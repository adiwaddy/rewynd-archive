from __future__ import annotations

import json
import os
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.game import GameDriver, GameError, season_package_for_build
from rewynd_runner.util import ConfigError

from tests.helpers import config_for, session


class GameDriverTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    def tearDown(self):
        self.temp.cleanup()

    def test_external_readiness_is_session_bound_and_requires_real_process(self):
        driver = GameDriver(config_for(self.root))
        plan = driver.prepare(session())
        plan["build"] = 12353830
        value = {
            "ready": True,
            "session_id": plan["session_id"],
            "ready_nonce": plan["ready_nonce"],
            "player_name": plan["player_name"],
            "era": plan["era"],
            "mode": plan["mode"],
            "build": plan["build"],
            "playlist": plan["playlist"],
            "game_pid": os.getpid(),
            "backend_online": True,
            "match_online": True,
            "human_count": 1,
            "bot_count": 50,
        }
        ready = driver.validate_readiness(value, plan)
        self.assertEqual(ready["game_pid"], os.getpid())
        self.assertEqual(ready["process"]["pid"], os.getpid())
        for key, wrong in (
            ("ready_nonce", "stale"),
            ("player_name", "Wrong Player"),
            ("bot_count", 0),
            ("backend_online", False),
            ("match_online", False),
            ("human_count", 2),
            ("era", 13),
            ("mode", "duos"),
            ("build", 3724489),
            ("playlist", "Playlist_DefaultDuo"),
        ):
            changed = dict(value)
            changed[key] = wrong
            with self.assertRaises(GameError):
                driver.validate_readiness(changed, plan)

    def test_packaged_builds_bind_live_event_support_to_readiness(self):
        driver = GameDriver(config_for(self.root))
        self.assertIsNone(season_package_for_build(12353830))
        for build, event, playlist in (
            (13498980, "theDevice1261", "Playlist_Fritter_40"),
            (14786821, "galactusEvent1460", "Playlist_Junior_32"),
        ):
            package = season_package_for_build(build)
            self.assertEqual(package["contract"], "rewynd.full-season-package.v1")
            self.assertEqual(package["live_event"], event)
            plan = driver.prepare(session())
            plan["build"] = build
            plan["season_package"] = package
            value = {
                "ready": True,
                "session_id": plan["session_id"],
                "ready_nonce": plan["ready_nonce"],
                "player_name": plan["player_name"],
                "era": plan["era"],
                "mode": plan["mode"],
                "build": build,
                "playlist": plan["playlist"],
                "season_package": package,
                "live_event": event,
                "live_event_playlist": playlist,
                "game_pid": os.getpid(),
                "backend_online": True,
                "match_online": True,
                "human_count": 1,
                "bot_count": 50,
            }
            ready = driver.validate_readiness(value, plan)
            self.assertEqual(ready["live_event"], event)
            for key, wrong in (
                ("season_package", {**package, "id": "wrong-package"}),
                ("live_event", "wrongEvent"),
                ("live_event_playlist", "Playlist_DefaultSolo"),
            ):
                changed = dict(value)
                changed[key] = wrong
                with self.assertRaises(GameError):
                    driver.validate_readiness(changed, plan)
            del value["live_event"]
            with self.assertRaises(GameError):
                driver.validate_readiness(value, plan)

    def test_wpf_settings_select_exact_era_mode_name_and_restore(self):
        config = config_for(
            self.root,
            REWYND_GAME_DRIVER="wpf-ui",
            REWYND_ENGINE_SETTINGS_FILE=str(self.root / "settings.json"),
            REWYND_ERA_BUILD_MAP_JSON=json.dumps({"12": str(self.root / "build12")}),
        )
        driver = GameDriver(config)
        build = self.root / "build12"
        client = build / "FortniteGame" / "Binaries" / "Win64" / "FortniteClient-Win64-Shipping.exe"
        client.parent.mkdir(parents=True)
        client.write_bytes(b"fixture")
        settings_path = self.root / "settings.json"
        original = {
            "ActiveUserId": "account",
            "Library": [{"Root": str(build), "Version": "12.40", "Changelist": 12353830}],
            "SelectedSlots": {"account": "account:one"},
            "PlayerNames": {"account:one": "Old Name"},
            "PlayerName": "Old Name",
            "BuildPath": "old-build",
            "Windowed": True,
            "FrameRateLimit": 30,
            "FutureSetting": {"preserved": True},
        }
        settings_path.write_text(json.dumps(original), encoding="utf-8")
        client_path, backup, changelist = driver._prepare_wpf_settings(session(), str(build), "duos")
        self.assertEqual(client_path, str(client))
        self.assertEqual(changelist, 12353830)
        changed = json.loads(settings_path.read_text(encoding="utf-8"))
        self.assertEqual(changed["BuildPath"], str(build))
        self.assertEqual(changed["Library"], original["Library"])
        self.assertEqual(changed["PlayerName"], "Cloud Player")
        self.assertEqual(changed["AccountName"], "Cloud Player")
        self.assertEqual(changed["PlayerNames"]["account:one"], "Cloud Player")
        self.assertEqual(changed["Playlist"], "Playlist_DefaultDuo")
        self.assertEqual(changed["BotCount"], 50)
        self.assertEqual(changed["FrameRateLimit"], 60)
        self.assertTrue(changed["HostServer"])
        self.assertFalse(changed["Windowed"])
        self.assertEqual(changed["FutureSetting"], {"preserved": True})
        driver.restore_settings({"settings_backup": backup})
        self.assertEqual(json.loads(settings_path.read_text(encoding="utf-8")), original)
        self.assertFalse(Path(backup).exists())

    def test_wpf_driver_rejects_unregistered_or_ambiguous_build_records_before_writing(self):
        config = config_for(
            self.root,
            REWYND_GAME_DRIVER="wpf-ui",
            REWYND_ENGINE_SETTINGS_FILE=str(self.root / "settings.json"),
            REWYND_ERA_BUILD_MAP_JSON=json.dumps({"12": str(self.root / "build12")}),
        )
        driver = GameDriver(config)
        build = self.root / "build12"
        client = build / "FortniteGame" / "Binaries" / "Win64" / "FortniteClient-Win64-Shipping.exe"
        client.parent.mkdir(parents=True)
        client.write_bytes(b"fixture")
        settings_path = self.root / "settings.json"
        original = {"Library": [{"Root": "other-root", "Version": "1.8", "Changelist": 3724489}]}
        settings_path.write_text(json.dumps(original), encoding="utf-8")
        before = settings_path.read_bytes()
        with self.assertRaises(GameError):
            driver._prepare_wpf_settings(session(), str(build), "duos")
        self.assertEqual(settings_path.read_bytes(), before)
        self.assertFalse((self.root / "sessions" / session()["id"] / "settings.before.json").exists())

    def test_wpf_helper_contract_requires_one_human_match_before_ready(self):
        script = Path(__file__).resolve().parent.parent / "scripts" / "Start-RewyndSession.ps1"
        source = script.read_text(encoding="utf-8")
        self.assertIn("Invoke-Backend 'GET' '/admin/api/sessions'", source)
        self.assertIn("$OnlinePlayers.Count -eq 1", source)
        self.assertIn("$MatchingSessions.Count -eq 1", source)
        self.assertIn("/rewynd/api/capabilities/", source)
        self.assertIn("/admin/api/launcher/events?build=", source)
        self.assertIn("$SeasonPackage.liveEvent.id", source)
        self.assertIn("$_.eventOnly -eq $true", source)
        self.assertIn("live_event_playlist = $ReadyLiveEventPlaylist", source)
        self.assertLess(source.index("/admin/api/launcher/events?build="), source.index("$Button = Find-PlayButton"))
        self.assertIn("[string]$_.build -eq [string]$Plan.build", source)
        self.assertIn("[string]$_.playlistName -eq [string]$Plan.playlist", source)
        self.assertIn("match_online = $true", source)
        self.assertIn("human_count = 1", source)
        self.assertLess(source.index("/admin/api/sessions"), source.index("$Ready ="))

    def test_wpf_host_helper_uses_signed_handoff_without_ui_automation(self):
        script = Path(__file__).resolve().parent.parent / "scripts" / "Start-RewyndSession.ps1"
        source = script.read_text(encoding="utf-8")
        self.assertIn("Plan.host_result", source)
        self.assertIn("Plan.host_build", source)
        self.assertIn("rewynd-host-play/v1", source)
        self.assertIn("$HostDocument.state -eq 'started'", source)
        self.assertIn("$HostDocument.state -eq 'failed'", source)
        self.assertIn("$HostDocument.state -eq 'exited'", source)
        self.assertIn("$HostDocument.changelist", source)
        self.assertIn("$HostDocument.root", source)
        self.assertIn("$HostState.processId", source)
        self.assertLess(source.index("Plan.host_result"), source.index("$Button = Find-PlayButton"))
        self.assertLess(source.index("$GamePid = [int]$Game.ProcessId"), source.index("$Online = $false"))

    def test_wpf_driver_requires_explicit_era_build_map(self):
        with self.assertRaises(ConfigError):
            config_for(
                self.root,
                REWYND_GAME_DRIVER="wpf-ui",
                REWYND_ENGINE_SETTINGS_FILE=str(self.root / "settings.json"),
                REWYND_ERA_BUILD_MAP_JSON="{}",
            )


if __name__ == "__main__":
    unittest.main()
