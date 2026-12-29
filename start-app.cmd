@echo off
setlocal

set "PROJECT_ROOT=%~dp0"
set "BACKEND_DIR=%PROJECT_ROOT%Backend\Backend"
set "FRONTEND_DIR=%PROJECT_ROOT%frontend"

echo Starting AI Recruitment Platform...
echo.
echo Backend:  https://localhost:7184
echo Frontend: http://localhost:5174
echo.

call :portInUse 7184
if errorlevel 1 (
    start "AI Recruitment Backend" /D "%BACKEND_DIR%" cmd /k "dotnet run --launch-profile https"
) else (
    echo Backend port 7184 is already in use. Checking existing server...
)
call :portInUse 5174
if errorlevel 1 (
    start "AI Recruitment Frontend" /D "%FRONTEND_DIR%" cmd /k "npm.cmd run dev -- --port 5174 --strictPort"
) else (
    echo Frontend port 5174 is already in use. Checking existing server...
)

echo Waiting for the development servers...
powershell -NoProfile -Command "for ($i=0; $i -lt 30; $i++) { try { $r=Invoke-WebRequest 'http://localhost:5174/api/Job' -UseBasicParsing -TimeoutSec 2; if ($r.StatusCode -eq 200 -and $r.Headers['Content-Type'] -like '*application/json*') { exit 0 } } catch {} Start-Sleep -Seconds 1 }; exit 1"
if errorlevel 1 (
    echo Application did not become ready. Check the backend and frontend terminals.
    exit /b 1
)
start "" "http://localhost:5174"

endlocal
exit /b 0

:portInUse
powershell -NoProfile -Command "if (netstat -ano | Select-String -Pattern ':\b%1\s+\S+\s+LISTENING\s+') { exit 0 }; exit 1"
exit /b %errorlevel%
