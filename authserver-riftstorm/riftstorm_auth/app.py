"""Application factory: wires configuration, storage, routes and middleware."""

from __future__ import annotations

import time
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager

from fastapi import FastAPI
from starlette.middleware.cors import CORSMiddleware

from . import __version__
from .accounts import AccountStore
from .characters import CharacterStore
from .config import Settings
from .database import Database
from .deps import Services
from .errors import install_error_handlers
from .middleware import RequestGuardMiddleware
from .passwords import PasswordHasher
from .presence import PresenceStore
from .ratelimit import Clock, LoginRateLimiter
from .routes_player import router as player_router
from .routes_public import router as public_router
from .routes_server import router as server_router
from .sessions import SessionStore


def create_app(
    settings: Settings, clock: Clock = time.time, hasher: PasswordHasher | None = None
) -> FastAPI:
    db = Database(settings.db_path)
    hasher = hasher or PasswordHasher()

    @asynccontextmanager
    async def lifespan(app: FastAPI) -> AsyncIterator[None]:
        yield
        db.close()

    # The interactive API pages exist only in development mode.
    app = FastAPI(
        title="Riftstorm account service",
        version=__version__,
        lifespan=lifespan,
        docs_url="/docs" if settings.dev_mode else None,
        redoc_url=None,
        openapi_url="/openapi.json" if settings.dev_mode else None,
    )
    app.state.services = Services(
        settings=settings,
        clock=clock,
        db=db,
        hasher=hasher,
        limiter=LoginRateLimiter(clock),
        accounts=AccountStore(db),
        sessions=SessionStore(db),
        characters=CharacterStore(db),
        presence=PresenceStore(db, settings.presence_ttl_seconds),
        decoy_password_hash=hasher.hash("decoy"),
    )
    install_error_handlers(app)
    app.include_router(public_router)
    app.include_router(player_router)
    app.include_router(server_router)

    # Added last = outermost, so even the guard's 413 answers carry the CORS headers.
    app.add_middleware(RequestGuardMiddleware)
    if settings.cors_origins:
        app.add_middleware(
            CORSMiddleware,
            allow_origins=list(settings.cors_origins),
            allow_methods=["GET", "POST", "DELETE"],
            allow_headers=["Authorization", "Content-Type"],
            max_age=600,
        )
    return app
