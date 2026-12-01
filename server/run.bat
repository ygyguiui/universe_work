@echo off
setlocal
cd /d "%~dp0"

if not exist ".venv" (
  echo [setup] creating virtual environment...
  python -m venv .venv
)

call ".venv\Scripts\activate.bat"

echo [setup] installing requirements...
python -m pip install --upgrade pip >nul
python -m pip install -r requirements.txt

if not exist ".env" (
  echo [setup] creating .env from .env.example
  copy ".env.example" ".env" >nul
)

echo [run] starting BuildIt VR assistant on http://127.0.0.1:8000
if /i "%1"=="reload" (
  python -m uvicorn app.main:app --host 127.0.0.1 --port 8000 --reload
) else (
  python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
)

endlocal
