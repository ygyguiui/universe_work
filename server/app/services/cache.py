"""Small in-process LRU cache with TTL.

The workload is tiny (a single VR user), so a database or Redis would be
over-engineering.  The cache mainly absorbs repeated questions such as
"内存插哪两个槽".
"""

from __future__ import annotations

import hashlib
import time
from collections import OrderedDict
from dataclasses import dataclass


@dataclass
class _Entry:
    value: str
    expires_at: float


class TTLCache:
    def __init__(self, maxsize: int = 200, ttl_sec: int = 600) -> None:
        self.maxsize = max(1, maxsize)
        self.ttl_sec = max(1, ttl_sec)
        self._data: OrderedDict[str, _Entry] = OrderedDict()

    @staticmethod
    def make_key(*parts: object) -> str:
        raw = "|".join(str(part) for part in parts)
        return hashlib.sha1(raw.encode("utf-8")).hexdigest()

    def get(self, key: str) -> str | None:
        entry = self._data.get(key)
        if entry is None:
            return None
        if entry.expires_at <= time.monotonic():
            self._data.pop(key, None)
            return None
        self._data.move_to_end(key)
        return entry.value

    def set(self, key: str, value: str) -> None:
        if not value:
            return
        self._data[key] = _Entry(value=value, expires_at=time.monotonic() + self.ttl_sec)
        self._data.move_to_end(key)
        while len(self._data) > self.maxsize:
            self._data.popitem(last=False)

    def clear(self) -> None:
        self._data.clear()

    def __len__(self) -> int:
        return len(self._data)
