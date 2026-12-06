# Exports only bookmarks, never credentials, cookies or browser databases.
# Windows PowerShell 5.1+; output must be a new local HTML file.
param(
    [string]$Source = (Join-Path $env:LOCALAPPDATA 'PTGamingSK\WOLF Browser\bookmarks.json'),
    [string]$Output = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'WOLF-bookmarks.html')
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Source -PathType Leaf)) { throw 'WOLF bookmarks file not found. Specify the path for the appropriate WOLF 1.x profile.' }
if ((Get-Item -LiteralPath $Source).Length -gt 32MB) { throw 'Bookmarks file is unexpectedly large.' }
if (Test-Path -LiteralPath $Output) { throw 'Output already exists. Choose a new filename; nothing was overwritten.' }
if ([IO.Path]::GetExtension($Output) -ine '.html') { throw 'Output must have an .html extension.' }
$items = Get-Content -LiteralPath $Source -Raw -Encoding UTF8 | ConvertFrom-Json
$lines = [Collections.Generic.List[string]]::new()
$lines.Add('<!DOCTYPE NETSCAPE-Bookmark-file-1>')
$lines.Add('<META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">')
$lines.Add('<TITLE>WOLF Bookmarks</TITLE>')
$lines.Add('<H1>WOLF Bookmarks</H1>')
$lines.Add('<DL><p>')
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$count = 0
foreach ($item in $items) {
    $uri = $null
    if (![Uri]::TryCreate([string]$item.Url,[UriKind]::Absolute,[ref]$uri)) { continue }
    if ($uri.Scheme -notin @('http','https') -or !$uri.Host -or $uri.UserInfo) { continue }
    if (!$seen.Add($uri.AbsoluteUri)) { continue }
    $href = [Net.WebUtility]::HtmlEncode($uri.AbsoluteUri)
    $title = [Net.WebUtility]::HtmlEncode([string]$item.Title)
    if (!$title) { $title = $href }
    $lines.Add(('    <DT><A HREF="{0}">{1}</A>' -f $href,$title))
    $count++
}
$lines.Add('</DL><p>')
# CreateNew prevents overwriting even if another program creates the file meanwhile.
$stream = [IO.File]::Open($Output,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
try {
    $writer = [IO.StreamWriter]::new($stream,[Text.UTF8Encoding]::new($false))
    try { foreach ($line in $lines) { $writer.WriteLine($line) } } finally { $writer.Dispose() }
} finally { $stream.Dispose() }
Write-Host "Exported $count bookmarks to $Output. Source untouched."
