@echo off
rem Builds the release:
rem   publish\Riko.exe                 one file with everything inside (send it, or run it directly)
rem   publish\RikoSetup-1.5.0.exe      the installer (Start menu, optional desktop shortcut, uninstall)
rem The installer needs Inno Setup 6 or 7 (free): https://jrsoftware.org/isdl.php
cd /d "%~dp0"
echo Building Riko.exe (the first time takes a minute)...
dotnet publish src\Riko.App -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:PublishReadyToRun=true ^
  -p:DebugType=none ^
  -o publish
if errorlevel 1 (
  echo.
  echo Something went wrong. Copy the red lines above and send them to Claude.
  pause
  exit /b 1
)

rem Find the Inno Setup compiler (version 7 or 6, installed for all users or just for you).
set "ISCC="
for %%V in (6 7) do (
  if exist "%ProgramFiles(x86)%\Inno Setup %%V\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup %%V\ISCC.exe"
  if exist "%ProgramFiles%\Inno Setup %%V\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup %%V\ISCC.exe"
  if exist "%LocalAppData%\Programs\Inno Setup %%V\ISCC.exe" set "ISCC=%LocalAppData%\Programs\Inno Setup %%V\ISCC.exe"
)
if not defined ISCC for /f "delims=" %%P in ('where ISCC.exe 2^>nul') do set "ISCC=%%P"
if not defined ISCC (
  echo.
  echo Riko.exe is ready, but Inno Setup isn't installed, so there's no installer yet.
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
echo   RikoSetup-1.5.0.exe      - the installer to share
explorer "%~dp0publish"
pause
