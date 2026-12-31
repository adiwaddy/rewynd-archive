"""Selkies process and secure-mode token integration.

Selkies, not this module, captures the actual desktop/audio and performs WebRTC,
WebSocket/H.264, keyboard and mouse transport. No browser or game is emulated here.
"""

from __future__ import annotations

import asyncio
import logging
import secrets
import subprocess
from typing import Any, Dict, Optional

from .config import Config
from .http import HTTPRequestError, HttpClient


log = logging.getLogger(__name__)


class SelkiesError(RuntimeError):
    pass


class SelkiesServer:
    def __init__(self, config: Config, http: Optional[HttpClient] = None):
        self.config = config
        self.http = http or HttpClient(timeout=10)
        self.process: Optional[subprocess.Popen] = None

    @property
    def headers(self) -> Dict[str, str]:
        return {"Authorization": f"Bearer {self.config.master_token}"}

    async def health(self) -> bool:
        try:
            response = await self.http.get(f"{self.config.selkies_url}/api/health", timeout=3)
            return 200 <= response.status < 300
        except HTTPRequestError:
            return False

    async def start(self) -> None:
        if self.config.selkies_managed:
            env = self.config.selkies_environment()
            # Do not put secrets on a command line visible to other OS users.
            log_path = self.config.state_dir / "selkies.log"
            log_path.parent.mkdir(parents=True, exist_ok=True)
            handle = log_path.open("ab", buffering=0)
            try:
                self.process = subprocess.Popen(
                    [self.config.selkies_executable],
                    env=env,
                    stdout=handle,
                    stderr=subprocess.STDOUT,
                )
            except Exception:
                handle.close()
                raise
            self._log_handle = handle
        await self.wait_ready()

    async def wait_ready(self, timeout: float = 60) -> None:
        deadline = asyncio.get_running_loop().time() + timeout
        while asyncio.get_running_loop().time() < deadline:
            if self.process is not None and self.process.poll() is not None:
                raise SelkiesError(f"Selkies exited during startup ({self.process.returncode}); see selkies.log")
            if await self.health():
                # No client may stream until its per-session controller token is provisioned.
                await self.replace_tokens({})
                return
            await asyncio.sleep(0.5)
        raise SelkiesError("Selkies did not become healthy at /api/health")

    async def replace_tokens(self, tokens: Dict[str, Dict[str, Any]]) -> None:
        response = await self.http.post(
            f"{self.config.selkies_url}/api/tokens",
            headers=self.headers,
            body=tokens,
        )
        if response.status < 200 or response.status >= 300:
            raise SelkiesError(f"Selkies token update returned {response.status}")

    async def issue_controller(self) -> str:
        token = secrets.token_urlsafe(48)
        await self.replace_tokens({token: {"role": "controller", "slot": 1, "mk_control": True}})
        return token

    async def revoke_all(self) -> None:
        await self.replace_tokens({})

    def assert_running(self) -> None:
        if self.process is not None and self.process.poll() is not None:
            raise SelkiesError(f"Selkies exited ({self.process.returncode})")

    async def close(self) -> None:
        if self.process is None:
            return
        try:
            if self.process.poll() is None:
                self.process.terminate()
                await asyncio.wait_for(asyncio.to_thread(self.process.wait), timeout=8)
        except (asyncio.TimeoutError, subprocess.SubprocessError):
            self.process.kill()
            await asyncio.to_thread(self.process.wait)
        finally:
            if hasattr(self, "_log_handle"):
                self._log_handle.close()
            self.process = None
