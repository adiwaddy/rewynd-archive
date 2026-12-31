"""Supabase/PostgREST adapter matching the existing cloud_nodes/cloud_sessions schema."""

from __future__ import annotations

from datetime import timedelta
from typing import Any, Dict, List, Optional

from .config import Config
from .http import HttpClient
from .util import iso_now, utcnow


class SupabaseBroker:
    def __init__(self, config: Config, http: Optional[HttpClient] = None):
        self.config = config
        self.http = http or HttpClient()
        self.base = f"{config.supabase_url}/rest/v1"

    @property
    def headers(self) -> Dict[str, str]:
        return {
            "apikey": self.config.supabase_key,
            "Authorization": f"Bearer {self.config.supabase_key}",
        }

    async def register_node(self) -> None:
        payload = {
            "id": self.config.node_id,
            "name": self.config.node_name,
            "region": self.config.node_region,
            "endpoint": self.config.public_stream_url if self.config.schedulable else "",
            "version": self.config.node_version,
            "capacity": 1,
            "last_seen_at": iso_now(),
            "updated_at": iso_now(),
            "meta": {
                "runner": "rewynd-selkies",
                "capture": "real-desktop",
                "transports": ["webrtc", "websockets-h264"],
                **({"eras": sorted(self.config.era_build_map)} if self.config.game_driver in ("wpf-ui", "wpf-host") else {}),
            },
        }
        headers = dict(self.headers)
        headers["Prefer"] = "resolution=merge-duplicates,return=representation"
        await self.http.post(f"{self.base}/cloud_nodes", params={"on_conflict": "id"}, headers=headers, body=payload)

    async def heartbeat_node(self) -> None:
        headers = dict(self.headers)
        headers["Prefer"] = "return=minimal"
        await self.http.patch(
            f"{self.base}/cloud_nodes",
            params={"id": f"eq.{self.config.node_id}"},
            headers=headers,
            body={"last_seen_at": iso_now(), "updated_at": iso_now()},
        )

    async def offline_node(self) -> None:
        """Stop new allocations during a graceful shutdown without deleting history."""
        headers = dict(self.headers)
        headers["Prefer"] = "return=minimal"
        last_seen = (utcnow() - timedelta(minutes=1)).isoformat().replace("+00:00", "Z")
        await self.http.patch(
            f"{self.base}/cloud_nodes",
            params={"id": f"eq.{self.config.node_id}"},
            headers=headers,
            body={"endpoint": "", "last_seen_at": last_seen, "updated_at": iso_now()},
        )

    async def next_queued(self) -> Optional[Dict[str, Any]]:
        response = await self.http.get(
            f"{self.base}/cloud_sessions",
            params={
                "select": "id,node_id,era,mode,player_name,status,created_at,expires_at,meta",
                "node_id": f"eq.{self.config.node_id}",
                "status": "eq.queued",
                "expires_at": f"gt.{iso_now()}",
                "order": "created_at.asc",
                "limit": 1,
            },
            headers=self.headers,
        )
        rows = response.json() or []
        return rows[0] if rows else None

    async def claim(self, session_id: str) -> Optional[Dict[str, Any]]:
        headers = dict(self.headers)
        headers["Prefer"] = "return=representation"
        response = await self.http.patch(
            f"{self.base}/cloud_sessions",
            params={
                "select": "id,node_id,era,mode,player_name,status,created_at,expires_at,meta",
                "id": f"eq.{session_id}",
                "node_id": f"eq.{self.config.node_id}",
                "status": "eq.queued",
                "expires_at": f"gt.{iso_now()}",
            },
            headers=headers,
            body={"status": "claimed", "claimed_at": iso_now()},
        )
        rows = response.json() or []
        return rows[0] if rows else None

    async def get_session(self, session_id: str) -> Optional[Dict[str, Any]]:
        response = await self.http.get(
            f"{self.base}/cloud_sessions",
            params={"select": "id,node_id,status,expires_at,error,client_seen_at", "id": f"eq.{session_id}", "limit": 1},
            headers=self.headers,
        )
        rows = response.json() or []
        return rows[0] if rows else None

    async def active_sessions(self) -> List[Dict[str, Any]]:
        response = await self.http.get(
            f"{self.base}/cloud_sessions",
            params={
                "select": "id,status,expires_at",
                "node_id": f"eq.{self.config.node_id}",
                "status": "in.(claimed,starting,live)",
            },
            headers=self.headers,
        )
        return response.json() or []

    async def mark_starting(self, session_id: str) -> bool:
        return await self._update_active(
            session_id,
            {"status": "starting"},
            expected="eq.claimed",
        )

    async def mark_live(self, session_id: str, stream_url: str) -> bool:
        expires = utcnow() + timedelta(seconds=self.config.session_ttl_seconds)
        return await self._update_active(
            session_id,
            {
                "status": "live",
                "stream_url": stream_url,
                "started_at": iso_now(),
                "game_ready_at": iso_now(),
                "client_seen_at": iso_now(),
                "expires_at": expires.isoformat().replace("+00:00", "Z"),
                "error": None,
            },
            expected="eq.starting",
        )

    async def extend_live(self, session_id: str, maximum_expires_at: Any) -> None:
        expires = min(utcnow() + timedelta(seconds=self.config.session_ttl_seconds), maximum_expires_at)
        await self._update_active(
            session_id,
            {"expires_at": expires.isoformat().replace("+00:00", "Z")},
            expected="eq.live",
        )

    async def mark_failed(self, session_id: str, error: str) -> None:
        await self._update_active(
            session_id,
            {"status": "failed", "ended_at": iso_now(), "error": error[:500], "stream_url": None},
            expected="in.(queued,claimed,starting,live)",
        )

    async def mark_ended(self, session_id: str, error: Optional[str] = None) -> None:
        body: Dict[str, Any] = {"status": "ended", "ended_at": iso_now(), "stream_url": None}
        if error:
            body["error"] = error[:500]
        await self._update_active(session_id, body, expected="in.(queued,claimed,starting,live)")

    async def _update_active(self, session_id: str, body: Dict[str, Any], expected: str) -> bool:
        headers = dict(self.headers)
        headers["Prefer"] = "return=representation"
        response = await self.http.patch(
            f"{self.base}/cloud_sessions",
            params={
                "select": "id,status,expires_at,error",
                "id": f"eq.{session_id}",
                "node_id": f"eq.{self.config.node_id}",
                "status": expected,
            },
            headers=headers,
            body=body,
        )
        return bool(response.json())

    async def fail_stale_sessions(self, reason: str = "Runner restarted; please start a new session") -> int:
        """Close sessions left live by a previous runner, so capacity cannot leak forever."""
        sessions = await self.active_sessions()
        count = 0
        for session in sessions:
            await self.mark_failed(session["id"], reason)
            count += 1
        return count
