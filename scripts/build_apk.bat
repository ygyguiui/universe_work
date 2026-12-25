@echo off
chcp 65001 >nul
setlocal
REM ============================================================
REM  Android APK 一键构建（PICO Neo3 / ARM64 / IL2CPP / API 29）
REM  前置：
REM    1) Unity 2022.3.62f3c1 已安装 Android Build Support 模块
REM       （Hub -> Installs -> 该版本 -> 齿轮 -> Add modules -> Android Build Support
REM        勾选 Android SDK & NDK Tools、OpenJDK）
REM    2) 工程 client/Assets/Editor/BuildAndroid.cs 已存在
REM  用法：scripts\build_apk.bat [Unity.exe 路径]
REM  产物：dist/android/BuildItVR.apk + dist/android/build-android-result.txt
REM ============================================================

set "UNITY_EXE=%~1"
if "%UNITY_EXE%"=="" set "UNITY_EXE=E:\unity working\2022.3.62f3c1\Editor\Unity.exe"
if not exist "%UNITY_EXE%" (
    echo [FAIL] 找不到 Unity.exe：%UNITY_EXE%
    echo        请把 Unity 安装路径作为第一个参数传入。
    exit /b 1
)

set "ROOT=%~dp0.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"
set "PROJECT=%ROOT%\client"

if not exist "%UNITY_EXE%" exit /b 1
echo [1/2] Unity 批处理构建 Android APK ...
"%UNITY_EXE%" -batchmode -quit -nographics -projectPath "%PROJECT%" -buildTarget Android ^
  -executeMethod BuildAndroid.Build -logFile "%ROOT%\dist\build-android.log"
set "CODE=%ERRORLEVEL%"

echo [2/2] 结果：
if exist "%ROOT%\dist\android\build-android-result.txt" type "%ROOT%\dist\android\build-android-result.txt"
echo.
echo 退出码：%CODE%（0 = 成功）
if not "%CODE%"=="0" (
    echo 构建失败，请查看 dist\build-android.log 里的 error CS / Android 模块缺失提示。
)
exit /b %CODE%
