from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict, Iterable, Optional
from uuid import uuid4

from rewynd_runner.config import Config
from rewynd_runner.http import Response


NODE_ID = "16a593c6-2b18-4a45-bf15-f35f994b95f4"
SESSION_ID = "6a2b698c-6e73-4dc3-9e07-f52ca7ef0d17"


def config_for(tmp: Path, **overrides: Any) -> Config:
    env: Dict[str, str] = {
        "SUPABASE_URL": "https://example.supabase.co",
        "SUPABASE_SERVICE_ROLE_KEY": "server-secret-key",
        "PUBLIC_STREAM_URL": "https://stream.example.com",
        "REWYND_WEB_ORIGINS": "https://rewynd.example.com",
        "REWYND_STATE_DIR": str(tmp),
        "REWYND_NODE_ID": NODE_ID,
        "SELKIES_MASTER_TOKEN": "a-master-token-that-is-long-enough",
        "REWYND_ENGINE_PATH": r"C:\Rewynd\RewyndEngine.exe",
        "REWYND_GAME_DRIVER": "external",
        "REWYND_ENGINE_READY_FILE": "{session_dir}/game-ready.json",
        "SELKIES_MANAGED": "false",
        "REWYND_POLL_SECONDS": "0.2",
    }
    for key, value in overrides.items():
        if value is None:
            env.pop(key, None)
        else:
            env[key] = str(value)
    return Config.from_env(env)


def session() -> Dict[str, Any]:
    return {
        "id": SESSION_ID,
        "node_id": NODE_ID,
        "era": 12,
        "mode": "battle-royale",
        "player_name": "Cloud Player",
        "status": "claimed",
        "expires_at": "2099-01-01T00:00:00Z",
    }


class MockHttp:
    def __init__(self, responses: Optional[Iterable[Any]] = None):
        self.responses = list(responses or [])
        self.calls = []

    def response(self, value: Any) -> Response:
        if isinstance(value, Response):
            return value
        if isinstance(value, (dict, list)) or value is None:
            return Response(200, {}, json.dumps(value).encode() if value is not None else b"")
        return Response(200, {}, b"")

    async def get(self, url: str, **kwargs: Any) -> Response:
        self.calls.append(("GET", url, kwargs))
        return self.response(self.responses.pop(0) if self.responses else [])

    async def post(self, url: str, **kwargs: Any) -> Response:
        self.calls.append(("POST", url, kwargs))
        return self.response(self.responses.pop(0) if self.responses else [])

    async def patch(self, url: str, **kwargs: Any) -> Response:
        self.calls.append(("PATCH", url, kwargs))
        return self.response(self.responses.pop(0) if self.responses else [])
