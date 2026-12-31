# Cloud entitlement reference

`rewynd_runner/entitlements.py` is an **isolated in-memory reference implementation** for the cloud allowances. Migration `0003_cloud_entitlements.sql` now supplies the corresponding durable Supabase schema/transaction contract, authenticated browser allocation, and runner reservation cap. Neither layer makes cloud available, and the migration has not been executed against production.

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

Migration 0003 implements the production transaction boundary:

1. `auth.uid()` authenticates the user; the browser registers a random installation UUID and sends only its SHA-256 hash. Supabase re-hashes it with the account and a server-only key before storing the durable device quota key.
2. One advisory-locked transaction checks one active account session, loads server-owned billing facts, selects capacity, and reserves daily/monthly/optional overage seconds in that order.
3. The reservation is attached to the cloud session; the runner treats its seconds as a hard cap without extending the configured maximum session length.
4. Queue/startup time has no `game_ready_at` and consumes zero live seconds.
5. A database trigger settles actual live seconds and unused reservations in the same transaction that marks a session `ended` or `failed`. Browser cancellation, heartbeat timeout, process exit, and runner restart recovery therefore share one settlement path.

The in-memory module remains useful as arithmetic/test oracle. It does not provide durability or RLS. The SQL migration provides no payment verification, physical-device attestation, or proof of a live GPU match. Production still needs migration 0002 then 0003, anonymous or account sign-in enabled in Supabase Auth, a real PostgREST migration/RLS check, and native cloud acceptance. Do not describe those launch gates as completed until they are measured.

Run the focused tests with:

```sh
python3 -m unittest tests.test_entitlements -v
```

The full runner suite is:

```sh
python3 -m unittest discover -s tests -v
```
