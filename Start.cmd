@echo off
setlocal
cd /d "%~dp0"
if not exist "Api\Api.exe" (
    echo Build the desktop package with Package.cmd first.
    pause
    exit /b 1
)
set "GMWOG_DESKTOP=1"
cd Api
Api.exe
if errorlevel 1 (
    echo Check .NET Desktop Runtime 8 and ASP.NET Core Runtime 8, and port 5184.
    pause
    exit /b 1
)

