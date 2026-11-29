namespace BongoCatAutoClaim.Core;

public static class Log
{
    private static readonly object Gate = new();
    public static string SessionId { get; } = Guid.NewGuid().ToString("N")[..12];
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BongoCatAutoClaim", "Logs");
    private static readonly string FilePath = Path.Combine(Folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{SessionId}.log");

    public static void Write(string text)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {text}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
