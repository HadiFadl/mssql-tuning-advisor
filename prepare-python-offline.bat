@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "VENV_DIR=.venv"
set "VENV_PY=%VENV_DIR%\Scripts\python.exe"

echo [Advisor] Preparing the offline Python environment in "%CD%" ...

if exist "%VENV_PY%" goto verify_venv

set "BASE_PY="
where py >nul 2>nul
if not errorlevel 1 (
  for /f "usebackq delims=" %%I in (`py -3 -c "import sys; print(sys.executable)" 2^>nul`) do set "BASE_PY=%%I"
)
if not defined BASE_PY (
  where python >nul 2>nul
  if not errorlevel 1 (
    for /f "usebackq delims=" %%I in (`python -c "import sys; print(sys.executable)" 2^>nul`) do set "BASE_PY=%%I"
  )
)
if not defined BASE_PY (
  echo [ERROR] Python 3.10 or newer was not found on PATH.
  echo         Install Python 3.10+ from the offline installer, then run this file again.
  exit /b 1
)

"%BASE_PY%" -c "import sys; raise SystemExit(0 if sys.version_info >= (3,10) else 1)"
if errorlevel 1 (
  echo [ERROR] Found Python at "%BASE_PY%", but version 3.10 or newer is required.
  "%BASE_PY%" --version
  exit /b 1
)

echo [Advisor] Creating local virtual environment at "%VENV_DIR%" (no network access)...
"%BASE_PY%" -m venv "%VENV_DIR%"
if errorlevel 1 (
  echo [Advisor] Standard venv creation failed; retrying without pip since this project uses only the standard library...
  if exist "%VENV_DIR%" rmdir /s /q "%VENV_DIR%"
  "%BASE_PY%" -m venv --without-pip "%VENV_DIR%"
)

if not exist "%VENV_PY%" (
  echo [ERROR] Could not create "%VENV_PY%".
  exit /b 1
)

:verify_venv
"%VENV_PY%" -c "import sys; raise SystemExit(0 if sys.version_info >= (3,10) else 1)"
if errorlevel 1 (
  echo [ERROR] Existing "%VENV_PY%" is older than Python 3.10.
  echo         Delete the .venv folder and run this file again with Python 3.10+.
  exit /b 1
)

echo [Advisor] Verifying the offline Python tooling...
"%VENV_PY%" tools\plan.py check
if errorlevel 1 (
  echo [ERROR] Offline Python checks failed.
  exit /b 1
)

echo.
echo [Advisor] Python environment ready: %VENV_PY%
echo [Advisor] No packages were downloaded; the tooling uses only the Python standard library.
echo [Advisor] Example: %VENV_PY% tools\plan.py status
exit /b 0
