# Cloud entitlement reference

`rewynd_runner/entitlements.py` is an **isolated in-memory reference implementation** for the proposed cloud allowances. It is not wired to the live runner, browser, payment processor, or Supabase schema, and it does not make cloud available.

## Behavior covered

- 2,700 live seconds (45 minutes) per authenticated account/device-hash/UTC day.
- 21,600 seconds (6 hours) per Plus billing period, consumed only after the daily free reservation.
- A 45-minute daily-free / 60-minute Plus session cap.
- Explicitly enabled $2.25/hour overage with a server-owned spending cap.
- One active session per account.
- Atomic reservations under a lock, idempotent allocation retries, and no double charging on repeated heartbeats/finalization.
- Unused reservations released at session end; a failed start with zero live seconds restores the full reservation.
- UTC quota dates, including correct behavior for non-UTC timezone offsets.

The `Entitlement` object represents **server-owned billing facts**. It must be loaded from authenticated server state; a browser cannot choose its own billing period, price, usage, or spending cap. The module accepts a device hash rather than a MAC address, serial number, or other hardware identity.

## Production integration boundary

CLOUD still needs to move the same semantics into an authenticated Supabase transaction. Production allocation must atomically:

1. Authenticate the user and registered device installation.
2. Read the billing entitlement and quota rows with locking/version checks.
3. Enforce the unique account/idempotency key and one active account session.
4. Reserve daily, monthly, and optional overage time in that order.
5. Allocate cloud capacity without charging queue/startup time.
6. Meter actual live seconds and release unused reservations exactly once at close/failure.

The in-memory module provides no durability, RLS, capacity allocation, payment verification, physical-device attestation, or restart recovery. Those limitations must remain visible in launch claims.

Run the focused tests with:

```sh
python3 -m unittest tests.test_entitlements -v
```

The full runner suite is:

```sh
python3 -m unittest discover -s tests -v
```
