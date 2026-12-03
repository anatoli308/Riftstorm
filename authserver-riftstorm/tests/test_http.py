from __future__ import annotations

from support import Api, AppFactory

ORIGIN = "https://play.example.com"


def test_healthz(api: Api) -> None:
    response = api.client.get("/healthz")

    assert response.status_code == 200
    assert response.json() == {"ok": True}


def test_no_cors_headers_by_default(api: Api) -> None:
    response = api.client.get("/api/status", headers={"Origin": ORIGIN})

    assert response.status_code == 200
    assert "access-control-allow-origin" not in response.headers


def test_cors_header_only_for_a_configured_origin(make_app: AppFactory) -> None:
    api = Api(make_app(RIFTSTORM_AUTH_CORS_ORIGINS=f"{ORIGIN}, http://localhost:8080"))

    allowed = api.client.get("/api/status", headers={"Origin": ORIGIN})
    foreign = api.client.get("/api/status", headers={"Origin": "https://evil.example.com"})
    no_origin = api.client.get("/api/status")

    assert allowed.headers["access-control-allow-origin"] == ORIGIN
    assert "access-control-allow-origin" not in foreign.headers
    assert "access-control-allow-origin" not in no_origin.headers
    assert "access-control-allow-credentials" not in allowed.headers


def test_cors_preflight_for_the_browser_client(make_app: AppFactory) -> None:
    api = Api(make_app(RIFTSTORM_AUTH_CORS_ORIGINS=ORIGIN))
    preflight = {
        "Access-Control-Request-Method": "POST",
        "Access-Control-Request-Headers": "authorization,content-type",
    }

    allowed = api.client.options("/api/characters", headers={"Origin": ORIGIN} | preflight)
    foreign = api.client.options(
        "/api/characters", headers={"Origin": "https://evil.example.com"} | preflight
    )

    assert allowed.status_code == 200
    assert allowed.headers["access-control-allow-origin"] == ORIGIN
    assert foreign.status_code == 400
    assert "access-control-allow-origin" not in foreign.headers


def test_cors_headers_also_on_errors(make_app: AppFactory) -> None:
    api = Api(make_app(RIFTSTORM_AUTH_CORS_ORIGINS=ORIGIN))

    unauthorized = api.client.get("/api/characters", headers={"Origin": ORIGIN})
    too_large = api.client.post(
        "/api/login", content=b"x" * 9000, headers={"Origin": ORIGIN}
    )

    assert unauthorized.status_code == 401
    assert unauthorized.headers["access-control-allow-origin"] == ORIGIN
    assert too_large.status_code == 413
    assert too_large.headers["access-control-allow-origin"] == ORIGIN


def test_player_request_bodies_are_limited(api: Api) -> None:
    response = api.register("Alice", "x" * 9000)

    assert response.status_code == 413
    assert response.json() == {"error": "body_too_large", "message": "The request is too large."}


def test_chunked_bodies_are_limited_too(api: Api) -> None:
    def chunks() -> object:
        for _ in range(20):
            yield b"x" * 1000

    response = api.client.post("/api/login", content=chunks())  # type: ignore[arg-type]

    assert response.status_code == 413


def test_errors_are_json_with_code_and_message(api: Api) -> None:
    not_found = api.client.get("/api/nothing")
    wrong_method = api.client.put("/api/login")
    invalid_json = api.client.post(
        "/api/login", content=b"{not json", headers={"Content-Type": "application/json"}
    )
    missing_fields = api.client.post("/api/login", json={})

    assert (not_found.status_code, not_found.json()["error"]) == (404, "not_found")
    assert (wrong_method.status_code, wrong_method.json()["error"]) == (405, "method_not_allowed")
    assert (invalid_json.status_code, invalid_json.json()["error"]) == (422, "invalid_request")
    assert (missing_fields.status_code, missing_fields.json()["error"]) == (422, "invalid_request")
    for response in (not_found, wrong_method, invalid_json, missing_fields):
        assert set(response.json()) == {"error", "message"}


def test_responses_are_not_cacheable(api: Api) -> None:
    api.register("Alice")

    response = api.login("Alice")

    assert response.headers["cache-control"] == "no-store"
    assert response.headers["x-content-type-options"] == "nosniff"


def test_api_pages_exist_only_in_dev_mode(api: Api, make_app: AppFactory) -> None:
    dev = Api(make_app(RIFTSTORM_AUTH_DEV="1"))

    assert api.client.get("/docs").status_code == 404
    assert api.client.get("/openapi.json").status_code == 404
    assert dev.client.get("/openapi.json").status_code == 200


def test_the_api_has_exactly_the_documented_routes(make_app: AppFactory) -> None:
    dev = Api(make_app(RIFTSTORM_AUTH_DEV="1"))

    paths = dev.client.get("/openapi.json").json()["paths"]

    # In particular there is no HTTP route for GM levels or other administration.
    assert {f"{method.upper()} {path}" for path, item in paths.items() for method in item} == {
        "POST /api/register",
        "POST /api/login",
        "POST /api/logout",
        "GET /api/characters",
        "POST /api/characters",
        "DELETE /api/characters/{character_id}",
        "POST /api/server/join",
        "PUT /api/server/characters/{character_id}/state",
        "POST /api/server/leave",
        "POST /api/server/presence",
        "GET /api/status",
        "GET /api/online",
        "GET /healthz",
    }
