"""Single-slot cloud lifecycle orchestrator."""

from __future__ import annotations

import asyncio
import logging
from datetime import timedelta
from typing import Any, Dict, Optional

from .broker import SupabaseBroker
from .config import Config
from .engine import EngineLauncher, EngineProcess
from .locks import InstanceLock
from .selkies import SelkiesServer
from .util import ConfigError, parse_time, utcnow


log = logging.getLogger(__name__)


class Runner:
    def __init__(
        self,
        config: Config,
        broker: Optional[SupabaseBroker] = None,
        streamer: Optional[SelkiesServer] = None,
        engine: Optional[EngineLauncher] = None,
    ):
        self.config = config
        self.broker = broker or SupabaseBroker(config)
        self.streamer = streamer or SelkiesServer(config)
        self.engine = engine or EngineLauncher(config)
        self.stopping = asyncio.Event()
        self.current: Optional[asyncio.Task] = None
        self.current_id: Optional[str] = None
        self.instance_lock = InstanceLock(config.state_dir / f"{config.node_id}.lock")

    def stop(self) -> None:
        self.stopping.set()

    async def start(self) -> None:
        if not self.config.schedulable:
            raise ConfigError(
                "Real-game launch/readiness is not configured; this node must not advertise capacity"
            )
        self.instance_lock.acquire()
        # A crashed predecessor can leave the interactive desktop and game alive.
        # Recover it before allocating another session or starting the replacement UI.
        await self.engine.recover()
        await self.streamer.start()
        stale = await self.broker.fail_stale_sessions()
        if stale:
            log.warning("Closed %d stale session(s) from the previous runner", stale)
        await self.broker.register_node()
        log.info("Node %s online at %s", self.config.node_id, self.config.public_stream_url)

    async def run(self) -> None:
        last_heartbeat = 0.0
        try:
            await self.start()
            while not self.stopping.is_set():
                loop_time = asyncio.get_running_loop().time()
                if loop_time - last_heartbeat >= self.config.heartbeat_seconds:
                    await self.broker.heartbeat_node()
                    last_heartbeat = loop_time
                if self.current is not None:
                    if self.current.done():
                        # Surface startup failures to the supervisor instead of silently
                        # advertising a dead Engine as a free slot.
                        await self.current
                        self.current = None
                        self.current_id = None
                    else:
                        await asyncio.sleep(self.config.poll_seconds)
                        continue
                session = await self.broker.next_queued()
                if session:
                    claimed = await self.broker.claim(session["id"])
                    if claimed:
                        self.current_id = claimed["id"]
                        self.current = asyncio.create_task(self.run_session(claimed))
                        log.info("Claimed session %s", claimed["id"])
                        continue
                await asyncio.sleep(self.config.poll_seconds)
        finally:
            if self.current is not None:
                self.current.cancel()
                try:
                    await self.current
                except (asyncio.CancelledError, Exception):
                    pass
                self.current = None
            await self.close()

    async def run_session(self, session: Dict[str, Any]) -> None:
        session_id = session["id"]
        process: Optional[EngineProcess] = None
        token: Optional[str] = None
        live = False
        failure: Optional[str] = None
        maximum_expiry = utcnow() + timedelta(seconds=self.config.max_session_seconds)
        quota_meta = session.get("meta") if isinstance(session.get("meta"), dict) else {}
        quota_seconds = quota_meta.get("quotaReservationSeconds")
        if isinstance(quota_seconds, int) and not isinstance(quota_seconds, bool) and quota_seconds > 0:
            # The SQL reservation is an additional hard cap, not extra TTL. The
            # database settles actual live seconds when this row closes.
            maximum_expiry = min(maximum_expiry, utcnow() + timedelta(seconds=quota_seconds))
        last_heartbeat = float("-inf")
        try:
            if not await self.broker.mark_starting(session_id):
                await self.broker.mark_failed(session_id, "Session state changed before startup")
                return
            process = await self.engine.launch(session)
            await self.engine.wait_ready(process, session)
            token = await self.streamer.issue_controller()
            if not await self.broker.mark_live(session_id, self.config.stream_url(token)):
                await self.broker.mark_failed(session_id, "Session state changed before going live")
                return
            live = True
            log.info("Session %s is live with a private Selkies controller token", session_id)
            while True:
                self.streamer.assert_running()
                code = process.poll()
                if code is not None:
                    if code == 0:
                        await self.broker.mark_ended(session_id)
                    else:
                        await self.broker.mark_failed(session_id, f"Engine exited with code {code}")
                    return
                row = await self.broker.get_session(session_id)
                if row is None:
                    await self.broker.mark_failed(session_id, "Session row disappeared")
                    return
                if row.get("status") in ("ended", "failed"):
                    return
                if row.get("status") != "live":
                    failure = f"Unexpected session state {row.get('status')}"
                    await self.broker.mark_failed(session_id, failure)
                    return
                if parse_time(row["expires_at"]) <= utcnow():
                    await self.broker.mark_ended(session_id, "Session time limit reached")
                    return
                client_seen_at = row.get("client_seen_at")
                if not client_seen_at or (utcnow() - parse_time(client_seen_at)).total_seconds() > self.config.browser_timeout_seconds:
                    await self.broker.mark_ended(session_id, "Browser connection timed out")
                    return
                now = asyncio.get_running_loop().time()
                if now - last_heartbeat >= self.config.heartbeat_seconds:
                    await self.broker.extend_live(session_id, maximum_expiry)
                    last_heartbeat = now
                await asyncio.sleep(self.config.poll_seconds)
        except asyncio.CancelledError:
            raise
        except Exception as exc:
            failure = str(exc)[:500] or exc.__class__.__name__
            log.exception("Session %s failed", session_id)
            try:
                await self.broker.mark_failed(session_id, failure)
            except Exception:
                log.exception("Could not mark %s failed", session_id)
        finally:
            # Always revoke first: even a difficult child-process shutdown must not
            # leave a browser credential attached to an open desktop.
            if token:
                try:
                    await self.streamer.revoke_all()
                except Exception:
                    log.exception("Could not revoke stream token for %s", session_id)
            if process:
                await process.stop(self.config.engine_stop_timeout)
            # Defensive cleanup of credentials if startup failed after Selkies came up.
            if not live and token is None:
                try:
                    await self.streamer.revoke_all()
                except Exception:
                    pass
            log.info("Session %s resources released", session_id)

    async def close(self) -> None:
        try:
            await self.broker.offline_node()
        except Exception:
            log.warning("Could not mark node offline", exc_info=True)
        try:
            await self.streamer.revoke_all()
        except Exception:
            pass
        await self.streamer.close()
        self.instance_lock.close()
