@echo off
setlocal
cd /d "%~dp0"
dotnet publish Api\Api.csproj -c Release -o Desktop\Api || exit /b 1
dotnet publish Client\Client.csproj -c Release -o Desktop\Client || exit /b 1
copy /y Start.cmd Desktop\Start.cmd
echo Desktop\Start.cmd

