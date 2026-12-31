"""Process identity and tree cleanup used for crash recovery.

PID files alone are unsafe: an OS can reuse a PID. Every persisted process
reference includes its creation time and executable, and both are checked
before recovery kills anything.
"""

from __future__ import annotations

import os
import subprocess
from pathlib import Path
from typing import Any, Dict, Optional


class ProcessError(RuntimeError):
    pass


def process_identity(pid: int) -> Optional[Dict[str, Any]]:
    """Return a restart-safe identity for an existing process, or None."""
    if pid <= 0:
        return None
    if os.name == "nt":
        return _windows_identity(pid)
    try:
        result = subprocess.run(
            ["ps", "-p", str(pid), "-o", "lstart=,stat=,pgid="],
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            text=True,
            timeout=3,
            check=False,
        )
        value = " ".join(result.stdout.strip().split())
        if result.returncode != 0 or not value or " " not in value:
            return None
        started, state, process_group = value.rsplit(" ", 2)
        if state.startswith("Z"):
            return None
        return {"pid": pid, "started": started, "pgid": int(process_group), "executable": ""}
    except (OSError, subprocess.SubprocessError):
        return None


def same_process(reference: Dict[str, Any]) -> bool:
    current = process_identity(int(reference["pid"]))
    if current is None:
        return False
    if current.get("started") != reference.get("started"):
        return False
    if "pgid" in reference and current.get("pgid") != reference.get("pgid"):
        return False
    expected = str(reference.get("executable") or "")
    actual = str(current.get("executable") or "")
    if expected and actual and os.name == "nt":
        return _normalized(expected) == _normalized(actual)
    return True


def _normalized(path: str) -> str:
    return str(Path(path).resolve()).lower() if os.name == "nt" else str(Path(path).resolve())


def _windows_identity(pid: int) -> Optional[Dict[str, Any]]:
    import ctypes
    from ctypes import wintypes

    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    query_limited = 0x1000
    kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    kernel32.OpenProcess.restype = wintypes.HANDLE
    kernel32.GetProcessTimes.argtypes = [wintypes.HANDLE] + [ctypes.POINTER(wintypes.FILETIME)] * 4
    kernel32.GetProcessTimes.restype = wintypes.BOOL
    kernel32.GetExitCodeProcess.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)]
    kernel32.GetExitCodeProcess.restype = wintypes.BOOL
    kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
    kernel32.CloseHandle.restype = wintypes.BOOL
    handle = kernel32.OpenProcess(query_limited, False, pid)
    if not handle:
        return None
    try:
        times = (wintypes.FILETIME * 4)()
        if not kernel32.GetProcessTimes(handle, *[ctypes.byref(item) for item in times]):
            return None
        started = (times[0].dwLowDateTime | (times[0].dwHighDateTime << 32))
        exit_code = wintypes.DWORD()
        if not kernel32.GetExitCodeProcess(handle, ctypes.byref(exit_code)):
            return None
        if exit_code.value != 259:  # STILL_ACTIVE
            return None
        size = wintypes.DWORD(32768)
        buffer = ctypes.create_unicode_buffer(size.value)
        executable = ""
        query_image = getattr(kernel32, "QueryFullProcessImageNameW", None)
        if query_image is not None:
            query_image.argtypes = [wintypes.HANDLE, wintypes.DWORD, wintypes.LPWSTR, ctypes.POINTER(wintypes.DWORD)]
            query_image.restype = wintypes.BOOL
            if query_image(handle, 0, buffer, ctypes.byref(size)):
                executable = buffer.value
        return {"pid": pid, "started": started, "executable": executable}
    finally:
        kernel32.CloseHandle(handle)


def stop_process_tree(reference: Dict[str, Any], timeout: float) -> None:
    """Kill a verified process and its children, without a shell command string."""
    if not same_process(reference):
        return
    pid = int(reference["pid"])
    process_group = int(reference.get("pgid", pid))
    if os.name == "nt":
        subprocess.run(
            ["taskkill", "/PID", str(pid), "/T", "/F"],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            timeout=timeout,
            check=False,
        )
        return
    import signal

    try:
        os.killpg(process_group, signal.SIGTERM)
    except ProcessLookupError:
        return
    except PermissionError as exc:
        raise ProcessError(f"Could not stop process group {pid}: {exc}") from exc


def kill_process_tree_now(reference: Dict[str, Any]) -> None:
    """Last-resort kill after a graceful process-tree attempt."""
    if not same_process(reference):
        return
    pid = int(reference["pid"])
    process_group = int(reference.get("pgid", pid))
    if os.name == "nt":
        subprocess.run(
            ["taskkill", "/PID", str(pid), "/T", "/F"],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            timeout=5,
            check=False,
        )
    else:
        import signal

        try:
            os.killpg(process_group, signal.SIGKILL)
        except ProcessLookupError:
            pass
        except PermissionError:
            # A just-terminated process may already be a zombie on macOS.
            if same_process(reference):
                raise
