param([switch]$FailHealth,[switch]$InterruptAfterSetup)
$ErrorActionPreference = 'Stop'
# Restricted test controller, never packaged or enabled on a user's PC.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_OS -ne 'Windows' -or !$env:RUNNER_TEMP) { throw 'Disposable Windows CI only' }
$dir = Join-Path $env:RUNNER_TEMP 'wolf-verified'
$dest = Join-Path $env:RUNNER_TEMP 'wolf-upgrade-fixture'
$root = Join-Path $env:LOCALAPPDATA 'PTGamingSK\WOLF Reborn Lab'
$profile = Join-Path $root 'Profile-PTGamingSK'
$base = (Resolve-Path baseline-setup/WOLF-Browser-Setup-x64.exe).Path
$upgrade = Join-Path $dir 'verified-setup.exe'
$marker = Join-Path $dir 'controller-phase.txt'
$notice = Join-Path $root 'wolf-update-notice.txt'
$versionFile = Join-Path $dest 'wolf-update-version.txt'
$journal = Join-Path $root 'wolf-update-transaction.json'
$setupArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/LANG=slovak',('/DIR="' + $dest + '"'),'/TASKS=""')
function Phase([string]$name) { Set-Content -LiteralPath $marker -Value $name -NoNewline -Encoding utf8 }
# Journal is a crash flag only; it never supplies executable paths or authorizes a package.
function Write-Journal {
  if (Test-Path -LiteralPath $journal) { throw 'Unresolved transaction already present' }
  $temp = $journal+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
  $bytes = [Text.Encoding]::UTF8.GetBytes('{"schema":1,"channel":"ci-only","from":"0.3.0","to":"0.3.1"}')
  try {
    $stream = [IO.File]::Open($temp,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try { $stream.Write($bytes,0,$bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
    [IO.File]::Move($temp,$journal)
  } finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force } }
}
function Verify-Journal {
  $info = Get-Item -LiteralPath $journal
  if ($info.PSIsContainer -or ($info.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $info.Length -gt 1024) { throw 'Unsafe journal' }
  if ((Get-Content -LiteralPath $journal -Raw) -cne '{"schema":1,"channel":"ci-only","from":"0.3.0","to":"0.3.1"}') { throw 'Unknown transaction; manual recovery required' }
}
function Verify-Package([string]$file,[string]$purpose,[string]$version) {
  $manifest = Join-Path $dir ($purpose+'.json')
  if ((Get-Item $manifest).Length -gt 32768) { throw 'Manifest too large' }
  $envelope = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
  [byte[]]$payload = [Convert]::FromBase64String($envelope.payload)
  [byte[]]$signature = [Convert]::FromBase64String($envelope.signature)
  $key = [System.Security.Cryptography.RSA]::Create()
  try {
    # RSAParameters avoids PowerShell binding to ReadOnlySpan<char> in ImportFromPem.
    $jwk = Get-Content -LiteralPath (Join-Path $dir 'controller-public.json') -Raw | ConvertFrom-Json
    if ($jwk.kty -ne 'RSA') { throw 'Invalid fixture key' }
    function Decode-UrlBase64([string]$s) {
      $s = $s.Replace('-','+').Replace('_','/')
      return [Convert]::FromBase64String($s.PadRight($s.Length + ((4 - $s.Length % 4) % 4),'='))
    }
    $parameters = [System.Security.Cryptography.RSAParameters]::new()
    $parameters.Modulus = [byte[]](Decode-UrlBase64 $jwk.n)
    $parameters.Exponent = [byte[]](Decode-UrlBase64 $jwk.e)
    $key.ImportParameters($parameters)
    if ($key.KeySize -lt 3072 -or !$key.VerifyData($payload,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pss)) { throw 'Invalid package signature' }
  } finally { $key.Dispose() }
  $m = [Text.Encoding]::UTF8.GetString($payload) | ConvertFrom-Json
  $now = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
  if ($m.schema -ne 1 -or $m.product -cne 'WOLF Browser' -or $m.channel -cne 'ci-only' -or $m.architecture -cne 'win-x64' -or $m.purpose -cne $purpose -or $m.version -cne $version -or $m.issuedAt -gt ($now+300000) -or $m.expiresAt -le $now -or $m.expiresAt -le $m.issuedAt -or ($m.expiresAt-$m.issuedAt) -gt 3600000 -or $m.size -le 0 -or $m.size -gt 1GB -or $m.sha256 -cnotmatch '^[a-f0-9]{64}$') { throw 'Invalid package metadata' }
  $info = Get-Item -LiteralPath $file
  if ($info.PSIsContainer -or ($info.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $info.Length -ne $m.size -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -cne $m.sha256) { throw 'Package integrity mismatch' }
}
function Wait-Closed {
  $deadline = [DateTime]::UtcNow.AddMinutes(3)
  while (Get-Process firefox,wolf-google -ErrorAction SilentlyContinue) {
    if ([DateTime]::UtcNow -gt $deadline) { throw 'Browser is still running; installation deferred' }
    Start-Sleep -Milliseconds 500
  }
}
function Install([string]$file,[string]$purpose,[string]$version) {
  Wait-Closed
  Verify-Package $file $purpose $version
  if (Get-Process firefox,wolf-google -ErrorAction SilentlyContinue) { throw 'Browser restarted; installation deferred' }
  $p = Start-Process -FilePath $file -ArgumentList $setupArgs -PassThru
  if (!$p.WaitForExit(180000)) { throw 'Setup timeout; manual recovery required' }
  if ($p.ExitCode -ne 0) { throw "Setup exit code $($p.ExitCode)" }
}
function Health([string]$name) {
  $shot = Join-Path $env:RUNNER_TEMP ("controller-"+$name+"-"+[Guid]::NewGuid().ToString('N')+".png")
  $exe = Join-Path $dest 'firefox.exe'
  # Health check has a separate disposable profile, never opens real user data.
  $testProfile = Join-Path $env:RUNNER_TEMP ("controller-health-"+[Guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory -Force $testProfile | Out-Null
  $p = Start-Process $exe -ArgumentList @('-headless','-no-remote','-profile',('"'+$testProfile+'"'),'-screenshot',('"'+$shot+'"'),'about:blank') -PassThru
  if (!$p.WaitForExit(90000) -or $p.ExitCode -ne 0 -or !(Test-Path $shot)) { throw 'Post-install health check failed' }
}
$gate = [IO.File]::Open((Join-Path $dir 'controller.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
  Verify-Package $base 'rollback' '0.3.0'
  Verify-Package $upgrade 'upgrade' '0.3.1'
  if (Test-Path $notice) { throw 'Unconsumed update notice' }
  Phase 'waiting'
  Wait-Closed
  # The same launcher gate is held throughout setup, health verification and rollback.
  $launchGate = [IO.File]::Open((Join-Path $root 'wolf-update-launch.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
  Phase 'launch-locked'
  # Prove a separate native launcher cannot acquire the gate while we hold it.
  $probe = Start-Process 'C:\wolf-helper\wolf-google.exe' -ArgumentList '--update-launch-gate-test' -Wait -PassThru
  if ($probe.ExitCode -ne 12) { throw 'Native launch interlock did not block' }
  if (Test-Path -LiteralPath $journal) {
    Verify-Journal
    Phase 'recovering-interrupted'
    if (Get-Process verified-setup,WOLF-Browser-Setup-x64 -ErrorAction SilentlyContinue) { throw 'Installer still running; recovery deferred' }
    Install $base 'rollback' '0.3.0'
    if (Test-Path $versionFile) { Remove-Item -LiteralPath $versionFile -Force }
    Health 'restored-interrupted'
    Remove-Item -LiteralPath $journal -Force
    Phase 'recovered-interrupted'
    exit 21
  }
  if (Test-Path $versionFile) { throw 'Expected original 0.3.0 fixture' }
  Write-Journal
  Phase 'installing'
  try {
    Install $upgrade 'upgrade' '0.3.1'
    if ((Get-Content $versionFile -Raw).Trim() -ne '0.3.1') { throw 'Wrong installed version' }
    # Simulate the controller disappearing after real setup but before health/commit.
    if ($InterruptAfterSetup) { Phase 'interrupted'; exit 22 }
    if ($FailHealth) { throw 'Injected health failure (CI only)' }
    Health 'updated'
  } catch {
    Phase 'recovering'
    # Never overwrite binaries while a setup or browser is still active.
    if (Get-Process verified-setup,WOLF-Browser-Setup-x64 -ErrorAction SilentlyContinue) { Phase 'manual-recovery'; throw }
    Install $base 'rollback' '0.3.0'
    if (Test-Path $versionFile) { Remove-Item -LiteralPath $versionFile -Force }
    Health 'restored'
    Remove-Item -LiteralPath $journal -Force
    Phase 'rolled-back'
    exit 20
  }
  Remove-Item -LiteralPath $journal -Force
  $tmpNotice = $notice+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
  try {
    Set-Content -LiteralPath $tmpNotice -Value '0.3.1' -NoNewline -Encoding utf8
    [IO.File]::Move($tmpNotice,$notice)
  } finally { if (Test-Path $tmpNotice) { Remove-Item -LiteralPath $tmpNotice -Force } }
  Phase 'updated'
  exit 0
} finally { if ($launchGate) { $launchGate.Dispose() }; $gate.Dispose() }
