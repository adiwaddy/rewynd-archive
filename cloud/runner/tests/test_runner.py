from __future__ import annotations

import tempfile
import unittest
from datetime import timedelta
from pathlib import Path
from typing import Any, Dict, List, Optional

from rewynd_runner.runner import Runner
from rewynd_runner.util import iso_now, utcnow

from tests.helpers import NODE_ID, SESSION_ID, config_for, session


class FakeBroker:
    def __init__(self, states: Optional[List[Optional[Dict[str, Any]]]] = None):
        self.states = list(states or [])
        self.calls: List[Any] = []
        self.live_url: Optional[str] = None
        self.stale_count = 0
        self.starting_result = True
        self.live_result = True
        self.maximums = []

    async def register_node(self):
        self.calls.append("register")

    async def heartbeat_node(self):
        self.calls.append("heartbeat")

    async def offline_node(self):
        self.calls.append("offline")

    async def fail_stale_sessions(self):
        self.calls.append("stale")
        return self.stale_count

    async def mark_starting(self, session_id):
        self.calls.append("starting")
        return self.starting_result

    async def mark_live(self, session_id, stream_url):
        self.calls.append("live")
        self.live_url = stream_url
        return self.live_result

    async def get_session(self, session_id):
        if self.states:
            state = self.states.pop(0)
            if state is not None:
                return {"id": session_id, "expires_at": iso_now(), "client_seen_at": iso_now(), **state}
        return {"id": session_id, "status": "live", "expires_at": iso_now(), "client_seen_at": iso_now()}

    async def extend_live(self, session_id, maximum):
        self.calls.append("extend")
        self.maximums.append(maximum)

    async def mark_ended(self, session_id, error=None):
        self.calls.append(("ended", error))

    async def mark_failed(self, session_id, error):
        self.calls.append(("failed", error))


class FakeStreamer:
    def __init__(self):
        self.calls = []

    async def start(self):
        self.calls.append("start")

    async def issue_controller(self):
        self.calls.append("issue")
        return "private-session-token"

    async def revoke_all(self):
        self.calls.append("revoke")

    def assert_running(self):
        self.calls.append("running")

    async def close(self):
        self.calls.append("close")


class FakeProcess:
    def __init__(self, codes: Optional[List[Optional[int]]] = None):
        self.codes = list(codes or [None])
        self.stopped = False

    def poll(self):
        return self.codes.pop(0) if len(self.codes) > 1 else self.codes[0]

    async def stop(self, timeout):
        self.stopped = True


class FakeEngine:
    def __init__(self, process=None, launch_error=None):
        self.process = process
        self.launch_error = launch_error
        self.calls = []

    async def recover(self):
        self.calls.append("recover")

    async def launch(self, row):
        self.calls.append("launch")
        if self.launch_error:
            raise self.launch_error
        return self.process

    async def wait_ready(self, process, row):
        self.calls.append("ready")


class RunnerTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    async def asyncTearDown(self):
        self.temp.cleanup()

    async def test_start_registers_stream_and_closes_stale_sessions(self):
        broker = FakeBroker()
        broker.stale_count = 2
        streamer = FakeStreamer()
        engine = FakeEngine()
        runner = Runner(config_for(self.root), broker, streamer, engine)
        await runner.start()
        self.assertEqual(engine.calls, ["recover"])
        self.assertEqual(broker.calls, ["stale", "register"])
        self.assertEqual(streamer.calls, ["start"])
        await runner.close()
        self.assertEqual(streamer.calls[-2:], ["revoke", "close"])

    async def test_full_lifecycle_and_process_exit_cleanup(self):
        process = FakeProcess([0])
        broker = FakeBroker()
        streamer = FakeStreamer()
        engine = FakeEngine(process)
        runner = Runner(config_for(self.root), broker, streamer, engine)
        await runner.run_session(session())
        self.assertEqual(broker.calls[0], "starting")
        self.assertIn("live", broker.calls)
        self.assertIn(("ended", None), broker.calls)
        self.assertEqual(streamer.calls, ["issue", "running", "revoke"])
        self.assertTrue(process.stopped)
        self.assertEqual(
            broker.live_url,
            "https://stream.example.com/#token=private-session-token",
        )

    async def test_nonzero_process_exit_is_failed(self):
        process = FakeProcess([19])
        broker = FakeBroker()
        runner = Runner(config_for(self.root), broker, FakeStreamer(), FakeEngine(process))
        await runner.run_session(session())
        self.assertIn(("failed", "Engine exited with code 19"), broker.calls)
        self.assertTrue(process.stopped)

    async def test_browser_cancel_stops_engine_and_revokes_token(self):
        process = FakeProcess([None])
        broker = FakeBroker([{"status": "ended"}])
        streamer = FakeStreamer()
        runner = Runner(config_for(self.root), broker, streamer, FakeEngine(process))
        await runner.run_session(session())
        self.assertEqual(broker.calls, ["starting", "live"])
        self.assertEqual(streamer.calls[-1], "revoke")
        self.assertTrue(process.stopped)

    async def test_expiry_and_heartbeat_use_schema_timestamps(self):
        process = FakeProcess([None])
        broker = FakeBroker([
            {"status": "live", "expires_at": (utcnow() + timedelta(minutes=1)).isoformat()},
            {"status": "live", "expires_at": (utcnow() - timedelta(seconds=1)).isoformat()},
        ])
        runner = Runner(config_for(self.root), broker, FakeStreamer(), FakeEngine(process))
        await runner.run_session(session())
        self.assertIn("extend", broker.calls)
        self.assertIn(("ended", "Session time limit reached"), broker.calls)
        self.assertTrue(process.stopped)

    async def test_quota_reservation_is_a_hard_ttl_cap(self):
        process = FakeProcess([None])
        broker = FakeBroker([
            {"status": "live", "expires_at": (utcnow() + timedelta(minutes=1)).isoformat()},
            {"status": "live", "expires_at": (utcnow() - timedelta(seconds=1)).isoformat()},
        ])
        claimed = dict(session())
        claimed["meta"] = {"quotaVersion": 1, "quotaReservationSeconds": 1}
        runner = Runner(config_for(self.root), broker, FakeStreamer(), FakeEngine(process))
        await runner.run_session(claimed)
        self.assertIn("extend", broker.calls)
        self.assertEqual(len(broker.maximums), 1)
        self.assertLessEqual((broker.maximums[0] - utcnow()).total_seconds(), 1.1)
        self.assertIn(("ended", "Session time limit reached"), broker.calls)
        self.assertTrue(process.stopped)

    async def test_browser_heartbeat_timeout_ends_and_cleans_session(self):
        process = FakeProcess([None])
        broker = FakeBroker([{
            "status": "live",
            "expires_at": (utcnow() + timedelta(minutes=1)).isoformat(),
            "client_seen_at": (utcnow() - timedelta(minutes=2)).isoformat(),
        }])
        streamer = FakeStreamer()
        runner = Runner(config_for(self.root), broker, streamer, FakeEngine(process))
        await runner.run_session(session())
        self.assertIn(("ended", "Browser connection timed out"), broker.calls)
        self.assertEqual(streamer.calls[-1], "revoke")
        self.assertTrue(process.stopped)

    async def test_missing_browser_heartbeat_fails_closed(self):
        process = FakeProcess([None])
        broker = FakeBroker([{
            "status": "live",
            "client_seen_at": None,
            "expires_at": (utcnow() + timedelta(minutes=1)).isoformat(),
        }])
        runner = Runner(config_for(self.root), broker, FakeStreamer(), FakeEngine(process))
        await runner.run_session(session())
        self.assertIn(("ended", "Browser connection timed out"), broker.calls)
        self.assertTrue(process.stopped)

    async def test_starting_conflict_closes_the_active_row(self):
        broker = FakeBroker()
        broker.starting_result = False
        engine = FakeEngine()
        runner = Runner(config_for(self.root), broker, FakeStreamer(), engine)
        await runner.run_session(session())
        self.assertEqual(broker.calls[0], "starting")
        self.assertEqual(broker.calls[1], ("failed", "Session state changed before startup"))
        self.assertNotIn("live", broker.calls)
        self.assertEqual(engine.calls, [])

    async def test_live_transition_conflict_closes_the_active_row(self):
        process = FakeProcess([None])
        broker = FakeBroker()
        broker.live_result = False
        runner = Runner(config_for(self.root), broker, FakeStreamer(), FakeEngine(process))
        await runner.run_session(session())
        self.assertEqual(broker.calls[0], "starting")
        self.assertEqual(broker.calls[1], "live")
        self.assertEqual(broker.calls[2], ("failed", "Session state changed before going live"))
        self.assertTrue(process.stopped)

    async def test_launch_failure_is_reported_and_never_marked_live(self):
        broker = FakeBroker()
        streamer = FakeStreamer()
        engine = FakeEngine(launch_error=RuntimeError("real executable missing"))
        runner = Runner(config_for(self.root), broker, streamer, engine)
        with self.assertLogs("rewynd_runner.runner", level="ERROR"):
            await runner.run_session(session())
        self.assertNotIn("live", broker.calls)
        self.assertIn(("failed", "real executable missing"), broker.calls)
        self.assertIn("revoke", streamer.calls)


if __name__ == "__main__":
    unittest.main()
