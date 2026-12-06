# Launch a built native browser in an isolated profile, never an existing profile.
param([Parameter(Mandatory=$true)][string]$BrowserExe)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $BrowserExe).Path
if ([IO.Path]::GetFileName($exe) -ne 'firefox.exe') { throw 'Expected experimental Gecko artifact executable firefox.exe' }
$profile = Join-Path $env:LOCALAPPDATA 'PTGamingSK\WOLF Rebuild Lab\Profile'
$template = Join-Path $PSScriptRoot '..\profile'
if (!(Test-Path -LiteralPath $profile)) {
  New-Item -ItemType Directory -Path $profile | Out-Null
  Copy-Item -LiteralPath (Join-Path $template 'user.js') -Destination $profile
  Copy-Item -LiteralPath (Join-Path $template 'chrome') -Destination $profile -Recurse
}
Write-Host 'Experimental WOLF build: only dummy credentials. No automatic updates or cloud sync yet.'
Start-Process -FilePath $exe -ArgumentList "-no-remote -profile `"$profile`" about:logins"
