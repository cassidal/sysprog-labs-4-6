@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
    echo Install .NET 8 SDK to run this application.
    pause
    exit /b 1
)
dotnet run --project "Lab6\Lab6.csproj"
if errorlevel 1 (
    pause
    exit /b 1
)
