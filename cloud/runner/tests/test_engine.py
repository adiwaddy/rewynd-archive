from __future__ import annotations

import asyncio
import json
import sys
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.engine import EngineError, EngineLauncher

from tests.helpers import MockHttp, SESSION_ID, config_for, session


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
            "import pathlib,time,json,os; "
            f"pathlib.Path({str(ready)!r}).write_text(json.dumps(dict("
            "ready=True,session_id=os.environ['REWYND_SESSION_ID'],"
            "ready_nonce=os.environ['REWYND_GAME_READY_NONCE'],"
            "player_name=os.environ['REWYND_PLAYER_NAME'],"
            "era=int(os.environ['REWYND_ERA']),mode=os.environ['REWYND_MODE'],"
            "playlist=os.environ['REWYND_PLAYLIST'],"
            "game_pid=os.getpid(),backend_online=True,match_online=True,human_count=1,bot_count=50))); "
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

    async def test_restart_recovery_stops_verified_previous_process_tree(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable, "-c", "import time; time.sleep(60)"]),
        )
        launcher = EngineLauncher(config)
        previous = await launcher.launch(session())
        self.assertIsNone(previous.poll())
        self.assertTrue(previous.active_path.is_file())
        await launcher.recover()
        for _ in range(20):
            if previous.poll() is not None:
                break
            await asyncio.sleep(0.1)
        self.assertIsNotNone(previous.poll())
        self.assertFalse(previous.active_path.exists())
        await previous.stop(1)

    async def test_http_readiness_must_echo_launch_nonce(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable, "-c", "import time; time.sleep(60)"]),
            REWYND_ENGINE_READY_FILE=None,
            REWYND_ENGINE_READY_URL="http://127.0.0.1:7777/ready",
        )
        http = MockHttp()
        launcher = EngineLauncher(config, http)
        process = await launcher.launch(session())
        try:
            http.responses.append({
                "ready": True,
                "session_id": SESSION_ID,
                "player_name": "Cloud Player",
                "era": 12,
                "mode": "battle-royale",
                "playlist": "Playlist_DefaultSolo",
                "game_pid": process.process.pid,
                "backend_online": True,
                "match_online": True,
                "human_count": 1,
                "bot_count": 50,
            })
            with self.assertRaises(EngineError) as caught:
                await launcher.wait_ready(process, session())
            self.assertIn("ready_nonce", str(caught.exception))
        finally:
            await process.stop(3)

    async def test_process_exiting_before_ready_fails(self):
        config = config_for(
            self.root,
            REWYND_ENGINE_PATH=None,
            REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable, "-c", "raise SystemExit(7)"]),
        )
        launcher = EngineLauncher(config)
        process = await launcher.launch(session())
        try:
            with self.assertRaises(EngineError) as caught:
                await launcher.wait_ready(process, session())
            self.assertIn("code 7", str(caught.exception))
        finally:
            await process.stop(3)

    async def test_wpf_host_command_uses_exact_engine_handoff(self):
        config = config_for(
            self.root,
            REWYND_GAME_DRIVER="wpf-host",
            REWYND_ENGINE_SETTINGS_FILE=str(self.root / "settings.json"),
            REWYND_ERA_BUILD_MAP_JSON=json.dumps({"12": str(self.root / "build12")}),
        )
        launcher = EngineLauncher(config)
        plan = {
            "build": 12353830,
            "host_build": str(self.root / "build12"),
            "host_result": str(self.root / "sessions" / "host-play.json"),
        }
        command = launcher.build_command(session(), plan)
        self.assertEqual(command[-4:], [
            "--host-play",
            f"--host-build={plan['host_build']}",
            "--host-changelist=12353830",
            f"--host-result={plan['host_result']}",
        ])
        with self.assertRaises(EngineError):
            launcher.build_command(session(), {**plan, "host_build": ""})
        with self.assertRaises(EngineError):
            launcher.build_command(session(), {**plan, "build": 0})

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
