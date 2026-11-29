using BongoCatAutoClaim.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace BongoCatAutoClaim;

public static class Program
{
    // Same names as earlier versions, so old and new builds never run side by side
    private const string MutexName = @"Local\BongoCatAutoClaimSingleton";
    private const string ShowEventName = @"Local\BongoCatAutoClaimShowEvent";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.FirstOrDefault() == "--apply-update") return AppUpdates.Apply(args);

        string? updateToken = AppUpdates.CompletedToken(args);
        bool updateFailed = updateToken is not null && args.Length == 3;
        bool startMinimized = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (args.Any(a => a.Equals("--once", StringComparison.OrdinalIgnoreCase)))
        {
            RunHeadlessOnce();
            return 0;
        }

        using var mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Bring the running instance to the front instead
            try
            {
                using EventWaitHandle evt = EventWaitHandle.OpenExisting(ShowEventName);
                evt.Set();
            }
            catch { }
            return 0;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        EnsurePriFileMatchesExecutable();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(callbackParams =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App(startMinimized, showEvent, updateToken, updateFailed);
        });
        return 0;
    }

    /// <summary>
    /// WinUI looks up &lt;ExecutableName&gt;.pri in the extracted app directory.
    /// Browsers rename repeat downloads to "BongoCatAutoClaim (1).exe", which otherwise fails with
    /// "Cannot locate resource from 'ms-appx:///MainWindow.xaml'".
    /// </summary>
    private static void EnsurePriFileMatchesExecutable()
    {
        try
        {
            string? processPath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(processPath)) return;

            string exeBaseName = Path.GetFileNameWithoutExtension(processPath);
            if (string.IsNullOrWhiteSpace(exeBaseName) ||
                string.Equals(exeBaseName, "BongoCatAutoClaim", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string sourcePri = Path.Combine(AppContext.BaseDirectory, "BongoCatAutoClaim.pri");
            if (!File.Exists(sourcePri)) return;

            string matchingPri = Path.Combine(AppContext.BaseDirectory, exeBaseName + ".pri");
            if (!File.Exists(matchingPri))
            {
                File.Copy(sourcePri, matchingPri, overwrite: false);
            }

            string fallbackPri = Path.Combine(AppContext.BaseDirectory, "resources.pri");
            if (!File.Exists(fallbackPri))
            {
                File.Copy(sourcePri, fallbackPri, overwrite: false);
            }
        }
        catch { }
    }

    private static void RunHeadlessOnce()
    {
        string? gameDir = SteamLocator.FindBongoCatDirectory();
        if (!SteamLocator.IsValidBongoCatDirectory(gameDir)) return;

        byte[] raw = File.ReadAllBytes(GameFiles.DllPath(gameDir!));
        PatchResult res = PatchEngine.Analyze(raw, inspectOnly: false);
        if (res.Success && !res.AlreadyPatched && res.PatchedBytes != null)
        {
            File.WriteAllBytes(GameFiles.BackupPath(gameDir!), raw);
            File.WriteAllBytes(GameFiles.DllPath(gameDir!), res.PatchedBytes);
        }
    }
}
