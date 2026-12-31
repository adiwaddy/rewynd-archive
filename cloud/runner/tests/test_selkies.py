from __future__ import annotations

import tempfile
import unittest
from pathlib import Path

from rewynd_runner.selkies import SelkiesServer

from tests.helpers import MockHttp, config_for


class SelkiesTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.config = config_for(Path(self.temp.name))

    async def asyncTearDown(self):
        self.temp.cleanup()

    async def test_health_initially_revokes_all_tokens(self):
        http = MockHttp([ResponseBuilder.status(200), []])
        streamer = SelkiesServer(self.config, http)
        await streamer.start()
        self.assertEqual(http.calls[0][0], "GET")
        self.assertTrue(http.calls[0][1].endswith("/api/health"))
        self.assertEqual(http.calls[1][1], "http://127.0.0.1:8080/api/tokens")
        self.assertEqual(http.calls[1][2]["body"], {})
        self.assertEqual(http.calls[1][2]["headers"]["Authorization"], f"Bearer {self.config.master_token}")

    async def test_per_session_controller_token_and_revoke(self):
        streamer = SelkiesServer(self.config, MockHttp([[], []]))
        token = await streamer.issue_controller()
        self.assertGreaterEqual(len(token), 40)
        table = streamer.http.calls[0][2]["body"]
        self.assertEqual(table[token]["role"], "controller")
        self.assertEqual(table[token]["slot"], 1)
        self.assertTrue(table[token]["mk_control"])
        await streamer.revoke_all()
        self.assertEqual(streamer.http.calls[1][2]["body"], {})

    async def test_stream_url_contains_only_session_fragment_token(self):
        streamer = SelkiesServer(self.config, MockHttp([[]]))
        token = await streamer.issue_controller()
        self.assertEqual(self.config.stream_url(token), f"https://stream.example.com/#token={token}")


class ResponseBuilder:
    @staticmethod
    def status(code):
        from rewynd_runner.http import Response

        return Response(code, {}, b"")


if __name__ == "__main__":
    unittest.main()
