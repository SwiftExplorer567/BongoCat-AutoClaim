namespace BongoCatAutoClaim.Core;

internal sealed record ReleaseNotes(string Version, IReadOnlyList<string> Changes)
{
    private static readonly Lazy<IReadOnlyList<ReleaseNotes>> English = new(() => Load("en"));
    private static readonly Lazy<IReadOnlyList<ReleaseNotes>> Turkish = new(() => Load("tr"));

    public static IReadOnlyList<ReleaseNotes> ForLanguage(bool turkish) => (turkish ? Turkish : English).Value;

    private static IReadOnlyList<ReleaseNotes> Load(string language)
    {
        using var stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream($"BongoCatAutoClaim.Changelog.{language}.md");
        if (stream is null) return [];

        using var reader = new StreamReader(stream);
        var releases = new List<ReleaseNotes>();
        List<string>? changes = null;
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("## [", StringComparison.Ordinal))
            {
                int end = line.IndexOf(']', 4);
                changes = null;
                if (end > 4 && System.Version.TryParse(line[4..end], out _))
                {
                    changes = [];
                    releases.Add(new ReleaseNotes(line[4..end], changes));
                }
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                changes?.Add(line[2..]);
            }
        }

        return releases;
    }
}
