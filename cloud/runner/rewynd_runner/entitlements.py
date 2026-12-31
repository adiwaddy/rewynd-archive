"""Reference entitlement arithmetic for daily free and monthly Plus cloud time.

This is an isolated, in-memory oracle for the future database transaction. It does not
provide durable storage, authentication, cloud capacity, or production allocation.
All quota-changing operations happen under one lock so tests can exercise the same
transaction boundaries that the Supabase implementation must provide.
"""

from __future__ import annotations

import re
import threading
import uuid
from dataclasses import dataclass, field
from datetime import datetime, timezone
from typing import Any, Dict, Optional, Tuple

DAILY_FREE_SECONDS = 45 * 60
PLUS_MONTHLY_SECONDS = 6 * 60 * 60
DAILY_SESSION_CAP_SECONDS = DAILY_FREE_SECONDS
PLUS_SESSION_CAP_SECONDS = 60 * 60
OVERAGE_CENTS_PER_HOUR = 225
# 225 cents / 3600 seconds = exactly one sixteenth of a cent per live second.
OVERAGE_SECONDS_PER_CENT = 16
DEVICE_HASH_PATTERN = re.compile(r"^[0-9a-f]{64}$")


@dataclass(frozen=True)
class Entitlement:
    """Server-owned billing facts. The browser never supplies pricing or used time."""

    plus_period: Optional[str] = None
    overage_enabled: bool = False
    spending_cap_cents: int = 0

    def fingerprint(self) -> Tuple[Any, ...]:
        return (
            self.plus_period,
            bool(self.overage_enabled),
            self.spending_cap_cents,
        )


@dataclass
class SessionRecord:
    session_id: str
    account_id: str
    device_hash: str
    quota_date: str
    entitlement: Entitlement
    request_fingerprint: Tuple[Any, ...]
    reserved_daily_seconds: int
    reserved_plus_seconds: int
    reserved_overage_seconds: int
    reserved_overage_cents: int
    reservation_seconds: int = field(init=False)
    receipt: Optional[Dict[str, Any]] = None

    def __post_init__(self) -> None:
        self.reservation_seconds = (
            self.reserved_daily_seconds
            + self.reserved_plus_seconds
            + self.reserved_overage_seconds
        )


class EntitlementStore:
    """Small reservation ledger used as a reference for atomic cloud entitlements."""

    def __init__(self) -> None:
        self._lock = threading.RLock()
        self._daily_used: Dict[Tuple[str, str, str], int] = {}
        self._plus_used: Dict[Tuple[str, str], int] = {}
        self._overage_used_cents: Dict[Tuple[str, str], int] = {}
        self._overage_reserved_cents: Dict[Tuple[str, str], int] = {}
        self._sessions: Dict[str, SessionRecord] = {}
        self._idempotency: Dict[Tuple[str, str], str] = {}
        self._active_by_account: Dict[str, str] = {}
        self._last_receipts: Dict[str, Dict[str, Any]] = {}

    @staticmethod
    def _text(value: Any, field_name: str, maximum: int = 128) -> str:
        if not isinstance(value, str) or not value or value.strip() != value or len(value) > maximum:
            raise ValueError(f"{field_name} must be a bounded non-empty string")
        return value

    @staticmethod
    def _seconds(value: Any, field_name: str) -> int:
        if isinstance(value, bool) or not isinstance(value, int) or value < 0:
            raise ValueError(f"{field_name} must be a non-negative integer")
        return value

    @staticmethod
    def _date(now: datetime) -> str:
        if not isinstance(now, datetime) or now.tzinfo is None or now.utcoffset() is None:
            raise ValueError("now must be a timezone-aware datetime")
        return now.astimezone(timezone.utc).date().isoformat()

    @staticmethod
    def _cents_for_seconds(seconds: int) -> int:
        return (seconds + OVERAGE_SECONDS_PER_CENT - 1) // OVERAGE_SECONDS_PER_CENT

    def _validate_begin(self, account_id: str, device_hash: str, entitlement: Entitlement) -> None:
        self._text(account_id, "account_id")
        if not isinstance(device_hash, str) or not DEVICE_HASH_PATTERN.fullmatch(device_hash):
            raise ValueError("device_hash must be the 64-character keyed hash, never a raw hardware ID")
        if not isinstance(entitlement, Entitlement):
            raise ValueError("entitlement must be an Entitlement")
        if entitlement.plus_period is not None:
            self._text(entitlement.plus_period, "plus_period")
        if not isinstance(entitlement.overage_enabled, bool):
            raise ValueError("overage_enabled must be a boolean")
        if entitlement.plus_period is None and entitlement.overage_enabled:
            raise ValueError("overage requires an active Plus period")
        self._seconds(entitlement.spending_cap_cents, "spending_cap_cents")

    @staticmethod
    def _notional_period(entitlement: Entitlement) -> str:
        return entitlement.plus_period or "free"

    def _usage(self, session: SessionRecord) -> Dict[str, Any]:
        daily_key = (session.account_id, session.device_hash, session.quota_date)
        period_key = (session.account_id, self._notional_period(session.entitlement))
        plus_seconds = self._plus_used.get(period_key, 0) if session.entitlement.plus_period else 0
        overage_cents = self._overage_used_cents.get(period_key, 0) if session.entitlement.plus_period else 0
        return {
            "quotaDate": session.quota_date,
            "freeDailySecondsRemaining": max(0, DAILY_FREE_SECONDS - self._daily_used.get(daily_key, 0)),
            "plusMonthlySecondsRemaining": max(0, PLUS_MONTHLY_SECONDS - plus_seconds),
            "plusPeriod": session.entitlement.plus_period,
            "overageEnabled": session.entitlement.overage_enabled,
            "spendingCapCents": session.entitlement.spending_cap_cents,
            "overageCostCents": overage_cents,
            "reservedOverageCents": self._overage_reserved_cents.get(period_key, 0),
        }

    def _allocation(self, session: SessionRecord) -> Dict[str, Any]:
        return {
            "status": "allocated",
            "reason": None,
            "sessionId": session.session_id,
            "reservedSeconds": session.reservation_seconds,
            "reservation": {
                "dailySeconds": session.reserved_daily_seconds,
                "plusSeconds": session.reserved_plus_seconds,
                "overageSeconds": session.reserved_overage_seconds,
                "overageCostCents": session.reserved_overage_cents,
            },
            "entitlement": self._usage(session),
        }

    def begin(
        self,
        account_id: str,
        device_hash: str,
        now: datetime,
        idempotency_key: str,
        entitlement: Entitlement,
    ) -> Dict[str, Any]:
        """Reserve live seconds atomically. Queue/startup time is never consumed."""

        self._validate_begin(account_id, device_hash, entitlement)
        self._text(idempotency_key, "idempotency_key", 80)
        quota_date = self._date(now)
        fingerprint = (account_id, device_hash, entitlement.fingerprint())

        with self._lock:
            existing_id = self._idempotency.get((account_id, idempotency_key))
            if existing_id:
                session = self._sessions[existing_id]
                if session.request_fingerprint != fingerprint:
                    raise ValueError("idempotency key was already used for another allocation")
                return self._allocation(session)

            active_id = self._active_by_account.get(account_id)
            if active_id:
                return {
                    "status": "denied",
                    "reason": "another_session_active",
                    "sessionId": None,
                    "existingSessionId": active_id,
                }

            session_cap = PLUS_SESSION_CAP_SECONDS if entitlement.plus_period else DAILY_SESSION_CAP_SECONDS
            daily_key = (account_id, device_hash, quota_date)
            period_key = (account_id, self._notional_period(entitlement))
            daily_available = max(0, DAILY_FREE_SECONDS - self._daily_used.get(daily_key, 0))
            plus_available = (
                max(0, PLUS_MONTHLY_SECONDS - self._plus_used.get(period_key, 0))
                if entitlement.plus_period
                else 0
            )

            reserved_daily = min(session_cap, daily_available)
            remaining_cap = session_cap - reserved_daily
            reserved_plus = min(remaining_cap, plus_available)
            remaining_cap -= reserved_plus

            overage_available_cents = 0
            if entitlement.plus_period and entitlement.overage_enabled:
                overage_available_cents = max(
                    0,
                    entitlement.spending_cap_cents
                    - self._overage_used_cents.get(period_key, 0)
                    - self._overage_reserved_cents.get(period_key, 0),
                )
            reserved_overage = min(remaining_cap, overage_available_cents * OVERAGE_SECONDS_PER_CENT)
            reserved_overage_cents = self._cents_for_seconds(reserved_overage)
            reservation_seconds = reserved_daily + reserved_plus + reserved_overage

            if reservation_seconds == 0:
                if entitlement.plus_period and entitlement.overage_enabled and overage_available_cents <= 0:
                    reason = "spending_cap"
                else:
                    reason = "quota_exhausted"
                return {
                    "status": "denied",
                    "reason": reason,
                    "sessionId": None,
                    "quotaDate": quota_date,
                }

            session_id = str(uuid.uuid4())
            session = SessionRecord(
                session_id=session_id,
                account_id=account_id,
                device_hash=device_hash,
                quota_date=quota_date,
                entitlement=entitlement,
                request_fingerprint=fingerprint,
                reserved_daily_seconds=reserved_daily,
                reserved_plus_seconds=reserved_plus,
                reserved_overage_seconds=reserved_overage,
                reserved_overage_cents=reserved_overage_cents,
            )
            self._sessions[session_id] = session
            self._idempotency[(account_id, idempotency_key)] = session_id
            self._active_by_account[account_id] = session_id
            self._daily_used[daily_key] = self._daily_used.get(daily_key, 0) + reserved_daily
            if entitlement.plus_period:
                self._plus_used[period_key] = self._plus_used.get(period_key, 0) + reserved_plus
                self._overage_reserved_cents[period_key] = (
                    self._overage_reserved_cents.get(period_key, 0) + reserved_overage_cents
                )
            return self._allocation(session)

    def _session_for(self, session_id: str) -> SessionRecord:
        self._text(session_id, "session_id", 80)
        try:
            return self._sessions[session_id]
        except KeyError as exc:
            raise ValueError("unknown session") from exc

    def meter(self, session_id: str, live_seconds: int) -> Dict[str, Any]:
        """Return meter progress without charging again for heartbeats."""

        self._seconds(live_seconds, "live_seconds")
        with self._lock:
            session = self._session_for(session_id)
            if session.receipt is not None:
                raise ValueError("session is already finalized")
            if live_seconds > session.reservation_seconds:
                raise ValueError("live seconds exceed the reservation")
            used = self._used_breakdown(session, live_seconds)
            return {
                "sessionId": session_id,
                "status": "metered",
                "liveSeconds": live_seconds,
                "remainingReservedSeconds": session.reservation_seconds - live_seconds,
                **used,
            }

    def _used_breakdown(self, session: SessionRecord, live_seconds: int) -> Dict[str, int]:
        daily_seconds = min(live_seconds, session.reserved_daily_seconds)
        remaining = live_seconds - daily_seconds
        plus_seconds = min(remaining, session.reserved_plus_seconds)
        overage_seconds = remaining - plus_seconds
        if overage_seconds > session.reserved_overage_seconds:
            raise ValueError("live seconds exceed the reservation")
        return {
            "dailySecondsUsed": daily_seconds,
            "plusSecondsUsed": plus_seconds,
            "overageSecondsUsed": overage_seconds,
            "overageCostCents": self._cents_for_seconds(overage_seconds),
        }

    def finish(self, session_id: str, live_seconds: int, failed_start: bool = False) -> Dict[str, Any]:
        """Release unused reservations exactly once and return the final usage receipt."""

        self._seconds(live_seconds, "live_seconds")
        if failed_start and live_seconds != 0:
            raise ValueError("a failed start must consume zero live seconds")
        with self._lock:
            session = self._session_for(session_id)
            if session.receipt is not None:
                if (
                    session.receipt["liveSeconds"] != live_seconds
                    or session.receipt["failedStart"] != failed_start
                ):
                    raise ValueError("session was already finalized differently")
                return dict(session.receipt)

            used = self._used_breakdown(session, live_seconds)
            if live_seconds > session.reservation_seconds:
                raise ValueError("live seconds exceed the reservation")

            daily_key = (session.account_id, session.device_hash, session.quota_date)
            period_key = (session.account_id, self._notional_period(session.entitlement))
            self._daily_used[daily_key] -= session.reserved_daily_seconds - used["dailySecondsUsed"]
            if session.entitlement.plus_period:
                self._plus_used[period_key] -= session.reserved_plus_seconds - used["plusSecondsUsed"]
                self._overage_reserved_cents[period_key] -= session.reserved_overage_cents
                self._overage_used_cents[period_key] = (
                    self._overage_used_cents.get(period_key, 0) + used["overageCostCents"]
                )

            receipt = {
                "sessionId": session_id,
                "status": "failed_start" if failed_start else "ended",
                "liveSeconds": live_seconds,
                "failedStart": failed_start,
                **used,
                "usageAfter": self._usage(session),
            }
            session.receipt = receipt
            self._active_by_account.pop(session.account_id, None)
            return dict(receipt)

    def usage_for(self, session_id: str) -> Dict[str, Any]:
        with self._lock:
            return self._usage(self._session_for(session_id))

    def active_session(self, account_id: str) -> Optional[str]:
        with self._lock:
            return self._active_by_account.get(account_id)
