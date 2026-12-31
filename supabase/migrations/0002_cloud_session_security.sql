-- Rewynd Cloud session security and browser-liveness contract.
-- Apply after 0001_rewynd_cloud.sql. The runner uses its service-role/secret
-- key; browsers use only these RPCs and a per-allocation bearer capability.

-- 0001 exposed every recent session row (including stream_url) to anon reads
-- and realtime. Close both paths before issuing any new capabilities.
drop policy if exists "cloud_sessions_recent_read" on public.cloud_sessions;
revoke all on table public.cloud_sessions from anon, authenticated;

do $$
begin
  if exists (
    select 1
    from pg_publication_tables
    where pubname = 'supabase_realtime'
      and schemaname = 'public'
      and tablename = 'cloud_sessions'
  ) then
    alter publication supabase_realtime drop table public.cloud_sessions;
  end if;
end $$;

alter table public.cloud_sessions
  add column if not exists access_token_hash text,
  add column if not exists client_seen_at timestamptz,
  add column if not exists game_ready_at timestamptz;

-- Existing rows have no owner capability. Fail them closed instead of leaving
-- an unreachable live session or allowing the old id-only RPC to control it.
update public.cloud_sessions
  set status = 'failed',
      ended_at = coalesce(ended_at, now()),
      error = coalesce(error, 'Cloud control plane upgraded; start a new session'),
      stream_url = null,
      access_token_hash = null
  where status in ('queued', 'claimed', 'starting', 'live');

create index if not exists cloud_sessions_heartbeat_idx
  on public.cloud_sessions (id, status, client_seen_at);

-- The raw capability is returned once by cloud_allocate_session. Only its
-- SHA-256 digest is stored. digest/gen_random_bytes are resolved from either
-- Supabase's extensions schema or a local public pgcrypto installation.
create or replace function public.cloud_session_token_hash(p_token text)
returns text
language sql
immutable
set search_path = public, extensions
as $$
  select encode(digest(p_token, 'sha256'), 'hex');
$$;

-- Refresh the public status implementation without the old dummy UPDATE in a
-- STABLE function. No endpoint or session credential is returned here.
create or replace function public.cloud_status()
returns jsonb
language sql
stable
security definer
set search_path = public, extensions
as $$
  with fresh as (
    select n.*
    from public.cloud_nodes n
    where n.last_seen_at > now() - interval '25 seconds'
  ), nodes as (
    select
      f.id,
      f.name,
      f.region,
      f.version,
      f.capacity,
      greatest(0, f.capacity - public.cloud_node_load(f.id)) as free_slots,
      public.cloud_node_load(f.id) as active_sessions,
      f.last_seen_at
    from fresh f
  )
  select jsonb_build_object(
    'online', (select count(*) from nodes),
    'freeSlots', coalesce((select sum(free_slots) from nodes), 0),
    'activeSessions', coalesce((select count(*) from public.cloud_sessions
        where status in ('queued','claimed','starting','live') and expires_at > now()), 0),
    'nodes', coalesce((select jsonb_agg(to_jsonb(nodes) order by free_slots desc, name) from nodes), '[]'::jsonb)
  );
$$;

create or replace function public.cloud_allocate_session(
  p_era int default 14,
  p_player_name text default 'Player',
  p_mode text default 'battle-royale'
)
returns jsonb
language plpgsql
security definer
set search_path = public, extensions
as $$
declare
  v_node public.cloud_nodes;
  v_session public.cloud_sessions;
  v_era int := coalesce(p_era, 14);
  v_name text := coalesce(nullif(btrim(p_player_name), ''), 'Player');
  v_mode text := coalesce(nullif(btrim(p_mode), ''), 'battle-royale');
  v_token text;
begin
  if v_era < 0 or v_era > 20 then
    return jsonb_build_object('ok', false, 'reason', 'invalid_era');
  end if;
  if v_mode not in ('battle-royale', 'solo', 'duos', 'squads') then
    return jsonb_build_object('ok', false, 'reason', 'invalid_mode');
  end if;
  if char_length(v_name) < 1 or char_length(v_name) > 24 then
    return jsonb_build_object('ok', false, 'reason', 'invalid_name');
  end if;

  -- PostgREST can run allocations concurrently. A database-wide advisory lock
  -- makes node selection + load check + insert atomic across all RPC workers.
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

  v_token := encode(gen_random_bytes(48), 'hex');
  insert into public.cloud_sessions (
    node_id, era, mode, player_name, expires_at, access_token_hash
  ) values (
    v_node.id, v_era, v_mode, v_name, now() + interval '4 minutes',
    public.cloud_session_token_hash(v_token)
  )
  returning * into v_session;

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
    )
  );
end;
$$;

-- Replace the id-only functions. A UUID remains the lookup key, but is no
-- longer treated as proof of ownership. Callers must present the capability
-- returned by their own allocation.
drop function if exists public.cloud_session_get(uuid);
drop function if exists public.cloud_end_session(uuid);
drop function if exists public.cloud_cancel_session(uuid);

create function public.cloud_session_get(p_id uuid, p_access_token text)
returns jsonb
language sql
stable
security definer
set search_path = public, extensions
as $$
  select jsonb_build_object(
    'id', s.id,
    'status', s.status,
    'stream_url', case when s.status = 'live' then s.stream_url else null end,
    'error', s.error,
    'era', s.era,
    'mode', s.mode,
    'player_name', s.player_name,
    'node_id', s.node_id,
    'node_name', n.name,
    'node_region', n.region,
    'created_at', s.created_at,
    'started_at', s.started_at,
    'expires_at', s.expires_at
  )
  from public.cloud_sessions s
  left join public.cloud_nodes n on n.id = s.node_id
  where s.id = p_id
    and s.access_token_hash = public.cloud_session_token_hash(p_access_token);
$$;

create function public.cloud_session_heartbeat(p_id uuid, p_access_token text)
returns boolean
language plpgsql
security definer
set search_path = public, extensions
as $$
begin
  update public.cloud_sessions
    set client_seen_at = now()
    where id = p_id
      and access_token_hash = public.cloud_session_token_hash(p_access_token)
      and status in ('queued', 'claimed', 'starting', 'live')
      and expires_at > now();
  return found;
end;
$$;

create function public.cloud_end_session(p_id uuid, p_access_token text)
returns boolean
language plpgsql
security definer
set search_path = public, extensions
as $$
begin
  update public.cloud_sessions
    set status = 'ended', ended_at = now(), stream_url = null
    where id = p_id
      and access_token_hash = public.cloud_session_token_hash(p_access_token)
      and status not in ('ended', 'failed');
  return found;
end;
$$;

create function public.cloud_cancel_session(p_id uuid, p_access_token text)
returns boolean
language plpgsql
security definer
set search_path = public, extensions
as $$
begin
  update public.cloud_sessions
    set status = 'ended', ended_at = now(), error = 'cancelled by player', stream_url = null
    where id = p_id
      and access_token_hash = public.cloud_session_token_hash(p_access_token)
      and status in ('queued', 'claimed', 'starting', 'live');
  return found;
end;
$$;

-- SECURITY DEFINER functions never inherit default PUBLIC execute access.
revoke all on function public.cloud_node_load(uuid) from public;
revoke all on function public.cloud_status() from public;
revoke all on function public.cloud_allocate_session(int, text, text) from public;
revoke all on function public.cloud_session_token_hash(text) from public;
revoke all on function public.cloud_session_get(uuid, text) from public;
revoke all on function public.cloud_session_heartbeat(uuid, text) from public;
revoke all on function public.cloud_end_session(uuid, text) from public;
revoke all on function public.cloud_cancel_session(uuid, text) from public;

revoke all on function public.cloud_session_token_hash(text) from anon, authenticated;
grant execute on function public.cloud_node_load(uuid) to service_role;
grant execute on function public.cloud_status() to anon, authenticated;
grant execute on function public.cloud_allocate_session(int, text, text) to anon, authenticated;
grant execute on function public.cloud_session_get(uuid, text) to anon, authenticated;
grant execute on function public.cloud_session_heartbeat(uuid, text) to anon, authenticated;
grant execute on function public.cloud_end_session(uuid, text) to anon, authenticated;
grant execute on function public.cloud_cancel_session(uuid, text) to anon, authenticated;

notify pgrst, 'reload schema';
