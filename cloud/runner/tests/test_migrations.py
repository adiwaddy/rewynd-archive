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
        cls.entitlements = (
            Path(__file__).resolve().parents[3]
            / "supabase"
            / "migrations"
            / "0003_cloud_entitlements.sql"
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

    def test_entitlement_allocation_requires_authenticated_account_and_device_hash(self):
        self.assertIn("drop function if exists public.cloud_allocate_session(int, text, text)", self.entitlements)
        self.assertIn("p_device_hash text", self.entitlements)
        self.assertIn("v_account uuid := auth.uid()", self.entitlements)
        self.assertIn("'authentication_required'", self.entitlements)
        self.assertIn("p_device_hash !~ '^[0-9a-f]{64}$'", self.entitlements)
        self.assertIn("grant execute on function public.cloud_allocate_session(int, text, text, text) to authenticated", self.entitlements)
        self.assertNotIn("cloud_allocate_session(int, text, text, text) to anon;", self.entitlements)

    def test_entitlement_reservations_are_durable_atomic_and_server_owned(self):
        for table in ("cloud_device_keys", "cloud_billing_entitlements", "cloud_daily_usage", "cloud_plus_usage", "cloud_quota_reservations"):
            self.assertIn(f"create table if not exists public.{table}", self.entitlements)
            self.assertIn(f"alter table public.{table} enable row level security", self.entitlements)
            self.assertIn(f"revoke all on table public.{table} from anon, authenticated", self.entitlements)
        self.assertIn("public.cloud_device_key_hash(v_account, p_device_hash)", self.entitlements)
        self.assertIn("hmac(p_account::text || ':' || p_device_hash, k.secret::text, 'sha256')", self.entitlements)
        self.assertIn("cloud_sessions_one_active_account", self.entitlements)
        self.assertIn("cloud_quota_one_account_reservation", self.entitlements)
        self.assertIn("pg_catalog.pg_advisory_xact_lock(18790, 4201)", self.entitlements)
        self.assertIn("used_seconds = used_seconds + v_reserved_daily", self.entitlements)
        self.assertIn("used_seconds = used_seconds + v_reserved_plus", self.entitlements)
        self.assertIn("v_reserved_overage_cents := (v_reserved_overage + 15) / 16", self.entitlements)
        self.assertIn("'quotaReservationSeconds', v_reserved_seconds", self.entitlements)

    def test_entitlement_settlement_is_shared_by_cancel_timeout_exit_and_recovery(self):
        self.assertIn("before update of status on public.cloud_sessions", self.entitlements)
        self.assertIn("NEW.status not in ('ended', 'failed')", self.entitlements)
        self.assertIn("OLD.game_ready_at is not null", self.entitlements)
        self.assertIn("reserved_daily_seconds - v_daily", self.entitlements)
        self.assertIn("reserved_plus_seconds - v_plus", self.entitlements)
        self.assertIn("live_overage_cents = v_overage_cents", self.entitlements)
        self.assertIn("finalized_at = now()", self.entitlements)
        self.assertIn("NEW.quota_live_seconds := v_live", self.entitlements)


if __name__ == "__main__":
    unittest.main()
