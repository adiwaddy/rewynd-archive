-- Rewynd Cloud durable daily/Plus entitlements.
-- Apply after 0002_cloud_session_security.sql. Allocation requires an
-- authenticated Supabase user (including an anonymous-auth user) and a
-- registered installation UUID's SHA-256 hash. No payment processor is enabled.

alter table public.cloud_sessions
  add column if not exists account_id uuid,
  add column if not exists device_hash text,
  add column if not exists quota_live_seconds int,
  add column if not exists quota_finalized_at timestamptz;

-- Legacy anonymous rows cannot prove account ownership or quota. Fail them
-- closed before enforcing one active cloud session per authenticated account.
update public.cloud_sessions
  set status = 'failed', ended_at = coalesce(ended_at, now()),
      error = coalesce(error, 'Authenticated cloud entitlement required; start a new session'),
      stream_url = null
  where account_id is null
    and status in ('queued', 'claimed', 'starting', 'live');

create unique index if not exists cloud_sessions_one_active_account
  on public.cloud_sessions (account_id)
  where account_id is not null
    and status in ('queued', 'claimed', 'starting', 'live');
create index if not exists cloud_sessions_account_device_idx
  on public.cloud_sessions (account_id, device_hash, created_at desc);

-- Server-keyed device digests. The browser's installation-UUID hash never
-- becomes the durable quota key directly, and the random server secret is not
-- exposed to anon/authenticated roles or returned by any RPC.
create table if not exists public.cloud_device_keys (
  id boolean primary key default true,
  secret bytea not null
);
insert into public.cloud_device_keys (id, secret)
values (true, gen_random_bytes(32))
on conflict (id) do nothing;
alter table public.cloud_device_keys enable row level security;
revoke all on table public.cloud_device_keys from anon, authenticated;
grant all on table public.cloud_device_keys to service_role;

create or replace function public.cloud_device_key_hash(p_account uuid, p_device_hash text)
returns text
language sql
stable
security definer
set search_path = public, extensions
as $$
  select encode(
    hmac(p_account::text || ':' || p_device_hash, k.secret::text, 'sha256'),
    'hex'
  )
  from public.cloud_device_keys k
  where k.id = true;
$$;
revoke all on function public.cloud_device_key_hash(uuid, text) from public;
revoke all on function public.cloud_device_key_hash(uuid, text) from anon, authenticated;
grant execute on function public.cloud_device_key_hash(uuid, text) to service_role;

create table if not exists public.cloud_billing_entitlements (
  account_id uuid primary key,
  plus_period text,
  overage_enabled boolean not null default false,
  spending_cap_cents int not null default 0 check (spending_cap_cents >= 0),
  updated_at timestamptz not null default now()
);

create table if not exists public.cloud_daily_usage (
  account_id uuid not null,
  device_hash text not null check (device_hash ~ '^[0-9a-f]{64}$'),
  quota_date date not null,
  used_seconds int not null default 0 check (used_seconds between 0 and 2700),
  primary key (account_id, device_hash, quota_date)
);

create table if not exists public.cloud_plus_usage (
  account_id uuid not null,
  plus_period text not null,
  used_seconds int not null default 0 check (used_seconds between 0 and 21600),
  overage_used_cents int not null default 0 check (overage_used_cents >= 0),
  primary key (account_id, plus_period)
);

create table if not exists public.cloud_quota_reservations (
  session_id uuid primary key references public.cloud_sessions(id) on delete cascade,
  account_id uuid not null,
  device_hash text not null,
  quota_date date not null,
  plus_period text,
  reserved_daily_seconds int not null check (reserved_daily_seconds >= 0),
  reserved_plus_seconds int not null check (reserved_plus_seconds >= 0),
  reserved_overage_seconds int not null check (reserved_overage_seconds >= 0),
  reserved_overage_cents int not null check (reserved_overage_cents >= 0),
  reserved_seconds int not null check (reserved_seconds > 0 and reserved_seconds <= 3600),
  live_daily_seconds int,
  live_plus_seconds int,
  live_overage_seconds int,
  live_overage_cents int,
  finalized_at timestamptz
);
create unique index if not exists cloud_quota_one_account_reservation
  on public.cloud_quota_reservations (account_id)
  where finalized_at is null;
create index if not exists cloud_quota_reservations_daily_idx
  on public.cloud_quota_reservations (account_id, device_hash, quota_date)
  where finalized_at is null;

alter table public.cloud_billing_entitlements enable row level security;
alter table public.cloud_daily_usage enable row level security;
alter table public.cloud_plus_usage enable row level security;
alter table public.cloud_quota_reservations enable row level security;

revoke all on table public.cloud_billing_entitlements from anon, authenticated;
revoke all on table public.cloud_daily_usage from anon, authenticated;
revoke all on table public.cloud_plus_usage from anon, authenticated;
revoke all on table public.cloud_quota_reservations from anon, authenticated;
grant all on table public.cloud_billing_entitlements to service_role;
grant all on table public.cloud_daily_usage to service_role;
grant all on table public.cloud_plus_usage to service_role;
grant all on table public.cloud_quota_reservations to service_role;

-- Settlement is part of the same transaction as ended/failed. This makes
-- browser cancel, browser timeout, Engine exit, runner recovery, and failed
-- startup use one durable code path. Queue/startup time has game_ready_at null
-- and therefore consumes zero live seconds.
create or replace function public.cloud_quota_settle_session()
returns trigger
language plpgsql
security definer
set search_path = public, extensions
as $$
declare
  v_res public.cloud_quota_reservations;
  v_live int := 0;
  v_daily int;
  v_plus int;
  v_overage int;
  v_overage_cents int;
begin
  if NEW.status not in ('ended', 'failed')
    or OLD.status in ('ended', 'failed')
    or OLD.status = NEW.status then
    return NEW;
  end if;

  select r.* into v_res
  from public.cloud_quota_reservations r
  where r.session_id = OLD.id and r.finalized_at is null
  for update;
  if v_res.session_id is null then
    return NEW;
  end if;

  if OLD.game_ready_at is not null then
    v_live := greatest(
      0,
      least(
        v_res.reserved_seconds,
        floor(extract(epoch from (coalesce(NEW.ended_at, now()) - OLD.game_ready_at)))::int
      )
    );
  end if;

  v_daily := least(v_live, v_res.reserved_daily_seconds);
  v_plus := least(v_live - v_daily, v_res.reserved_plus_seconds);
  v_overage := v_live - v_daily - v_plus;
  v_overage_cents := (v_overage + 15) / 16;

  update public.cloud_daily_usage
    set used_seconds = greatest(0, used_seconds - (v_res.reserved_daily_seconds - v_daily))
    where account_id = v_res.account_id
      and device_hash = v_res.device_hash
      and quota_date = v_res.quota_date;

  if v_res.plus_period is not null then
    update public.cloud_plus_usage
      set used_seconds = greatest(0, used_seconds - (v_res.reserved_plus_seconds - v_plus)),
          overage_used_cents = greatest(0, overage_used_cents - (v_res.reserved_overage_cents - v_overage_cents))
      where account_id = v_res.account_id
        and plus_period = v_res.plus_period;
  end if;

  update public.cloud_quota_reservations
    set live_daily_seconds = v_daily,
        live_plus_seconds = v_plus,
        live_overage_seconds = v_overage,
        live_overage_cents = v_overage_cents,
        finalized_at = now()
    where session_id = v_res.session_id
      and finalized_at is null;

  NEW.quota_live_seconds := v_live;
  NEW.quota_finalized_at := now();
  return NEW;
end;
$$;

drop trigger if exists cloud_quota_settle_session on public.cloud_sessions;
create trigger cloud_quota_settle_session
  before update of status on public.cloud_sessions
  for each row
  execute function public.cloud_quota_settle_session();

-- Remove the anonymous allocator. A replacement with the old signature must
-- never bypass auth.uid() or reservation enforcement.
drop function if exists public.cloud_allocate_session(int, text, text);

create function public.cloud_allocate_session(
  p_era int,
  p_player_name text,
  p_mode text,
  p_device_hash text
)
returns jsonb
language plpgsql
security definer
set search_path = public, extensions
as $$
declare
  v_account uuid := auth.uid();
  v_node public.cloud_nodes;
  v_session public.cloud_sessions;
  v_entitlement public.cloud_billing_entitlements;
  v_plus_period text;
  v_daily public.cloud_daily_usage;
  v_plus public.cloud_plus_usage;
  v_era int := coalesce(p_era, 14);
  v_name text := coalesce(nullif(btrim(p_player_name), ''), 'Player');
  v_mode text := coalesce(nullif(btrim(p_mode), ''), 'battle-royale');
  v_quota_date date := (now() at time zone 'UTC')::date;
  v_device_hash text;
  v_daily_available int;
  v_plus_available int := 0;
  v_overage_available_cents int := 0;
  v_reserved_daily int;
  v_reserved_plus int;
  v_reserved_overage int;
  v_reserved_overage_cents int;
  v_remaining_cap int;
  v_reserved_seconds int;
  v_session_cap int;
  v_token text;
begin
  if v_account is null then
    return jsonb_build_object('ok', false, 'reason', 'authentication_required');
  end if;
  if p_device_hash is null or p_device_hash !~ '^[0-9a-f]{64}$' then
    return jsonb_build_object('ok', false, 'reason', 'invalid_device');
  end if;
  v_device_hash := public.cloud_device_key_hash(v_account, p_device_hash);
  if v_era < 0 or v_era > 20 then
    return jsonb_build_object('ok', false, 'reason', 'invalid_era');
  end if;
  if v_mode not in ('battle-royale', 'solo', 'duos', 'squads') then
    return jsonb_build_object('ok', false, 'reason', 'invalid_mode');
  end if;
  if char_length(v_name) < 1 or char_length(v_name) > 24 then
    return jsonb_build_object('ok', false, 'reason', 'invalid_name');
  end if;

  -- Capacity, active-account checks and usage reservation share one database
  -- transaction. Concurrent PostgREST workers cannot reserve the same seconds.
  perform pg_catalog.pg_advisory_xact_lock(18790, 4201);

  update public.cloud_sessions
    set status = 'ended', ended_at = now(), error = coalesce(error, 'expired'),
        stream_url = null
    where status in ('queued', 'claimed', 'starting', 'live')
      and expires_at <= now();

  update public.cloud_sessions
    set status = 'failed', ended_at = now(), error = coalesce(error, 'queue timeout'),
        stream_url = null
    where status = 'queued' and created_at < now() - interval '30 seconds';

  if exists (
    select 1 from public.cloud_sessions
    where account_id = v_account
      and status in ('queued', 'claimed', 'starting', 'live')
      and expires_at > now()
  ) then
    return jsonb_build_object('ok', false, 'reason', 'another_session_active');
  end if;

  if (select count(*) from public.cloud_sessions
      where status in ('queued', 'claimed', 'starting', 'live') and expires_at > now()) >= 200 then
    return jsonb_build_object('ok', false, 'reason', 'busy');
  end if;

  select n.* into v_node
  from public.cloud_nodes n
  where n.last_seen_at > now() - interval '25 seconds'
    and n.endpoint is not null
    and n.endpoint <> ''
    and public.cloud_node_load(n.id) < n.capacity
    and (
      not (n.meta ? 'eras')
      or jsonb_typeof(n.meta -> 'eras') <> 'array'
      or (n.meta -> 'eras') @> to_jsonb(v_era)
    )
  order by public.cloud_node_load(n.id) asc, random()
  limit 1;
  if v_node.id is null then
    return jsonb_build_object('ok', false, 'reason', 'no_nodes',
      'status', public.cloud_status());
  end if;

  -- Billing facts are server-owned. The browser supplies no price, period,
  -- usage, Plus status, overage flag, or spending cap.
  select e.* into v_entitlement
  from public.cloud_billing_entitlements e
  where e.account_id = v_account;
  v_plus_period := nullif(btrim(v_entitlement.plus_period), '');

  insert into public.cloud_daily_usage (account_id, device_hash, quota_date)
  values (v_account, v_device_hash, v_quota_date)
  on conflict (account_id, device_hash, quota_date) do nothing;
  select u.* into v_daily
  from public.cloud_daily_usage u
  where u.account_id = v_account
    and u.device_hash = v_device_hash
    and u.quota_date = v_quota_date
  for update;
  v_daily_available := greatest(0, 2700 - v_daily.used_seconds);

  if v_plus_period is not null then
    insert into public.cloud_plus_usage (account_id, plus_period)
    values (v_account, v_plus_period)
    on conflict (account_id, plus_period) do nothing;
    select u.* into v_plus
    from public.cloud_plus_usage u
    where u.account_id = v_account
      and u.plus_period = v_plus_period
    for update;
    v_plus_available := greatest(0, 21600 - v_plus.used_seconds);
    if v_entitlement.overage_enabled then
      v_overage_available_cents := greatest(
        0,
        v_entitlement.spending_cap_cents - v_plus.overage_used_cents
      );
    end if;
  end if;

  v_session_cap := case when v_plus_period is null then 2700 else 3600 end;
  v_reserved_daily := least(v_session_cap, v_daily_available);
  v_remaining_cap := v_session_cap - v_reserved_daily;
  v_reserved_plus := least(v_remaining_cap, v_plus_available);
  v_remaining_cap := v_remaining_cap - v_reserved_plus;
  v_reserved_overage := least(v_remaining_cap, v_overage_available_cents * 16);
  v_reserved_overage_cents := (v_reserved_overage + 15) / 16;
  v_reserved_seconds := v_reserved_daily + v_reserved_plus + v_reserved_overage;

  if v_reserved_seconds = 0 then
    if v_plus_period is not null
      and v_entitlement.overage_enabled
      and v_overage_available_cents <= 0 then
      return jsonb_build_object('ok', false, 'reason', 'spending_cap');
    end if;
    return jsonb_build_object('ok', false, 'reason', 'quota_exhausted');
  end if;

  v_token := encode(gen_random_bytes(48), 'hex');
  insert into public.cloud_sessions (
    node_id, era, mode, player_name, expires_at, access_token_hash,
    account_id, device_hash, meta
  ) values (
    v_node.id, v_era, v_mode, v_name,
    now() + make_interval(secs => least(240, v_reserved_seconds)),
    public.cloud_session_token_hash(v_token), v_account, v_device_hash,
    jsonb_build_object('quotaVersion', 1, 'quotaReservationSeconds', v_reserved_seconds)
  )
  returning * into v_session;

  insert into public.cloud_quota_reservations (
    session_id, account_id, device_hash, quota_date, plus_period,
    reserved_daily_seconds, reserved_plus_seconds,
    reserved_overage_seconds, reserved_overage_cents, reserved_seconds
  ) values (
    v_session.id, v_account, v_device_hash, v_quota_date, v_plus_period,
    v_reserved_daily, v_reserved_plus,
    v_reserved_overage, v_reserved_overage_cents, v_reserved_seconds
  );

  update public.cloud_daily_usage
    set used_seconds = used_seconds + v_reserved_daily
    where account_id = v_account
      and device_hash = v_device_hash
      and quota_date = v_quota_date;

  if v_plus_period is not null then
    update public.cloud_plus_usage
      set used_seconds = used_seconds + v_reserved_plus,
          overage_used_cents = overage_used_cents + v_reserved_overage_cents
      where account_id = v_account
        and plus_period = v_plus_period;
  end if;

  return jsonb_build_object(
    'ok', true,
    'access_token', v_token,
    'session', jsonb_build_object(
      'id', v_session.id,
      'era', v_session.era,
      'mode', v_session.mode,
      'player_name', v_session.player_name,
      'status', v_session.status,
      'created_at', v_session.created_at,
      'expires_at', v_session.expires_at
    ),
    'node', jsonb_build_object(
      'id', v_node.id,
      'name', v_node.name,
      'region', v_node.region,
      'version', v_node.version
    ),
    'entitlement', jsonb_build_object(
      'quotaDate', v_quota_date,
      'freeDailySecondsRemaining', v_daily_available - v_reserved_daily,
      'plusMonthlySecondsRemaining', v_plus_available - v_reserved_plus,
      'plusPeriod', v_plus_period,
      'reservedSeconds', v_reserved_seconds
    )
  );
end;
$$;

revoke all on function public.cloud_quota_settle_session() from public;
revoke all on function public.cloud_quota_settle_session() from anon, authenticated;
grant execute on function public.cloud_quota_settle_session() to service_role;

revoke all on function public.cloud_allocate_session(int, text, text, text) from public;
grant execute on function public.cloud_allocate_session(int, text, text, text) to authenticated;

-- Owner capabilities still protect every session operation. Tighten execution
-- to the authenticated identity used for allocation rather than allowing an
-- unauthenticated request to allocate or resume a durable entitlement session.
revoke execute on function public.cloud_session_get(uuid, text) from anon;
revoke execute on function public.cloud_session_heartbeat(uuid, text) from anon;
revoke execute on function public.cloud_end_session(uuid, text) from anon;
revoke execute on function public.cloud_cancel_session(uuid, text) from anon;
grant execute on function public.cloud_session_get(uuid, text) to authenticated;
grant execute on function public.cloud_session_heartbeat(uuid, text) to authenticated;
grant execute on function public.cloud_end_session(uuid, text) to authenticated;
grant execute on function public.cloud_cancel_session(uuid, text) to authenticated;

notify pgrst, 'reload schema';
