from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.config import Config
from rewynd_runner.util import ConfigError, env_with_file
from rewynd_runner.validation import capability_problems, host_contract_problem, validate_host

from tests.helpers import config_for


class ConfigTests(unittest.TestCase):
    def test_minimal_config_and_private_stream_url(self):
        with tempfile.TemporaryDirectory() as directory:
            config = config_for(Path(directory))
            self.assertEqual(config.node_name, "Rewynd Windows GPU")
            url = config.stream_url("abc_123-token")
            self.assertEqual(url, "https://stream.example.com/#token=abc_123-token")
            self.assertNotIn("?token=", url)
            self.assertEqual(config.session_ttl_seconds, 240)
            self.assertEqual(config.max_session_seconds, 1800)

    def test_launcher_process_alive_is_not_a_readiness_contract(self):
        with tempfile.TemporaryDirectory() as directory:
            config = config_for(Path(directory), REWYND_GAME_DRIVER="disabled")
            self.assertFalse(config.schedulable)
            self.assertIsNone(config.engine_ready_url)
            self.assertTrue(config.engine_command)

    def test_host_preflight_checks_real_executable_and_launch_contract(self):
        with tempfile.TemporaryDirectory() as directory:
            config = config_for(
                Path(directory),
                REWYND_ENGINE_PATH=None,
                REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable]),
                SELKIES_MANAGED="false",
            )
            self.assertEqual(validate_host(config), [])
            broken = config_for(
                Path(directory),
                REWYND_GAME_DRIVER="disabled",
                REWYND_ENGINE_PATH=None,
                REWYND_ENGINE_COMMAND_JSON=json.dumps([sys.executable]),
                SELKIES_MANAGED="false",
            )
            self.assertTrue(any("launching/readiness" in problem for problem in validate_host(broken)))

    def test_wpf_preflight_requires_an_exact_registered_build_record(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            engine = root / "RewyndEngine.exe"
            engine.write_bytes(b"fixture" + "--host-play".encode("utf-16le") + "rewynd-host-play/v1".encode("utf-16le"))
            build = root / "build12"
            client = build / "FortniteGame" / "Binaries" / "Win64" / "FortniteClient-Win64-Shipping.exe"
            client.parent.mkdir(parents=True)
            client.write_bytes(b"fixture")
            settings = root / "settings.json"
            settings.write_text(json.dumps({"Library": []}), encoding="utf-8")
            for driver in ("wpf-ui", "wpf-host"):
                with self.subTest(driver=driver):
                    settings.write_text(json.dumps({"Library": []}), encoding="utf-8")
                    config = config_for(
                        root,
                        REWYND_ENGINE_PATH=str(engine),
                        REWYND_GAME_DRIVER=driver,
                        REWYND_ENGINE_SETTINGS_FILE=str(settings),
                        REWYND_ERA_BUILD_MAP_JSON=json.dumps({"12": str(build)}),
                        SELKIES_MANAGED="false",
                    )
                    problems = validate_host(config)
                    self.assertTrue(any("matching WPF Library record" in problem for problem in problems))
                    settings.write_text(json.dumps({"Library": [{"Root": str(build), "Version": "12.40", "Changelist": 12353830}]}), encoding="utf-8")
                    problems = validate_host(config)
                    self.assertFalse(any("matching WPF Library record" in problem for problem in problems))
                    if driver == "wpf-host":
                        self.assertFalse(any("UI Automation" in problem for problem in problems))

    def test_wpf_host_preflight_requires_background_handoff(self):
        with tempfile.TemporaryDirectory() as directory:
            engine = Path(directory) / "RewyndEngine.exe"
            engine.write_bytes(b"older-engine")
            self.assertIn("rewynd-host-play/v1", host_contract_problem([str(engine)]))
            engine.write_bytes(b"fixture" + "--host-play".encode("utf-16le") + "rewynd-host-play/v1".encode("utf-16le"))
            self.assertEqual(host_contract_problem([str(engine)]), "")

    def test_offline_capability_check_uses_the_real_backend_registry(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            capability_dir = root / "backend" / "src" / "builds"
            capability_dir.mkdir(parents=True)
            source_dir = Path(__file__).resolve().parents[3] / "engine" / "backend" / "src" / "builds"
            for name in ("capabilities.js", "detect.js"):
                (capability_dir / name).write_bytes((source_dir / name).read_bytes())
            command = [str(root / "RewyndEngine.exe")]
            self.assertEqual(capability_problems(command, {12: 12353830}), [])
            self.assertEqual(capability_problems(command, {12: 13498980, 14: 14786821}), [])
            self.assertTrue(any("not registered" in problem for problem in capability_problems(command, {12: 99999999})))
            self.assertTrue(any("another era" in problem for problem in capability_problems(command, {13: 12353830})))
            self.assertEqual(capability_problems(command, {}), [])

    def test_json_command_and_arguments(self):
        with tempfile.TemporaryDirectory() as directory:
            config = config_for(
                Path(directory),
                REWYND_ENGINE_PATH=None,
                REWYND_ENGINE_COMMAND_JSON=json.dumps(["wine", "/opt/Rewynd/RewyndEngine.exe"]),
                REWYND_ENGINE_ARGS_JSON=json.dumps(["--era", "{era}", "--player", "{player_name}"]),
            )
            self.assertEqual(config.engine_command[0], "wine")
            self.assertEqual(config.engine_args[1], "{era}")

    def test_plain_http_only_allowed_on_localhost(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(ConfigError):
                config_for(Path(directory), PUBLIC_STREAM_URL="http://stream.example.com")
            config = config_for(Path(directory), PUBLIC_STREAM_URL="http://127.0.0.1:8080")
            self.assertEqual(config.public_stream_url, "http://127.0.0.1:8080")

    def test_selkies_security_defaults_and_overrides(self):
        with tempfile.TemporaryDirectory() as directory:
            config = config_for(Path(directory), SELKIES_FRAMERATE="30")
            self.assertEqual(config.selkies_environment()["SELKIES_FRAMERATE"], "30")
            env = config.selkies_environment()
            self.assertEqual(env["SELKIES_MODE"], "webrtc")
            self.assertEqual(env["SELKIES_ENABLE_DUAL_MODE"], "true")
            self.assertEqual(env["SELKIES_ENCODER"], "h264enc")
            self.assertEqual(env["SELKIES_FRAMERATE"], "30")
            self.assertEqual(env["SELKIES_VIDEO_BITRATE"], "16000,100-16000")
            self.assertEqual(env["SELKIES_VIDEO_FULLCOLOR"], "true")
            self.assertEqual(env["SELKIES_AUDIO_BITRATE"], "128000")
            self.assertEqual(env["SELKIES_AUDIO_REDUNDANCY"], "true")
            self.assertEqual(env["SELKIES_VIDEO_STREAMING_MODE"], "true")
            self.assertNotIn("SUPABASE_SERVICE_ROLE_KEY", env)
            self.assertEqual(env["SELKIES_ENABLE_BASIC_AUTH"], "false")
            self.assertEqual(env["SELKIES_FILE_TRANSFERS"], "none")
            self.assertEqual(env["SELKIES_FRAME_ANCESTORS"], "https://rewynd.example.com")

    def test_invalid_origins_and_key(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(ConfigError):
                config_for(Path(directory), REWYND_WEB_ORIGINS="not-a-url")
            with self.assertRaises(ConfigError):
                config_for(Path(directory), SUPABASE_SERVICE_ROLE_KEY="sb_publishable_key")

    def test_env_file_does_not_override_process_values(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "runner.env"
            path.write_text("FROM_FILE=yes\nQUOTED='some value'\n", encoding="utf-8")
            env = env_with_file({"EXISTING": "process"}, path)
            self.assertEqual(env["FROM_FILE"], "yes")
            self.assertEqual(env["QUOTED"], "some value")
            self.assertEqual(env["EXISTING"], "process")


if __name__ == "__main__":
    unittest.main()
