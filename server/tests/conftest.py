import os
from pathlib import Path

# Tests must never require Ollama. Set these before importing the app.
os.environ["MOCK_MODE"] = "true"
os.environ["LOG_DIR"] = str(Path(__file__).resolve().parent / "_logs")

import pytest
from fastapi.testclient import TestClient

from app.main import app


@pytest.fixture()
def client():
    with TestClient(app) as test_client:
        yield test_client
