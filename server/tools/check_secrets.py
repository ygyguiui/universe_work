"""Pre-push guard: refuse to ship credentials or local data files.

Run before every push (from anywhere inside the repo):

    python server/tools/check_secrets.py

It inspects every git-tracked file in the working tree and reports:
  1. tracked local-only files (real .env, SQLite databases, keystores, keys,
     generated admin passwords, logs);
  2. credential-looking literals in text files (ADMIN_PASSWORD with a real
     value, GitHub / cloud tokens, private key blocks).

Exit code 0 = clean, 1 = findings (do not push until fixed).
Only the Python standard library is used.
"""

from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]

# Local-only files that must never be tracked.
FORBIDDEN_NAMES = {
    ".env",
    "admin_password.txt",
    "id_rsa",
    "id_ed25519",
}
FORBIDDEN_SUFFIXES = (
    ".db",
    ".sqlite",
    ".sqlite3",
    ".db-wal",
    ".db-shm",
    ".keystore",
    ".jks",
    ".pem",
    ".key",
    ".pfx",
    ".p12",
    ".jsonl",
)
FORBIDDEN_PARTS = ("/logs/", "/data/", "/tests/_data/", "/tests/_logs/")

TEXT_SUFFIXES = (
    ".md", ".txt", ".py", ".js", ".ts", ".json", ".yml", ".yaml", ".toml",
    ".ini", ".cfg", ".bat", ".sh", ".cs", ".html", ".css", ".xml", ".env",
    ".example", ".slide", "",
)
SKIP_DIR_PARTS = ("/docs/images/", "/docs/test/attachments/")
MAX_BYTES = 2 * 1024 * 1024

PLACEHOLDER_HINTS = (
    "请", "你的", "your", "change", "example", "placeholder", "xxx", "***",
    "<", ">", "替换", "自己", "set-me", "todo",
)

CONTENT_RULES: list[tuple[str, re.Pattern[str]]] = [
    ("admin password literal", re.compile(r"^\s*ADMIN_PASSWORD\s*=\s*(.+?)\s*$", re.M)),
    ("GitHub token", re.compile(r"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}\b")),
    ("GitHub fine-grained token", re.compile(r"\bgithub_pat_[A-Za-z0-9_]{20,}\b")),
    ("OpenAI-style key", re.compile(r"\bsk-[A-Za-z0-9]{20,}\b")),
    ("AWS access key", re.compile(r"\bAKIA[0-9A-Z]{16}\b")),
    ("private key block", re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----")),
]


def tracked_files() -> list[str]:
    out = subprocess.run(
        ["git", "-C", str(REPO_ROOT), "ls-files", "-z"],
        capture_output=True,
        check=True,
    ).stdout.decode("utf-8", "replace")
    return [item for item in out.split("\0") if item]


def is_forbidden_path(rel: str) -> str | None:
    posix = "/" + rel.replace("\\", "/")
    name = posix.rsplit("/", 1)[-1].lower()
    if name in FORBIDDEN_NAMES:
        return f"local-only file: {name}"
    if name.endswith(FORBIDDEN_SUFFIXES):
        return f"local-only suffix: {name}"
    for part in FORBIDDEN_PARTS:
        if part in posix.lower():
            return f"local-only directory: {part.strip('/')}/"
    return None


def is_placeholder(value: str) -> bool:
    lowered = value.lower()
    return any(hint in lowered for hint in PLACEHOLDER_HINTS)


def scan_content(rel: str, text: str) -> list[str]:
    findings: list[str] = []
    for label, pattern in CONTENT_RULES:
        for match in pattern.finditer(text):
            if label == "admin password literal" and is_placeholder(match.group(1)):
                continue
            line_no = text.count("\n", 0, match.start()) + 1
            findings.append(f"{rel}:{line_no}: {label}")
    return findings


def main() -> int:
    files = tracked_files()
    problems: list[str] = []
    scanned = 0
    for rel in files:
        reason = is_forbidden_path(rel)
        if reason:
            problems.append(f"{rel}: {reason}")
            continue
        if any(part in "/" + rel.replace("\\", "/") for part in SKIP_DIR_PARTS):
            continue
        path = REPO_ROOT / rel
        if not path.is_file() or path.suffix.lower() not in TEXT_SUFFIXES:
            continue
        if path.stat().st_size > MAX_BYTES:
            continue
        try:
            text = path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        scanned += 1
        problems.extend(scan_content(rel, text))

    if problems:
        print(f"[check_secrets] FAIL: {len(problems)} finding(s) in {scanned} tracked files:")
        for item in problems:
            print("  -", item)
        print("Remove the value from the file, rotate the credential, and check git history.")
        return 1
    print(f"[check_secrets] OK: {scanned} tracked text files scanned, 0 findings.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
