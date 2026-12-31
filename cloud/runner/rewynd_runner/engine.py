"""Launch and supervise the real Rewynd Engine process, without a shell."""

from __future__ import annotations

import asyncio
import logging
import os
import signal
import subprocess
from pathlib import Path
from typing import Any, Dict, List, Optional

from .config import Config
from .http import HTTPRequestError, HttpClient


log = logging.getLogger(__name__)


class EngineError(RuntimeError):
    pass


class EngineProcess:
    def __init__(self, command: List[str], cwd: str, env: Dict[str, str], log_path: Path):
        self.command = command
        self.cwd = cwd
        self.env = env
        self.log_path = log_path
        self.process: Optional[subprocess.Popen] = None
        self.log_handle: Any = None
        self.stopped = False

    def start(self) -> None:
        self.log_path.parent.mkdir(parents=True, exist_ok=True)
        self.log_handle = self.log_path.open("ab", buffering=0)
        kwargs: Dict[str, Any] = {
            "cwd": self.cwd,
            "env": self.env,
            "stdout": self.log_handle,
            "stderr": subprocess.STDOUT,
        }
        if os.name == "nt":
            kwargs["creationflags"] = getattr(subprocess, "CREATE_NEW_PROCESS_GROUP", 0)
        else:
            kwargs["start_new_session"] = True
        try:
            self.process = subprocess.Popen(self.command, **kwargs)
        except Exception:
            self.log_handle.close()
            raise

    def poll(self) -> Optional[int]:
        if self.process is None:
            return -1
        return self.process.poll()

    async def stop(self, timeout: float) -> None:
        if self.process is None or self.stopped:
            return
        self.stopped = True
        try:
            if self.process.poll() is None:
                if os.name == "nt":
                    # taskkill /T terminates launchers and their child game processes too.
                    result = await asyncio.to_thread(
                        subprocess.run,
                        ["taskkill", "/PID", str(self.process.pid), "/T", "/F"],
                        stdout=subprocess.DEVNULL,
                        stderr=subprocess.DEVNULL,
                        timeout=timeout,
                    )
                    if result.returncode != 0 and self.process.poll() is None:
                        self.process.kill()
                else:
                    try:
                        os.killpg(self.process.pid, signal.SIGTERM)
                    except ProcessLookupError:
                        pass
                    try:
                        await asyncio.wait_for(asyncio.to_thread(self.process.wait), timeout=timeout)
                    except asyncio.TimeoutError:
                        os.killpg(self.process.pid, signal.SIGKILL)
                if self.process.poll() is None:
                    await asyncio.to_thread(self.process.wait)
        finally:
            if self.log_handle:
                self.log_handle.close()


class EngineLauncher:
    def __init__(self, config: Config, http: Optional[HttpClient] = None):
        self.config = config
        self.http = http or HttpClient(timeout=5)

    def values(self, session: Dict[str, Any]) -> Dict[str, str]:
        session_dir = self.config.state_dir / "sessions" / session["id"]
        return {
            "session_id": session["id"],
            "era": str(session.get("era", 14)),
            "mode": str(session.get("mode", "battle-royale")),
            "player_name": str(session.get("player_name", "Player")),
            "session_dir": str(session_dir),
        }

    def render(self, template: str, session: Dict[str, Any]) -> str:
        values = self.values(session)
        try:
            return template.format(**values)
        except KeyError as exc:
            raise EngineError(f"Unknown Engine placeholder {exc}; use {sorted(values)}") from exc

    def build_command(self, session: Dict[str, Any]) -> List[str]:
        if not self.config.engine_command:
            raise EngineError("No Engine command configured; refusing to substitute a browser demo")
        command = [self.render(part, session) for part in self.config.engine_command]
        command.extend(self.render(part, session) for part in self.config.engine_args)
        return command

    def environment(self, session: Dict[str, Any]) -> Dict[str, str]:
        env = dict(os.environ)
        values = self.values(session)
        env.update(
            REWYND_SESSION_ID=values["session_id"],
            REWYND_ERA=values["era"],
            REWYND_MODE=values["mode"],
            REWYND_PLAYER_NAME=values["player_name"],
            REWYND_SESSION_DIR=values["session_dir"],
        )
        return env

    def working_directory(self, session: Dict[str, Any]) -> str:
        if self.config.engine_cwd:
            cwd = self.render(self.config.engine_cwd, session)
        elif self.config.engine_command and Path(self.config.engine_command[0]).parent != Path("."):
            cwd = str(Path(self.config.engine_command[0]).parent)
        else:
            cwd = os.getcwd()
        Path(cwd).mkdir(parents=True, exist_ok=True)
        return cwd

    async def launch(self, session: Dict[str, Any]) -> EngineProcess:
        command = self.build_command(session)
        cwd = self.working_directory(session)
        env = self.environment(session)
        log_path = Path(self.values(session)["session_dir"]) / "engine.log"
        process = EngineProcess(command, cwd, env, log_path)
        try:
            await asyncio.to_thread(process.start)
        except OSError as exc:
            raise EngineError(f"Could not launch real Engine {command[0]}: {exc}") from exc
        log.info("Started real Engine for %s: %s", session["id"], command[0])
        return process

    async def wait_ready(self, process: EngineProcess, session: Dict[str, Any]) -> None:
        """Wait for an explicit readiness signal, or a conservative process-alive delay."""
        ready_file = self.render(self.config.engine_ready_file, session) if self.config.engine_ready_file else None
        ready_url = self.render(self.config.engine_ready_url, session) if self.config.engine_ready_url else None
        loop = asyncio.get_running_loop()
        started = loop.time()
        while True:
            code = process.poll()
            if code is not None:
                raise EngineError(f"Engine exited before becoming ready (code {code}); see engine.log")
            if ready_file and Path(ready_file).is_file():
                return
            if ready_url:
                try:
                    response = await self.http.get(ready_url, timeout=3)
                    if 200 <= response.status < 400:
                        return
                except HTTPRequestError:
                    pass
            if not ready_file and not ready_url and loop.time() - started >= self.config.engine_live_delay:
                return
            if loop.time() - started >= self.config.engine_ready_timeout:
                raise EngineError("Engine readiness timed out; configure a valid READY_FILE/READY_URL or launcher")
            await asyncio.sleep(0.25)
