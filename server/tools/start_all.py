"""一键启动：Ollama 模型服务 + 助教后端。

用法：
    python tools/start_all.py --dry-run     # 只打印将要执行什么，不动手
    python tools/start_all.py               # 真的启动（Ctrl+C 停后端）

做的事只有三件：
1. 没在跑就拉起 Ollama（带 OLLAMA_MODELS，避免它满硬盘找模型、偷偷重下 5GB）
2. 等 11434 端口有响应（最多 60 秒）
3. 在当前窗口起 FastAPI 后端，Ctrl+C 结束

注意：脚本只负责"把它跑起来"，不负责改配置。MOCK_MODE 等仍由 .env 决定。
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

SERVER_DIR = Path(__file__).resolve().parent.parent
DEFAULT_EXE = Path(r"D:\ollama_model\ollama.exe")
DEFAULT_MODEL_DIR = Path(r"D:\ollama_model")
OLLAMA_URL = "http://127.0.0.1:11434"


def say(msg: str) -> None:
    print(f"[start] {msg}", flush=True)


def ollama_up(timeout: float = 1.5) -> bool:
    try:
        with urllib.request.urlopen(f"{OLLAMA_URL}/api/tags", timeout=timeout):
            return True
    except (urllib.error.URLError, TimeoutError, OSError):
        return False


def find_ollama() -> str | None:
    env_exe = os.environ.get("OLLAMA_EXE")
    if env_exe and Path(env_exe).exists():
        return env_exe
    if DEFAULT_EXE.exists():
        return str(DEFAULT_EXE)
    return shutil.which("ollama")


def has_models(path: Path) -> bool:
    """目录里是否真有模型 manifest（.ollama 这种残留目录会是空的）。"""
    lib = path / "manifests" / "registry.ollama.ai" / "library"
    try:
        return any(p.is_file() for p in lib.rglob("*"))
    except OSError:
        return False


def find_model_dir(exe: str | None) -> Path | None:
    candidates: list[Path] = []
    env_dir = os.environ.get("OLLAMA_MODELS")
    if env_dir:
        candidates.append(Path(env_dir))
    if exe:
        candidates.append(Path(exe).parent)
    candidates.append(DEFAULT_MODEL_DIR)
    for cand in candidates:
        if cand.exists() and has_models(cand):
            return cand
    # 没有任何一个目录有模型：退回第一个存在的目录，至少别让 Ollama 崩在启动
    return next((c for c in candidates if c.exists()), None)


def backend_python() -> str:
    venv = SERVER_DIR / ".venv" / "Scripts" / "python.exe"
    return str(venv) if venv.exists() else sys.executable


def main() -> int:
    parser = argparse.ArgumentParser(description="一键启动 Ollama + 后端")
    parser.add_argument("--dry-run", action="store_true", help="只打印计划，不执行")
    parser.add_argument("--host", default=os.environ.get("APP_HOST", "127.0.0.1"))
    parser.add_argument("--port", default=os.environ.get("APP_PORT", "8000"))
    parser.add_argument("--wait", type=int, default=60, help="等 Ollama 就绪的秒数")
    args = parser.parse_args()

    exe = find_ollama()
    model_dir = find_model_dir(exe)
    py = backend_python()

    print("=" * 58)
    print(" BuildIt 助教 · 一键启动")
    print("=" * 58)
    say(f"Python      : {py}")
    say(f"Ollama 程序 : {exe or '未找到（后端仍可启动，会走兜底话术）'}")
    say(f"模型目录    : {model_dir or '未找到（Ollama 可能重新下载模型）'}")
    env_dir = os.environ.get("OLLAMA_MODELS")
    if env_dir and model_dir and Path(env_dir) != model_dir:
        say(f"注意        : OLLAMA_MODELS={env_dir} 里没有模型，已改用 {model_dir}")
        say(f"              建议一次性修好：setx OLLAMA_MODELS \"{model_dir}\"（重开终端生效）")
    say(f"后端地址    : http://{args.host}:{args.port}")
    print("=" * 58)

    if args.dry_run:
        say("--dry-run：以上为将要执行的动作，未真正启动。")
        return 0

    if ollama_up():
        say("Ollama 已在运行，跳过启动")
    elif exe:
        env = os.environ.copy()
        if model_dir:
            env["OLLAMA_MODELS"] = str(model_dir)
        say("拉起 Ollama …（模型首次加载约 10–20 秒）")
        flags = 0
        if os.name == "nt":
            flags = getattr(subprocess, "CREATE_NEW_CONSOLE", 0)
        try:
            subprocess.Popen([exe, "serve"], env=env, creationflags=flags)
        except OSError as exc:
            say(f"Ollama 启动失败：{exc}")
    else:
        say("没找到 Ollama，跳过。后端起得来，但 AI 回答会走本地兜底")

    if not ollama_up() and exe:
        for sec in range(args.wait):
            if ollama_up(0.8):
                say(f"Ollama 就绪（{sec + 1}s）")
                break
            time.sleep(1)
        else:
            say(f"等了 {args.wait}s 还没就绪，继续启动后端；AI 会先走兜底")

    if ollama_up():
        try:
            with urllib.request.urlopen(f"{OLLAMA_URL}/api/tags", timeout=2) as resp:
                names = [m.get("name") for m in json.loads(resp.read()).get("models", [])]
            say(f"可用模型：{', '.join(n for n in names if n) or '（空）'}")
        except Exception:  # noqa: BLE001 - 列表失败不影响启动
            pass

    say(f"启动后端 → http://{args.host}:{args.port}   （Ctrl+C 停止）")
    os.chdir(SERVER_DIR)
    try:
        import uvicorn
    except ImportError:
        say("当前 Python 缺 uvicorn，先执行：pip install -r requirements.txt")
        return 1
    uvicorn.run("app.main:app", host=args.host, port=int(args.port), log_level="info")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
