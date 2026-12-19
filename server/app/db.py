"""SQLite persistence for accounts and assistant records.

The database is a single local file (default ``server/data/app.db``).  It is
owned by the machine that runs this backend; other devices on the LAN reach it
only through the HTTP API, never by opening the file directly.
"""

from __future__ import annotations

import json
import sqlite3
import threading
from contextlib import contextmanager
from datetime import datetime, timezone
from typing import Any, Iterator

from app.config import get_settings

_init_lock = threading.Lock()
_ready_paths: set[str] = set()

SCHEMA = """
CREATE TABLE IF NOT EXISTS users (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  username TEXT NOT NULL UNIQUE COLLATE NOCASE,
  display_name TEXT NOT NULL DEFAULT '',
  password_hash TEXT NOT NULL,
  password_salt TEXT NOT NULL,
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS auth_tokens (
  token TEXT PRIMARY KEY,
  user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  created_at TEXT NOT NULL,
  expires_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ask_records (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
  session_id TEXT NOT NULL,
  step_index INTEGER NOT NULL,
  question TEXT NOT NULL,
  answer TEXT NOT NULL,
  source TEXT NOT NULL,
  fallback INTEGER NOT NULL DEFAULT 0,
  latency_ms INTEGER NOT NULL DEFAULT 0,
  model TEXT NOT NULL DEFAULT '',
  prompt_version TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS explain_records (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
  session_id TEXT NOT NULL,
  step_index INTEGER NOT NULL,
  error_type TEXT NOT NULL,
  part_id TEXT NOT NULL,
  explanation TEXT NOT NULL,
  cause TEXT NOT NULL DEFAULT '',
  source TEXT NOT NULL,
  fallback INTEGER NOT NULL DEFAULT 0,
  latency_ms INTEGER NOT NULL DEFAULT 0,
  model TEXT NOT NULL DEFAULT '',
  prompt_version TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS finish_records (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
  session_id TEXT NOT NULL,
  score INTEGER NOT NULL,
  duration_sec INTEGER NOT NULL DEFAULT 0,
  error_count INTEGER NOT NULL DEFAULT 0,
  errors_json TEXT NOT NULL DEFAULT '[]',
  comment TEXT NOT NULL,
  tips_json TEXT NOT NULL DEFAULT '[]',
  source TEXT NOT NULL,
  fallback INTEGER NOT NULL DEFAULT 0,
  latency_ms INTEGER NOT NULL DEFAULT 0,
  model TEXT NOT NULL DEFAULT '',
  prompt_version TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_tokens_user ON auth_tokens(user_id);
CREATE INDEX IF NOT EXISTS idx_ask_user ON ask_records(user_id, created_at);
CREATE INDEX IF NOT EXISTS idx_ask_session ON ask_records(session_id);
CREATE INDEX IF NOT EXISTS idx_explain_user ON explain_records(user_id, created_at);
CREATE INDEX IF NOT EXISTS idx_explain_session ON explain_records(session_id);
CREATE INDEX IF NOT EXISTS idx_finish_user ON finish_records(user_id, created_at);
CREATE INDEX IF NOT EXISTS idx_finish_session ON finish_records(session_id);
"""


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="seconds")


@contextmanager
def connect() -> Iterator[sqlite3.Connection]:
    path = get_settings().db_file
    path.parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(path, timeout=5.0)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA journal_mode=WAL")
    conn.execute("PRAGMA busy_timeout=5000")
    conn.execute("PRAGMA foreign_keys=ON")
    key = str(path.resolve())
    if key not in _ready_paths:
        with _init_lock:
            if key not in _ready_paths:
                conn.executescript(SCHEMA)
                conn.commit()
                _ready_paths.add(key)
    try:
        yield conn
        conn.commit()
    except Exception:
        conn.rollback()
        raise
    finally:
        conn.close()


# ---------------------------------------------------------------------------
# users and tokens
# ---------------------------------------------------------------------------

def create_user(
    username: str,
    display_name: str,
    password_hash: str,
    password_salt: str,
    created_at: str,
) -> int:
    with connect() as conn:
        cur = conn.execute(
            "INSERT INTO users (username, display_name, password_hash, password_salt, created_at) "
            "VALUES (?, ?, ?, ?, ?)",
            (username, display_name, password_hash, password_salt, created_at),
        )
        return int(cur.lastrowid)


def get_user_by_username(username: str) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute(
            "SELECT * FROM users WHERE username = ? COLLATE NOCASE", (username,)
        ).fetchone()
        return dict(row) if row else None


def get_user_by_id(user_id: int) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute("SELECT * FROM users WHERE id = ?", (user_id,)).fetchone()
        return dict(row) if row else None


def save_token(token: str, user_id: int, created_at: str, expires_at: str) -> None:
    with connect() as conn:
        conn.execute(
            "INSERT INTO auth_tokens (token, user_id, created_at, expires_at) VALUES (?, ?, ?, ?)",
            (token, user_id, created_at, expires_at),
        )


def get_token(token: str) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute("SELECT * FROM auth_tokens WHERE token = ?", (token,)).fetchone()
        return dict(row) if row else None


def delete_token(token: str) -> None:
    with connect() as conn:
        conn.execute("DELETE FROM auth_tokens WHERE token = ?", (token,))


# ---------------------------------------------------------------------------
# assistant records
# ---------------------------------------------------------------------------

def record_ask(
    user_id: int | None,
    session_id: str,
    step_index: int,
    question: str,
    answer: str,
    source: str,
    fallback: bool,
    latency_ms: int,
    model: str,
    prompt_version: str,
) -> None:
    with connect() as conn:
        conn.execute(
            "INSERT INTO ask_records (user_id, session_id, step_index, question, answer, source, "
            "fallback, latency_ms, model, prompt_version, created_at) "
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (
                user_id,
                session_id,
                step_index,
                question,
                answer,
                source,
                int(fallback),
                latency_ms,
                model,
                prompt_version,
                utc_now(),
            ),
        )


def record_explain(
    user_id: int | None,
    session_id: str,
    step_index: int,
    error_type: str,
    part_id: str,
    explanation: str,
    cause: str,
    source: str,
    fallback: bool,
    latency_ms: int,
    model: str,
    prompt_version: str,
) -> None:
    with connect() as conn:
        conn.execute(
            "INSERT INTO explain_records (user_id, session_id, step_index, error_type, part_id, "
            "explanation, cause, source, fallback, latency_ms, model, prompt_version, created_at) "
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (
                user_id,
                session_id,
                step_index,
                error_type,
                part_id,
                explanation,
                cause,
                source,
                int(fallback),
                latency_ms,
                model,
                prompt_version,
                utc_now(),
            ),
        )


def record_finish(
    user_id: int | None,
    session_id: str,
    score: int,
    duration_sec: int,
    errors: list[dict[str, Any]],
    comment: str,
    tips: list[str],
    source: str,
    fallback: bool,
    latency_ms: int,
    model: str,
    prompt_version: str,
) -> None:
    with connect() as conn:
        conn.execute(
            "INSERT INTO finish_records (user_id, session_id, score, duration_sec, error_count, "
            "errors_json, comment, tips_json, source, fallback, latency_ms, model, prompt_version, "
            "created_at) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (
                user_id,
                session_id,
                score,
                duration_sec,
                len(errors),
                json.dumps(errors, ensure_ascii=False),
                comment,
                json.dumps(tips, ensure_ascii=False),
                source,
                int(fallback),
                latency_ms,
                model,
                prompt_version,
                utc_now(),
            ),
        )


_RECORDS_UNION = """
SELECT 'ask' AS type, id, created_at, step_index, question AS text, answer AS response,
       source, fallback, latency_ms
  FROM ask_records WHERE user_id = :uid
UNION ALL
SELECT 'explain' AS type, id, created_at, step_index,
       error_type || ':' || part_id AS text, explanation AS response,
       source, fallback, latency_ms
  FROM explain_records WHERE user_id = :uid
UNION ALL
SELECT 'finish' AS type, id, created_at, NULL AS step_index,
       'score=' || score || ' duration=' || duration_sec AS text, comment AS response,
       source, fallback, latency_ms
  FROM finish_records WHERE user_id = :uid
"""


def list_records(
    user_id: int,
    limit: int = 50,
    offset: int = 0,
    record_type: str | None = None,
) -> tuple[list[dict[str, Any]], int]:
    where = ""
    params: dict[str, Any] = {"uid": user_id, "limit": limit, "offset": offset}
    if record_type:
        where = " WHERE type = :rtype"
        params["rtype"] = record_type
    with connect() as conn:
        total = conn.execute(
            f"SELECT COUNT(*) AS n FROM ({_RECORDS_UNION}){where}", params
        ).fetchone()["n"]
        rows = conn.execute(
            f"SELECT * FROM ({_RECORDS_UNION}){where} "
            "ORDER BY created_at DESC, id DESC LIMIT :limit OFFSET :offset",
            params,
        ).fetchall()
    items = [
        {
            "type": row["type"],
            "id": row["id"],
            "createdAt": row["created_at"],
            "stepIndex": row["step_index"],
            "text": row["text"],
            "response": row["response"],
            "source": row["source"],
            "fallback": bool(row["fallback"]),
            "latencyMs": row["latency_ms"],
        }
        for row in rows
    ]
    return items, int(total)


def user_stats(user_id: int) -> dict[str, Any]:
    with connect() as conn:
        ask = conn.execute(
            "SELECT COUNT(*) AS n, MAX(created_at) AS last FROM ask_records WHERE user_id = ?",
            (user_id,),
        ).fetchone()
        explain = conn.execute(
            "SELECT COUNT(*) AS n, MAX(created_at) AS last FROM explain_records WHERE user_id = ?",
            (user_id,),
        ).fetchone()
        finish = conn.execute(
            "SELECT COUNT(*) AS n, MAX(created_at) AS last FROM finish_records WHERE user_id = ?",
            (user_id,),
        ).fetchone()
        best = conn.execute(
            "SELECT MAX(score) AS best FROM finish_records WHERE user_id = ?", (user_id,)
        ).fetchone()["best"]
        last_finish = conn.execute(
            "SELECT score FROM finish_records WHERE user_id = ? ORDER BY id DESC LIMIT 1",
            (user_id,),
        ).fetchone()
        stamps = [item["last"] for item in (ask, explain, finish) if item["last"]]
        return {
            "askCount": int(ask["n"]),
            "explainCount": int(explain["n"]),
            "finishCount": int(finish["n"]),
            "bestScore": int(best) if best is not None else None,
            "lastScore": int(last_finish["score"]) if last_finish else None,
            "lastActiveAt": max(stamps) if stamps else None,
        }
