-- Rewynd Cloud: Supabase is the control plane, session broker and asset store.
-- A Windows GPU node (or any Windows PC with a GPU) runs the real Rewynd Engine
-- and Rewynd client, registers here, claims sessions, and exposes a WebRTC
-- stream URL. The browser site allocates a session and embeds that stream.

create extension if not exists pgcrypto;

create table if not exists public.cloud_nodes (
  id uuid primary key default gen_random_uuid(),
  name text not null,
  region text not null default 'us-east',
  endpoint text,
  version text not null default '1.1.0',
  capacity int not null default 1 check (capacity between 1 and 8),
  meta jsonb not null default '{}'::jsonb,
  last_seen_at timestamptz not null default now(),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table if not exists public.cloud_sessions (
  id uuid primary key default gen_random_uuid(),
  node_id uuid references public.cloud_nodes(id) on delete set null,
  era int not null default 14 check (era between 0 and 20),
  mode text not null default 'battle-royale',
  player_name text not null default 'Player',
  status text not null default 'queued'
    check (status in ('queued', 'claimed', 'starting', 'live', 'ended', 'failed')),
  stream_url text,
  error text,
  meta jsonb not null default '{}'::jsonb,
  created_at timestamptz not null default now(),
  claimed_at timestamptz,
  started_at timestamptz,
  ended_at timestamptz,
  expires_at timestamptz not null default (now() + interval '10 minutes')
);

create index if not exists cloud_sessions_status_idx on public.cloud_sessions (status, created_at desc);
create index if not exists cloud_sessions_node_idx on public.cloud_sessions (node_id, status);
create index if not exists cloud_nodes_seen_idx on public.cloud_nodes (last_seen_at desc);

-- Build / engine catalogue. Actual files live in Storage (bucket rewynd-builds).
create table if not exists public.cloud_builds (
  id text primary key,
  name text not null,
  channel text not null default 'stable',
  version text,
  size_bytes bigint,
  storage_path text,
  sha256 text,
  is_current boolean not null default false,
  notes text,
  created_at timestamptz not null default now()
);

alter table public.cloud_nodes enable row level security;
alter table public.cloud_sessions enable row level security;
alter table public.cloud_builds enable row level security;

drop policy if exists "cloud_nodes_public_read" on public.cloud_nodes;
create policy "cloud_nodes_public_read" on public.cloud_nodes
  for select using (true);

drop policy if exists "cloud_sessions_recent_read" on public.cloud_sessions;
create policy "cloud_sessions_recent_read" on public.cloud_sessions
  for select using (created_at > now() - interval '20 minutes');

drop policy if exists "cloud_builds_public_read" on public.cloud_builds;
create policy "cloud_builds_public_read" on public.cloud_builds
  for select using (true);

-- Helper: live capacity for a node, derived from recent sessions so a crashed
-- runner can never leak a slot forever.
create or replace function public.cloud_node_load(p_node_id uuid)
returns int
language sql
stable
security definer
set search_path = public
as $$
  select count(*)::int
  from public.cloud_sessions s
  where s.node_id = p_node_id
    and s.status in ('queued', 'claimed', 'starting', 'live')
    and s.expires_at > now();
$$;

-- Public status for the website. Safe fields only.
create or replace function public.cloud_status()
returns jsonb
language plpgsql
stable
security definer
set search_path = public
as $$
declare
  result jsonb;
begin
  update public.cloud_nodes
    set updated_at = updated_at
    where false;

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
  ) into result;
  return result;
end;
$$;

-- Allocate a cloud session to the least-loaded online node.
create or replace function public.cloud_allocate_session(
  p_era int default 14,
  p_player_name text default 'Player',
  p_mode text default 'battle-royale'
)
returns jsonb
language plpgsql
security definer
set search_path = public
as $$
declare
  v_node public.cloud_nodes;
  v_session public.cloud_sessions;
  v_era int := greatest(0, least(20, coalesce(p_era, 14)));
  v_name text := left(coalesce(nullif(trim(p_player_name), ''), 'Player'), 18);
  v_mode text := left(coalesce(nullif(trim(p_mode), ''), 'battle-royale'), 32);
begin
  -- Housekeeping: stale queued sessions and expired sessions.
  update public.cloud_sessions
    set status = 'ended', ended_at = now(), error = coalesce(error, 'expired')
    where status in ('queued', 'claimed', 'starting', 'live')
      and expires_at <= now();

  update public.cloud_sessions
    set status = 'failed', ended_at = now(), error = coalesce(error, 'queue timeout')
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
  order by public.cloud_node_load(n.id) asc, random()
  limit 1;

  if v_node.id is null then
    return jsonb_build_object('ok', false, 'reason', 'no_nodes',
      'status', public.cloud_status());
  end if;

  insert into public.cloud_sessions (node_id, era, mode, player_name, expires_at)
  values (v_node.id, v_era, v_mode, v_name, now() + interval '4 minutes')
  returning * into v_session;

  return jsonb_build_object(
    'ok', true,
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

-- Poll a session (safe for the owning browser; UUID is the capability).
create or replace function public.cloud_session_get(p_id uuid)
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'id', s.id,
    'status', s.status,
    'stream_url', s.stream_url,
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
  where s.id = p_id;
$$;

create or replace function public.cloud_end_session(p_id uuid)
returns boolean
language plpgsql
security definer
set search_path = public
as $$
begin
  update public.cloud_sessions
    set status = 'ended', ended_at = now()
    where id = p_id and status not in ('ended', 'failed');
  return found;
end;
$$;

-- Optional: let a waiting player cancel a queued session.
create or replace function public.cloud_cancel_session(p_id uuid)
returns boolean
language plpgsql
security definer
set search_path = public
as $$
begin
  update public.cloud_sessions
    set status = 'ended', ended_at = now(), error = 'cancelled by player'
    where id = p_id and status in ('queued', 'claimed', 'starting', 'live');
  return found;
end;
$$;

revoke all on function public.cloud_status() from public;
revoke all on function public.cloud_allocate_session(int, text, text) from public;
revoke all on function public.cloud_session_get(uuid) from public;
revoke all on function public.cloud_end_session(uuid) from public;
revoke all on function public.cloud_cancel_session(uuid) from public;

grant execute on function public.cloud_status() to anon, authenticated;
grant execute on function public.cloud_allocate_session(int, text, text) to anon, authenticated;
grant execute on function public.cloud_session_get(uuid) to anon, authenticated;
grant execute on function public.cloud_end_session(uuid) to anon, authenticated;
grant execute on function public.cloud_cancel_session(uuid) to anon, authenticated;

-- Realtime for instant session/node updates on the website.
do $$
begin
  if exists (select 1 from pg_publication where pubname = 'supabase_realtime') then
    begin
      alter publication supabase_realtime add table public.cloud_nodes;
    exception when duplicate_object then null;
    end;
    begin
      alter publication supabase_realtime add table public.cloud_sessions;
    exception when duplicate_object then null;
    end;
  end if;
end $$;

-- Storage buckets used by the site / runner.
insert into storage.buckets (id, name, public, file_size_limit)
values
  ('rewynd-art', 'rewynd-art', true, 52428800),
  ('rewynd-builds', 'rewynd-builds', true, 5368709120),
  ('rewynd-replays', 'rewynd-replays', true, 1073741824)
on conflict (id) do update set public = excluded.public, file_size_limit = excluded.file_size_limit;

do $$
begin
  begin
    create policy "rewynd_art_public_read" on storage.objects
      for select using (bucket_id in ('rewynd-art', 'rewynd-builds', 'rewynd-replays'));
  exception when duplicate_object then null;
  end;
end $$;
