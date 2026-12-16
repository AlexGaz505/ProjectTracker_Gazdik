@echo off
cd /d "%~dp0"
if not exist "frontend\node_modules\.bin\ng.cmd" (
  call npm.cmd --prefix frontend ci
  if errorlevel 1 goto failed
)
start "ProjectTracker API" cmd /k dotnet run --project src/ProjectTracker.Api
call npm.cmd --prefix frontend start
:failed
pause
