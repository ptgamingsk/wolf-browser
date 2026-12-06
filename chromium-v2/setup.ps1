# Development build only. Requires existing Git, VS C++ toolchain and Windows SDK.
param([string]$Version, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitOperatingSystem) {
    throw 'Windows x64 is required.'
}
$root = Join-Path $env:SystemDrive 'wolf2'
$source = Join-Path $root 'chromium\src'
$marker = Join-Path $root 'prepared-revision.txt'
$drive = Get-PSDrive -Name ($env:SystemDrive.TrimEnd(':'))
$volume = Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))
if ($volume.FileSystem -ne 'NTFS') { throw 'NTFS is required.' }
Write-Host ('Free space: {0:N1} GB' -f ($drive.Free / 1GB))
if (!(Get-Command git.exe -ErrorAction SilentlyContinue)) {
    throw 'Install Git for Windows: https://git-scm.com/download/win'
}
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) {
    throw 'Install Visual Studio with Desktop development with C++ and Windows SDK. See Chromium Windows build instructions.'
}
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Visual Studio C++ x64 compiler not found.' }
Write-Host "Visual Studio: $vs"
$prepared = (Test-Path -LiteralPath $marker) -and (Test-Path -LiteralPath (Join-Path $source 'chrome\BUILD.gn'))
if (!$prepared -and $drive.Free -lt 100GB) {
    throw 'At least 100 GB free space is required for a fresh checkout; more is recommended.'
}
if (!$prepared -and (Test-Path -LiteralPath (Join-Path $source '.git'))) {
    throw 'Partial or existing Chromium checkout found. No files will be overwritten. See README for recovery.'
}
if ($CheckOnly) {
    Write-Host 'Basic prerequisites passed. Exact SDK and toolchain compatibility will be checked by the upstream build.'
    exit 0
}
if ($prepared) {
    $recorded = (Get-Content -LiteralPath $marker -Raw).Trim()
    if ($recorded -notmatch '^[0-9a-f]{40}$') { throw 'Invalid preparation marker.' }
    $actual = (& git.exe -C $source rev-parse HEAD)
    if ($LASTEXITCODE -ne 0 -or $actual -ne $recorded) {
        throw 'Source revision differs from prepared revision. Review the checkout before building.'
    }
    if ($Version) { throw 'A source checkout already exists; this script does not change its version.' }
    Write-Host "Using previously prepared revision $recorded"
    Write-Host 'For a security-current release, verify this revision against current upstream before testing.'
} else {
    if (!$Version) {
        # Public release metadata only. No account, cookies, or browser data.
        $Version = ([string](Invoke-RestMethod -Uri 'https://googlechromelabs.github.io/chrome-for-testing/LATEST_RELEASE_STABLE' -TimeoutSec 30)).Trim()
    }
    if ($Version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Invalid upstream version tag.' }
    & git.exe ls-remote --exit-code --tags https://chromium.googlesource.com/chromium/src.git "refs/tags/$Version" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Upstream Chromium tag $Version not found; no source downloaded." }
    Write-Host "Selected upstream Chromium tag: $Version"
}
Write-Host 'This is an experimental development build, not a released WOLF 2.0 installer.'
Write-Host 'Large source download and compilation will use disk, CPU and network.'
Write-Host 'Chrome, WOLF 1.x profiles, passwords and browser sync settings will not be modified.'
if ((Read-Host 'Type BUILD to proceed') -cne 'BUILD') { Write-Host 'Cancelled.'; exit 0 }
if (!$prepared) {
    & (Join-Path $PSScriptRoot 'prepare.cmd') $Version
    if ($LASTEXITCODE -ne 0) { throw 'Chromium preparation failed.' }
}
# Branding is intentionally a separate opt-in until validated against the pinned tag.
& (Join-Path $PSScriptRoot 'build.cmd')
if ($LASTEXITCODE -ne 0) { throw 'Chromium build failed.' }
& (Join-Path $PSScriptRoot 'launch-test.cmd')
if ($LASTEXITCODE -ne 0) { throw 'Test launch failed.' }
Write-Host 'Development build command completed. Verify the browser manually with dummy accounts only.'
