@echo off
rem Allow inbound TCP 8000 and switch the Wi-Fi network profile to Private.
rem Both steps need elevation, so this script relaunches itself with UAC.
rem Needed before a PICO Neo3 on the same Wi-Fi can reach this PC's backend.
setlocal
net session >nul 2>&1
if errorlevel 1 (
    echo [fix-lan] Administrator rights required, requesting elevation...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

echo [fix-lan] 1/2 firewall rule: allow inbound TCP 8000 (private, domain)
netsh advfirewall firewall delete rule name="BuildItVR Backend 8000" >nul 2>&1
netsh advfirewall firewall add rule name="BuildItVR Backend 8000" dir=in action=allow protocol=TCP localport=8000 profile=private,domain

echo [fix-lan] 2/2 set the connected WLAN network profile to Private
powershell -NoProfile -Command "Get-NetConnectionProfile | Where-Object { $_.InterfaceAlias -like 'WLAN*' -or $_.InterfaceAlias -like 'Wi-Fi*' } | ForEach-Object { Set-NetConnectionProfile -InterfaceIndex $_.InterfaceIndex -NetworkCategory Private }"

echo.
echo [fix-lan] current network profiles:
powershell -NoProfile -Command "Get-NetConnectionProfile | Select-Object InterfaceAlias, Name, NetworkCategory | Format-Table -AutoSize"
echo.
echo [fix-lan] done.
pause
