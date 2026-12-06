@echo off
setlocal
set "WOLF_EXE=%SystemDrive%\wolf2\chromium\src\out\WolfDev\chrome.exe"
set "WOLF_PROFILE=%LOCALAPPDATA%\PTGamingSK\WOLF Chromium Lab\User Data"
if not exist "%WOLF_EXE%" (
  echo Build not found. Run build.cmd first.
  exit /b 1
)
rem Do not use any existing Chrome, Chromium or WebView2 profile.
rem Do not bypass sandbox, certificate checks, or OS security prompts.
start "WOLF Chromium development" "%WOLF_EXE%" --user-data-dir="%WOLF_PROFILE%" --no-first-run --no-default-browser-check --lang=sk "chrome://password-manager/settings"
