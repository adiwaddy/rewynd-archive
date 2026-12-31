import hashlib
import unittest
import uuid
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
from typing import List

from rewynd_runner.entitlements import (
    DAILY_FREE_SECONDS,
    PLUS_MONTHLY_SECONDS,
    Entitlement,
    EntitlementStore,
)


class EntitlementTests(unittest.TestCase):
    def setUp(self):
        self.store = EntitlementStore()
        self.now = datetime(2026, 12, 31, 12, 0, tzinfo=timezone.utc)
        self.account = "account-a"
        self.device = self.device_hash("device-a")

    @staticmethod
    def device_hash(value):
        return hashlib.sha256(value.encode()).hexdigest()

    def key(self):
        return str(uuid.uuid4())

    def begin(self, **kwargs):
        return self.store.begin(
            kwargs.get("account", self.account),
            kwargs.get("device", self.device),
            kwargs.get("now", self.now),
            kwargs.get("idempotency_key", self.key()),
            kwargs.get("entitlement", Entitlement()),
        )

    def test_daily_allocation_is_idempotent_and_bounded(self):
        key = self.key()
        first = self.store.begin(self.account, self.device, self.now, key, Entitlement())
        self.assertEqual(first["status"], "allocated")
        self.assertEqual(first["reservedSeconds"], DAILY_FREE_SECONDS)
        self.assertEqual(first["reservation"]["dailySeconds"], 2700)
        self.assertEqual(first["entitlement"]["freeDailySecondsRemaining"], 0)
        second = self.store.begin(self.account, self.device, self.now, key, Entitlement())
        self.assertEqual(first, second)
        next_day_retry = self.store.begin(
            self.account,
            self.device,
            self.now + timedelta(days=1),
            key,
            Entitlement(),
        )
        self.assertEqual(first, next_day_retry)

    def test_failed_start_restores_full_daily_reservation(self):
        first = self.begin()
        receipt = self.store.finish(first["sessionId"], 0, failed_start=True)
        self.assertEqual(receipt["status"], "failed_start")
        self.assertEqual(receipt["usageAfter"]["freeDailySecondsRemaining"], 2700)
        retry = self.begin()
        self.assertEqual(retry["reservation"]["dailySeconds"], 2700)
        self.assertNotEqual(first["sessionId"], retry["sessionId"])
        self.assertEqual(self.store.active_session(self.account), retry["sessionId"])
        self.store.finish(retry["sessionId"], 0, failed_start=True)
        self.assertIsNone(self.store.active_session(self.account))

    def test_heartbeat_and_finish_charge_live_seconds_once(self):
        first = self.begin()
        self.assertEqual(self.store.meter(first["sessionId"], 600)["remainingReservedSeconds"], 2100)
        self.assertEqual(self.store.meter(first["sessionId"], 600)["remainingReservedSeconds"], 2100)
        receipt = self.store.finish(first["sessionId"], 600)
        self.assertEqual(receipt["dailySecondsUsed"], 600)
        self.assertEqual(receipt["plusSecondsUsed"], 0)
        self.assertEqual(receipt["usageAfter"]["freeDailySecondsRemaining"], 2100)
        self.assertEqual(receipt, self.store.finish(first["sessionId"], 600))

    def test_utc_day_and_account_device_pair_define_quota(self):
        first = self.begin()
        self.store.finish(first["sessionId"], 2700)
        denied = self.begin()
        self.assertEqual(denied["reason"], "quota_exhausted")
        other_device = self.begin(device=self.device_hash("device-b"))
        self.assertEqual(other_device["status"], "allocated")
        self.store.finish(other_device["sessionId"], 2700)
        next_day = self.begin(now=self.now + timedelta(days=1))
        self.assertEqual(next_day["reservation"]["dailySeconds"], 2700)
        self.assertEqual(next_day["entitlement"]["quotaDate"], "2027-01-01")

    def test_quota_date_uses_utc_instead_of_the_local_offset(self):
        local_now = self.now.replace(hour=23, tzinfo=timezone(timedelta(hours=-5)))
        allocation = self.begin(now=local_now)
        self.assertEqual(allocation["entitlement"]["quotaDate"], "2027-01-01")

    def test_plus_time_is_additional_and_consumed_after_daily(self):
        entitlement = Entitlement(plus_period="2026-12")
        first = self.begin(entitlement=entitlement)
        self.assertEqual(first["reservedSeconds"], 3600)
        self.assertEqual(first["reservation"], {
            "dailySeconds": 2700,
            "plusSeconds": 900,
            "overageSeconds": 0,
            "overageCostCents": 0,
        })
        receipt = self.store.finish(first["sessionId"], 3600)
        self.assertEqual(receipt["dailySecondsUsed"], 2700)
        self.assertEqual(receipt["plusSecondsUsed"], 900)
        self.assertEqual(receipt["overageCostCents"], 0)
        self.assertEqual(receipt["usageAfter"]["plusMonthlySecondsRemaining"], PLUS_MONTHLY_SECONDS - 900)
        self.assertEqual(self.store.active_session(self.account), None)

    def test_plus_period_is_scoped_to_billing_period(self):
        december = self.begin(entitlement=Entitlement(plus_period="2026-12"))
        self.store.finish(december["sessionId"], 3600)
        january = self.begin(
            now=self.now + timedelta(days=1),
            entitlement=Entitlement(plus_period="2027-01"),
        )
        self.assertEqual(january["reservation"]["dailySeconds"], 2700)
        self.assertEqual(january["reservation"]["plusSeconds"], 900)
        self.assertEqual(january["entitlement"]["plusPeriod"], "2027-01")

    def test_overage_is_opt_in_and_spending_cap_is_enforced(self):
        first = self.begin()
        self.store.finish(first["sessionId"], 2700)
        no_overage = self.begin(entitlement=Entitlement(plus_period="2026-12"))
        self.store.finish(no_overage["sessionId"], 3600)
        self.assertEqual(self.store.usage_for(no_overage["sessionId"])["plusMonthlySecondsRemaining"], 18000)

        plus_exhausted = Entitlement(plus_period="2026-12", overage_enabled=False)
        for _ in range(20):
            current = self.begin(entitlement=plus_exhausted)
            if current["status"] == "denied":
                break
            self.store.finish(current["sessionId"], current["reservedSeconds"])
        self.assertEqual(current["status"], "denied")
        self.assertEqual(current["reason"], "quota_exhausted")

        capped = Entitlement(plus_period="2026-12", overage_enabled=True, spending_cap_cents=3)
        extra = self.begin(entitlement=capped)
        self.assertEqual(extra["reservation"]["overageSeconds"], 48)
        self.assertEqual(extra["reservation"]["overageCostCents"], 3)
        self.assertEqual(extra["reservedSeconds"], 48)
        receipt = self.store.finish(extra["sessionId"], 32)
        self.assertEqual(receipt["overageCostCents"], 2)
        self.assertEqual(receipt["usageAfter"]["overageCostCents"], 2)
        self.assertEqual(receipt["usageAfter"]["reservedOverageCents"], 0)

    def test_only_one_active_session_per_account(self):
        first = self.begin()
        second = self.begin(device=self.device_hash("device-b"))
        self.assertEqual(second["status"], "denied")
        self.assertEqual(second["reason"], "another_session_active")
        self.assertEqual(second["existingSessionId"], first["sessionId"])
        self.store.finish(first["sessionId"], 0)
        third = self.begin(device=self.device_hash("device-b"))
        self.assertEqual(third["status"], "allocated")

    def test_concurrent_retries_cannot_allocate_multiple_sessions(self):
        key = self.key()

        def allocate(_):
            return self.store.begin(
                self.account,
                self.device,
                self.now,
                key,
                Entitlement(),
            )

        with ThreadPoolExecutor(max_workers=8) as pool:
            results: List[dict] = list(pool.map(allocate, range(16)))
        self.assertEqual(len({result["sessionId"] for result in results}), 1)
        self.assertEqual(len(self.store._sessions), 1)
        self.assertEqual(self.store.usage_for(results[0]["sessionId"])["freeDailySecondsRemaining"], 0)

    def test_receipt_and_reservation_validation(self):
        key = self.key()
        first = self.store.begin(self.account, self.device, self.now, key, Entitlement())
        with self.assertRaises(ValueError):
            self.store.meter(first["sessionId"], 2701)
        with self.assertRaises(ValueError):
            self.store.finish(first["sessionId"], 10, failed_start=True)
        with self.assertRaises(ValueError):
            self.store.finish(first["sessionId"], 2701)
        self.store.finish(first["sessionId"], 2700)
        with self.assertRaises(ValueError):
            self.store.meter(first["sessionId"], 2700)
        with self.assertRaises(ValueError):
            self.store.begin(
                self.account,
                self.device,
                self.now,
                key,
                Entitlement(plus_period="different-period"),
            )

    def test_overage_cannot_exist_without_plus(self):
        with self.assertRaises(ValueError):
            self.begin(entitlement=Entitlement(overage_enabled=True, spending_cap_cents=100))

    def test_device_identifier_must_be_a_hash_not_hardware_identity(self):
        with self.assertRaises(ValueError):
            self.begin(device="00:11:22:33:44:55")
        with self.assertRaises(ValueError):
            self.begin(now=datetime(2026, 12, 31, 12, 0))


if __name__ == "__main__":
    unittest.main()
