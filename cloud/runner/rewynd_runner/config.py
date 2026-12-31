"""Environment-only configuration. No key or master token is written to the website."""

from __future__ import annotations

import os
import shutil
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Mapping, Optional
from urllib.parse import quote

from .util import (
    ConfigError,
    as_bool,
    as_float,
    as_int,
    json_list,
    json_string_map,
    load_or_create_identity,
    normalize_loopback_url,
    normalize_origins,
    normalize_public_url,
)


def default_state_dir(env: Mapping[str, str]) -> Path:
    if env.get("REWYND_STATE_DIR"):
        return Path(env["REWYND_STATE_DIR"]).expanduser()
    if os.name == "nt":
        return Path(env.get("LOCALAPPDATA", str(Path.home() / "AppData/Local"))) / "RewyndCloudRunner"
    return Path(env.get("XDG_STATE_HOME", str(Path.home() / ".local/state"))) / "rewynd-cloud-runner"


def bundled_selkies_path() -> Path:
    return Path(__file__).resolve().parent.parent / ".selkies" / ("selkies.exe" if os.name == "nt" else "selkies")


@dataclass
class Config:
    supabase_url: str
    supabase_key: str
    public_stream_url: str
    web_origins: str
    state_dir: Path
    node_id: str
    node_name: str
    node_region: str
    node_version: str
    master_token: str
    selkies_url: str
    selkies_executable: str
    selkies_managed: bool
    engine_command: List[str]
    engine_args: List[str]
    engine_cwd: Optional[str]
    engine_ready_file: Optional[str]
    engine_ready_url: Optional[str]
    engine_ready_timeout: float
    engine_stop_timeout: float
    game_driver: str
    game_launch_command: List[str]
    engine_settings_file: Optional[str]
    engine_backend_url: str
    era_build_map: Dict[int, str]
    session_ttl_seconds: int
    max_session_seconds: int
    poll_seconds: float
    heartbeat_seconds: float
    browser_timeout_seconds: float
    selkies_overrides: Dict[str, str]
    log_level: str = "INFO"

    @classmethod
    def from_env(cls, env: Mapping[str, str]) -> "Config":
        supabase_url = env.get("SUPABASE_URL", "").rstrip("/")
        supabase_key = env.get("SUPABASE_SERVICE_ROLE_KEY", "") or env.get("SUPABASE_SECRET_KEY", "")
        if not supabase_url.startswith(("http://", "https://")) or not supabase_key:
            raise ConfigError("SUPABASE_URL and SUPABASE_SERVICE_ROLE_KEY are required")
        if "publishable" in supabase_key or "anon" in supabase_key.lower():
            raise ConfigError("Use the server-only Supabase secret/service_role key, never the anon key")

        public_stream_url = normalize_public_url(env.get("PUBLIC_STREAM_URL", ""))
        web_origins = normalize_origins(env.get("REWYND_WEB_ORIGINS", ""))
        state_dir = default_state_dir(env)

        # Explicit IDs/secrets make attached and multi-runner deployments reproducible.
        # Otherwise one identity is created per OS user, outside the repository.
        if env.get("REWYND_NODE_ID") and env.get("SELKIES_MASTER_TOKEN"):
            node_id = env["REWYND_NODE_ID"]
            master_token = env["SELKIES_MASTER_TOKEN"]
        else:
            identity = load_or_create_identity(state_dir / "identity.json")
            node_id = env.get("REWYND_NODE_ID", identity["node_id"])
            master_token = env.get("SELKIES_MASTER_TOKEN", identity["master_token"])
        if len(master_token) < 32:
            raise ConfigError("SELKIES_MASTER_TOKEN must contain at least 32 characters")

        selkies_executable = env.get("SELKIES_EXECUTABLE", "")
        if not selkies_executable:
            bundled = bundled_selkies_path()
            if bundled.exists():
                selkies_executable = str(bundled)
            elif os.name == "nt" and Path("C:/Program Files/Selkies/selkies.exe").exists():
                selkies_executable = "C:/Program Files/Selkies/selkies.exe"
            else:
                selkies_executable = shutil.which("selkies") or "selkies"
        selkies_managed = as_bool(env.get("SELKIES_MANAGED", "true"), True)

        if env.get("REWYND_ENGINE_COMMAND_JSON"):
            engine_command = json_list("REWYND_ENGINE_COMMAND_JSON", env["REWYND_ENGINE_COMMAND_JSON"])
        else:
            engine_path = env.get("REWYND_ENGINE_PATH", "")
            engine_command = [engine_path] if engine_path else []
        engine_args = json_list("REWYND_ENGINE_ARGS_JSON", env.get("REWYND_ENGINE_ARGS_JSON", "[]"))
        if not engine_command:
            # An explicit opt-out is useful for config diagnostics, but never lets
            # the node advertise a free slot without a real Engine command.
            if not as_bool(env.get("REWYND_ALLOW_NO_ENGINE", "false")):
                raise ConfigError("Set REWYND_ENGINE_PATH or REWYND_ENGINE_COMMAND_JSON to the real Engine executable")

        ready_file = env.get("REWYND_ENGINE_READY_FILE") or None
        ready_url = env.get("REWYND_ENGINE_READY_URL") or None
        game_driver = env.get("REWYND_GAME_DRIVER", "disabled").strip().lower()
        if game_driver not in ("disabled", "wpf-ui", "wpf-host", "external"):
            raise ConfigError("REWYND_GAME_DRIVER must be disabled, wpf-ui, wpf-host or external")
        game_launch_command = json_list(
            "REWYND_GAME_LAUNCH_COMMAND_JSON", env.get("REWYND_GAME_LAUNCH_COMMAND_JSON", "[]")
        )
        engine_settings_file = env.get("REWYND_ENGINE_SETTINGS_FILE") or None
        engine_backend_url = normalize_loopback_url(
            "REWYND_ENGINE_BACKEND_URL", env.get("REWYND_ENGINE_BACKEND_URL", "http://127.0.0.1:8640")
        )
        raw_build_map = json_string_map("REWYND_ERA_BUILD_MAP_JSON", env.get("REWYND_ERA_BUILD_MAP_JSON", "{}"))
        era_build_map: Dict[int, str] = {}
        for raw_era, build_path in raw_build_map.items():
            try:
                era = int(raw_era)
            except ValueError as exc:
                raise ConfigError("REWYND_ERA_BUILD_MAP_JSON keys must be era integers") from exc
            if era < 0 or era > 20 or not build_path.strip():
                raise ConfigError("REWYND_ERA_BUILD_MAP_JSON must map era integers 0-20 to build paths")
            era_build_map[era] = build_path
        if game_driver in ("wpf-ui", "wpf-host"):
            if not engine_settings_file or not era_build_map:
                raise ConfigError(
                    f"{game_driver} requires REWYND_ENGINE_SETTINGS_FILE and an explicit REWYND_ERA_BUILD_MAP_JSON"
                )
            ready_file = ready_file or "{session_dir}/game-ready.json"
        ready_timeout = as_float("REWYND_ENGINE_READY_TIMEOUT_SECONDS", env.get("REWYND_ENGINE_READY_TIMEOUT_SECONDS", "180"), 1, 900)
        stop_timeout = as_float("REWYND_ENGINE_STOP_TIMEOUT_SECONDS", env.get("REWYND_ENGINE_STOP_TIMEOUT_SECONDS", "10"), 1, 120)
        poll_seconds = as_float("REWYND_POLL_SECONDS", env.get("REWYND_POLL_SECONDS", "1"), 0.2, 30)
        heartbeat_seconds = as_float("REWYND_HEARTBEAT_SECONDS", env.get("REWYND_HEARTBEAT_SECONDS", "10"), 2, 20)
        session_ttl = as_int("REWYND_SESSION_TTL_SECONDS", env.get("REWYND_SESSION_TTL_SECONDS", "240"), 60, 3600)
        max_session = as_int("REWYND_MAX_SESSION_SECONDS", env.get("REWYND_MAX_SESSION_SECONDS", "1800"), session_ttl, 86400)
        browser_timeout = as_float(
            "REWYND_BROWSER_TIMEOUT_SECONDS", env.get("REWYND_BROWSER_TIMEOUT_SECONDS", "75"), 30, 900
        )
        log_level = env.get("REWYND_LOG_LEVEL", "INFO").upper()

        # A malformed UUID is reported on first use by PostgREST; validate early for clarity.
        from uuid import UUID

        try:
            node_id = str(UUID(node_id))
        except ValueError as exc:
            raise ConfigError("REWYND_NODE_ID must be a UUID") from exc

        return cls(
            supabase_url=supabase_url,
            supabase_key=supabase_key,
            public_stream_url=public_stream_url,
            web_origins=web_origins,
            state_dir=state_dir,
            node_id=node_id,
            node_name=env.get("REWYND_NODE_NAME", "Rewynd Windows GPU")[:80],
            node_region=env.get("REWYND_NODE_REGION", "us-east")[:40],
            node_version=env.get("REWYND_NODE_VERSION", "1.1.0")[:40],
            master_token=master_token,
            selkies_url=env.get("SELKIES_URL", "http://127.0.0.1:8080").rstrip("/"),
            selkies_executable=selkies_executable,
            selkies_managed=selkies_managed,
            engine_command=engine_command,
            engine_args=engine_args,
            engine_cwd=env.get("REWYND_ENGINE_CWD") or None,
            engine_ready_file=ready_file,
            engine_ready_url=ready_url,
            engine_ready_timeout=ready_timeout,
            engine_stop_timeout=stop_timeout,
            game_driver=game_driver,
            game_launch_command=game_launch_command,
            engine_settings_file=engine_settings_file,
            engine_backend_url=engine_backend_url,
            era_build_map=era_build_map,
            session_ttl_seconds=session_ttl,
            max_session_seconds=max_session,
            poll_seconds=poll_seconds,
            heartbeat_seconds=heartbeat_seconds,
            browser_timeout_seconds=browser_timeout,
            selkies_overrides={key: value for key, value in env.items() if key.startswith("SELKIES_")},
            log_level=log_level,
        )

    @property
    def schedulable(self) -> bool:
        """A slot is advertised only with a real-game launch and evidence contract."""
        return bool(
            self.engine_command
            and self.game_driver != "disabled"
            and (self.engine_ready_file or self.engine_ready_url)
        )

    def stream_url(self, token: str) -> str:
        # Fragment credentials never appear in HTTP request lines, proxy logs or Referer.
        return f"{self.public_stream_url}/#token={quote(token, safe='')}"

    def selkies_environment(self) -> Dict[str, str]:
        """Build a least-privilege Selkies environment while allowing SELKIES_* overrides."""
        result = dict(os.environ)
        result.update(self.selkies_overrides)
        # Broker and Engine credentials are never needed by the capture process.
        for key in list(result):
            if key.startswith("SUPABASE_") or key.startswith("REWYND_"):
                result.pop(key, None)
        defaults = {
            "SELKIES_MODE": "webrtc",
            "SELKIES_ENABLE_DUAL_MODE": "true",  # WebRTC <-> WebSocket/H.264 fallback.
            "SELKIES_ENCODER": "h264enc",
            "SELKIES_FRAMERATE": "60,8-60",
            "SELKIES_RATE_CONTROL_MODE": "cbr",
            "SELKIES_VIDEO_BITRATE": "16000,100-16000",
            "SELKIES_VIDEO_FULLCOLOR": "true",
            "SELKIES_VIDEO_STREAMING_MODE": "true",
            "SELKIES_AUDIO_ENABLED": "true",
            "SELKIES_AUDIO_BITRATE": "128000",
            "SELKIES_AUDIO_REDUNDANCY": "true",
            "SELKIES_AUDIO_FRAME_DURATION_MS": "10",
            "SELKIES_CONGESTION_CONTROL": "true",
            "SELKIES_WEBRTC_PACER": "true",
            "SELKIES_ENABLE_WEBRTC_STATISTICS": "true",
            "SELKIES_WEBRTC_STATISTICS_DIR": str(self.state_dir / "selkies" / "stats"),
            "SELKIES_UI_SHOW_CONNECTION_INDICATOR": "true",
            "SELKIES_UI_SIDEBAR_SHOW_GAMING_MODE": "true",
            "SELKIES_UI_SIDEBAR_SHOW_FULLSCREEN": "true",
            "SELKIES_ENABLE_BASIC_AUTH": "false",
            "SELKIES_MASTER_TOKEN": self.master_token,
            "SELKIES_ALLOWED_ORIGINS": self.web_origins,
            "SELKIES_FRAME_ANCESTORS": self.web_origins,
            "SELKIES_FILE_TRANSFERS": "none",
            "SELKIES_PRINTING_ENABLED": "false",
            "SELKIES_ENABLE_CLIPBOARD": "false",
            "SELKIES_COMMAND_ENABLED": "false",
            "SELKIES_MICROPHONE_ENABLED": "false",
            "SELKIES_WEBCAM_ENABLED": "false",
            "SELKIES_ENABLE_SHARING": "false",
            "SELKIES_UI_TITLE": "Rewynd Cloud",
            "SELKIES_UI_SHOW_LOGO": "false",
            "SELKIES_DATA_DIR": str(self.state_dir / "selkies"),
        }
        for key, value in defaults.items():
            result.setdefault(key, value)
        # These values are enforced even when inherited from the parent: all stream
        # access must be through the per-session token table.
        result["SELKIES_MASTER_TOKEN"] = self.master_token
        result["SELKIES_ENABLE_BASIC_AUTH"] = "false"
        result["SELKIES_ALLOWED_ORIGINS"] = self.web_origins
        result["SELKIES_FRAME_ANCESTORS"] = self.web_origins
        return result


def load_config() -> Config:
    from .util import env_with_file

    env = env_with_file(dict(os.environ))
    return Config.from_env(env)
