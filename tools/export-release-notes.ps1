param(
    [Parameter(Mandatory)] [string]$Tag,
    [Parameter(Mandatory)] [string]$Output
)

$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'Release notes require a stable vMAJOR.MINOR.PATCH tag.'
}

$version = [regex]::Escape($Tag.Substring(1))
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$pattern = '(?ms)^## \[' + $version + '\][^\r\n]*\r?\n(?<notes>.*?)(?=^## \[|\z)'
$notes = foreach ($language in @(
    @{ Title = 'English'; File = 'CHANGELOG.md' },
    @{ Title = "T$([char]0x00FC)rk$([char]0x00E7)e"; File = 'CHANGELOG.tr.md' }
)) {
    $file = Join-Path $repositoryRoot $language.File
    $matches = [regex]::Matches((Get-Content -LiteralPath $file -Raw -Encoding utf8), $pattern)
    if ($matches.Count -ne 1 -or [string]::IsNullOrWhiteSpace($matches[0].Groups['notes'].Value)) {
        throw "Expected one non-empty $Tag entry in $($language.File)."
    }

    "## $($language.Title)`n`n$($matches[0].Groups['notes'].Value.Trim())"
}

Set-Content -LiteralPath $Output -Encoding utf8 -Value ($notes -join "`n`n")
