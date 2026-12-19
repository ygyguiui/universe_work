import os
from pathlib import Path

# Tests must never require Ollama. Set these before importing the app.
os.environ["MOCK_MODE"] = "true"
os.environ["LOG_DIR"] = str(Path(__file__).resolve().parent / "_logs")

# Every test session starts from an empty SQLite file so account and record
# assertions are deterministic.
_DATA_DIR = Path(__file__).resolve().parent / "_data"
_DATA_DIR.mkdir(exist_ok=True)
for _name in ("test.db", "test.db-wal", "test.db-shm"):
    _path = _DATA_DIR / _name
    if _path.exists():
        _path.unlink()
os.environ["DB_PATH"] = str(_DATA_DIR / "test.db")
# Fixed administrator credentials so the admin console tests are deterministic.
os.environ["ADMIN_USERNAME"] = "admin"
os.environ["ADMIN_PASSWORD"] = "admin-test-pass"

import pytest
from fastapi.testclient import TestClient

from app.main import app


@pytest.fixture()
def client():
    with TestClient(app) as test_client:
        yield test_client
