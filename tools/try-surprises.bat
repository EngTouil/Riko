@echo off
rem Starts Riko with the next surprise right away: a gift on the floor of his room, and a rare moment after about 15 seconds.
rem Quit Riko first. Run it again for another one.
cd /d "%~dp0.."
dotnet run --project src\Riko.App -c Release -- --surprises
if errorlevel 1 pause
