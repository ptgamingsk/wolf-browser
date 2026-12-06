@echo off
setlocal
rem Run from a normal Windows Command Prompt. Use a dedicated checkout.
if "%~1"=="" (
  echo Usage: prepare.cmd VERSION_TAG
  echo Select a currently supported upstream Chromium release tag first.
  exit /b 2
)
set "WOLF_REV=%~1"
powershell -NoProfile -Command "if ($env:WOLF_REV -notmatch '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$') { exit 1 }"
if errorlevel 1 exit /b 2
set "WOLF_ROOT=%SystemDrive%\wolf2"
where git >nul 2>nul || (echo Install Git for Windows first. & exit /b 1)
powershell -NoProfile -Command "$d=Get-PSDrive -Name ($env:SystemDrive.TrimEnd(':')); if($d.Free -lt 100GB){Write-Error 'At least 100 GB free space is required for a fresh checkout.';exit 1}"
if errorlevel 1 exit /b 1
if not exist "%WOLF_ROOT%" mkdir "%WOLF_ROOT%" || exit /b 1
if not exist "%WOLF_ROOT%\depot_tools\gclient.bat" (
  git clone https://chromium.googlesource.com/chromium/tools/depot_tools.git "%WOLF_ROOT%\depot_tools" || exit /b 1
)
set "PATH=%WOLF_ROOT%\depot_tools;%PATH%"
set "DEPOT_TOOLS_WIN_TOOLCHAIN=0"
call gclient.bat help || exit /b 1
if not exist "%WOLF_ROOT%\chromium" mkdir "%WOLF_ROOT%\chromium" || exit /b 1
cd /d "%WOLF_ROOT%\chromium" || exit /b 1
if exist src\.git (
  echo Existing checkout found. This preparation script will not replace it.
  echo For updates, review the upstream instructions and preserve local patches.
  exit /b 1
)
call fetch.bat --no-history --nohooks chromium || exit /b 1
cd src || exit /b 1
git fetch --depth=1 origin "refs/tags/%WOLF_REV%" || exit /b 1
git checkout --detach FETCH_HEAD || exit /b 1
for /f %%i in ('git rev-parse HEAD') do set "WOLF_SHA=%%i"
if not defined WOLF_SHA exit /b 1
call gclient.bat sync --no-history --revision "src@%WOLF_SHA%" || exit /b 1
git rev-parse HEAD > "%WOLF_ROOT%\prepared-revision.txt" || exit /b 1
echo Source prepared. Next run build.cmd.
