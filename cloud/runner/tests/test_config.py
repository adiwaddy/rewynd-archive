from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.config import Config
from rewynd_runner.util import ConfigError, env_with_file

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
            # Config does not inherit a mutable test mapping, so put an override in os.environ.
            self.assertEqual(config.selkies_environment()["SELKIES_FRAMERATE"], "60,8-60")
            env = config.selkies_environment()
            self.assertEqual(env["SELKIES_MODE"], "webrtc")
            self.assertEqual(env["SELKIES_ENABLE_DUAL_MODE"], "true")
            self.assertEqual(env["SELKIES_ENCODER"], "h264enc")
            self.assertEqual(env["SELKIES_FRAMERATE"], "60,8-60")
            self.assertEqual(env["SELKIES_VIDEO_BITRATE"], "16000,100-16000")
            self.assertEqual(env["SELKIES_VIDEO_FULLCOLOR"], "true")
            self.assertEqual(env["SELKIES_AUDIO_BITRATE"], "128000")
            self.assertEqual(env["SELKIES_AUDIO_REDUNDANCY"], "true")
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
