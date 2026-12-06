@echo off
setlocal
set "WOLF_ROOT=%SystemDrive%\wolf2"
set "PATH=%WOLF_ROOT%\depot_tools;%PATH%"
set "DEPOT_TOOLS_WIN_TOOLCHAIN=0"
if not exist "%WOLF_ROOT%\chromium\src\chrome\BUILD.gn" (
  echo Chromium source not found. Run prepare.cmd with a supported release tag.
  exit /b 1
)
cd /d "%WOLF_ROOT%\chromium\src" || exit /b 1
if not exist out\WolfDev mkdir out\WolfDev || exit /b 1
copy /y "%~dp0args.gn" out\WolfDev\args.gn >nul || exit /b 1
call gn.bat gen out\WolfDev || exit /b 1
rem Limit parallelism for developer machines. Increase only after checking memory.
call autoninja.bat -C out\WolfDev -j 4 chrome || exit /b 1
if not exist out\WolfDev\chrome.exe exit /b 1
git rev-parse HEAD > out\WolfDev\wolf-upstream-revision.txt
echo Native development build completed. Run launch-test.cmd.
