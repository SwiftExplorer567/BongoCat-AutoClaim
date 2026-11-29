using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace BongoCatAutoClaim.Core;

internal static partial class AppUpdates
{
    private const string SignatureName = AssetName + ".sig";
    private static readonly string? SigningPublicKey = Assembly.GetEntryAssembly()?
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "ReleaseSigningPublicKey")?.Value;

    private static async Task VerifyPublishedSignatureAsync(Release release, Update update, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(SigningPublicKey)) return;

        string signatureUrl = $"https://github.com/{Repository}/releases/download/{release.Tag}/{SignatureName}";
        var asset = release.Assets?.FirstOrDefault(a => a.Name == SignatureName);
        if (asset is null || asset.Download != signatureUrl || asset.Size is < 256 or > 1024)
            throw new InvalidDataException("The release is missing its required publisher signature.");

        using var request = new HttpRequestMessage(HttpMethod.Get, signatureUrl);
        request.Headers.Accept.ParseAdd("application/octet-stream");
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps ||
            response.Content.Headers.ContentLength is long length && length != asset.Size)
        {
            throw new InvalidDataException("The signature download has an unexpected address or size.");
        }

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        byte[] signature = new byte[(int)asset.Size];
        await body.ReadExactlyAsync(signature, cancellationToken);
        if (await body.ReadAsync(new byte[1], cancellationToken) != 0 ||
            !VerifyReleaseSignature(release.Tag!, update, signature, SigningPublicKey))
        {
            throw new InvalidDataException("The update failed publisher signature verification.");
        }
    }

    internal static bool VerifyReleaseSignature(string tag, Update update, byte[] signature, string publicKey)
    {
        using var rsa = RSA.Create();
        byte[] key = Convert.FromBase64String(publicKey);
        rsa.ImportSubjectPublicKeyInfo(key, out int bytesRead);

        string material = string.Join('\n', Repository, tag, AssetName,
            update.Size.ToString(CultureInfo.InvariantCulture), Convert.ToHexStringLower(update.Sha256));
        return bytesRead == key.Length && rsa.KeySize is >= 2048 and <= 8192 &&
            rsa.VerifyData(Encoding.UTF8.GetBytes(material), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }
}
