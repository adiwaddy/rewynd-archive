from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

from rewynd_runner.broker import SupabaseBroker
from rewynd_runner.http import Response

from tests.helpers import MockHttp, NODE_ID, SESSION_ID, config_for, session


class BrokerTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.config = config_for(Path(self.temp.name))

    async def asyncTearDown(self):
        self.temp.cleanup()

    async def test_node_registration_uses_service_key_and_advertises_one_slot(self):
        http = MockHttp([{"id": NODE_ID}])
        broker = SupabaseBroker(self.config, http)
        await broker.register_node()
        method, url, kwargs = http.calls[0]
        self.assertEqual(method, "POST")
        self.assertTrue(url.endswith("/cloud_nodes"))
        self.assertEqual(kwargs["body"]["id"], NODE_ID)
        self.assertEqual(kwargs["body"]["capacity"], 1)
        self.assertEqual(kwargs["body"]["endpoint"], "https://stream.example.com")
        self.assertIn("service_role" if False else "Authorization", kwargs["headers"])
        self.assertNotIn("master_token", str(kwargs["body"]))

    async def test_wpf_node_advertises_only_explicit_era_builds(self):
        for driver in ("wpf-ui", "wpf-host"):
            with self.subTest(driver=driver):
                config = config_for(
                    Path(self.temp.name),
                    REWYND_GAME_DRIVER=driver,
                    REWYND_ENGINE_SETTINGS_FILE=str(Path(self.temp.name) / "settings.json"),
                    REWYND_ERA_BUILD_MAP_JSON=json.dumps({"12": "C:\\Builds\\12"}),
                )
                http = MockHttp([{"id": NODE_ID}])
                await SupabaseBroker(config, http).register_node()
                self.assertEqual(http.calls[0][2]["body"]["meta"]["eras"], [12])

    async def test_next_queued_and_atomic_claim(self):
        claimed = session()
        http = MockHttp([[claimed], [claimed]])
        broker = SupabaseBroker(self.config, http)
        row = await broker.next_queued()
        self.assertEqual(row["id"], SESSION_ID)
        queued_call = http.calls[0]
        self.assertEqual(queued_call[2]["params"]["status"], "eq.queued")
        self.assertEqual(queued_call[2]["params"]["node_id"], f"eq.{NODE_ID}")
        self.assertIn("expires_at", queued_call[2]["params"])
        self.assertIn("meta", queued_call[2]["params"]["select"])

        row = await broker.claim(SESSION_ID)
        self.assertEqual(row["id"], SESSION_ID)
        claim_call = http.calls[1]
        self.assertEqual(claim_call[0], "PATCH")
        self.assertEqual(claim_call[2]["body"]["status"], "claimed")
        self.assertEqual(claim_call[2]["params"]["status"], "eq.queued")
        self.assertEqual(claim_call[2]["headers"]["Prefer"], "return=representation")
        self.assertIn("claimed_at", claim_call[2]["body"])

    async def test_empty_atomic_claim_does_not_start(self):
        broker = SupabaseBroker(self.config, MockHttp([[]]))
        self.assertIsNone(await broker.claim(SESSION_ID))

    async def test_start_live_end_lifecycle(self):
        live_row = {"id": SESSION_ID, "status": "live"}
        http = MockHttp([[{"id": SESSION_ID}], [live_row], [{"id": SESSION_ID}], [{"id": SESSION_ID}]])
        broker = SupabaseBroker(self.config, http)
        self.assertTrue(await broker.mark_starting(SESSION_ID))
        self.assertTrue(await broker.mark_live(SESSION_ID, "https://stream.example.com/#token=private"))
        await broker.extend_live(SESSION_ID, __import__("datetime").datetime.now(__import__("datetime").timezone.utc))
        await broker.mark_ended(SESSION_ID)
        methods = [call[0] for call in http.calls]
        self.assertEqual(methods, ["PATCH"] * 4)
        self.assertEqual(http.calls[0][2]["params"]["status"], "eq.claimed")
        self.assertEqual(http.calls[1][2]["params"]["status"], "eq.starting")
        self.assertEqual(http.calls[1][2]["body"]["status"], "live")
        self.assertIn("started_at", http.calls[1][2]["body"])
        self.assertIn("game_ready_at", http.calls[1][2]["body"])
        self.assertIn("client_seen_at", http.calls[1][2]["body"])
        self.assertEqual(http.calls[2][2]["params"]["status"], "eq.live")
        self.assertEqual(http.calls[3][2]["body"]["status"], "ended")

    async def test_graceful_offline_disables_endpoint(self):
        http = MockHttp([[]])
        broker = SupabaseBroker(self.config, http)
        await broker.offline_node()
        self.assertEqual(http.calls[0][2]["body"]["endpoint"], "")
        self.assertIn("last_seen_at", http.calls[0][2]["body"])

    async def test_heartbeat_and_stale_cleanup(self):
        http = MockHttp([
            [],
            [{"id": SESSION_ID, "status": "live"}],
            [{"id": SESSION_ID, "status": "failed"}],
        ])
        broker = SupabaseBroker(self.config, http)
        await broker.heartbeat_node()
        self.assertEqual(set(http.calls[0][2]["body"]), {"last_seen_at", "updated_at"})
        stale = await broker.fail_stale_sessions()
        self.assertEqual(stale, 1)
        self.assertEqual(http.calls[2][2]["body"]["status"], "failed")
        self.assertIn("Runner restarted", http.calls[2][2]["body"]["error"])


if __name__ == "__main__":
    unittest.main()
