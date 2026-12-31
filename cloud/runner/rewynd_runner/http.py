"""Small asyncio-friendly HTTP client used by both Supabase and Selkies adapters."""

from __future__ import annotations

import asyncio
import json
import ssl
from dataclasses import dataclass
from typing import Any, Mapping, Optional
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

from .util import sanitize_log_text


@dataclass
class Response:
    status: int
    headers: Mapping[str, str]
    body: bytes

    def json(self) -> Any:
        if not self.body:
            return None
        return json.loads(self.body.decode("utf-8"))


class HTTPRequestError(RuntimeError):
    def __init__(self, method: str, url: str, status: int, detail: str):
        super().__init__(f"{method} {url} failed ({status}): {detail}")
        self.status = status
        self.detail = detail


class HttpClient:
    def __init__(self, timeout: float = 15):
        self.timeout = timeout

    async def request(
        self,
        method: str,
        url: str,
        *,
        params: Optional[Mapping[str, Any]] = None,
        headers: Optional[Mapping[str, str]] = None,
        body: Any = None,
        timeout: Optional[float] = None,
    ) -> Response:
        return await asyncio.to_thread(self.request_sync, method, url, params, headers, body, timeout)

    def request_sync(
        self,
        method: str,
        url: str,
        params: Optional[Mapping[str, Any]] = None,
        headers: Optional[Mapping[str, str]] = None,
        body: Any = None,
        timeout: Optional[float] = None,
    ) -> Response:
        if params:
            query = urlencode(list(params.items()))
            url = f"{url}{'&' if '?' in url else '?'}{query}"
        request_headers = {"Accept": "application/json", "User-Agent": "rewynd-cloud-runner/1.0"}
        if headers:
            request_headers.update(headers)
        payload = None
        if body is not None:
            payload = json.dumps(body, separators=(",", ":")).encode("utf-8")
            request_headers.setdefault("Content-Type", "application/json")
        req = Request(url, data=payload, headers=request_headers, method=method.upper())
        context = ssl.create_default_context() if url.lower().startswith("https:") else None
        try:
            with urlopen(req, timeout=timeout or self.timeout, context=context) as response:
                return Response(response.status, dict(response.headers.items()), response.read())
        except HTTPError as exc:
            # Remote errors may be JSON, HTML or plain text; never include request headers.
            detail = sanitize_log_text(exc.read().decode("utf-8", errors="replace"))
            raise HTTPRequestError(method.upper(), url, exc.code, detail) from exc
        except URLError as exc:
            raise HTTPRequestError(method.upper(), url, 0, sanitize_log_text(exc.reason)) from exc
        except TimeoutError as exc:
            raise HTTPRequestError(method.upper(), url, 0, "request timed out") from exc

    async def get(self, url: str, **kwargs: Any) -> Response:
        return await self.request("GET", url, **kwargs)

    async def post(self, url: str, **kwargs: Any) -> Response:
        return await self.request("POST", url, **kwargs)

    async def patch(self, url: str, **kwargs: Any) -> Response:
        return await self.request("PATCH", url, **kwargs)
