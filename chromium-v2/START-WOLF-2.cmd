@echo off
setlocal
cd /d "%~dp0" || exit /b 1
title WOLF 2.0 - Chromium Development Setup
powershell -NoProfile -File "%~dp0setup.ps1" %*
if errorlevel 1 (
  echo.
  echo Setup did not complete. Read the error above. Your browser profiles were not changed.
  pause
  exit /b 1
)
pause
