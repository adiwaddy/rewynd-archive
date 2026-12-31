"""Prevent two runner processes from sharing one interactive desktop."""

from __future__ import annotations

import os
from pathlib import Path
from typing import Optional


class InstanceLock:
    def __init__(self, path: Path):
        self.path = path
        self.fd: Optional[int] = None

    def acquire(self) -> None:
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self.fd = os.open(str(self.path), os.O_RDWR | os.O_CREAT, 0o600)
        try:
            if os.name == "nt":
                import msvcrt

                # locking() requires a byte to exist and leaves the descriptor at 0.
                if os.write(self.fd, b"0") < 1:
                    raise OSError("could not initialize instance lock")
                os.lseek(self.fd, 0, os.SEEK_SET)
                msvcrt.locking(self.fd, msvcrt.LK_NBLCK, 1)
            else:
                import fcntl

                fcntl.flock(self.fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except Exception:
            self.close()
            raise RuntimeError(f"Another runner already holds {self.path}")

    def close(self) -> None:
        if self.fd is None:
            return
        fd = self.fd
        self.fd = None
        try:
            if os.name == "nt":
                import msvcrt

                os.lseek(fd, 0, os.SEEK_SET)
                msvcrt.locking(fd, msvcrt.LK_UNLCK, 1)
            else:
                import fcntl

                fcntl.flock(fd, fcntl.LOCK_UN)
        finally:
            os.close(fd)
