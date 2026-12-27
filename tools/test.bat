@echo off
rem Runs Riko's automatic tests (the logic: flight paths, focus timer, mood, petting, quotes...).
cd /d "%~dp0.."
dotnet test tests\Riko.Core.Tests -c Release
if errorlevel 1 (
  echo.
  echo Some tests failed. Copy the lines above and send them to Claude.
) else (
  echo.
  echo All tests passed!
)
pause
