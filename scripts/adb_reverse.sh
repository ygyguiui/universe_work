#!/usr/bin/env bash
# 头显联调（首选）：adb reverse tcp:8000 tcp:8000
# 把 PICO 头显里的 127.0.0.1:8000 转发到本 PC 的后端，不依赖局域网。
# 用法：bash scripts/adb_reverse.sh [port]
set -euo pipefail

PORT="${1:-8000}"

if ! command -v adb >/dev/null 2>&1; then
    echo "[FAIL] 找不到 adb。请安装 Android Platform-Tools 并把 platform-tools 加入 PATH。" >&2
    exit 1
fi

echo "[1/4] 当前设备列表："
adb devices

if ! adb devices | awk 'NR>1 && $2=="device" {found=1} END{exit !found}'; then
    echo "[FAIL] 没有已授权设备。请用 USB 连接 PICO，并在头显里确认允许 USB 调试。" >&2
    exit 1
fi

echo "[2/4] 建立反向端口转发 tcp:${PORT} -> PC tcp:${PORT} ..."
adb reverse "tcp:${PORT}" "tcp:${PORT}"

echo "[3/4] 设备端转发列表（应出现 tcp:${PORT}）："
adb reverse --list

echo "[4/4] 检查本 PC 后端是否启动："
if curl -fsS -m 3 "http://127.0.0.1:${PORT}/api/v1/health"; then
    echo
    echo "完成。客户端 ServerConfig 填 http://127.0.0.1:${PORT} 即可。"
else
    echo "[WARN] 本机 ${PORT} 端口没有响应，请先启动后端（server/start-all.bat 或 run.bat）。" >&2
fi

echo "取消转发：adb reverse --remove tcp:${PORT}"
