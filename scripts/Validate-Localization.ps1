$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectRoot = Join-Path $repoRoot "src/GameMetadataManager"
$resourcePaths = @(
    (Join-Path $projectRoot "Strings.resx"),
    (Join-Path $projectRoot "Strings.zh-TW.resx"),
    (Join-Path $projectRoot "Strings.en.resx")
)

function Read-ResourceFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Localization resource file not found: $Path"
    }

    [xml]$document = Get-Content -LiteralPath $Path -Raw -Encoding UTF8
    $entries = [System.Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($item in $document.root.data) {
        $key = [string]$item.name
        if ([string]::IsNullOrWhiteSpace($key)) { throw "An empty resource key was found in $Path." }
        if ($entries.ContainsKey($key)) { throw "Duplicate localization key '$key' in $Path." }
        $value = [string]$item.value
        if ([string]::IsNullOrWhiteSpace($value)) { throw "Localization value '$key' is empty in $Path." }
        $entries.Add($key, $value)
    }
    return [pscustomobject]@{ Path = $Path; Entries = $entries }
}

$resources = @($resourcePaths | ForEach-Object { Read-ResourceFile $_ })
$base = $resources[0]
$traditional = $resources[1]
$english = $resources[2]

foreach ($localized in @($traditional, $english)) {
    $missing = @($base.Entries.Keys | Where-Object { -not $localized.Entries.ContainsKey($_) })
    $extra = @($localized.Entries.Keys | Where-Object { -not $base.Entries.ContainsKey($_) })
    if ($missing.Count -gt 0 -or $extra.Count -gt 0) {
        if ($missing.Count -gt 0) { Write-Host "Missing keys in $($localized.Path): $($missing -join ', ')" }
        if ($extra.Count -gt 0) { Write-Host "Unknown keys in $($localized.Path): $($extra -join ', ')" }
        throw "All supported language resources must contain exactly the same keys."
    }
}

$sourceFiles = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot "src") -Filter "*.cs" -File -Recurse)
foreach ($file in $sourceFiles) {
    $source = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $relativePath = [System.IO.Path]::GetRelativePath($repoRoot, $file.FullName)

    # All user-visible text must be stored in shared resources. Dynamic values are still
    # allowed; only literal CJK strings in C# source are rejected.
    $stringLiterals = [regex]::Matches($source, '(?:\$|@|\$@|@\$)?"((?:\\.|[^"\\])*)"')
    foreach ($literalMatch in $stringLiterals) {
        $literal = $literalMatch.Groups[1].Value
        $literal = $literal.Replace('\r\n', "`n").Replace('\n', "`n").Replace('\r', "`r").Replace('\\"', '"').Replace('\\\\', '\\')
        if ([regex]::IsMatch($literal, '[\u3400-\u9fff]')) {
            $line = ($source.Substring(0, $literalMatch.Index) -split "`n").Count
            throw "$relativePath contains hard-coded Chinese text at line ${line}: '$literal'. Move it to the shared localization resources."
        }
    }

    $keyMatches = [regex]::Matches($source, '(?:UiText|LauncherText)\.(?:Get|Format|GetInvariant|FormatInvariant)\(\s*"([^"]+)"')
    foreach ($match in $keyMatches) {
        $key = $match.Groups[1].Value
        foreach ($localized in $resources) {
            if (-not $localized.Entries.ContainsKey($key)) {
                throw "$relativePath references missing localization key '$key' in $($localized.Path)."
            }
        }
    }

    $formatMatches = [regex]::Matches($source, '(?:UiText|LauncherText)\.Format(?:Invariant)?\(\s*"([^"]+)"')
    foreach ($match in $formatMatches) {
        $key = $match.Groups[1].Value
        $placeholderPattern = '\{(\d+)(?:,[^}:]+)?(?::[^}]+)?\}'
        $sets = @()
        foreach ($localized in $resources) {
            $sets += ,@([regex]::Matches($localized.Entries[$key], $placeholderPattern) |
                ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        }
        if (($sets[0] -join ",") -ne ($sets[1] -join ",") -or
            ($sets[0] -join ",") -ne ($sets[2] -join ",")) {
            throw "Format placeholders do not match across languages for resource '$key'."
        }
    }
}

Write-Host "Localization validation passed: $($base.Entries.Count) shared keys across three languages; no hard-coded Chinese C# strings."
