$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Disposable CI only' }
$dist = 'C:\wolf-gecko\obj-wolf\dist\firefox'
dotnet publish tools/google-helper/WolfGoogle.csproj -c Release -r win-x64 --self-contained true -o C:\wolf-helper
if ($LASTEXITCODE) { throw 'Native helper build failed' }
$helper = 'C:\wolf-helper\wolf-google.exe'
foreach ($arg in @('--self-test','--picker-self-test','--native-update-self-test')) {
  $p = Start-Process $helper -ArgumentList $arg -Wait -PassThru
  if ($p.ExitCode -ne 0) { throw "Native helper test failed: $arg" }
}
Remove-Item (Join-Path $dist 'wolf-google') -Recurse -Force
Copy-Item C:\wolf-helper (Join-Path $dist 'wolf-google') -Recurse
New-Item -ItemType Directory -Force branding | Out-Null
Copy-Item (Join-Path $dist 'wolf-home\wolf.ico') branding/wolf.ico -Force
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
if (!(Test-Path $iscc)) {
  choco install innosetup -y --no-progress
  if ($LASTEXITCODE) { throw 'Inno Setup installation failed' }
}
& $iscc '/DAppVersion=0.3.1' 'installer\WolfReborn.iss'
if ($LASTEXITCODE) { throw 'Setup build failed' }
node update-lab/stage-real-setup.mjs installer-output/WOLF-Browser-Setup-x64.exe "$env:RUNNER_TEMP\wolf-verified"
if ($LASTEXITCODE) { throw 'Signed staging failed' }
$dest = Join-Path $env:RUNNER_TEMP 'wolf-upgrade-fixture'
$root = Join-Path $env:LOCALAPPDATA 'PTGamingSK\WOLF Reborn Lab'
$profile = Join-Path $root 'Profile-PTGamingSK'
$setupArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/LANG=slovak',('/DIR="' + $dest + '"'),'/TASKS=""')
$base = (Resolve-Path baseline-setup/WOLF-Browser-Setup-x64.exe).Path
$p = Start-Process $base -ArgumentList $setupArgs -Wait -PassThru
if ($p.ExitCode -ne 0) { throw 'Baseline Setup failed' }
$exe = Join-Path $dest 'firefox.exe'
function Smoke($name) {
  $shot = Join-Path $env:RUNNER_TEMP "$name.png"
  $p = Start-Process $exe -ArgumentList @('-headless','-no-remote','-profile',('"' + $profile + '"'),'-screenshot',('"' + $shot + '"'),'about:blank') -PassThru
  if (!$p.WaitForExit(90000) -or $p.ExitCode -ne 0 -or !(Test-Path $shot)) { throw "Gecko smoke test failed: $name" }
}
Smoke 'before-update'
$oldExeHash = (Get-FileHash $exe).Hash
$oldHelperHash = (Get-FileHash (Join-Path $dest 'wolf-google\wolf-google.exe')).Hash
$baselineHash = (Get-FileHash $base -Algorithm SHA256).Hash
$sentinel = Join-Path $profile 'wolf-test-preserve.txt'
Set-Content $sentinel 'synthetic profile data' -Encoding utf8
$prefs = Join-Path $profile 'prefs.js'
$running = Start-Process $exe -ArgumentList @('-headless','-no-remote','-profile',('"' + $profile + '"'),'about:blank') -PassThru
try {
  Start-Sleep -Seconds 3
  if ($running.HasExited) { throw 'Browser did not remain open' }
  $check = Start-Process $helper -ArgumentList '--update-preflight' -Wait -PassThru
  if ($check.ExitCode -ne 10) { throw 'Preflight did not block a running browser' }
} finally {
  # Disposable runner cleanup only; actual helper never terminates processes.
  if (!$running.HasExited) { Stop-Process -Id $running.Id -Force; $running.WaitForExit() }
  Get-Process firefox -ErrorAction SilentlyContinue | Stop-Process -Force
  for ($i=0; $i -lt 30 -and (Get-Process firefox -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Seconds 1 }
}
$before = (Get-FileHash $prefs).Hash
$check = Start-Process $helper -ArgumentList '--update-preflight' -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'Browser is not fully closed' }
$verified = Join-Path $env:RUNNER_TEMP 'wolf-verified\verified-setup.exe'
$expected = (Get-Content (Join-Path $env:RUNNER_TEMP 'wolf-verified\sha256.txt') -Raw).Trim()
if ((Get-FileHash $verified -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { throw 'Staged Setup changed' }
$p = Start-Process $verified -ArgumentList $setupArgs -Wait -PassThru
if ($p.ExitCode -ne 0) { throw 'Test upgrade Setup failed' }
if ((Get-FileHash $prefs).Hash -ne $before) { throw 'Setup changed profile preferences' }
if ((Get-Content $sentinel -Raw).Trim() -ne 'synthetic profile data') { throw 'Profile data missing' }
if ((Get-Content (Join-Path $root 'wolf-install-language.txt') -Raw).Trim() -ne 'sk') { throw 'Language changed' }
if ((Get-Content (Join-Path $dest 'wolf-update-version.txt') -Raw).Trim() -ne '0.3.1') { throw 'Version marker missing' }
$check = Start-Process (Join-Path $dest 'wolf-google\wolf-google.exe') -ArgumentList '--update-status' -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'Installed update helper failed' }
Smoke 'after-update'
# Notice is written only after successful health check, by CI controller.
$notice = Join-Path $root 'wolf-update-notice.txt'
Set-Content $notice '0.3.1' -NoNewline -Encoding utf8
$installed = Join-Path $dest 'wolf-google\wolf-google.exe'
$check = Start-Process $installed -ArgumentList '--update-notice-status' -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'Success notification receipt rejected' }
$check = Start-Process $installed -ArgumentList '--update-notice-status' -Wait -PassThru
if ($check.ExitCode -ne 2) { throw 'Success notice repeated' }
# Exercise a real recovery after a deliberately failed synthetic health gate.
# Reinstall the original pinned Setup, not an arbitrary downloaded older version.
$rollbackPrefs = (Get-FileHash $prefs).Hash
$check = Start-Process $helper -ArgumentList '--update-preflight' -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'Rollback preflight blocked' }
if ((Get-FileHash $base -Algorithm SHA256).Hash -ne $baselineHash) { throw 'Baseline Setup changed' }
$p = Start-Process $base -ArgumentList $setupArgs -Wait -PassThru
if ($p.ExitCode -ne 0) { throw 'Real baseline recovery failed' }
# The original 0.3.0 installer predates the new marker.
Remove-Item (Join-Path $dest 'wolf-update-version.txt') -Force
if ((Get-FileHash $exe).Hash -ne $oldExeHash -or (Get-FileHash $installed).Hash -ne $oldHelperHash) { throw 'Original binaries were not restored' }
if ((Get-FileHash $prefs).Hash -ne $rollbackPrefs -or (Get-Content $sentinel -Raw).Trim() -ne 'synthetic profile data') { throw 'Rollback altered profile' }
Smoke 'after-rollback'
'Original Windows binaries restored and browser restarted successfully.' | Out-File $env:GITHUB_STEP_SUMMARY -Append
'Real installer integration passed on disposable runner; no production release.' | Out-File $env:GITHUB_STEP_SUMMARY -Append

# Stage 5: automatic CI controller, waiting without killing a browser itself.
$verifiedDir = Join-Path $env:RUNNER_TEMP 'wolf-verified'
node update-lab/sign-controller-fixture.mjs $base $verified $verifiedDir
if ($LASTEXITCODE) { throw 'Controller fixture signing failed' }
$phase = Join-Path $verifiedDir 'controller-phase.txt'
$controller = (Resolve-Path update-lab/controller-ci.ps1).Path
function Start-Controller([bool]$fail) {
  $a = @('-NoProfile','-NonInteractive','-File',('"'+$controller+'"'))
  if ($fail) { $a += '-FailHealth' }
  return Start-Process pwsh -ArgumentList $a -PassThru
}
$running = Start-Process $exe -ArgumentList @('-headless','-no-remote','-profile',('"'+$profile+'"'),'about:blank') -PassThru
$worker = $null
try {
  Start-Sleep -Seconds 3
  if ($running.HasExited) { throw 'Controller fixture browser failed to remain open' }
  $worker = Start-Controller $true
  for ($i=0; $i -lt 60 -and !(Test-Path $phase) -and !$worker.HasExited; $i++) { Start-Sleep -Seconds 1 }
  if (!(Test-Path $phase) -or (Get-Content $phase -Raw).Trim() -ne 'waiting' -or $worker.HasExited -or (Test-Path (Join-Path $dest 'wolf-update-version.txt'))) { throw 'Controller did not defer while browser was running' }
  Start-Sleep -Seconds 2
  if ((Get-Content $phase -Raw).Trim() -ne 'waiting') { throw 'Controller applied too early' }
} finally {
  # Only the test harness closes the synthetic browser; controller waits for exit.
  if (!$running.HasExited) { Stop-Process -Id $running.Id -Force; $running.WaitForExit() }
  Get-Process firefox -ErrorAction SilentlyContinue | Stop-Process -Force
}
if (!$worker -or !$worker.WaitForExit(600000) -or $worker.ExitCode -ne 20 -or (Get-Content $phase -Raw).Trim() -ne 'rolled-back') { throw 'Automatic rollback did not complete' }
if ((Get-FileHash $exe).Hash -ne $oldExeHash -or (Get-FileHash $installed).Hash -ne $oldHelperHash -or (Test-Path $notice)) { throw 'Automatic rollback did not restore original binary or incorrectly reported success' }
if ((Get-Content $sentinel -Raw).Trim() -ne 'synthetic profile data') { throw 'Profile missing after rollback' }
# Interrupt a real installation before health/commit. The next controller invocation
# must restore the signed baseline before allowing the normal launcher again.
$journal = Join-Path $root 'wolf-update-transaction.json'
$interruptArgs = @('-NoProfile','-NonInteractive','-File',('"'+$controller+'"'),'-InterruptAfterSetup')
$worker = Start-Process pwsh -ArgumentList $interruptArgs -PassThru
if (!$worker.WaitForExit(600000) -or $worker.ExitCode -ne 22 -or !(Test-Path $journal) -or (Test-Path $notice)) { throw 'Interrupted transaction fixture failed' }
$probe = Start-Process $installed -ArgumentList '--update-recovery-probe' -Wait -PassThru
if ($probe.ExitCode -ne 13) { throw 'Native recovery guard failed' }
# Both entry points must reject the transaction before showing profile-picker UI.
foreach ($entry in @('launch','picker')) {
  $probe = Start-Process $installed -ArgumentList $entry -PassThru
  if (!$probe.WaitForExit(15000)) {
    # Disposable test process only; never terminate user browser processes.
    Stop-Process -Id $probe.Id -Force -ErrorAction SilentlyContinue
    throw "Recovery guard opened interactive UI or stalled: $entry"
  }
  if ($probe.ExitCode -ne 13) { throw "Native entry did not block unresolved transaction: $entry" }
}
$worker = Start-Controller $false
if (!$worker.WaitForExit(600000) -or $worker.ExitCode -ne 21 -or (Test-Path $journal) -or (Get-Content $phase -Raw).Trim() -ne 'recovered-interrupted') { throw 'Interrupted transaction recovery failed' }
if ((Get-FileHash $exe).Hash -ne $oldExeHash -or (Get-FileHash $installed).Hash -ne $oldHelperHash -or (Get-Content $sentinel -Raw).Trim() -ne 'synthetic profile data' -or (Test-Path $notice)) { throw 'Interrupted recovery lost original binaries or data' }
$beforeAuto = (Get-FileHash $prefs).Hash
$worker = Start-Controller $false
if (!$worker.WaitForExit(600000) -or $worker.ExitCode -ne 0 -or (Get-Content $phase -Raw).Trim() -ne 'updated') { throw 'Automatic update failed' }
if ((Get-FileHash $prefs).Hash -ne $beforeAuto -or (Get-Content $sentinel -Raw).Trim() -ne 'synthetic profile data') { throw 'Automatic update changed profile data' }
$check = Start-Process $installed -ArgumentList '--update-notice-status' -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'Automatic success receipt missing' }
$check = Start-Process $installed -ArgumentList '--update-notice-status' -Wait -PassThru
if ($check.ExitCode -ne 2) { throw 'Automatic success receipt repeated' }
'Automatic CI controller: deferred installation, signed package verification, recovery and success notice passed.' | Out-File $env:GITHUB_STEP_SUMMARY -Append

$probe = Start-Process $installed -ArgumentList '--update-launch-gate-test' -Wait -PassThru
if ($probe.ExitCode -ne 0) { throw 'Launch interlock was not released after update' }
'Native launch gate blocked launch during controller transaction and released afterward.' | Out-File $env:GITHUB_STEP_SUMMARY -Append
