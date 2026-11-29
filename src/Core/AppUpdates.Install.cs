using System.Diagnostics;
using System.Globalization;

namespace BongoCatAutoClaim.Core;

internal static partial class AppUpdates
{
    private const string ApplySwitch = "--apply-update";
    private const string UpdatedSwitch = "--updated";
    private const string StagePrefix = ".bongocat-update-";
    private const string HelperFile = "apply.exe";
    private const string CandidateFile = "candidate.exe";
    private const string BackupFile = "previous.exe";
    private const string RetainedMarker = "retained";

    public static async Task PrepareInstallAsync(Update update, CancellationToken cancellationToken)
    {
        string current = Environment.ProcessPath ?? throw new IOException("The current executable path is unavailable.");
        string token = Guid.NewGuid().ToString("N");
        string stage = StagePath(current, token);
        Directory.CreateDirectory(stage);
        bool handedOff = false;
        try
        {
            string candidate = Path.Combine(stage, CandidateFile);
            await DownloadAsync(update, candidate, cancellationToken);
            var version = FileVersionInfo.GetVersionInfo(candidate);
            if (new Version(version.FileMajorPart, version.FileMinorPart, version.FileBuildPart, version.FilePrivatePart) != update.Version)
            {
                throw new InvalidDataException("The executable version does not match the release tag.");
            }

            string helper = Path.Combine(stage, HelperFile);
            await Task.Run(() => File.Copy(current, helper), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "ready"));
            using var currentProcess = Process.GetCurrentProcess();
            using var worker = Start(helper, ApplySwitch, token, Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
                currentProcess.StartTime.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture));
            try
            {
                int signaled = await Task.Run(() => WaitHandle.WaitAny([ready, cancellationToken.WaitHandle], TimeSpan.FromSeconds(15)));
                cancellationToken.ThrowIfCancellationRequested();
                if (signaled != 0) throw new IOException("The update helper did not start.");
                handedOff = true;
            }
            finally
            {
                if (!handedOff && !worker.HasExited)
                {
                    worker.Kill();
                    worker.WaitForExit(5000);
                }
            }
        }
        finally
        {
            if (!handedOff) CleanStage(stage);
        }
    }

    public static int Apply(string[] args)
    {
        string? stage = null;
        string? target = null;
        bool oldExited = false;
        bool installed = false;
        Process? replacement = null;
        try
        {
            if (args.Length != 4 || args[0] != ApplySwitch || !Guid.TryParseExact(args[1], "N", out _) ||
                !int.TryParse(args[2], CultureInfo.InvariantCulture, out int parentId) ||
                !long.TryParse(args[3], CultureInfo.InvariantCulture, out long parentStart))
            {
                return 1;
            }

            string token = args[1];
            using var parent = Process.GetProcessById(parentId);
            if (parent.StartTime.ToFileTimeUtc() != parentStart) return 1;
            target = parent.MainModule?.FileName;
            if (target is null) return 1;
            stage = StagePath(target, token);
            if (!string.Equals(Environment.ProcessPath, Path.Combine(stage, HelperFile), StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            using var ready = EventWaitHandle.OpenExisting(EventName(token, "ready"));
            using var started = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "started"));
            ready.Set();
            if (!parent.WaitForExit(30000)) return 1;
            oldExited = true;

            string backup = Path.Combine(stage, BackupFile);
            File.Replace(Path.Combine(stage, CandidateFile), target, backup);
            installed = true;
            replacement = Start(target, UpdatedSwitch, token);

            var timeout = Stopwatch.StartNew();
            while (!started.WaitOne(200))
            {
                if (replacement.HasExited || timeout.Elapsed > TimeSpan.FromSeconds(30))
                {
                    throw new IOException("The new version did not finish starting.");
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write("Could not install update: " + ex.Message);
            if (!oldExited || target is null || stage is null) return 1;

            try
            {
                if (replacement is { HasExited: false })
                {
                    replacement.Kill();
                    if (!replacement.WaitForExit(5000)) return 1;
                }

                if (installed) File.Replace(Path.Combine(stage, BackupFile), target, null);
                Start(target, UpdatedSwitch, args[1], "failed").Dispose();
            }
            catch (Exception rollbackError)
            {
                Log.Write("Could not restore the previous version: " + rollbackError.Message);
            }
            return 1;
        }
        finally
        {
            replacement?.Dispose();
        }
    }

    public static string? CompletedToken(string[] args)
    {
        if ((args.Length == 2 || (args.Length == 3 && args[2] == "failed")) &&
            args[0] == UpdatedSwitch && Guid.TryParseExact(args[1], "N", out _))
        {
            return args[1];
        }
        return null;
    }

    public static void Finish(string token, bool failed)
    {
        if (!failed)
        {
            try
            {
                using var started = EventWaitHandle.OpenExisting(EventName(token, "started"));
                started.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return;
            }
        }

        string stage = StagePath(Environment.ProcessPath!, token);
        _ = Task.Run(async () =>
        {
            for (int attempt = 0; attempt < 20 && !CleanStage(stage, keepBackup: !failed); attempt++)
            {
                await Task.Delay(500);
            }
        });
    }

    private static Process Start(string executable, params string[] args)
    {
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false
        };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("Could not start " + Path.GetFileName(executable));
    }

    private static string StagePath(string executable, string token) =>
        Path.Combine(Path.GetDirectoryName(executable)!, StagePrefix + token);

    private static string EventName(string token, string state) => $@"Local\BongoCatAutoClaim.Update.{token}.{state}";

    public static void PrunePreviousBuilds()
    {
        if (Environment.ProcessPath is not { } executable) return;
        string folder = Path.GetDirectoryName(executable)!;
        try
        {
            foreach (string stage in Directory.EnumerateDirectories(folder, StagePrefix + "*"))
            {
                string name = Path.GetFileName(stage);
                if (!name.StartsWith(StagePrefix, StringComparison.Ordinal) ||
                    !Guid.TryParseExact(name[StagePrefix.Length..], "N", out _) ||
                    File.GetAttributes(stage).HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                string marker = Path.Combine(stage, RetainedMarker);
                if (File.Exists(marker) && DateTime.UtcNow - File.GetLastWriteTimeUtc(marker) >= TimeSpan.FromDays(1))
                    CleanStage(stage);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write("Could not prune old update backups: " + ex.Message);
        }
    }

    private static bool CleanStage(string stage, bool keepBackup = false)
    {
        try
        {
            if (!Directory.Exists(stage)) return true;
            if (File.GetAttributes(stage).HasFlag(FileAttributes.ReparsePoint)) return false;
            File.Delete(Path.Combine(stage, HelperFile));
            File.Delete(Path.Combine(stage, CandidateFile));
            if (keepBackup && File.Exists(Path.Combine(stage, BackupFile)))
            {
                File.WriteAllText(Path.Combine(stage, RetainedMarker), "");
                return true;
            }

            File.Delete(Path.Combine(stage, BackupFile));
            File.Delete(Path.Combine(stage, RetainedMarker));
            if (!Directory.EnumerateFileSystemEntries(stage).Any()) Directory.Delete(stage);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
