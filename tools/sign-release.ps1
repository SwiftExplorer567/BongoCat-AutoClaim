param(
    [Parameter(Mandatory)] [string]$Tag,
    [Parameter(Mandatory)] [string]$Executable
)

$ErrorActionPreference = 'Stop'
$publicText = $env:SIGNING_PUBLIC_KEY
$privateText = $env:SIGNING_PRIVATE_KEY
if (-not $publicText -and -not $privateText) { return }
if (-not $publicText -or -not $privateText) {
    throw 'Configure both the release signing public variable and private secret.'
}
if ($Tag -cnotmatch '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'Use a stable vMAJOR.MINOR.PATCH tag.'
}

$file = Get-Item -LiteralPath $Executable
if ($file.Name -cne 'BongoCatAutoClaim.exe') { throw 'Unexpected release executable name.' }
$version = $file.VersionInfo
$expectedTag = 'v{0}.{1}.{2}' -f $version.FileMajorPart, $version.FileMinorPart, $version.FileBuildPart
if ($Tag -cne $expectedTag -or $version.FilePrivatePart -ne 0) {
    throw 'The executable version does not match the tag.'
}

$rsa = [System.Security.Cryptography.RSA]::Create()
$key = [Convert]::FromBase64String($privateText)
try {
    $bytesRead = 0
    $rsa.ImportPkcs8PrivateKey($key, [ref]$bytesRead)
    if ($bytesRead -ne $key.Length -or $rsa.KeySize -lt 2048 -or $rsa.KeySize -gt 8192 -or
        [Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()) -cne $publicText) {
        throw 'The release signing keys do not match or use an unsupported key size.'
    }

    $sha = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $material = @('SwiftExplorer567/BongoCat-AutoClaim', $Tag, $file.Name,
        $file.Length.ToString([Globalization.CultureInfo]::InvariantCulture), $sha) -join "`n"
    $signature = $rsa.SignData([Text.Encoding]::UTF8.GetBytes($material),
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllBytes($file.FullName + '.sig', $signature)
} finally {
    [Array]::Clear($key)
    $rsa.Dispose()
}
