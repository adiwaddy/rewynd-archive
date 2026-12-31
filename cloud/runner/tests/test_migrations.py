from __future__ import annotations

import unittest
from pathlib import Path


class MigrationContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.migration = (
            Path(__file__).resolve().parents[3]
            / "supabase"
            / "migrations"
            / "0002_cloud_session_security.sql"
        ).read_text(encoding="utf-8")

    def test_anonymous_row_and_realtime_disclosure_are_closed(self):
        self.assertIn('drop policy if exists "cloud_sessions_recent_read"', self.migration)
        self.assertIn("revoke all on table public.cloud_sessions from anon, authenticated", self.migration)
        self.assertIn("alter publication supabase_realtime drop table public.cloud_sessions", self.migration)

    def test_every_browser_session_rpc_requires_an_owner_capability(self):
        for name in ("cloud_session_get", "cloud_session_heartbeat", "cloud_end_session", "cloud_cancel_session"):
            self.assertIn(f"create function public.{name}(p_id uuid, p_access_token text)", self.migration)
            self.assertNotIn(f"drop function if exists public.{name}(uuid, text)", self.migration)
        self.assertIn("'access_token', v_token", self.migration)
        self.assertIn("public.cloud_session_token_hash(v_token)", self.migration)
        self.assertIn("add column if not exists access_token_hash text", self.migration)

    def test_browser_liveness_and_atomic_capacity_are_explicit(self):
        self.assertIn("add column if not exists client_seen_at timestamptz", self.migration)
        self.assertIn("set client_seen_at = now()", self.migration)
        self.assertIn("pg_catalog.pg_advisory_xact_lock", self.migration)

    def test_stream_credentials_are_cleared_when_sessions_close(self):
        self.assertGreaterEqual(self.migration.count("stream_url = null"), 4)
        self.assertIn("'stream_url', case when s.status = 'live' then s.stream_url else null end", self.migration)


if __name__ == "__main__":
    unittest.main()
