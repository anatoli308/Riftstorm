"""Public routes: population, online list and health check."""

from __future__ import annotations

from fastapi import APIRouter

from . import __version__
from .deps import CurrentAccount, ServicesDep
from .models import Health, OnlinePlayerInfo, OnlineResponse, ServerStatus, StatusResponse

router = APIRouter()


@router.get("/api/status")
def status(services: ServicesDep) -> StatusResponse:
    populations = services.presence.server_populations(services.clock())
    return StatusResponse(
        online=sum(population.players for population in populations),
        servers=[
            ServerStatus(name=population.name, players=population.players)
            for population in populations
        ],
        version=__version__,
    )


@router.get("/api/online")
def online(account: CurrentAccount, services: ServicesDep) -> OnlineResponse:
    players = services.presence.list_online(services.clock())
    return OnlineResponse(
        players=[
            OnlinePlayerInfo(name=player.name, level=player.level, map=player.map, server=player.server)
            for player in players
        ]
    )


@router.get("/healthz")
def healthz() -> Health:
    return Health(ok=True)
