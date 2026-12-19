@echo off
rem LAN mode: bind 0.0.0.0 so other devices on the same LAN can reach this backend.
rem The SQLite data file still lives only on THIS machine (server\data\app.db).
setlocal
cd /d "%~dp0"

if exist ".venv\Scripts\python.exe" (
  set "PY=.venv\Scripts\python.exe"
) else (
  set "PY=python"
)

echo [lan] BuildIt VR backend listening on 0.0.0.0:8000
echo [lan] Other devices use: http://THIS-PC-LAN-IP:8000
echo [lan] Find this PC's IPv4 address with: ipconfig
echo [lan] Allow inbound TCP 8000 in Windows Firewall if other devices cannot connect.
echo.
"%PY%" -m uvicorn app.main:app --host 0.0.0.0 --port 8000
endlocal
