@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "API_URL=http://127.0.0.1:5080"
set "WEB_URL=http://127.0.0.1:5173"
set "FIXTURE=raw"
set "OPEN_BROWSER=1"

:parse_args
if "%~1"=="" goto args_done
if /I "%~1"=="--no-browser" (
  set "OPEN_BROWSER=0"
) else if /I "%~1"=="raw" (
  set "FIXTURE=raw"
) else if /I "%~1"=="aggregated" (
  set "FIXTURE=aggregated"
) else (
  echo Usage: %~nx0 [raw^|aggregated] [--no-browser]
  exit /b 2
)
shift
goto parse_args

:args_done
where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] The .NET SDK was not found on PATH. Install the SDK pinned by global.json.
  exit /b 1
)
where npm.cmd >nul 2>nul
if errorlevel 1 (
  echo [ERROR] npm.cmd was not found on PATH. Install Node.js 22.12 or newer.
  exit /b 1
)
where node >nul 2>nul
if errorlevel 1 (
  echo [ERROR] node was not found on PATH. Install Node.js 22.12 or newer.
  exit /b 1
)

if not exist "web\node_modules" (
  echo [Advisor] Frontend dependencies are missing; installing from web\package-lock.json...
  call npm.cmd --prefix web ci --no-audit --no-fund
  if errorlevel 1 (
    echo [ERROR] Could not install frontend dependencies.
    echo         On an offline machine, make web\node_modules available before starting.
    exit /b 1
  )
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "try { $response = Invoke-WebRequest -UseBasicParsing -Uri '%API_URL%/health' -TimeoutSec 2; if ($response.StatusCode -eq 200) { exit 0 } } catch {}; exit 1"
if errorlevel 1 (
  echo [Advisor] Starting the fixture-only API using the %FIXTURE% fixture...
  start "Advisor API" /D "%CD%" cmd /k "dotnet run --project src\Advisor.Api -- --Advisor:Demo:Fixture=%FIXTURE%"
  call :wait_for_url "%API_URL%/health" 120 "Advisor API"
  if errorlevel 1 exit /b 1
) else (
  echo [Advisor] Advisor API is already running at %API_URL%.
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "try { $response = Invoke-WebRequest -UseBasicParsing -Uri '%WEB_URL%' -TimeoutSec 2; if ($response.StatusCode -eq 200) { exit 0 } } catch {}; exit 1"
if errorlevel 1 (
  echo [Advisor] Starting the web dashboard...
  start "Advisor Web" /D "%CD%\web" cmd /k "set VITE_API_TARGET=%API_URL%&& npm.cmd run dev"
  call :wait_for_url "%WEB_URL%" 90 "Web dashboard"
  if errorlevel 1 exit /b 1
) else (
  echo [Advisor] Web dashboard is already running at %WEB_URL%.
)

if "%OPEN_BROWSER%"=="1" (
  echo [Advisor] Opening %WEB_URL% in the default browser...
  start "" "%WEB_URL%"
)

echo.
echo [Advisor] Dashboard: %WEB_URL%
echo [Advisor] API health: %API_URL%/health
echo [Advisor] Fixture: %FIXTURE%
echo [Advisor] Keep the spawned API and web command windows open. Close them to stop the application.
exit /b 0

:wait_for_url
set "WAIT_URL=%~1"
set "WAIT_SECONDS=%~2"
set "WAIT_NAME=%~3"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$deadline = (Get-Date).AddSeconds(%WAIT_SECONDS%); while ((Get-Date) -lt $deadline) { try { $response = Invoke-WebRequest -UseBasicParsing -Uri '%WAIT_URL%' -TimeoutSec 2; if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 500) { exit 0 } } catch {}; Start-Sleep -Milliseconds 500 }; exit 1"
if errorlevel 1 (
  echo [ERROR] %WAIT_NAME% did not become ready at %WAIT_URL% within %WAIT_SECONDS% seconds.
  echo         Check the spawned API and web command windows for details.
  exit /b 1
)
exit /b 0
