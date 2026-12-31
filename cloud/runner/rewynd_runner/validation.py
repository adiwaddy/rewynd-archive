"""Fail-closed host preflight used by ``python -m rewynd_runner --check``."""

from __future__ import annotations

import json
import os
import shutil
import subprocess
from pathlib import Path
from typing import Dict, List

from .config import Config
from .game import GameError, season_package_for_build, wpf_build_record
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


def host_contract_problem(engine_command: List[str]) -> str:
    """Check the installed Engine's static background-host contract markers."""
    if not engine_command:
        return ""
    executable = Path(engine_command[0]).expanduser()
    if not executable.is_file():
        return ""
    markers = {
        "host-play": "--host-play".encode("utf-16le"),
        "host-result": "rewynd-host-play/v1".encode("utf-16le"),
    }
    found = {name: False for name in markers}
    try:
        with executable.open("rb") as handle:
            previous = b""
            while not all(found.values()):
                chunk = handle.read(1024 * 1024)
                if not chunk:
                    break
                data = previous + chunk
                for name, marker in markers.items():
                    found[name] = found[name] or marker in data
                previous = data[-128:]
    except OSError as exc:
        return f"The Engine background host contract could not be inspected: {exc}"
    return "" if all(found.values()) else "wpf-host requires an Engine with the rewynd-host-play/v1 background handoff"


def capability_problems(engine_command: List[str], mapped_builds: Dict[int, int]) -> List[str]:
    """Evaluate the installed backend registry without starting the Engine or a server."""
    if not mapped_builds:
        return []
    if not engine_command:
        return ["The real Engine command is required to locate backend build capabilities"]
    node = shutil.which("node")
    if not node:
        return ["Node.js is required to verify the installed backend build capabilities"]
    module_path = Path(engine_command[0]).resolve().parent / "backend" / "src" / "builds" / "capabilities.js"
    script = """
import { pathToFileURL } from 'node:url';
const modulePath = process.argv[1];
const builds = JSON.parse(process.argv[2]);
const { capabilityManifest } = await import(pathToFileURL(modulePath).href);
const result = Object.fromEntries(builds.map(([era, build]) => [era, capabilityManifest(build)]));
process.stdout.write(JSON.stringify(result));
"""
    try:
        completed = subprocess.run(
            [node, "--input-type=module", "--eval", script, str(module_path), json.dumps(list(mapped_builds.items()))],
            capture_output=True,
            text=True,
            timeout=10,
            check=False,
        )
        if completed.returncode != 0:
            raise ValueError("registry evaluation failed")
        manifests = json.loads(completed.stdout)
    except (OSError, ValueError, subprocess.SubprocessError, json.JSONDecodeError):
        return ["The installed backend capability registry could not be evaluated; verify the Engine package and Node.js"]
    problems: List[str] = []
    for era in mapped_builds:
        manifest = manifests.get(str(era)) if isinstance(manifests, dict) else None
        if not isinstance(manifest, dict) or manifest.get("manifestVersion") != 1 or manifest.get("known") is not True:
            problems.append(f"Era {era}: changelist {mapped_builds[era]} is not registered by the installed backend")
            continue
        if not isinstance(manifest.get("era"), dict) or manifest["era"].get("season") != era:
            problems.append(f"Era {era}: the backend capability manifest belongs to another era")
            continue
        capabilities = manifest.get("capabilities")
        if not isinstance(capabilities, dict) or any(capabilities.get(name) is not True for name in ("battleRoyale", "matchmaking", "bots")):
            problems.append(f"Era {era}: backend capabilities do not provide Battle Royale, matchmaking and bots")
        package = season_package_for_build(mapped_builds[era])
        if package is not None:
            declared = manifest.get("seasonPackage")
            live_event = declared.get("liveEvent") if isinstance(declared, dict) else None
            ltm = declared.get("ltm") if isinstance(declared, dict) else None
            if not isinstance(declared, dict) or any((
                declared.get("contract") != package["contract"],
                declared.get("id") != package["id"],
                not isinstance(live_event, dict) or live_event.get("id") != package["live_event"],
                not isinstance(ltm, dict) or ltm.get("id") != package["ltm"],
                ltm.get("event") != package["live_event"] if isinstance(ltm, dict) else True,
            )):
                problems.append(f"Era {era}: the installed backend does not expose this season's live event package")
    return problems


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
        elif config.game_driver == "wpf-host":
            problem = host_contract_problem(config.engine_command)
            if problem:
                problems.append(problem)
    if config.selkies_managed:
        problem = _executable_problem(config.selkies_executable)
        if problem:
            problems.append(f"Selkies: {problem}")

    if config.game_driver in ("wpf-ui", "wpf-host"):
        if os.name != "nt":
            problems.append(f"{config.game_driver} requires an interactive Windows desktop" + (" and PowerShell UI Automation" if config.game_driver == "wpf-ui" else ""))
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
        mapped_builds: Dict[int, int] = {}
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
                    record = wpf_build_record(settings_value, root)
                    mapped_builds[era] = record["Changelist"]
                except GameError as exc:
                    problems.append(f"Era {era}: {exc}")
        problems.extend(capability_problems(config.engine_command, mapped_builds))
        if not shutil.which("powershell.exe") and not shutil.which("powershell"):
            problems.append(f"PowerShell was not found; {config.game_driver} cannot run the match-readiness helper")
    return problems


def require_valid_host(config: Config) -> None:
    problems = validate_host(config)
    if problems:
        raise ConfigError("\n - ".join(["Host preflight failed:"] + problems))
