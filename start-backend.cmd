@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0"
set "ASPNETCORE_ENVIRONMENT=Development"
set "DOTNET_ENVIRONMENT=Development"
set "DemoData__Enabled=true"
dotnet run --project "backend\Finance.Api" --no-launch-profile --urls http://localhost:5082
if errorlevel 1 pause
