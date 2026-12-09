@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0frontend"
set "FINANCE_API_ORIGIN=http://localhost:5082"
if not exist node_modules call npm ci
if errorlevel 1 exit /b 1
call npm run dev -- -p 3216
if errorlevel 1 pause
