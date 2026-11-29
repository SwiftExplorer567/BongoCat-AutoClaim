using System.Text.Json;

namespace BongoCatAutoClaim.Core;

internal enum ChestKind
{
    Cosmetic,
    Emote
}

internal sealed record ChestOpening(ChestKind Kind, DateTimeOffset ObservedAt);

internal sealed record ChestHistory(long Cosmetic, long Emote, IReadOnlyList<ChestOpening> Recent)
{
    public long Total => Cosmetic + Emote;
}

/// <summary>Records near-zero to full cooldown transitions seen while auto-claim is active.</summary>
internal sealed class ChestActivity
{
    private const int RecentLimit = 30;
    private readonly string _path;
    private (int ProcessId, int Cosmetic, int Emote, DateTimeOffset At)? _previous;
    private DateTimeOffset _retryAfter;
    private bool _pendingSave;
    private readonly bool _readFailed;

    public ChestHistory History { get; private set; } = new(0, 0, []);
    public bool StorageError { get; private set; }

    public ChestActivity() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BongoCatAutoClaim", "chest-history.json"))
    {
    }

    internal ChestActivity(string path)
    {
        _path = path;
        try
        {
            using var file = File.OpenRead(path);
            var history = JsonSerializer.Deserialize<ChestHistory>(file);
            if (history is null || history.Recent is null || history.Cosmetic < 0 || history.Emote < 0 ||
                history.Cosmetic > long.MaxValue - history.Emote ||
                history.Recent.Any(item => item is null || !Enum.IsDefined(item.Kind)))
            {
                throw new JsonException("Invalid chest history.");
            }

            History = history with { Recent = history.Recent.Take(RecentLimit).ToArray() };
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _readFailed = StorageError = true;
            Log.Write("Could not read chest history: " + ex.Message);
        }
    }

    public bool Observe(int? processId, bool autoClaimActive, int cosmetic, int emote, DateTimeOffset now)
    {
        bool changed = false;
        bool hadStorageError = StorageError;
        if (processId is int pid && autoClaimActive)
        {
            if (_previous is { } previous && previous.ProcessId == pid &&
                now >= previous.At && now - previous.At <= TimeSpan.FromSeconds(5))
            {
                bool cosmeticOpened = LooksLikeOpening(previous.Cosmetic, cosmetic);
                bool emoteOpened = LooksLikeOpening(previous.Emote, emote);
                if (cosmeticOpened || emoteOpened)
                {
                    List<ChestOpening> recent = [];
                    if (cosmeticOpened) recent.Add(new(ChestKind.Cosmetic, now));
                    if (emoteOpened) recent.Add(new(ChestKind.Emote, now));
                    History = new(
                        History.Cosmetic + (cosmeticOpened ? 1 : 0),
                        History.Emote + (emoteOpened ? 1 : 0),
                        recent.Concat(History.Recent).Take(RecentLimit).ToArray());
                    changed = _pendingSave = true;
                }
            }
            _previous = (pid, cosmetic, emote, now);
        }
        else
        {
            _previous = null;
        }

        if (_pendingSave && !_readFailed && now >= _retryAfter) Save(now);
        return changed || hadStorageError != StorageError;
    }

    // The game resets to a full cycle on success and to 60 seconds on failure.
    private static bool LooksLikeOpening(int before, int after) =>
        before is >= 0 and <= 4 &&
        after is >= ChestTimers.CycleSeconds - 5 and <= ChestTimers.CycleSeconds;

    private void Save(DateTimeOffset now)
    {
        string temp = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, History);
                file.Flush(flushToDisk: true);
            }
            File.Move(temp, _path, overwrite: true);
            _pendingSave = StorageError = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StorageError = true;
            _retryAfter = now.AddSeconds(30);
            Log.Write("Could not save chest history: " + ex.Message);
        }
    }
}
