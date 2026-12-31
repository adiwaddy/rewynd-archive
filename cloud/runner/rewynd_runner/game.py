"""Real-game launch/readiness contracts for the stock Rewynd Engine.

``wpf-host`` uses the Engine's exact background host handoff; legacy ``wpf-ui``
uses the existing Play button. Both use the loopback backend and never treat a
launcher process as proof that a game launched.
"""

from __future__ import annotations

import json
import os
import secrets
import subprocess
from pathlib import Path
from typing import Any, Dict, Optional

from .config import Config
from .processes import process_identity, same_process


MODE_PLAYLISTS = {
    "battle-royale": "Playlist_DefaultSolo",
    "solo": "Playlist_DefaultSolo",
    "duos": "Playlist_DefaultDuo",
    "squads": "Playlist_DefaultSquad",
}


SEASON_PACKAGES = {
    13498980: {
        "contract": "rewynd.full-season-package.v1",
        "id": "chapter2-season2",
        "live_event": "theDevice1261",
        "ltm": "theDevice",
        "event_playlist": "Playlist_Fritter_40",
    },
    14786821: {
        "contract": "rewynd.full-season-package.v1",
        "id": "chapter2-season4",
        "live_event": "galactusEvent1460",
        "ltm": "galactusEvent",
        "event_playlist": "Playlist_Junior_32",
    },
}


def season_package_for_build(build: Any) -> Optional[Dict[str, Any]]:
    """Return the canonical package identity only for the two exact event builds."""
    package = SEASON_PACKAGES.get(build)
    return dict(package) if package is not None else None


class GameError(RuntimeError):
    pass


def atomic_json(path: Path, value: Dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + ".tmp")
    with temporary.open("w", encoding="utf-8") as handle:
        json.dump(value, handle, indent=2)
        handle.write("\n")
        handle.flush()
        os.fsync(handle.fileno())
    os.replace(temporary, path)


def atomic_bytes(path: Path, value: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + ".tmp")
    with temporary.open("wb") as handle:
        handle.write(value)
        handle.flush()
        os.fsync(handle.fileno())
    os.replace(temporary, path)


def wpf_build_record(settings: Dict[str, Any], build_root: str) -> Dict[str, Any]:
    """Resolve the configured root to one exact, registered WPF build record."""
    def path_key(value: Any) -> str:
        if not isinstance(value, str) or not value.strip():
            return ""
        return os.path.normcase(os.path.abspath(os.path.normpath(value)))

    target = path_key(build_root)
    records = settings.get("Library")
    matches = [
        record for record in records if isinstance(record, dict) and path_key(record.get("Root")) == target
    ] if isinstance(records, list) else []
    if len(matches) != 1:
        raise GameError("The mapped build must have exactly one matching WPF Library record with a changelist")
    record = matches[0]
    changelist = record.get("Changelist")
    if isinstance(changelist, bool) or not isinstance(changelist, int) or changelist <= 0:
        raise GameError("The mapped WPF Library record needs a positive integer Changelist")
    return record


class GameDriver:
    def __init__(self, config: Config):
        self.config = config

    def session_dir(self, session: Dict[str, Any]) -> Path:
        session_id = str(session["id"])
        if not session_id or any(char not in "0123456789abcdefABCDEF-" for char in session_id):
            raise GameError("Session ID contains unsafe path characters")
        return self.config.state_dir / "sessions" / session_id

    def prepare(self, session: Dict[str, Any]) -> Dict[str, Any]:
        if self.config.game_driver == "disabled":
            raise GameError(
                "Real-game launching is not configured; set REWYND_GAME_DRIVER=wpf-host, wpf-ui or external"
            )
        session_dir = self.session_dir(session)
        session_dir.mkdir(parents=True, exist_ok=True)
        nonce = secrets.token_urlsafe(32)
        client_path = ""
        backup_path = ""
        host_build = ""
        host_result = ""
        build = session.get("build")
        mode = str(session.get("mode", "battle-royale")).lower()
        if mode not in MODE_PLAYLISTS:
            raise GameError(f"Unsupported game mode {mode}; refusing to ignore it")
        if self.config.game_driver in ("wpf-ui", "wpf-host"):
            if os.name != "nt":
                requirement = "Windows PowerShell UI Automation" if self.config.game_driver == "wpf-ui" else "Windows and the Engine background host contract"
                raise GameError(f"{self.config.game_driver} requires {requirement}; use external for Wine")
            try:
                build_root = self.config.era_build_map[int(session.get("era", 14))]
            except (KeyError, ValueError, TypeError) as exc:
                raise GameError(f"No build is configured for era {session.get('era')}; refusing to ignore era") from exc
            client_path, backup_path, build = self._prepare_wpf_settings(session, build_root, mode)
            if self.config.game_driver == "wpf-host":
                host_build = build_root
                host_result = str(session_dir / "host-play.json")
        ready_file = ""
        if self.config.engine_ready_file:
            ready_file = self.config.engine_ready_file.format(
                session_id=str(session["id"]),
                session_dir=str(session_dir),
                era=str(session.get("era", 14)),
                mode=mode,
                player_name=str(session.get("player_name", "Player")),
            )
        plan = {
            "version": 1,
            "session_id": str(session["id"]),
            "ready_nonce": nonce,
            "player_name": str(session.get("player_name", "Player")),
            "era": int(session.get("era", 14)),
            "mode": mode,
            "build": build,
            "playlist": MODE_PLAYLISTS[mode],
            "season_package": season_package_for_build(build),
            "backend_url": self.config.engine_backend_url,
            "client_path": client_path,
            "host_build": host_build,
            "host_result": host_result,
            "bot_count": 50,
            "ready_file": ready_file,
            "settings_backup": backup_path,
        }
        plan_path = session_dir / "game-plan.json"
        atomic_json(plan_path, plan)
        plan["plan_path"] = str(plan_path)
        return plan

    def _prepare_wpf_settings(self, session: Dict[str, Any], build_root: str, mode: str) -> tuple:
        settings_path = Path(self.config.engine_settings_file or "")
        if not settings_path.is_file():
            raise GameError(f"Engine settings file is missing: {settings_path}")
        original = settings_path.read_bytes()
        try:
            settings = json.loads(original.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            raise GameError("Engine settings.json is not valid JSON") from exc
        if not isinstance(settings, dict):
            raise GameError("Engine settings.json must contain an object")
        build_record = wpf_build_record(settings, build_root)
        root = Path(build_root)
        win64 = root / "FortniteGame" / "Binaries" / "Win64" / "FortniteClient-Win64-Shipping.exe"
        win32 = root / "FortniteGame" / "Binaries" / "Win32" / "FortniteClient-Win32-Shipping.exe"
        client_path = win64 if win64.is_file() else win32
        if not client_path.is_file():
            raise GameError(f"Real game client is missing for era {session.get('era')}: {client_path}")
        player_name = str(session.get("player_name", "Player"))
        profile_key = settings.get("SelectedSlots", {}).get(settings.get("ActiveUserId", ""), settings.get("ActiveUserId", ""))
        if not isinstance(profile_key, str):
            profile_key = str(settings.get("ActiveUserId", ""))
        settings["BuildPath"] = str(root)
        settings["PlayerName"] = player_name
        settings["AccountName"] = player_name
        settings["HostServer"] = True
        settings["FriendAddress"] = ""
        settings["Windowed"] = False
        settings["FrameRateLimit"] = 60
        settings["BotCount"] = 50
        settings["Playlist"] = MODE_PLAYLISTS[mode]
        player_names = settings.get("PlayerNames")
        if not isinstance(player_names, dict):
            player_names = {}
        player_names[profile_key] = player_name
        settings["PlayerNames"] = player_names
        session_dir = self.session_dir(session)
        backup_path = session_dir / "settings.before.json"
        atomic_bytes(backup_path, original)
        temporary = settings_path.with_name(settings_path.name + ".rewynd-cloud.tmp")
        temporary.write_text(json.dumps(settings, indent=2) + "\n", encoding="utf-8")
        os.replace(temporary, settings_path)
        return str(client_path), str(backup_path), build_record["Changelist"]

    def start(self, process: Any, session: Dict[str, Any], plan: Dict[str, Any]) -> Optional[subprocess.Popen]:
        """Start the external helper, if configured, after the real launcher starts."""
        if self.config.game_driver in ("wpf-ui", "wpf-host"):
            script = Path(__file__).resolve().parent.parent / "scripts" / "Start-RewyndSession.ps1"
            command = [
                "powershell.exe",
                "-NoLogo",
                "-NoProfile",
                "-NonInteractive",
                "-ExecutionPolicy",
                "Bypass",
                "-File",
                str(script),
                "-PlanFile",
                str(plan["plan_path"]),
                "-LauncherProcessId",
                str(process.process.pid),
            ]
        else:
            command = [process.render(part, session, plan) for part in self.config.game_launch_command]
        if not command:
            return None
        log_path = self.session_dir(session) / "game-driver.log"
        handle = log_path.open("ab", buffering=0)
        try:
            return subprocess.Popen(command, cwd=str(self.session_dir(session)), env=process.env, stdout=handle, stderr=subprocess.STDOUT)
        finally:
            handle.close()

    def readiness_from_file(self, plan: Dict[str, Any]) -> Optional[Dict[str, Any]]:
        ready_file = str(plan.get("ready_file") or "")
        if not ready_file or not Path(ready_file).is_file():
            return None
        try:
            value = json.loads(Path(ready_file).read_text(encoding="utf-8-sig"))
        except (OSError, json.JSONDecodeError):
            return None
        return self.validate_readiness(value, plan)

    def validate_readiness(self, value: Any, plan: Dict[str, Any]) -> Dict[str, Any]:
        if not isinstance(value, dict):
            raise GameError("Game readiness response must be a JSON object")
        expected = {
            "session_id": plan["session_id"],
            "ready_nonce": plan["ready_nonce"],
            "player_name": plan["player_name"],
            "era": plan["era"],
            "mode": plan["mode"],
            "playlist": plan["playlist"],
        }
        if plan.get("build") is not None:
            expected["build"] = plan["build"]
        if plan.get("season_package"):
            expected["season_package"] = plan["season_package"]
            expected["live_event"] = plan["season_package"]["live_event"]
            expected["live_event_playlist"] = plan["season_package"]["event_playlist"]
        for key, expected_value in expected.items():
            if value.get(key) != expected_value:
                raise GameError(f"Game readiness {key} does not match this session")
        if value.get("ready") is not True or value.get("backend_online") is not True:
            raise GameError("Game readiness did not prove a backend-online game client")
        if value.get("match_online") is not True or value.get("human_count") != 1:
            raise GameError("Game readiness did not prove a real match with exactly one human")
        if value.get("bot_count") != 50:
            raise GameError("Game readiness did not prove the 50-bot configuration")
        game_pid = value.get("game_pid")
        if not isinstance(game_pid, int) or game_pid <= 0:
            raise GameError("Game readiness needs the real client PID")
        reference = process_identity(game_pid)
        if reference is None:
            raise GameError("Game client in the readiness signal is not running")
        if plan.get("client_path"):
            actual = str(reference.get("executable") or "")
            if os.name == "nt" and actual and str(Path(actual)).lower() != str(Path(str(plan["client_path"]))).lower():
                raise GameError("Game readiness client executable does not match the selected era build")
        if not same_process(reference):
            raise GameError("Game client identity changed during readiness")
        value = dict(value)
        value["process"] = reference
        return value

    def restore_settings(self, active: Dict[str, Any]) -> None:
        backup = active.get("settings_backup")
        if not backup or not self.config.engine_settings_file:
            return
        backup_path = Path(str(backup))
        if backup_path.is_file():
            atomic_bytes(Path(self.config.engine_settings_file), backup_path.read_bytes())
            backup_path.unlink(missing_ok=True)


def helper_exit_code(helper: Optional[subprocess.Popen]) -> Optional[int]:
    return helper.poll() if helper is not None else None
