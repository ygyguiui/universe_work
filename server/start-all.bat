@echo off
rem One-click start: Ollama model service + FastAPI backend.
rem Add --dry-run to preview without starting anything.
setlocal
cd /d "%~dp0"

if exist ".venv\Scripts\python.exe" (
  ".venv\Scripts\python.exe" "tools\start_all.py" %*
) else (
  python "tools\start_all.py" %*
)

if errorlevel 1 (
  echo.
  echo [start-all] exited with error, see messages above.
  pause
)
endlocal
