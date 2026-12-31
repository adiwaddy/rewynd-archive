"""Small, dependency-free helpers shared by the runner."""

from __future__ import annotations

import json
import os
import re
import secrets
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, Mapping, Optional
from urllib.parse import urlparse, urlunparse
from uuid import UUID


class ConfigError(ValueError):
    """A configuration error which should be shown without a traceback."""


def utcnow() -> datetime:
    return datetime.now(timezone.utc)


def iso_now() -> str:
    return utcnow().isoformat().replace("+00:00", "Z")


def parse_time(value: str) -> datetime:
    """Parse the timestamp forms returned by PostgREST."""
    parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
    if parsed.tzinfo is None:
        parsed = parsed.replace(tzinfo=timezone.utc)
    return parsed.astimezone(timezone.utc)


def as_bool(value: str, default: bool = False) -> bool:
    if value is None or value == "":
        return default
    return value.strip().lower() in ("1", "true", "yes", "on")


def as_int(name: str, value: str, minimum: int, maximum: int) -> int:
    try:
        result = int(value)
    except (TypeError, ValueError) as exc:
        raise ConfigError(f"{name} must be an integer") from exc
    if result < minimum or result > maximum:
        raise ConfigError(f"{name} must be between {minimum} and {maximum}")
    return result


def as_float(name: str, value: str, minimum: float, maximum: float) -> float:
    try:
        result = float(value)
    except (TypeError, ValueError) as exc:
        raise ConfigError(f"{name} must be a number") from exc
    if result < minimum or result > maximum:
        raise ConfigError(f"{name} must be between {minimum} and {maximum}")
    return result


def json_list(name: str, value: str) -> list:
    try:
        result = json.loads(value or "[]")
    except json.JSONDecodeError as exc:
        raise ConfigError(f"{name} must be a JSON array of strings") from exc
    if not isinstance(result, list) or not all(isinstance(item, str) for item in result):
        raise ConfigError(f"{name} must be a JSON array of strings")
    return result


def json_string_map(name: str, value: str) -> Dict[str, str]:
    try:
        result = json.loads(value or "{}")
    except json.JSONDecodeError as exc:
        raise ConfigError(f"{name} must be a JSON object of string values") from exc
    if not isinstance(result, dict) or not all(isinstance(key, str) and isinstance(item, str) for key, item in result.items()):
        raise ConfigError(f"{name} must be a JSON object of string values")
    return result


def normalize_loopback_url(name: str, value: str) -> str:
    """Validate a local HTTP endpoint; cloud hosts must not expose admin APIs."""
    parsed = urlparse(value.strip())
    if parsed.scheme != "http" or not parsed.netloc:
        raise ConfigError(f"{name} must be an http:// loopback URL")
    if parsed.hostname not in ("127.0.0.1", "localhost", "::1"):
        raise ConfigError(f"{name} must stay on loopback (127.0.0.1 or localhost)")
    if parsed.username or parsed.password or parsed.query or parsed.fragment or parsed.path not in ("", "/"):
        raise ConfigError(f"{name} must not contain credentials, a path, query or fragment")
    return urlunparse((parsed.scheme, parsed.netloc, "", "", "", "")).rstrip("/")


def normalize_public_url(value: str) -> str:
    """Return a browser-safe HTTP(S) URL without query or fragment."""
    parsed = urlparse(value.strip())
    if parsed.scheme not in ("http", "https") or not parsed.netloc:
        raise ConfigError("PUBLIC_STREAM_URL must be an absolute http:// or https:// URL")
    if parsed.username or parsed.password:
        raise ConfigError("PUBLIC_STREAM_URL must not contain credentials")
    if parsed.query or parsed.fragment:
        raise ConfigError("PUBLIC_STREAM_URL must not contain a query or fragment")
    host = (parsed.hostname or "").lower()
    if parsed.scheme != "https" and host not in ("localhost", "127.0.0.1", "::1"):
        raise ConfigError("PUBLIC_STREAM_URL must use HTTPS except for localhost development")
    return urlunparse((parsed.scheme, parsed.netloc, parsed.path.rstrip("/"), "", "", "")).rstrip("/")


def normalize_origins(value: str) -> str:
    """Validate the exact website origins used by Selkies' iframe and WS guards."""
    origins = []
    for raw in value.split(","):
        raw = raw.strip()
        if not raw:
            continue
        parsed = urlparse(raw)
        if parsed.scheme not in ("http", "https") or not parsed.netloc:
            raise ConfigError("REWYND_WEB_ORIGINS entries must be absolute HTTP(S) origins")
        if parsed.path not in ("", "/") or parsed.query or parsed.fragment or parsed.username:
            raise ConfigError(f"Not an origin: {raw}")
        origins.append(urlunparse((parsed.scheme, parsed.netloc, "", "", "", "")))
    if not origins:
        raise ConfigError("REWYND_WEB_ORIGINS is required (for example https://rewynd.example)")
    return ",".join(dict.fromkeys(origins))


def load_or_create_identity(path: Path) -> Dict[str, str]:
    """Persist the node UUID and managed Selkies master token, never in Supabase."""
    if path.exists():
        data = json.loads(path.read_text(encoding="utf-8"))
        node_id = str(UUID(data["node_id"]))
        master_token = data["master_token"]
        if not isinstance(master_token, str) or len(master_token) < 32:
            raise ConfigError(f"Invalid identity in {path}")
        return {"node_id": node_id, "master_token": master_token}
    path.parent.mkdir(parents=True, exist_ok=True)
    data = {"node_id": str(UUID(int=secrets.randbits(128))), "master_token": secrets.token_urlsafe(48)}
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL
    fd = os.open(str(path), flags, 0o600)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as handle:
            json.dump(data, handle)
            handle.write("\n")
    except Exception:
        try:
            path.unlink()
        except OSError:
            pass
        raise
    return data


def sanitize_log_text(value: Any, limit: int = 500) -> str:
    """Keep remote errors useful without allowing log injection or secrets dumps."""
    text = re.sub(r"[\x00-\x1f\x7f]+", " ", str(value)).strip()
    return text[:limit]


def env_with_file(env: Optional[Mapping[str, str]] = None, env_file: Optional[Path] = None) -> Dict[str, str]:
    """Load KEY=VALUE lines without overwriting explicit process environment values."""
    result = dict(env or {})
    if env_file is None:
        env_file = Path(result.get("REWYND_ENV_FILE", ".env"))
    if env_file.exists():
        for number, line in enumerate(env_file.read_text(encoding="utf-8-sig").splitlines(), 1):
            stripped = line.strip()
            if not stripped or stripped.startswith("#"):
                continue
            if stripped.startswith("export "):
                stripped = stripped[7:].lstrip()
            if "=" not in stripped:
                raise ConfigError(f"{env_file}:{number}: expected KEY=VALUE")
            key, value = stripped.split("=", 1)
            key = key.strip()
            if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", key):
                raise ConfigError(f"{env_file}:{number}: invalid environment key")
            value = value.strip()
            if len(value) >= 2 and value[0] == value[-1] and value[0] in ("'", '"'):
                value = value[1:-1]
            else:
                value = value.split(" #", 1)[0].rstrip()
            result.setdefault(key, value)
    return result
