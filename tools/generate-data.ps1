# Builds ..\emoji.tsv (the plugin's embedded data) from Unicode's emoji-test.txt and the CLDR English annotations.
# Usage: pwsh tools\generate-data.ps1     (downloads the files named in tools\sources.lock.json into tools\sources\ when they are\n# missing, checks their SHA-256, writes emoji.tsv at the repository root). tools\sources\ is not committed.
# One line per emoji: emoji <TAB> name <TAB> group <TAB> keywords joined by '|'. Only fully-qualified emoji, without
# skin-tone and hair variants, so each emoji appears once.
$ErrorActionPreference = 'Stop'
$sources = Join-Path $PSScriptRoot 'sources'
$lock = Get-Content (Join-Path $PSScriptRoot 'sources.lock.json') -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Force $sources | Out-Null
foreach ($s in $lock.sources) {
    $path = Join-Path $sources $s.file
    if (-not (Test-Path $path)) { Invoke-WebRequest -Uri $s.url -OutFile $path }
    $hash = (Get-FileHash $path -Algorithm SHA256).Hash
    if ($hash -ne $s.sha256) { throw "$($s.file) does not match the pinned SHA-256 (got $hash). Update tools\sources.lock.json if the change is meant." }
}
$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'emoji.tsv'

function Read-Annotations($file, $root) {
    $json = Get-Content (Join-Path $sources $file) -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    $json[$root]['annotations']
}
$base = Read-Annotations 'annotations.json' 'annotations'
$derived = Read-Annotations 'annotationsDerived.json' 'annotationsDerived'
$fe0f = [string][char]0xFE0F

function Find-Annotation($emoji) {
    foreach ($table in $base, $derived) {
        foreach ($key in $emoji, $emoji.Replace($fe0f, '')) {
            if ($table.ContainsKey($key)) { return $table[$key] }
        }
    }
    $null
}

$group = ''
$lines = [System.Collections.Generic.List[string]]::new()
$seen = [System.Collections.Generic.HashSet[string]]::new()
$missing = 0
foreach ($line in Get-Content (Join-Path $sources 'emoji-test.txt') -Encoding UTF8) {
    if ($line -match '^# group: (.+)$') { $group = $Matches[1]; continue }
    if ($line -notmatch '^([0-9A-F ]+?)\s*; fully-qualified\s+# \S+ E[0-9.]+ (.+)$') { continue }
    $codes = $Matches[1].Trim() -split ' ' | ForEach-Object { [Convert]::ToInt32($_, 16) }
    $fallbackName = $Matches[2]
    if ($codes | Where-Object { ($_ -ge 0x1F3FB -and $_ -le 0x1F3FF) -or ($_ -ge 0x1F9B0 -and $_ -le 0x1F9B3) }) { continue }
    $emoji = -join ($codes | ForEach-Object { [char]::ConvertFromUtf32($_) })
    if (-not $seen.Add($emoji)) { continue }
    $note = Find-Annotation $emoji
    $name = if ($note -and $note['tts']) { $note['tts'][0] } else { $missing++; $fallbackName }
    $keywords = if ($note -and $note['default']) { @($note['default'] | Where-Object { $_ -ne $name }) } else { @() }
    $lines.Add(($emoji, $name, $group, ($keywords -join '|')) -join "`t")
}
[System.IO.File]::WriteAllText($out, ($lines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
"$($lines.Count) emoji written to $out ($missing without a CLDR name)"
