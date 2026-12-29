@echo off
rem Install BuildItVR.apk onto the USB-connected PICO Neo3 and push the backend address file.
rem Usage: double-click after the APK has been built by Unity (menu: BuildItVR - Build Android APK).
setlocal
set "ROOT=%~dp0..\.."
set "APK=%ROOT%\dist\android\BuildItVR.apk"
set "URLFILE=%ROOT%\client\Assets\Resources\server_url.txt"
set "PKG=com.universe_work.client"

set "ADB=adb"
where adb >nul 2>&1
if errorlevel 1 set "ADB=D:\universe\unity\2022.3.62f3c1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"

if not exist "%APK%" (
    echo [install] APK not found: %APK%
    echo [install] Build it first in Unity: BuildItVR - Build Android APK ^(PICO Neo3^)
    pause
    exit /b 1
)

echo [install] connected devices:
"%ADB%" devices
echo.
echo [install] installing %APK% ...
"%ADB%" install -r "%APK%"
if errorlevel 1 (
    echo [install] FAILED. Check on the headset: developer mode on, USB debugging on, "allow USB debugging" accepted.
    pause
    exit /b 1
)

if exist "%URLFILE%" (
    echo [install] pushing backend address file ...
    "%ADB%" shell mkdir -p /sdcard/Android/data/%PKG%/files >nul 2>&1
    "%ADB%" push "%URLFILE%" /sdcard/Android/data/%PKG%/files/server_url.txt
)

echo.
echo [install] done. Launch "BuildIt VR" on the headset.
echo [install] First voice use will ask for microphone permission - choose Allow.
pause
