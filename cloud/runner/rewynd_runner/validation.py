"""Fail-closed host preflight used by ``python -m rewynd_runner --check``."""

from __future__ import annotations

import json
import os
import shutil
from pathlib import Path
from typing import List

from .config import Config
from .game import GameError, wpf_build_record
from .util import ConfigError


def _executable_problem(command: str) -> str:
    expanded = str(Path(command).expanduser())
    has_path = os.path.isabs(expanded) or "/" in expanded or "\\" in expanded
    if has_path:
        if Path(expanded).is_file():
            return ""
        return f"Executable is missing: {expanded}"
    if shutil.which(command):
        return ""
    return f"Executable is not on PATH: {command}"


def validate_host(config: Config) -> List[str]:
    """Return actionable configuration problems without exposing any secrets.

    This validates files and contracts only. It deliberately does not claim a
    GPU capture, Windows UI automation run, match, or Chrome WebRTC session.
    """
    problems: List[str] = []
    if not config.schedulable:
        problems.append(
            "Real-game launching/readiness is incomplete: set REWYND_GAME_DRIVER and READY_FILE/READY_URL"
        )
    if not config.engine_command:
        problems.append("REWYND_ENGINE_PATH or REWYND_ENGINE_COMMAND_JSON is required")
    else:
        problem = _executable_problem(config.engine_command[0])
        if problem:
            problems.append(problem)
    if config.selkies_managed:
        problem = _executable_problem(config.selkies_executable)
        if problem:
            problems.append(f"Selkies: {problem}")

    if config.game_driver == "wpf-ui":
        if os.name != "nt":
            problems.append("wpf-ui requires an interactive Windows desktop and PowerShell UI Automation")
        settings = Path(config.engine_settings_file or "")
        settings_value = None
        if not settings.is_file():
            problems.append(f"Engine settings file is missing: {settings}")
        else:
            try:
                settings_value = json.loads(settings.read_text(encoding="utf-8-sig"))
                if not isinstance(settings_value, dict):
                    problems.append("Engine settings.json must contain an object")
            except (OSError, UnicodeDecodeError, json.JSONDecodeError):
                problems.append("Engine settings.json is not valid JSON")
        script = Path(__file__).resolve().parent.parent / "scripts" / "Start-RewyndSession.ps1"
        if not script.is_file():
            problems.append(f"WPF launch helper is missing: {script}")
        if not config.era_build_map:
            problems.append("REWYND_ERA_BUILD_MAP_JSON must name every supported era explicitly")
        for era, root in sorted(config.era_build_map.items()):
            build = Path(root)
            win64 = build / "FortniteGame" / "Binaries" / "Win64" / "FortniteClient-Win64-Shipping.exe"
            win32 = build / "FortniteGame" / "Binaries" / "Win32" / "FortniteClient-Win32-Shipping.exe"
            if not win64.is_file() and not win32.is_file():
                problems.append(
                    f"Era {era}: real FortniteClient executable not found under {build}"
                )
            if isinstance(settings_value, dict):
                try:
                    wpf_build_record(settings_value, root)
                except GameError as exc:
                    problems.append(f"Era {era}: {exc}")
        if not shutil.which("powershell.exe") and not shutil.which("powershell"):
            problems.append("PowerShell was not found; wpf-ui cannot invoke the stock launcher")
    return problems


def require_valid_host(config: Config) -> None:
    problems = validate_host(config)
    if problems:
        raise ConfigError("\n - ".join(["Host preflight failed:"] + problems))
