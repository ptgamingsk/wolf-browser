@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Install .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0
  pause
  exit /b 1
)
dotnet publish WolfBrowser.csproj -c Release -r win-x64 --self-contained true -o publish
if errorlevel 1 (
  echo Build failed. See errors above.
  pause
  exit /b 1
)
echo Build OK. Open the publish folder and launch WOLF Browser.exe.
explorer "%~dp0publish"
pause
