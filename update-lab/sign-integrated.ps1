# Run on the owner's trusted PC only. No private key leaves the machine.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -eq 'true') { throw 'Local owner only' }
$dir = $PSScriptRoot
$setup = Join-Path $dir 'WOLF-Browser-Setup-x64.exe'
$signer = Join-Path $dir 'sign-native.mjs'
$hashFile = Join-Path $dir 'SHA256SUMS.txt'
$key = Join-Path $env:LOCALAPPDATA 'WOLF-Update-Keys\wolf-update-private.pem'
foreach ($file in @($setup,$signer,$hashFile,$key)) {
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file missing: $file" }
}
$expected = (Get-Content -LiteralPath $hashFile -Raw).Trim()
if ($expected -cnotmatch '^([a-f0-9]{64})  WOLF-Browser-Setup-x64\.exe$') { throw 'Invalid checksum file' }
$hash = $Matches[1]
if ((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant() -cne $hash) { throw 'Setup hash mismatch' }
$upgrade = Join-Path $dir 'wolf-update-native.json'
$recovery = Join-Path $dir 'wolf-recovery-native.json'
if ((Test-Path -LiteralPath $upgrade) -or (Test-Path -LiteralPath $recovery)) { throw 'Existing manifest; refusing overwrite' }
$secret = Read-Host 'Enter your WOLF private key password (not shown)' -AsSecureString
$ptr = [IntPtr]::Zero
$oldEncoding = $OutputEncoding
try {
  $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
  $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
  $OutputEncoding = [Text.UTF8Encoding]::new($false)
  $plain | & node $signer $key $setup '1.0.0' $upgrade 'experimental'
  if ($LASTEXITCODE -ne 0) { throw 'Upgrade signing failed' }
  $plain | & node $signer $key $setup '1.0.0' $recovery 'recovery'
  if ($LASTEXITCODE -ne 0) { throw 'Recovery signing failed' }
} finally {
  $plain = $null
  $OutputEncoding = $oldEncoding
  if ($ptr -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
  $secret.Dispose()
}
Write-Host 'Signed exact candidate metadata locally. Do not publish or activate until reviewed.'
