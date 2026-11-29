using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace BongoCatAutoClaim.Core;

internal static partial class AppUpdates
{
    private const string Repository = "SwiftExplorer567/BongoCat-AutoClaim";
    private const string AssetName = "BongoCatAutoClaim.exe";
    private const long MaxAssetSize = 256L * 1024 * 1024;
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(25) };

    internal sealed record Update(Version Version, Uri Download, long Size, byte[] Sha256);

    public static Version CurrentVersion { get; } = Assembly.GetEntryAssembly()!.GetName().Version!;

    static AppUpdates()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("BongoCatAutoClaim/" + CurrentVersion.ToString(3));
        Client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        Client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    public static async Task<Update?> CheckAsync(CancellationToken cancellationToken, Version? installed = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var response = await Client.GetAsync(
            $"https://api.github.com/repos/{Repository}/releases/latest", HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var release = await response.Content.ReadFromJsonAsync<Release>(cancellationToken: deadline.Token);
        if (release is null || release.Draft || release.Prerelease ||
            !TryReadVersion(release.Tag, out Version? version) || version <= (installed ?? CurrentVersion))
        {
            return null;
        }

        if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            throw new PlatformNotSupportedException("GitHub releases currently provide a Windows x64 executable.");
        }

        var asset = release.Assets?.FirstOrDefault(a => a.Name == AssetName);
        string expectedUrl = $"https://github.com/{Repository}/releases/download/{release.Tag}/{AssetName}";
        if (asset is null || asset.Download != expectedUrl || asset.Size is <= 0 or > MaxAssetSize ||
            asset.Digest is not { Length: 71 } digest || !digest.StartsWith("sha256:", StringComparison.Ordinal))
        {
            throw new InvalidDataException("The release is missing a verifiable Windows download.");
        }

        var update = new Update(version!, new Uri(expectedUrl), asset.Size, Convert.FromHexString(digest[7..]));
        await VerifyPublishedSignatureAsync(release, update, deadline.Token);
        return update;
    }

    private static bool TryReadVersion(string? tag, out Version? version)
    {
        version = null;
        if (tag is not { Length: > 1 } || tag[0] != 'v' ||
            !Version.TryParse(tag[1..], out var parsed) || parsed.Build < 0 || parsed.Revision >= 0 ||
            tag != "v" + parsed.ToString(3))
        {
            return false;
        }

        version = new Version(parsed.Major, parsed.Minor, parsed.Build, 0);
        return true;
    }

    private static async Task DownloadAsync(Update update, string path, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        var token = deadline.Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, update.Download);
        request.Headers.Accept.ParseAdd("application/octet-stream");
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps ||
            response.Content.Headers.ContentLength is long length && length != update.Size)
        {
            throw new InvalidDataException("The update download has an unexpected address or size.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(token);
        await using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            int read = await source.ReadAsync(buffer, token);
            if (read == 0) break;
            total += read;
            if (total > update.Size) throw new InvalidDataException("The update download is too large.");
            sha256.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), token);
        }

        if (total != update.Size || !CryptographicOperations.FixedTimeEquals(sha256.GetHashAndReset(), update.Sha256))
        {
            throw new InvalidDataException("The update failed GitHub's SHA-256 and size checks.");
        }
    }

    private sealed record Release(
        [property: JsonPropertyName("tag_name")] string? Tag,
        bool Draft,
        bool Prerelease,
        Asset[]? Assets);

    private sealed record Asset(
        string? Name,
        [property: JsonPropertyName("browser_download_url")] string? Download,
        long Size,
        string? Digest);
}
