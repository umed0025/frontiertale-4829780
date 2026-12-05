[CmdletBinding()]
param(
    [string] $GamePath,
    # 改訳を当てる前の公式の ja_JP.json。導入後はゲームフォルダの ja_JP.json が改訳済みになるため、バックアップを使う。
    [string] $BaseJapanesePath,
    [string] $OutputDirectory = (Join-Path $PSScriptRoot '../.codex-local/artifacts/27112553'),
    # 改訳していないキーも含めて用語の不一致を一覧にする。生成は止めない。
    [switch] $ReportAll
)

$ErrorActionPreference = 'Stop'

if (-not $GamePath) {
    $sourceFile = Join-Path $PSScriptRoot '../.codex-local/game-source.json'
    $GamePath = (Get-Content -LiteralPath $sourceFile -Raw | ConvertFrom-Json).sourcePath
}

$localizationPath = Join-Path $GamePath 'FrontierTale_Data/StreamingAssets/Localization'
$installedJapanesePath = Join-Path $localizationPath 'ja_JP.json'
$sourcePath = Join-Path $localizationPath 'zh_CN.json'
$keyMapPath = Join-Path $localizationPath 'LocalizationKeyMap.json'

if (-not $BaseJapanesePath) {
    $backupPath = Join-Path $PSScriptRoot '../.codex-local/artifacts/27112553/official-ja_JP.json'
    $BaseJapanesePath = if (Test-Path -LiteralPath $backupPath) { $backupPath } else { $installedJapanesePath }
}

$expectedHashes = @{
    $BaseJapanesePath = 'FF9BE568709B52629544B88BAFF9EE61E7BAE097AB183B678D4DED718CA7903C'
    $sourcePath = '21CA6A27C3C3B4216EB933CE199B2B1613BCE38E5C4EA9B6A94E97800AC5CECA'
}

foreach ($file in $expectedHashes.Keys) {
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expectedHashes[$file]) {
        throw "Localization data differs from Steam build 27112553: $file"
    }
}

$outputPath = Join-Path $OutputDirectory 'ja_JP.json'
if ($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($outputPath) -eq
    (Resolve-Path -LiteralPath $installedJapanesePath).ProviderPath) {
    throw 'Set OutputDirectory to a folder outside the installed localization directory.'
}

$japanese = Get-Content -LiteralPath $BaseJapanesePath -Raw | ConvertFrom-Json -AsHashtable
$source = Get-Content -LiteralPath $sourcePath -Raw | ConvertFrom-Json -AsHashtable
$keyMap = Get-Content -LiteralPath $keyMapPath -Raw | ConvertFrom-Json -AsHashtable
$overridesPath = Join-Path $PSScriptRoot 'ja-JP.overrides.json'
$overrides = Get-Content -LiteralPath $overridesPath -Raw | ConvertFrom-Json -AsHashtable
$glossaryPath = Join-Path $PSScriptRoot 'glossary.json'
$glossary = (Get-Content -LiteralPath $glossaryPath -Raw | ConvertFrom-Json -AsHashtable).terms

$placeholderPattern = '(?<!\{)\{\d+(?:,[+-]?\d+)?(?::[^{}]+)?\}(?!\})'
$tagPattern = '<\/?[A-Za-z][^<>]*>'
foreach ($key in $overrides.Keys) {
    $translation = $overrides[$key]
    if (-not $source.Contains($key) -or -not $japanese.Contains($key)) {
        throw "Unknown localization key: $key"
    }
    if ($translation -isnot [string] -or [string]::IsNullOrWhiteSpace($translation)) {
        throw "Invalid translation: $key"
    }

    $original = $source[$key]
    $sourceFields = ([regex]::Matches($original, $placeholderPattern).Value | Sort-Object -CaseSensitive) -join '|'
    $translatedFields = ([regex]::Matches($translation, $placeholderPattern).Value | Sort-Object -CaseSensitive) -join '|'
    $sourceTags = [regex]::Matches($original, $tagPattern).Value -join '|'
    $translatedTags = [regex]::Matches($translation, $tagPattern).Value -join '|'
    if ($sourceFields -cne $translatedFields -or $sourceTags -cne $translatedTags) {
        throw "Formatting differs from the source: $key"
    }

    $japanese[$key] = $translation
}

# 用語集の訳語。原文の語ごとに、使ってよい訳語の一覧を持つ。
$allowedTerms = @{}
foreach ($term in $glossary) {
    $allowedTerms[$term.zh] = @($term.ja) + @($term.variants | Where-Object { $_ })
}

# アイテム名や建物名などの名称キーから、原文の名称と訳語の対応を作る。
# 名称キーの多くは LocalizationKeyMap.json で shared.auto.* などの実体のキーを参照している。
$namePattern = '^(itemconfig|buildingconfig|npcconfig|gatherconfig|bookconfig|statsconfig|rarityconfig|equipmentconfig|weaponconfig|animalconfig|goodsconfig|itemsetconfig|upgradeconfig|planconfig|shopconfig|randomdropconfig)\.\d+\.name$|\.mapname$|^npcextraconfig\.\d+\.race$'
$nameKeys = @($source.Keys) + @($keyMap.Keys) | Where-Object { $_ -match $namePattern }
$names = @{}
foreach ($nameKey in $nameKeys) {
    $target = if ($keyMap.Contains($nameKey)) { $keyMap[$nameKey] } else { $nameKey }
    $sourceName = $source[$target]
    if (-not $sourceName -or $sourceName.Length -lt 2 -or $sourceName -match '[{<\r\n]') { continue }
    if (-not $names.Contains($sourceName)) { $names[$sourceName] = [System.Collections.Generic.HashSet[string]]::new() }
    [void]$names[$sourceName].Add($japanese[$target])
}
foreach ($sourceName in $names.Keys) {
    if ($names[$sourceName].Count -gt 1 -and -not $allowedTerms.Contains($sourceName)) {
        Write-Warning "Name has several translations: $sourceName => $($names[$sourceName] -join ' / ')"
    }
}

function Find-TermMismatch([string] $key) {
    $original = $source[$key]
    $translation = $japanese[$key]
    foreach ($sourceTerm in $allowedTerms.Keys) {
        if ($original.Contains($sourceTerm) -and -not ($allowedTerms[$sourceTerm] | Where-Object { $translation.Contains($_) })) {
            "[$key] $sourceTerm => $($allowedTerms[$sourceTerm] -join '/')"
        }
    }
    foreach ($sourceName in $names.Keys) {
        if (-not $original.Contains($sourceName) -or $allowedTerms.Contains($sourceName)) { continue }
        if (-not ($names[$sourceName] | Where-Object { $translation.Contains($_) })) {
            "[$key] $sourceName => $($names[$sourceName] -join '/')"
        }
    }
}

$mismatches = @($overrides.Keys | Sort-Object | ForEach-Object { Find-TermMismatch $_ })
if ($mismatches) {
    throw "Translations do not follow the glossary or item names:`n$($mismatches -join "`n")"
}

if ($ReportAll) {
    $source.Keys | Where-Object { -not $overrides.Contains($_) } | Sort-Object | ForEach-Object { Find-TermMismatch $_ } |
        ForEach-Object { Write-Warning "Not in overrides: $_" }
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$japanese | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $outputPath -Encoding utf8NoBOM
Get-Item -LiteralPath $outputPath
