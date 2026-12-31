from __future__ import annotations

import tempfile
import unittest
from pathlib import Path

from rewynd_runner.locks import InstanceLock


class InstanceLockTests(unittest.TestCase):
    def test_only_one_process_can_hold_lock(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "node.lock"
            first = InstanceLock(path)
            second = InstanceLock(path)
            first.acquire()
            try:
                with self.assertRaises(RuntimeError):
                    second.acquire()
            finally:
                first.close()
            second.acquire()
            second.close()


if __name__ == "__main__":
    unittest.main()
