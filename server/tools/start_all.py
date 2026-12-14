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
# 从 tools/ 里被调用时 sys.path[0] 是 tools/，uvicorn 找不到 app 包（实测踩过，见 D-08）。
if str(SERVER_DIR) not in sys.path:
    sys.path.insert(0, str(SERVER_DIR))
DEFAULT_EXE = Path(r"D:\ollama_model\ollama.exe")
DEFAULT_MODEL_DIR = Path(r"D:\ollama_model")
OLLAMA_URL = "http://127.0.0.1:11434"
_OLLAMA_LOG_FH = None  # 见启动处注释：这个句柄必须活到进程结束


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


def _has_deps(py: str) -> bool:
    """这个解释器能不能 import 后端依赖（多解释器的机器上，PATH 第一个往往是空的）。"""
    try:
        r = subprocess.run(
            [py, "-c", "import fastapi, uvicorn, httpx"],
            capture_output=True, timeout=25, text=True,
        )
        return r.returncode == 0
    except (OSError, subprocess.SubprocessError):
        return False


def backend_python() -> tuple[str, bool]:
    """返回 (解释器路径, 是否为回落候选)。优先 .venv，其次 BUILDIT_PYTHON，最后 PATH 里第一个能用的。"""
    cands: list[str] = []
    venv = SERVER_DIR / ".venv" / "Scripts" / "python.exe"
    if venv.exists():
        cands.append(str(venv))
    env_py = os.environ.get("BUILDIT_PYTHON")
    if env_py:
        cands.append(env_py)
    cands.append(sys.executable)
    for name in ("python", "python3"):
        found = shutil.which(name)
        if found:
            cands.append(found)

    seen: set[str] = set()
    for cand in cands:
        key = cand.lower()
        if key in seen:
            continue
        seen.add(key)
        if _has_deps(cand):
            return cand, cand != sys.executable
    return sys.executable, False



def model_name() -> str:
    """当前要用的模型名：命令行 > 环境变量 / .env > 默认值。"""
    name = os.environ.get("OLLAMA_MODEL")
    if name:
        return name
    env_file = SERVER_DIR / ".env"
    if env_file.exists():
        try:
            for line in env_file.read_text(encoding="utf-8").splitlines():
                line = line.strip()
                if line.startswith("OLLAMA_MODEL="):
                    return line.split("=", 1)[1].strip().strip('"').strip("'")
        except OSError:
            pass
    return "qwen3:8b"


def probe_inference(model: str, timeout: float = 180.0) -> tuple[bool, str]:
    """真跑一次最小推理。冷启动要加载 5 GB 权重，所以超时给得宽。"""
    payload = json.dumps({
        "model": model,
        "prompt": "你好",
        "stream": False,
        "think": False,
        "options": {"num_predict": 1},
    }).encode("utf-8")
    req = urllib.request.Request(
        f"{OLLAMA_URL}/api/generate", data=payload,
        headers={"Content-Type": "application/json"}, method="POST",
    )
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            body = json.loads(resp.read().decode("utf-8"))
        if body.get("error"):
            return False, str(body["error"])[:160]
        return True, ""
    except urllib.error.HTTPError as exc:
        detail = ""
        try:
            detail = exc.read().decode("utf-8", "replace")[:160]
        except Exception:  # noqa: BLE001
            pass
        return False, f"HTTP {exc.code} {detail}".strip()
    except Exception as exc:  # noqa: BLE001 - URLError / timeout / 解析失败
        return False, str(exc)[:160]


def port_in_use(host: str, port: int) -> bool:
    import socket

    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
        sock.settimeout(0.8)
        return sock.connect_ex((host, port)) == 0


def kill_stale_runners() -> int:
    """清掉脱离父进程存活的 llama-server。

    强杀 ollama.exe 不会带走它的 llama-server 子进程，那几个进程抱着几 GB 显存不放；
    新起的 Ollama 装不下模型，于是每次推理都 `exit status 5`、不监听 11434。
    这是 D-10 的真实成因，所以要能自动收拾。
    """
    if os.name != "nt":
        return 0
    try:
        res = subprocess.run(
            ["taskkill", "/IM", "llama-server.exe", "/F"],
            capture_output=True, text=True, timeout=20,
        )
        return res.stdout.count("成功") or res.stdout.count("SUCCESS")
    except (OSError, subprocess.SubprocessError):
        return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="一键启动 Ollama + 后端")
    parser.add_argument("--dry-run", action="store_true", help="只打印计划，不执行")
    parser.add_argument("--skip-probe", action="store_true", help="跳过推理自检（省 5–20 秒）")
    parser.add_argument("--host", default=os.environ.get("APP_HOST", "127.0.0.1"))
    parser.add_argument("--port", default=os.environ.get("APP_PORT", "8000"))
    parser.add_argument("--wait", type=int, default=60, help="等 Ollama 就绪的秒数")
    args = parser.parse_args()

    exe = find_ollama()
    model_dir = find_model_dir(exe)
    py, py_fallback = backend_python()

    print("=" * 58)
    print(" BuildIt 助教 · 一键启动")
    print("=" * 58)
    say(f"Python      : {py}{'（PATH 首个解释器缺依赖，已回落）' if py_fallback else ''}")
    say(f"Ollama 程序 : {exe or '未找到（后端仍可启动，会走兜底话术）'}")
    say(f"模型目录    : {model_dir or '未找到（Ollama 可能重新下载模型）'}")
    env_dir = os.environ.get("OLLAMA_MODELS")
    if env_dir and model_dir and Path(env_dir) != model_dir:
        say(f"注意        : OLLAMA_MODELS={env_dir} 里没有模型，已改用 {model_dir}")
        say(f"              建议一次性修好：setx OLLAMA_MODELS \"{model_dir}\"（重开终端生效）")
    say(f"后端地址    : http://{args.host}:{args.port}")
    print("=" * 58)

    if args.dry_run:
        say(f"将执行    : {py} -m uvicorn app.main:app --host {args.host} --port {args.port}")
        say("--dry-run：以上为将要执行的动作，未真正启动。")
        return 0

    if port_in_use(args.host, int(args.port)):
        say(f"端口 {args.port} 已被占用 —— 后端很可能已经在跑了。")
        say(f"  直接用   : http://{args.host}:{args.port}/api/v1/health")
        say(f"  要重启就 : netstat -ano | findstr :{args.port} 查到 PID 后 taskkill /PID <PID> /F")
        say("             （或直接关掉那个后端窗口）")
        return 1

    if not _has_deps(py):
        say("这台机器上的 Python 都缺后端依赖，先装一次：")
        say(f'  "{py}" -m pip install -r requirements.txt')
        say("（想隔离环境就先建：python -m venv .venv，再装，本脚本会自动认 .venv）")
        return 1

    if ollama_up():
        say("Ollama 已在运行，跳过启动")
    elif exe:
        env = os.environ.copy()
        if model_dir:
            env["OLLAMA_MODELS"] = str(model_dir)
        say("拉起 Ollama …（模型首次加载约 10–20 秒）")
        # 输出写日志而不是让它刷在窗口里：D-10 的 "exit status 5" 一闪而过，
        # 现场没人抄得下来。保留一个控制台窗口（组员知道怎么关它），
        # 但句柄必须活到进程结束 —— 用 with 关掉会让子进程 stdout 失效。
        log_path = SERVER_DIR / "logs" / "ollama.log"
        log_path.parent.mkdir(parents=True, exist_ok=True)
        global _OLLAMA_LOG_FH
        flags = getattr(subprocess, "CREATE_NEW_CONSOLE", 0) if os.name == "nt" else 0
        try:
            _OLLAMA_LOG_FH = open(log_path, "a", encoding="utf-8", errors="replace")
            _OLLAMA_LOG_FH.write(f"\n===== {time.strftime('%Y-%m-%d %H:%M:%S')} start =====\n")
            _OLLAMA_LOG_FH.flush()
            subprocess.Popen([exe, "serve"], env=env, stdout=_OLLAMA_LOG_FH,
                             stderr=subprocess.STDOUT, creationflags=flags)
            say(f"Ollama 日志  : {log_path}")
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

        # /api/tags 只证明进程活着，不证明能推理。D-10：tags 返回 200，
        # 每次 generate 都是 500，于是全站静默降级、面板一片琥珀色，没人知道为什么。
        if not args.skip_probe:
            ok, reason = probe_inference(model_name())
            if not ok:
                say(f"推理自检    : FAIL — {reason}")
                runners = kill_stale_runners()
                if runners:
                    say(f"              发现 {runners} 个残留 llama-server 占着显存，已清理，重试…")
                    time.sleep(2)
                    ok, reason = probe_inference(model_name())
            if ok:
                say("推理自检    : OK（真模型可用）")
            else:
                say(f"推理自检    : FAIL — {reason}")
                say("              不是配置问题，是 Ollama 推理进程起不来。按顺序试：")
                say("              1) 任务管理器结束所有 ollama.exe 和 llama-server.exe，再重跑本脚本")
                say(f"              2) 仍失败就看 {SERVER_DIR / 'logs' / 'ollama.log'}")
                say("              3) 临时可用：.env 里 MOCK_MODE=true（答案会是兜底话术）")

    say(f"启动后端 → http://{args.host}:{args.port}   （Ctrl+C 停止）")
    env = os.environ.copy()
    # 用选中解释器起子进程：避免「依赖装在 A 解释器、脚本却用 B 解释器」的经典翻车。
    # PYTHONPATH 显式指向 server/，uvicorn 在 tools/ 下也能找到 app 包。
    prev = env.get("PYTHONPATH")
    env["PYTHONPATH"] = str(SERVER_DIR) + (os.pathsep + prev if prev else "")
    env.setdefault("PYTHONIOENCODING", "utf-8")
    cmd = [py, "-m", "uvicorn", "app.main:app",
           "--host", args.host, "--port", str(args.port), "--log-level", "info"]
    try:
        return subprocess.call(cmd, cwd=str(SERVER_DIR), env=env)
    except KeyboardInterrupt:
        say("已停止")
        return 0
    except OSError as exc:
        say(f"后端启动失败：{exc}")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
