from __future__ import annotations

import asyncio
import json
import sys
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.engine import EngineError, EngineLauncher

from tests.helpers import SESSION_ID, config_for, session


class EngineTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    async def asyncTearDown(self):
        self.temp.cleanup()

    async def test_command_placeholders_and_session_environment(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps(["/opt/Rewynd/RewyndEngine.exe", "--session={session_id}"]),
            REWYND_ENGINE_ARGS_JSON=json.dumps(["--era={era}", "--mode={mode}", "--name={player_name}"]),
        )
        launcher = EngineLauncher(config)
        command = launcher.build_command(session())
        self.assertEqual(command[1], f"--session={SESSION_ID}")
        self.assertEqual(command[2], "--era=12")
        self.assertEqual(command[3], "--mode=battle-royale")
        self.assertEqual(command[4], "--name=Cloud Player")
        env = launcher.environment(session())
        self.assertEqual(env["REWYND_SESSION_ID"], SESSION_ID)
        self.assertEqual(env["REWYND_ERA"], "12")
        self.assertNotIn("PUBLIC_STREAM_URL", env)

    async def test_real_subprocess_ready_file_and_graceful_cleanup(self):
        ready = self.root / "engine-ready.txt"
        # This is a local process fixture, not a game simulation or a game-launch claim.
        script = (
            "import pathlib,time; "
            f"pathlib.Path({str(ready)!r}).write_text('ready'); "
            "time.sleep(60)"
        )
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable, "-c", script]),
            REWYND_ENGINE_READY_FILE=str(ready),
            REWYND_ENGINE_READY_TIMEOUT_SECONDS="8",
        )
        launcher = EngineLauncher(config)
        process = await launcher.launch(session())
        try:
            await asyncio.wait_for(launcher.wait_ready(process, session()), timeout=5)
            self.assertIsNone(process.poll())
        finally:
            await process.stop(3)
        self.assertIsNotNone(process.poll())
        self.assertTrue((self.root / "sessions" / SESSION_ID / "engine.log").exists())

    async def test_process_exiting_before_ready_fails(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable, "-c", "raise SystemExit(7)"]),
            REWYND_ENGINE_LIVE_DELAY_SECONDS="10",
        )
        launcher = EngineLauncher(config)
        process = await launcher.launch(session())
        try:
            with self.assertRaises(EngineError) as caught:
                await launcher.wait_ready(process, session())
            self.assertIn("code 7", str(caught.exception))
        finally:
            await process.stop(3)

    async def test_unknown_placeholder_is_rejected(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps(["/opt/RewyndEngine.exe", "{unknown}"]),
        )
        with self.assertRaises(EngineError):
            EngineLauncher(config).build_command(session())


if __name__ == "__main__":
    unittest.main()
