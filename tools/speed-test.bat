@echo off
rem Measures how smooth Riko is on this PC. Quit Riko first. Takes about 1 minute; the result goes into tools\speed-test.txt.
cd /d "%~dp0.."
echo Riko plays through his window by himself, once.
echo Please do not touch the mouse or the keyboard for about 1 minute...
dotnet run --project src\Riko.App -c Release -- --speed-test "%~dp0speed-test.txt"
if errorlevel 1 pause
if exist "%~dp0speed-test.txt" type "%~dp0speed-test.txt"
pause
