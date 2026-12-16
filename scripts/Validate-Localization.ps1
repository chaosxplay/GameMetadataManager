$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectRoot = Join-Path $repoRoot "src/GameMetadataManager"
$basePath = Join-Path $projectRoot "Strings.resx"
$englishPath = Join-Path $projectRoot "Strings.en.resx"
$legacyMapPath = Join-Path $projectRoot "Localization/legacy-map.json"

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

$base = Read-ResourceFile $basePath
$english = Read-ResourceFile $englishPath
$traditional = Read-ResourceFile (Join-Path $projectRoot "Strings.zh-TW.resx")

$missingEnglish = @($base.Entries.Keys | Where-Object { -not $english.Entries.ContainsKey($_) })
$extraEnglish = @($english.Entries.Keys | Where-Object { -not $base.Entries.ContainsKey($_) })
if ($missingEnglish.Count -gt 0 -or $extraEnglish.Count -gt 0) {
    if ($missingEnglish.Count -gt 0) { Write-Host "Missing English keys: $($missingEnglish -join ', ')" }
    if ($extraEnglish.Count -gt 0) { Write-Host "Unknown English keys: $($extraEnglish -join ', ')" }
    throw "English resources must contain exactly the same keys as Strings.resx."
}

$languageFiles = @(Get-ChildItem -LiteralPath $projectRoot -Filter "Strings.*.resx" -File)
foreach ($file in $languageFiles) {
    if ($file.Name -eq "Strings.en.resx") { continue }
    $culture = $file.BaseName.Substring("Strings.".Length)
    $localized = Read-ResourceFile $file.FullName
    $unknown = @($localized.Entries.Keys | Where-Object { -not $base.Entries.ContainsKey($_) })
    if ($unknown.Count -gt 0) {
        throw "Unknown keys in $($file.Name): $($unknown -join ', ')"
    }

    $missing = @($base.Entries.Keys | Where-Object { -not $localized.Entries.ContainsKey($_) })
    if ($culture -eq "zh-TW") {
        $missingSemantic = @($missing | Where-Object { -not $_.StartsWith("Legacy_", [StringComparison]::Ordinal) })
        if ($missingSemantic.Count -gt 0) {
            throw "$($file.Name) is missing semantic localization key(s): $($missingSemantic -join ', '). Add every new/maintained key to all supported languages."
        }
        $missingLegacy = @($missing | Where-Object { $_.StartsWith("Legacy_", [StringComparison]::Ordinal) })
        if ($missingLegacy.Count -gt 0) {
            Write-Warning "$($file.Name) uses automatic Simplified-to-Traditional conversion for $($missingLegacy.Count) legacy compatibility string(s)."
        }
    }
    elseif ($missing.Count -gt 0) {
        throw "$($file.Name) is missing $($missing.Count) localization key(s): $($missing -join ', ')"
    }
}

if (-not (Test-Path -LiteralPath $legacyMapPath -PathType Leaf)) {
    throw "Legacy localization map not found: $legacyMapPath"
}
$legacyMap = Get-Content -LiteralPath $legacyMapPath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$legacyKeys = @($legacyMap.Values)
if ($legacyKeys.Count -ne ($legacyKeys | Select-Object -Unique).Count) {
    throw "The legacy localization map contains duplicate resource keys."
}
$legacyResourceKeys = @($base.Entries.Keys | Where-Object { $_.StartsWith("Legacy_", [StringComparison]::Ordinal) })
$unmappedLegacy = @($legacyResourceKeys | Where-Object { -not ($legacyKeys -contains $_) })
if ($unmappedLegacy.Count -gt 0) {
    throw "Unmapped legacy resource keys: $($unmappedLegacy -join ', ')"
}

foreach ($sourceText in $legacyMap.Keys) {
    $key = [string]$legacyMap[$sourceText]
    if (-not $key.StartsWith("Legacy_", [StringComparison]::Ordinal)) {
        throw "Legacy map entry '$sourceText' does not use a Legacy_ resource key."
    }
    if (-not $base.Entries.ContainsKey($key) -or -not $english.Entries.ContainsKey($key)) {
        throw "Legacy map entry '$sourceText' refers to missing resource '$key'."
    }
    $normalizedSource = [regex]::Replace($sourceText, '\r\n?', [string][char]10)
    $normalizedResource = [regex]::Replace($base.Entries[$key], '\r\n?', [string][char]10)
    if ($normalizedResource -cne $normalizedSource) {
        throw "Legacy source text does not match Strings.resx for key '$key'."
    }
}

$codeFiles = Get-ChildItem -LiteralPath $projectRoot -Filter "*.cs" -File -Recurse
foreach ($file in $codeFiles) {
    $source = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $matches = [regex]::Matches($source, 'UiText\.(?:Get|Format)\(\s*"([^"]+)"')
    foreach ($match in $matches) {
        $key = $match.Groups[1].Value
        if (-not $base.Entries.ContainsKey($key) -or -not $english.Entries.ContainsKey($key)) {
            throw "$($file.Name) references missing localization key '$key'. Add it to Strings.resx and Strings.en.resx."
        }
    }
}

# Guard the actual WinForms surface against new hard-coded Chinese text that is not in the
# compatibility catalog. Dynamic values (game names, ROM paths, provider payloads) are not
# translated; only literal UI/source fragments are checked here.
$uiSourceFiles = @(Get-ChildItem -LiteralPath $projectRoot -Filter "*.cs" -File -Recurse | Where-Object { $_.Name -ne "UiText.cs" })
$launcherSourcePath = Join-Path $repoRoot "src/Launcher/Launcher.cs"
if (Test-Path -LiteralPath $launcherSourcePath -PathType Leaf) { $uiSourceFiles += Get-Item -LiteralPath $launcherSourcePath }

foreach ($file in $uiSourceFiles) {
    $name = [System.IO.Path]::GetRelativePath($projectRoot, $file.FullName)
    $source = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $stringLiterals = [regex]::Matches($source, '(?:\$|@|\$@|@\$)?"((?:\\.|[^"\\])*)"')
    foreach ($literalMatch in $stringLiterals) {
        $literal = $literalMatch.Groups[1].Value
        $literal = $literal.Replace('\r\n', "`n").Replace('\n', "`n").Replace('\r', "`r").Replace('\"', '"').Replace('\\', '\')
        if (-not [regex]::IsMatch($literal, '[\u3400-\u9fff]')) { continue }
        # The window title is deliberately assembled per culture in UpdateWindowTitle().
        if ($literal -ceq "遊戲資料管理器 - Game Metadata Manager v1.0.0") { continue }
        $mappingKeys = @($legacyMap.Keys)
        if ($name -like "*Launcher.cs") {
            $mappingKeys = @([regex]::Matches($source, 'new KeyValuePair<string, string>\("((?:\\.|[^"\\])*)",') | ForEach-Object { $_.Groups[1].Value })
        }
        $hasLegacyMapping = $false
        foreach ($sourceText in $mappingKeys) {
            if ($literal.Contains([string]$sourceText)) {
                $hasLegacyMapping = $true
                break
            }
        }
        if (-not $hasLegacyMapping) {
            $line = ($source.Substring(0, $literalMatch.Index) -split "`n").Count
            throw "$name contains untranslated hard-coded Chinese UI text at line ${line}: '$literal'. Add a legacy mapping or use UiText.Get/Format."
        }
    }
}

foreach ($file in $codeFiles) {
    $source = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $formatMatches = [regex]::Matches($source, 'UiText\.Format\(\s*"([^"]+)"')
    foreach ($match in $formatMatches) {
        $key = $match.Groups[1].Value
        $placeholderPattern = '\{(\d+)(?:,[^}]*)?\}'
        $sourcePlaceholders = @([regex]::Matches($base.Entries[$key], $placeholderPattern) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        $englishPlaceholders = @([regex]::Matches($english.Entries[$key], $placeholderPattern) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        $traditionalPlaceholders = @([regex]::Matches($traditional.Entries[$key], $placeholderPattern) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        if (($sourcePlaceholders -join ",") -ne ($englishPlaceholders -join ",") -or
            ($sourcePlaceholders -join ",") -ne ($traditionalPlaceholders -join ",")) {
            throw "Format placeholders do not match across languages for resource '$key'."
        }
    }
}

Write-Host "Localization validation passed: $($base.Entries.Count) source/English keys, $($legacyKeys.Count) legacy mappings, $($languageFiles.Count + 1) localized resource files."
