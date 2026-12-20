@echo off
rem Builds the release:
rem   publish\Riko.exe                 one file with everything inside (send it, or run it directly)
rem   publish\RikoSetup-1.0.0.exe      the installer (Start menu, optional desktop shortcut, uninstall)
rem The installer needs Inno Setup 6 (free): https://jrsoftware.org/isdl.php
cd /d "%~dp0"
echo Building Riko.exe (the first time takes a minute)...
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

set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC (
  echo.
  echo Riko.exe is ready, but Inno Setup 6 isn't installed, so there's no installer yet.
  echo Get it free from https://jrsoftware.org/isdl.php , then run publish.bat again.
  explorer "%~dp0publish"
  pause
  exit /b 0
)

echo.
echo Building the installer...
"%ISCC%" /Q installer\Riko.iss
if errorlevel 1 (
  echo.
  echo The installer failed. Copy the lines above and send them to Claude.
  pause
  exit /b 1
)
echo.
echo Done! In the publish folder:
echo   Riko.exe                 - the app itself
echo   RikoSetup-1.0.0.exe      - the installer to share
explorer "%~dp0publish"
pause
