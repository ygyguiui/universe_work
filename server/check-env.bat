@echo off
rem Environment self-check. Read-only, starts nothing.
setlocal
cd /d "%~dp0"

if exist ".venv\Scripts\python.exe" (
  ".venv\Scripts\python.exe" "tools\doctor.py" %*
) else (
  python "tools\doctor.py" %*
)

if errorlevel 1 pause
endlocal
