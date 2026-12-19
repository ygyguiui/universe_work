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
from datetime import datetime, timedelta, timezone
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
  created_at TEXT NOT NULL,
  is_admin INTEGER NOT NULL DEFAULT 0,
  disabled INTEGER NOT NULL DEFAULT 0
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


def _migrate(conn: sqlite3.Connection) -> None:
    """Bring databases created before the admin console up to date."""
    columns = {row["name"] for row in conn.execute("PRAGMA table_info(users)")}
    if "is_admin" not in columns:
        conn.execute("ALTER TABLE users ADD COLUMN is_admin INTEGER NOT NULL DEFAULT 0")
    if "disabled" not in columns:
        conn.execute("ALTER TABLE users ADD COLUMN disabled INTEGER NOT NULL DEFAULT 0")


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
                _migrate(conn)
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


# ---------------------------------------------------------------------------
# admin console queries
# ---------------------------------------------------------------------------

_USER_STATS_COLUMNS = """
  (SELECT COUNT(*) FROM ask_records a WHERE a.user_id = u.id) AS ask_count,
  (SELECT COUNT(*) FROM explain_records e WHERE e.user_id = u.id) AS explain_count,
  (SELECT COUNT(*) FROM finish_records f WHERE f.user_id = u.id) AS finish_count,
  (SELECT MAX(score) FROM finish_records f WHERE f.user_id = u.id) AS best_score,
  (SELECT MAX(t) FROM (
      SELECT MAX(created_at) AS t FROM ask_records a WHERE a.user_id = u.id
      UNION ALL
      SELECT MAX(created_at) AS t FROM explain_records e WHERE e.user_id = u.id
      UNION ALL
      SELECT MAX(created_at) AS t FROM finish_records f WHERE f.user_id = u.id
  )) AS last_active_at
"""


def _admin_user(row: sqlite3.Row) -> dict[str, Any]:
    return {
        "userId": int(row["id"]),
        "username": row["username"],
        "displayName": row["display_name"] or row["username"],
        "isAdmin": bool(row["is_admin"]),
        "disabled": bool(row["disabled"]),
        "createdAt": row["created_at"],
        "askCount": int(row["ask_count"]),
        "explainCount": int(row["explain_count"]),
        "finishCount": int(row["finish_count"]),
        "bestScore": int(row["best_score"]) if row["best_score"] is not None else None,
        "lastActiveAt": row["last_active_at"],
    }


def list_users(q: str | None = None, limit: int = 50, offset: int = 0) -> tuple[list[dict[str, Any]], int]:
    where = ""
    params: dict[str, Any] = {"limit": limit, "offset": offset}
    if q and q.strip():
        where = " WHERE u.username LIKE :q OR u.display_name LIKE :q"
        params["q"] = f"%{q.strip()}%"
    with connect() as conn:
        total = conn.execute(f"SELECT COUNT(*) AS n FROM users u{where}", params).fetchone()["n"]
        rows = conn.execute(
            f"SELECT u.*, {_USER_STATS_COLUMNS} FROM users u{where} "
            "ORDER BY u.id DESC LIMIT :limit OFFSET :offset",
            params,
        ).fetchall()
    return [_admin_user(row) for row in rows], int(total)


def get_admin_user(user_id: int) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute(
            f"SELECT u.*, {_USER_STATS_COLUMNS} FROM users u WHERE u.id = :uid",
            {"uid": user_id},
        ).fetchone()
    return _admin_user(row) if row else None


def update_user(user_id: int, disabled: bool | None = None, display_name: str | None = None) -> None:
    with connect() as conn:
        if disabled is not None:
            conn.execute("UPDATE users SET disabled = ? WHERE id = ?", (int(disabled), user_id))
            if disabled:
                # Disabling an account also revokes every existing token.
                conn.execute("DELETE FROM auth_tokens WHERE user_id = ?", (user_id,))
        if display_name is not None:
            conn.execute("UPDATE users SET display_name = ? WHERE id = ?", (display_name, user_id))


def update_user_password(user_id: int, password_hash: str, password_salt: str) -> None:
    with connect() as conn:
        conn.execute(
            "UPDATE users SET password_hash = ?, password_salt = ? WHERE id = ?",
            (password_hash, password_salt, user_id),
        )
        conn.execute("DELETE FROM auth_tokens WHERE user_id = ?", (user_id,))


def set_user_admin(user_id: int, is_admin: bool) -> None:
    with connect() as conn:
        conn.execute("UPDATE users SET is_admin = ? WHERE id = ?", (int(is_admin), user_id))


def delete_user(user_id: int) -> None:
    with connect() as conn:
        conn.execute("DELETE FROM users WHERE id = ?", (user_id,))


def list_admin_usernames() -> list[str]:
    with connect() as conn:
        rows = conn.execute("SELECT username FROM users WHERE is_admin = 1").fetchall()
    return [row["username"] for row in rows]


_ADMIN_RECORDS_UNION = """
SELECT 'ask' AS type, a.id AS id, a.user_id AS user_id, u.username AS username,
       u.display_name AS display_name, a.created_at AS created_at, a.step_index AS step_index,
       a.question AS text, a.answer AS response, a.source AS source,
       a.fallback AS fallback, a.latency_ms AS latency_ms
  FROM ask_records a LEFT JOIN users u ON u.id = a.user_id
UNION ALL
SELECT 'explain', e.id, e.user_id, u.username, u.display_name, e.created_at, e.step_index,
       e.error_type || ':' || e.part_id, e.explanation, e.source, e.fallback, e.latency_ms
  FROM explain_records e LEFT JOIN users u ON u.id = e.user_id
UNION ALL
SELECT 'finish', f.id, f.user_id, u.username, u.display_name, f.created_at, NULL,
       'score=' || f.score || ' duration=' || f.duration_sec, f.comment, f.source, f.fallback,
       f.latency_ms
  FROM finish_records f LEFT JOIN users u ON u.id = f.user_id
"""


def _admin_records_where(record_type: str | None, user_id: int | None, q: str | None):
    clauses = []
    params: dict[str, Any] = {}
    if record_type:
        clauses.append("type = :rtype")
        params["rtype"] = record_type
    if user_id is not None:
        clauses.append("user_id = :uid")
        params["uid"] = user_id
    if q and q.strip():
        clauses.append(
            "(text LIKE :q OR response LIKE :q OR IFNULL(username, '') LIKE :q "
            "OR IFNULL(display_name, '') LIKE :q)"
        )
        params["q"] = f"%{q.strip()}%"
    return (" WHERE " + " AND ".join(clauses)) if clauses else "", params


def _admin_record(row: sqlite3.Row) -> dict[str, Any]:
    return {
        "type": row["type"],
        "id": int(row["id"]),
        "userId": int(row["user_id"]) if row["user_id"] is not None else None,
        "username": row["username"],
        "displayName": row["display_name"],
        "createdAt": row["created_at"],
        "stepIndex": row["step_index"],
        "text": row["text"],
        "response": row["response"],
        "source": row["source"],
        "fallback": bool(row["fallback"]),
        "latencyMs": int(row["latency_ms"]),
    }


def list_admin_records(
    record_type: str | None = None,
    user_id: int | None = None,
    q: str | None = None,
    limit: int = 50,
    offset: int = 0,
) -> tuple[list[dict[str, Any]], int]:
    where, params = _admin_records_where(record_type, user_id, q)
    params.update({"limit": limit, "offset": offset})
    with connect() as conn:
        total = conn.execute(
            f"SELECT COUNT(*) AS n FROM ({_ADMIN_RECORDS_UNION}){where}", params
        ).fetchone()["n"]
        rows = conn.execute(
            f"SELECT * FROM ({_ADMIN_RECORDS_UNION}){where} "
            "ORDER BY created_at DESC, id DESC LIMIT :limit OFFSET :offset",
            params,
        ).fetchall()
    return [_admin_record(row) for row in rows], int(total)


def export_admin_records(
    record_type: str | None = None,
    user_id: int | None = None,
    q: str | None = None,
    max_rows: int = 5000,
) -> list[dict[str, Any]]:
    where, params = _admin_records_where(record_type, user_id, q)
    params["limit"] = max_rows
    with connect() as conn:
        rows = conn.execute(
            f"SELECT * FROM ({_ADMIN_RECORDS_UNION}){where} "
            "ORDER BY created_at DESC, id DESC LIMIT :limit",
            params,
        ).fetchall()
    return [_admin_record(row) for row in rows]


def admin_overview() -> dict[str, Any]:
    today = datetime.now(timezone.utc).date().isoformat()
    with connect() as conn:
        users = conn.execute(
            "SELECT COUNT(*) AS total, "
            "SUM(CASE WHEN disabled = 1 THEN 1 ELSE 0 END) AS disabled, "
            "SUM(CASE WHEN is_admin = 1 THEN 1 ELSE 0 END) AS admins "
            "FROM users"
        ).fetchone()
        active_users = conn.execute(
            "SELECT COUNT(DISTINCT uid) AS n FROM ("
            "  SELECT user_id AS uid FROM ask_records WHERE user_id IS NOT NULL"
            "  UNION ALL SELECT user_id FROM explain_records WHERE user_id IS NOT NULL"
            "  UNION ALL SELECT user_id FROM finish_records WHERE user_id IS NOT NULL"
            ")"
        ).fetchone()["n"]
        today_users = conn.execute(
            "SELECT COUNT(DISTINCT uid) AS n FROM ("
            "  SELECT user_id AS uid FROM ask_records WHERE user_id IS NOT NULL AND substr(created_at, 1, 10) = :d"
            "  UNION ALL SELECT user_id FROM explain_records WHERE user_id IS NOT NULL AND substr(created_at, 1, 10) = :d"
            "  UNION ALL SELECT user_id FROM finish_records WHERE user_id IS NOT NULL AND substr(created_at, 1, 10) = :d"
            ")",
            {"d": today},
        ).fetchone()["n"]
        per_table = {}
        for table in ("ask_records", "explain_records", "finish_records"):
            row = conn.execute(
                f"SELECT COUNT(*) AS n, SUM(fallback) AS fb, AVG(latency_ms) AS lat, "
                f"SUM(CASE WHEN created_at LIKE :d THEN 1 ELSE 0 END) AS today, "
                f"SUM(CASE WHEN user_id IS NULL THEN 1 ELSE 0 END) AS anon "
                f"FROM {table}",
                {"d": f"{today}%"},
            ).fetchone()
            per_table[table] = row
        source_rows = conn.execute(
            "SELECT source, COUNT(*) AS n FROM ("
            "  SELECT source FROM ask_records"
            "  UNION ALL SELECT source FROM explain_records"
            "  UNION ALL SELECT source FROM finish_records"
            ") GROUP BY source ORDER BY n DESC"
        ).fetchall()
        daily_rows = conn.execute(
            "SELECT substr(created_at, 1, 10) AS day, type, COUNT(*) AS n FROM ("
            "  SELECT created_at, 'ask' AS type FROM ask_records"
            "  UNION ALL SELECT created_at, 'explain' FROM explain_records"
            "  UNION ALL SELECT created_at, 'finish' FROM finish_records"
            ") WHERE substr(created_at, 1, 10) >= :since GROUP BY day, type",
            {"since": (datetime.now(timezone.utc).date() - timedelta(days=6)).isoformat()},
        ).fetchall()

    ask_n = int(per_table["ask_records"]["n"] or 0)
    explain_n = int(per_table["explain_records"]["n"] or 0)
    finish_n = int(per_table["finish_records"]["n"] or 0)
    total_records = ask_n + explain_n + finish_n
    fallback_count = sum(int(per_table[t]["fb"] or 0) for t in per_table)
    latency_sum = 0.0
    latency_weight = 0
    for t, n in (("ask_records", ask_n), ("explain_records", explain_n), ("finish_records", finish_n)):
        if n:
            latency_sum += float(per_table[t]["lat"] or 0.0) * n
            latency_weight += n
    today_records = sum(int(per_table[t]["today"] or 0) for t in per_table)
    anon_records = sum(int(per_table[t]["anon"] or 0) for t in per_table)

    days = [
        (datetime.now(timezone.utc).date() - timedelta(days=offset)).isoformat()
        for offset in range(6, -1, -1)
    ]
    daily = {day: {"date": day, "ask": 0, "explain": 0, "finish": 0} for day in days}
    for row in daily_rows:
        if row["day"] in daily:
            daily[row["day"]][row["type"]] = int(row["n"])

    recent, _ = list_users(limit=5, offset=0)
    return {
        "totalUsers": int(users["total"] or 0),
        "activeUsers": int(active_users or 0),
        "disabledUsers": int(users["disabled"] or 0),
        "adminUsers": int(users["admins"] or 0),
        "totalRecords": total_records,
        "askCount": ask_n,
        "explainCount": explain_n,
        "finishCount": finish_n,
        "anonymousRecords": anon_records,
        "fallbackCount": fallback_count,
        "fallbackRate": round(fallback_count / total_records, 4) if total_records else 0.0,
        "avgLatencyMs": round(latency_sum / latency_weight, 1) if latency_weight else 0.0,
        "todayRecords": today_records,
        "todayUsers": int(today_users or 0),
        "last7Days": [daily[day] for day in days],
        "sourceBreakdown": {row["source"]: int(row["n"]) for row in source_rows},
        "recentUsers": recent,
    }
