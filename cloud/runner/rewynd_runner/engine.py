"""Launch and supervise the real Rewynd Engine and its actual game client."""

from __future__ import annotations

import asyncio
import json
import logging
import os
import signal
import subprocess
from pathlib import Path
from typing import Any, Dict, List, Optional

from .config import Config
from .game import GameDriver, GameError, atomic_json
from .http import HTTPRequestError, HttpClient
from .processes import kill_process_tree_now, process_identity, same_process, stop_process_tree


log = logging.getLogger(__name__)


class EngineError(RuntimeError):
    pass


class EngineProcess:
    def __init__(
        self,
        command: List[str],
        cwd: str,
        env: Dict[str, str],
        log_path: Path,
        driver: Optional[GameDriver] = None,
        session: Optional[Dict[str, Any]] = None,
        plan: Optional[Dict[str, Any]] = None,
    ):
        self.command = command
        self.cwd = cwd
        self.env = env
        self.log_path = log_path
        self.process: Optional[subprocess.Popen] = None
        self.log_handle: Any = None
        self.helper: Optional[subprocess.Popen] = None
        self.stopped = False
        self.driver = driver
        self.session = session or {}
        self.plan = plan or {}
        self.launcher_reference: Optional[Dict[str, Any]] = None
        self.game_reference: Optional[Dict[str, Any]] = None

    @property
    def active_path(self) -> Path:
        return Path(self.plan.get("plan_path", str(self.log_path.parent / "game-plan.json"))).parent / "active.json"

    def render(self, template: str, session: Dict[str, Any], plan: Optional[Dict[str, Any]] = None) -> str:
        values = dict(plan or self.plan)
        values.setdefault("session_id", session["id"])
        values.setdefault("launcher_pid", str(self.process.pid if self.process else ""))
        return template.format(**values)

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
            self.launcher_reference = process_identity(self.process.pid)
            if self.launcher_reference is None:
                raise EngineError("Could not identify the real Engine process for restart recovery")
            self.record_active()
        except Exception:
            if self.process is not None and self.process.poll() is None:
                self.process.kill()
                self.process.wait()
            self.log_handle.close()
            raise

    def record_active(self) -> None:
        active: Dict[str, Any] = {
            "version": 1,
            "session_id": self.session.get("id"),
            "launcher": self.launcher_reference,
            "settings_backup": self.plan.get("settings_backup", ""),
        }
        if self.game_reference:
            active["game"] = self.game_reference
        atomic_json(self.active_path, active)

    def attach_game(self, readiness: Dict[str, Any]) -> None:
        self.game_reference = dict(readiness["process"])
        self.record_active()

    def poll(self) -> Optional[int]:
        if self.process is None:
            return -1
        code = self.process.poll()
        if code is not None:
            return code
        if self.game_reference is not None and not same_process(self.game_reference):
            return 0
        return None

    async def stop(self, timeout: float) -> None:
        if self.process is None or self.stopped:
            return
        self.stopped = True
        active: Dict[str, Any] = {"settings_backup": self.plan.get("settings_backup", "")}
        try:
            if self.helper is not None and self.helper.poll() is None:
                self.helper.terminate()
                try:
                    await asyncio.wait_for(asyncio.to_thread(self.helper.wait), timeout=timeout)
                except asyncio.TimeoutError:
                    self.helper.kill()
                    await asyncio.to_thread(self.helper.wait)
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
            # A launcher may exit while its real client stays alive. Always check
            # the separately verified client identity before releasing the slot.
            if self.game_reference is not None and same_process(self.game_reference):
                await asyncio.to_thread(kill_process_tree_now, self.game_reference)
        finally:
            if self.log_handle:
                self.log_handle.close()
            try:
                if self.driver:
                    self.driver.restore_settings(active)
            finally:
                self.active_path.unlink(missing_ok=True)


class EngineLauncher:
    def __init__(self, config: Config, http: Optional[HttpClient] = None):
        self.config = config
        self.http = http or HttpClient(timeout=5)
        self.driver = GameDriver(config)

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

    def build_command(self, session: Dict[str, Any], plan: Optional[Dict[str, Any]] = None) -> List[str]:
        if not self.config.engine_command:
            raise EngineError("No Engine command configured; refusing to substitute a browser demo")
        command = [self.render(part, session) for part in self.config.engine_command]
        command.extend(self.render(part, session) for part in self.config.engine_args)
        if self.config.game_driver == "wpf-host":
            if not plan or not plan.get("host_build") or not plan.get("host_result") or not isinstance(plan.get("build"), int) or plan["build"] <= 0:
                raise EngineError("The exact Engine host build and result path are required")
            command.extend([
                "--host-play",
                f"--host-build={plan['host_build']}",
                f"--host-changelist={plan['build']}",
                f"--host-result={plan['host_result']}",
            ])
        return command

    def environment(self, session: Dict[str, Any], plan: Optional[Dict[str, Any]] = None) -> Dict[str, str]:
        env = dict(os.environ)
        # The game needs no control-plane credentials. In particular, do not give
        # it a Supabase service key or the Selkies master token.
        for key in list(env):
            if key.startswith("SUPABASE_") or key == "SELKIES_MASTER_TOKEN":
                env.pop(key, None)
        values = self.values(session)
        env.update(
            REWYND_SESSION_ID=values["session_id"],
            REWYND_ERA=values["era"],
            REWYND_MODE=values["mode"],
            REWYND_PLAYER_NAME=values["player_name"],
            REWYND_SESSION_DIR=values["session_dir"],
        )
        if plan:
            env["REWYND_GAME_READY_NONCE"] = str(plan["ready_nonce"])
            env["REWYND_GAME_READY_FILE"] = str(plan.get("ready_file") or "")
            env["REWYND_PLAYLIST"] = str(plan["playlist"])
            if plan.get("build") is not None:
                env["REWYND_BUILD"] = str(plan["build"])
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

    async def recover(self) -> None:
        """Stop verified processes left by a crash and restore per-session settings."""
        sessions = self.config.state_dir / "sessions"
        if not sessions.is_dir():
            return
        for active_path in sessions.glob("*/active.json"):
            try:
                active = json.loads(active_path.read_text(encoding="utf-8"))
                launcher = active.get("launcher")
                if isinstance(launcher, dict) and same_process(launcher):
                    await asyncio.to_thread(stop_process_tree, launcher, self.config.engine_stop_timeout)
                    if same_process(launcher):
                        await asyncio.to_thread(kill_process_tree_now, launcher)
                game = active.get("game")
                if isinstance(game, dict) and same_process(game):
                    await asyncio.to_thread(kill_process_tree_now, game)
                self.driver.restore_settings(active)
                active_path.unlink(missing_ok=True)
            except Exception as exc:
                raise EngineError(f"Could not recover {active_path}: {exc}") from exc

    async def launch(self, session: Dict[str, Any]) -> EngineProcess:
        plan = await asyncio.to_thread(self.driver.prepare, session)
        ready_file = str(plan.get("ready_file") or "")
        if ready_file:
            Path(ready_file).unlink(missing_ok=True)
        host_result = str(plan.get("host_result") or "")
        if host_result:
            Path(host_result).unlink(missing_ok=True)
        command = self.build_command(session, plan)
        cwd = self.working_directory(session)
        env = self.environment(session, plan)
        log_path = Path(self.values(session)["session_dir"]) / "engine.log"
        process = EngineProcess(command, cwd, env, log_path, self.driver, session, plan)
        try:
            await asyncio.to_thread(process.start)
        except Exception as exc:
            self.driver.restore_settings({"settings_backup": plan.get("settings_backup", "")})
            if isinstance(exc, EngineError):
                raise
            raise EngineError(f"Could not launch real Engine {command[0]}: {exc}") from exc
        log.info("Started real Engine for %s: %s", session["id"], command[0])
        return process

    async def wait_ready(self, process: EngineProcess, session: Dict[str, Any]) -> None:
        """Require signed, per-session evidence from a real game client.

        There is deliberately no process-alive fallback. A WPF launcher by itself
        can never move a session to live.
        """
        plan = process.plan
        ready_file = str(plan.get("ready_file") or "")
        ready_url = self.render(self.config.engine_ready_url, session) if self.config.engine_ready_url else None
        if not ready_file and not ready_url:
            raise EngineError("Real-game readiness is not configured; configure READY_FILE/READY_URL")
        if process.helper is None:
            process.helper = await asyncio.to_thread(self.driver.start, process, session, plan)
        loop = asyncio.get_running_loop()
        started = loop.time()
        while True:
            code = process.process.poll() if process.process else -1
            if code is not None:
                raise EngineError(f"Engine exited before game readiness (code {code}); see engine.log")
            if process.helper is not None:
                helper_code = process.helper.poll()
                if helper_code not in (None, 0):
                    raise EngineError(f"Real-game launch helper exited with code {helper_code}; see game-driver.log")
            try:
                readiness = None
                if ready_file:
                    readiness = self.driver.readiness_from_file(plan)
                if readiness is None and ready_url:
                    try:
                        response = await self.http.get(ready_url, timeout=3)
                        if 200 <= response.status < 300:
                            value = response.json()
                            # The helper must echo the nonce issued for this launch.
                            # Never manufacture it from the polling side of the contract.
                            readiness = self.driver.validate_readiness(value, plan)
                    except HTTPRequestError:
                        pass
                if readiness is not None:
                    process.attach_game(readiness)
                    log.info("Real game client %s ready for %s", readiness["game_pid"], session["id"])
                    return
            except GameError as exc:
                raise EngineError(str(exc)) from exc
            if loop.time() - started >= self.config.engine_ready_timeout:
                raise EngineError("Real game readiness timed out; check game-driver.log and the selected build")
            await asyncio.sleep(0.25)
