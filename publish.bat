@echo off
rem Builds ONE file, publish\Riko.exe, that you can send to friends.
rem Everything Riko needs is inside it: your friend doesn't have to install anything.
cd /d "%~dp0"
echo Building Riko.exe for sharing (the first time takes a minute)...
dotnet publish src\Riko.App -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none ^
  -o publish
if errorlevel 1 (
  echo.
  echo Something went wrong. Copy the red lines above and send them to Claude.
  pause
  exit /b 1
)
echo.
echo Done! The file to send is:  %~dp0publish\Riko.exe
explorer "%~dp0publish"
pause
