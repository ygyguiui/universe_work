@echo off
rem Allow inbound TCP 8000 for the PICO Neo3 on the same Wi-Fi OR on the PC mobile hotspot,
rem and remove the accidental python.exe inbound BLOCK rules that Windows creates on Public networks.
rem Needs elevation, so this script relaunches itself with UAC.
setlocal
net session >nul 2>&1
if errorlevel 1 (
    echo [fix-lan] Administrator rights required, requesting elevation...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fix-lan-firewall.ps1"
echo.
echo [fix-lan] done.
pause
