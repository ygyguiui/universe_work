@echo off
chcp 65001 >nul
setlocal enabledelayedexpansion
REM ============================================================
REM  头显联调（首选）：adb reverse tcp:8000 tcp:8000
REM  作用：把 PICO 头显里的 127.0.0.1:8000 转发到本 PC 的后端，
REM        不依赖局域网 / 校园网 AP 隔离，插上 USB 就能用。
REM  用法：scripts\adb_reverse.bat            （默认 8000）
REM        scripts\adb_reverse.bat 8001
REM ============================================================

set PORT=%1
if "%PORT%"=="" set PORT=8000

where adb >nul 2>nul
if errorlevel 1 (
    echo [FAIL] 找不到 adb。请安装 Android Platform-Tools 并把 platform-tools 加入 PATH，
    echo        或把本脚本放到 platform-tools 目录下运行。
    exit /b 1
)

echo [1/4] 当前设备列表：
adb devices
for /f "skip=1 tokens=1,2" %%A in ('adb devices') do (
    if "%%B"=="device" set FOUND=1
)
if not defined FOUND (
    echo [FAIL] 没有已授权设备。请用 USB 连接 PICO，头显里确认"允许 USB 调试"。
    exit /b 1
)

echo [2/4] 建立反向端口转发 tcp:%PORT% ^-^> PC tcp:%PORT% ...
adb reverse tcp:%PORT% tcp:%PORT%
if errorlevel 1 (
    echo [FAIL] adb reverse 失败，请重新插拔 USB 再试。
    exit /b 1
)

echo [3/4] 设备端转发列表（应出现 tcp:%PORT%）：
adb reverse --list

echo [4/4] 从设备侧自检后端连通性 ...
adb shell "curl -s -m 3 http://127.0.0.1:%PORT%/api/v1/health" 2>nul
if errorlevel 1 (
    echo [WARN] 设备内没有 curl，改为 PC 侧检查后端是否已启动：
    curl -s -m 3 http://127.0.0.1:%PORT%/api/v1/health
) else (
    echo.
)
echo.
echo 完成。客户端 ServerConfig 填 http://127.0.0.1:%PORT% 即可。
echo 取消转发：adb reverse --remove tcp:%PORT%
endlocal
