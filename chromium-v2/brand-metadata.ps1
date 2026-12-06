# Optional development-only metadata patch. Run after prepare, before build.
# This changes only upstream branding resource strings; not installer identity or icons.
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:SystemDrive 'wolf2\chromium\src'
$path = Join-Path $root 'chrome\app\theme\chromium\BRANDING'
if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Chromium BRANDING not found.' }
$content = [IO.File]::ReadAllText($path)
$values = @{
  PRODUCT_FULLNAME = 'WOLF Browser'
  PRODUCT_SHORTNAME = 'WOLF'
  PRODUCT_INSTALLER_FULLNAME = 'WOLF Browser Installer'
  PRODUCT_INSTALLER_SHORTNAME = 'WOLF Installer'
}
foreach ($key in $values.Keys) {
  $pattern = '(?m)^' + [regex]::Escape($key) + '=[^\r\n]*'
  if ([regex]::Matches($content, $pattern).Count -ne 1) { throw "Unexpected branding format: $key" }
  $content = [regex]::Replace($content, $pattern, "$key=$($values[$key])")
}
[IO.File]::WriteAllText($path, $content, [Text.UTF8Encoding]::new($false))
Write-Host 'Development product name updated. Upstream copyright and license unchanged.'
