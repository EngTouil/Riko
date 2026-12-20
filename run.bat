@echo off
rem Builds and starts Riko. Needs the .NET 10 SDK: https://dotnet.microsoft.com/download
cd /d "%~dp0"
dotnet run --project src\Riko.App -c Release
if errorlevel 1 pause
