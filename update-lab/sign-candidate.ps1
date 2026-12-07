# Run locally from the extracted, reviewed candidate folder. Never on CI.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -eq 'true') { throw 'Local owner only' }
$dir = $PSScriptRoot
$setup = Join-Path $dir 'WOLF-Browser-Setup-x64.exe'
$signer = Join-Path $dir 'sign-native.mjs'
$hashFile = Join-Path $dir 'sha256.txt'
$output = Join-Path $dir 'wolf-update-native.json'
$key = Join-Path $env:LOCALAPPDATA 'WOLF-Update-Keys\wolf-update-private.pem'
foreach ($file in @($setup,$signer,$hashFile,$key)) {
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file missing: $file" }
}
if (Test-Path -LiteralPath $output) { throw 'Manifest already exists; refusing overwrite' }
$expected = (Get-Content -LiteralPath $hashFile -Raw).Trim()
if ($expected -cnotmatch '^[a-f0-9]{64}$' -or (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant() -cne $expected) { throw 'Candidate hash mismatch' }
$secret = Read-Host 'Enter your WOLF private key password (not shown)' -AsSecureString
$ptr = [IntPtr]::Zero
$oldEncoding = $OutputEncoding
try {
  $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
  $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
  $OutputEncoding = [Text.UTF8Encoding]::new($false)
  $plain | & node $signer $key $setup '0.3.1' $output
  if ($LASTEXITCODE -ne 0) { throw 'Signing failed' }
} finally {
  $plain = $null
  $OutputEncoding = $oldEncoding
  if ($ptr -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
  $secret.Dispose()
}
Write-Host 'Candidate signed locally. Do not publish or install automatically.'
