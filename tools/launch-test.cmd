@echo off
setlocal
set "WOLF_PROFILE=%LOCALAPPDATA%\PTGamingSK\WOLF Reborn Lab\Profile"
if not exist "%~dp0firefox.exe" (
  echo Firefox-based test binary not found in this folder.
  exit /b 1
)
if not exist "%WOLF_PROFILE%" mkdir "%WOLF_PROFILE%" || exit /b 1
start "" "%~dp0firefox.exe" -no-remote -profile "%WOLF_PROFILE%" about:logins
