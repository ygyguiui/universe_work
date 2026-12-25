"""环境自检：一条命令看清这台机器能不能把助教后端跑起来。

用法：
    python tools/doctor.py
    python tools/doctor.py --json

退出码：0 = 可用（允许 WARN）；1 = 有 FAIL，先按提示修。

设计原则：只读、不改任何文件、不启动服务；任何一项探测失败都不抛异常，
而是降级成一条人能看懂的提示。答辩前、组员接手前各跑一次。
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
import urllib.error
import urllib.request
from pathlib import Path

SERVER_DIR = Path(__file__).resolve().parent.parent
DEFAULT_MODEL_DIR = Path(r"D:\ollama_model")
DEFAULT_MODEL = "qwen3:8b"

OK, WARN, FAIL = "OK", "WARN", "FAIL"
results: list[dict[str, str]] = []


def record(level: str, item: str, detail: str, fix: str = "") -> None:
    results.append({"level": level, "item": item, "detail": detail, "fix": fix})


def http_json(url: str, timeout: float = 2.0):
    with urllib.request.urlopen(url, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def check_python() -> None:
    ver = sys.version_info
    if ver >= (3, 10):
        record(OK, "Python 版本", f"{ver.major}.{ver.minor}.{ver.micro}")
    else:
        record(FAIL, "Python 版本", f"{ver.major}.{ver.minor}，要求 ≥ 3.10",
               "装 Python 3.11/3.12 后重开终端")


def check_deps() -> None:
    missing = []
    for mod in ("fastapi", "uvicorn", "httpx", "pydantic", "pydantic_settings"):
        try:
            __import__(mod)
        except Exception:
            missing.append(mod)
    if missing:
        record(FAIL, "Python 依赖", "缺 " + ", ".join(missing),
               "pip install -r requirements.txt")
    else:
        record(OK, "Python 依赖", "fastapi / uvicorn / httpx / pydantic 齐备")


def read_env() -> dict[str, str]:
    """.env.example 打底，.env 覆盖；都没有则用内置默认值。"""
    values: dict[str, str] = {"MOCK_MODE": "true", "OLLAMA_MODEL": DEFAULT_MODEL,
                              "OLLAMA_BASE_URL": "http://127.0.0.1:11434",
                              "OLLAMA_TIMEOUT_ASK": "3.0", "APP_PORT": "8000"}
    for name in (".env.example", ".env"):  # 后面的覆盖前面的
        path = SERVER_DIR / name
        if not path.exists():
            continue
        for raw in path.read_text(encoding="utf-8").splitlines():
            line = raw.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            key, val = line.split("=", 1)
            values[key.strip().upper()] = val.strip()
    return values


def check_env_file(env: dict[str, str]) -> None:
    path = SERVER_DIR / ".env"
    if path.exists():
        record(OK, "配置文件 .env", "存在")
    else:
        record(WARN, "配置文件 .env", "不存在，当前用的是 .env.example 的默认值",
               "copy .env.example .env 后按注释改两行（MOCK_MODE / OLLAMA_MODEL）")

    mock = env.get("MOCK_MODE", "true").lower() in ("1", "true", "yes", "on")
    if mock:
        record(WARN, "回答模式", "MOCK_MODE=true（规则假答，不调用模型）",
               "要真 AI 回答：改 .env 里 MOCK_MODE=false")
    else:
        record(OK, "回答模式", "MOCK_MODE=false（走真实模型）")

    timeout = env.get("OLLAMA_TIMEOUT_ASK", "3.0")
    try:
        if float(timeout) < 10:
            record(WARN, "模型超时", f"OLLAMA_TIMEOUT_ASK={timeout}s，冷启动会被判失败",
                   "改成 15.0；客户端的 3 秒预算由前端控制，不靠这个值")
        else:
            record(OK, "模型超时", f"OLLAMA_TIMEOUT_ASK={timeout}s")
    except ValueError:
        record(WARN, "模型超时", f"OLLAMA_TIMEOUT_ASK={timeout} 不是数字", "改成 15.0")


def check_knowledge() -> None:
    knowledge = SERVER_DIR / "app" / "knowledge"
    missing = [n for n in ("steps.json", "errors.json", "faq.json")
               if not (knowledge / n).exists()]
    if missing:
        record(FAIL, "知识库数据", "缺 " + ", ".join(missing), "检查仓库是否完整 clone")
        return
    try:
        steps = json.loads((knowledge / "steps.json").read_text(encoding="utf-8"))
        idx = sorted(int(s["stepIndex"]) for s in steps)
        if idx == list(range(1, 9)):
            record(OK, "知识库步骤", "steps.json 覆盖 1–8，编号连续")
        else:
            record(FAIL, "知识库步骤", f"编号异常：{idx}", "恢复 steps.json 的 1–8 步定义")
    except Exception as exc:  # noqa: BLE001 - 自检工具不该因数据问题崩
        record(FAIL, "知识库步骤", f"steps.json 读取失败：{exc}", "检查文件是否损坏")

    fallback = (SERVER_DIR.parent / "client" / "Assets" / "_Project" /
                "Resources" / "Fallback" / "fallback_zh.json")
    if not fallback.exists():
        record(WARN, "兜底话术", "未找到客户端 fallback_zh.json（只影响离线文案）",
               "python tools/export_fallback.py")
        return
    try:
        doc = json.loads(fallback.read_text(encoding="utf-8"))
    except Exception as exc:  # noqa: BLE001
        record(FAIL, "兜底话术", f"fallback_zh.json 解析失败：{exc}",
               "python tools/export_fallback.py")
        return

    lines = {int(x["stepIndex"]): str(x["text"]).strip() for x in doc.get("lines", [])}
    steps_text = {int(s["stepIndex"]): str(s.get("teachingPoint", "")).strip()
                  for s in json.loads((knowledge / "steps.json").read_text(encoding="utf-8"))}
    drift = [i for i in range(1, 9)
             if lines.get(i, "").rstrip("。") != steps_text.get(i, "").rstrip("。")]
    digest = hashlib.sha256((knowledge / "steps.json").read_bytes()).hexdigest()[:12]
    stale = doc.get("sourceSha256") not in (None, digest)
    if drift or stale:
        record(FAIL, "兜底话术",
               f"与 steps.json 不一致（差异步骤 {drift or '无'}，sha 过期={stale}）",
               "python tools/export_fallback.py 重新导出")
    else:
        record(OK, "兜底话术", f"客户端 8 条与知识库逐字一致（sha:{digest}）")


def manifest_path(model_dir: Path, model: str) -> Path:
    name, _, tag = model.partition(":")
    return model_dir / "manifests" / "registry.ollama.ai" / "library" / name / (tag or "latest")


def check_model_files(env: dict[str, str]) -> None:
    """模型文件在哪、环境变量有没有指错门 —— 这是最容易白下 5GB 的坑。"""
    model = env.get("OLLAMA_MODEL", DEFAULT_MODEL)
    env_dir = os.environ.get("OLLAMA_MODELS")
    if env_dir:
        path = Path(env_dir)
        if manifest_path(path, model).exists():
            record(OK, "OLLAMA_MODELS", f"{path}（含 {model}）")
            return
        record(FAIL, "OLLAMA_MODELS",
               f"{path} 里没有 {model} 的 manifest，Ollama 会当成没装过、重新下载",
               f'setx OLLAMA_MODELS "{DEFAULT_MODEL_DIR}" 后重开终端；'
               f"或启动前 set OLLAMA_MODELS={DEFAULT_MODEL_DIR}")
        return
    if manifest_path(DEFAULT_MODEL_DIR, model).exists():
        record(WARN, "OLLAMA_MODELS", f"未设置；{DEFAULT_MODEL_DIR} 里有 {model}",
               f'setx OLLAMA_MODELS "{DEFAULT_MODEL_DIR}" 免得记不住')
    else:
        record(WARN, "OLLAMA_MODELS", f"未设置，且 {DEFAULT_MODEL_DIR} 里没找到 {model}",
               "确认模型存放目录后 setx OLLAMA_MODELS <目录>")


def check_ollama(env: dict[str, str]) -> None:
    base = env.get("OLLAMA_BASE_URL", "http://127.0.0.1:11434").rstrip("/")
    model = env.get("OLLAMA_MODEL", DEFAULT_MODEL)
    try:
        data = http_json(f"{base}/api/tags", timeout=2.0)
    except (urllib.error.URLError, TimeoutError, OSError):
        record(FAIL, "Ollama 服务", f"{base} 连不上（没启动）",
               "start-all.bat 会自动拉起；或手动 "
               "set OLLAMA_MODELS=D:\\ollama_model && D:\\ollama_model\\ollama.exe serve")
        return
    names = [m.get("name", "") for m in data.get("models", [])]
    record(OK, "Ollama 服务", f"在线，已加载 {len(names)} 个模型")
    if model in names:
        record(OK, "模型可用", model)
    else:
        record(FAIL, "模型可用", f"没有 {model}，现有：{', '.join(names) or '空'}",
               f"确认 OLLAMA_MODELS 指向模型目录，或 ollama pull {model}")


def check_port(env: dict[str, str]) -> None:
    port = env.get("APP_PORT", "8000")
    url = f"http://127.0.0.1:{port}/"
    try:
        data = http_json(url, timeout=2.0)
    except Exception:
        record(OK, "后端端口", f"{port} 空闲，可以启动")
        return
    name = data.get("name", "") if isinstance(data, dict) else ""
    if "BuildIt" in str(name):
        record(OK, "后端端口", f"{port} 已有本服务在跑（{name}）")
    else:
        record(WARN, "后端端口", f"{port} 被别的程序占用",
               "换端口：set APP_PORT=8010，或关掉占用程序")


def main() -> int:
    parser = argparse.ArgumentParser(description="BuildIt 助教后端环境自检")
    parser.add_argument("--json", action="store_true", help="输出 JSON")
    args = parser.parse_args()

    env = read_env()
    check_python()
    check_deps()
    check_env_file(env)
    check_knowledge()
    check_model_files(env)
    check_ollama(env)
    check_port(env)

    fails = [r for r in results if r["level"] == FAIL]
    warns = [r for r in results if r["level"] == WARN]

    if args.json:
        print(json.dumps({"ok": not fails, "results": results},
                         ensure_ascii=False, indent=2))
        return 0 if not fails else 1

    icon = {OK: "[ OK ]", WARN: "[WARN]", FAIL: "[FAIL]"}
    print("BuildIt 助教后端 · 环境自检")
    print("-" * 58)
    for r in results:
        print(f"{icon[r['level']]} {r['item']}：{r['detail']}")
        if r["fix"] and r["level"] != OK:
            print(f"        → {r['fix']}")
    print("-" * 58)
    if fails:
        print(f"结论：{len(fails)} 项必须修，{len(warns)} 项建议改。修完再跑一次本命令。")
        return 1
    print(f"结论：可以跑。{len(warns)} 项建议项不影响启动。")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
