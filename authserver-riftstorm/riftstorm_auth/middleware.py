"""ASGI guard: caps request bodies and adds conservative response headers."""

from __future__ import annotations

from starlette.datastructures import MutableHeaders
from starlette.types import ASGIApp, Message, Receive, Scope, Send

from .errors import error_response

PLAYER_BODY_LIMIT = 8 * 1024
SERVER_BODY_LIMIT = 1024 * 1024
_SERVER_PREFIX = "/api/server/"


class RequestGuardMiddleware:
    def __init__(self, app: ASGIApp) -> None:
        self._app = app

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http":
            await self._app(scope, receive, send)
            return
        guarded_send = _with_response_headers(send)
        limit = SERVER_BODY_LIMIT if scope["path"].startswith(_SERVER_PREFIX) else PLAYER_BODY_LIMIT
        declared = _declared_length(scope)
        if declared is not None and declared > limit:
            await _reject(scope, receive, guarded_send)
            return

        # Buffering up to the limit also covers chunked bodies without Content-Length.
        body = bytearray()
        more_body = True
        while more_body:
            message = await receive()
            if message["type"] != "http.request":
                return
            body.extend(message.get("body", b""))
            if len(body) > limit:
                await _reject(scope, receive, guarded_send)
                return
            more_body = message.get("more_body", False)

        delivered = False

        async def replay() -> Message:
            nonlocal delivered
            if delivered:
                return await receive()
            delivered = True
            return {"type": "http.request", "body": bytes(body), "more_body": False}

        await self._app(scope, replay, guarded_send)


def _declared_length(scope: Scope) -> int | None:
    for name, value in scope["headers"]:
        if name == b"content-length":
            try:
                return int(value)
            except ValueError:
                return None
    return None


async def _reject(scope: Scope, receive: Receive, send: Send) -> None:
    response = error_response(413, "body_too_large", "The request is too large.")
    await response(scope, receive, send)


def _with_response_headers(send: Send) -> Send:
    async def guarded_send(message: Message) -> None:
        if message["type"] == "http.response.start":
            headers = MutableHeaders(scope=message)
            headers.setdefault("Cache-Control", "no-store")
            headers.setdefault("X-Content-Type-Options", "nosniff")
        await send(message)

    return guarded_send
