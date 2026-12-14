import sqlite3
from uuid import UUID

import pytest
from fastapi.testclient import TestClient

from dashboard_metrics import AzureMetadata
from main import MAX_INT32, MAX_RUN_DURATION_S, app


@pytest.fixture
def client(tmp_path, monkeypatch):
    monkeypatch.setenv("SQLITE_DATA_DIR", str(tmp_path))
    monkeypatch.setenv("API_KEY", "pytest-key")
    with TestClient(app, headers={"X-API-Key": "pytest-key"}) as test_client:
        yield test_client


@pytest.fixture
def player_id(client):
    return client.post("/players").json()["player_id"]


def test_health_without_key():
    with TestClient(app) as client:
        response = client.get("/health")
    assert response.status_code == 200
    assert response.json() == {"status": "ok"}


def test_create_player(client, monkeypatch):
    response = client.post("/players")
    assert response.status_code == 201
    assert UUID(response.json()["player_id"])
    assert response.json()["nickname"] is None
    with TestClient(app) as public:
        assert public.post("/players").status_code == 401
    monkeypatch.delenv("API_KEY")
    assert client.post("/players").status_code == 401


def test_create_player_with_nickname_and_validation(client):
    response = client.post("/players", json={"nickname": "Hau"})
    assert response.status_code == 201
    data = response.json()
    assert UUID(data["player_id"])
    assert data["nickname"] == "Hau"

    stats = client.get(f"/players/{data['player_id']}/stats")
    assert stats.status_code == 200
    assert stats.json()["nickname"] == "Hau"
    assert stats.json()["accuracy"] is None

    assert client.post("/players", json={"nickname": ""}).status_code == 422
    assert client.post("/players", json={"nickname": "a" * 25}).status_code == 422


def test_save_score(client, player_id):
    path = f"/players/{player_id}/scores"
    score = {"level": 6, "score": 100, "stars": 2}
    response = client.post(path, json=score)
    assert response.status_code == 200
    assert response.json() == {"status": "ok"}
    for invalid_level in (0, 7, "1"):
        assert client.post(path, json={**score, "level": invalid_level}).status_code == 422
    assert client.post("/players/unknown/scores", json=score).status_code == 404
    assert client.post(path, json=score, headers={"X-API-Key": "wrong"}).status_code == 401


def test_progress_returns_best_score_per_level(client, player_id):
    path = f"/players/{player_id}"
    assert client.get(f"{path}/progress").json() == {"levels": []}
    for level, score, stars in [(6, 20, 1), (1, 10, 3), (1, 30, 2), (1, 30, 3), (1, 25, 3)]:
        response = client.post(f"{path}/scores", json={
            "level": level, "score": score, "stars": stars,
        })
        assert response.status_code == 200
    response = client.get(f"{path}/progress")
    assert response.status_code == 200
    assert response.json() == {"levels": [
        {"level": 1, "map": 1, "stage": 1, "score": 30, "stars": 3},
        {"level": 6, "map": 1, "stage": 6, "score": 20, "stars": 1},
    ]}
    assert client.get("/players/unknown/progress").status_code == 404
    assert client.get(f"{path}/progress", headers={"X-API-Key": "wrong"}).status_code == 401


def test_runs_accumulate_symbol_stats_and_best_rules(client):
    pid = client.post("/players", json={"nickname": "Khoi"}).json()["player_id"]

    # Loss with high score must NOT update best scores
    loss_payload = {
        "level": 1,
        "won": False,
        "score": 999,
        "stars": 0,
        "duration_s": 42.5,
        "strokes_total": 10,
        "strokes_correct": 6,
        "mistakes": 4,
        "zombies_killed": 5,
        "symbols": {
            "circle": {"correct": 4, "wrong": 1},
            "lightning": {"correct": 2, "wrong": 3},
        },
    }
    r1 = client.post(f"/players/{pid}/runs", json=loss_payload)
    assert r1.status_code == 201
    assert isinstance(r1.json()["run_id"], int)
    assert client.get(f"/players/{pid}/progress").json() == {"levels": []}

    # First win updates best
    win1_payload = {
        "level": 1,
        "won": True,
        "score": 150,
        "stars": 2,
        "duration_s": 60.0,
        "strokes_total": 10,
        "strokes_correct": 9,
        "mistakes": 1,
        "zombies_killed": 12,
        "symbols": {
            "circle": {"correct": 6, "wrong": 0},
            "lightning": {"correct": 3, "wrong": 1},
        },
    }
    r2 = client.post(f"/players/{pid}/runs", json=win1_payload)
    assert r2.status_code == 201
    assert r2.json()["run_id"] > r1.json()["run_id"]

    # Equal score with higher stars updates best
    win2_payload = {
        "level": 1,
        "won": True,
        "score": 150,
        "stars": 3,
        "duration_s": 50.5,
        "strokes_total": 5,
        "strokes_correct": 5,
        "mistakes": 0,
        "zombies_killed": 8,
    }
    r3 = client.post(f"/players/{pid}/runs", json=win2_payload)
    assert r3.status_code == 201

    stats = client.get(f"/players/{pid}/stats")
    assert stats.status_code == 200
    body = stats.json()
    assert body["player_id"] == pid
    assert body["nickname"] == "Khoi"
    assert body["total_runs"] == 3
    assert body["wins"] == 2
    assert body["total_playtime_s"] == pytest.approx(153.0)
    assert body["strokes_total"] == 25
    assert body["strokes_correct"] == 20
    assert body["accuracy"] == pytest.approx(20 / 25)
    assert body["zombies_killed"] == 25
    assert body["best"] == [{"level": 1, "map": 1, "stage": 1, "score": 150, "stars": 3}]
    assert body["symbols"] == [
        {"symbol_id": "circle", "correct": 10, "wrong": 1, "accuracy": pytest.approx(10 / 11)},
        {"symbol_id": "lightning", "correct": 5, "wrong": 4, "accuracy": pytest.approx(5 / 9)},
    ]


def test_runs_validation_and_errors(client, player_id):
    base_run = {
        "level": 2,
        "won": True,
        "score": 100,
        "stars": 2,
        "duration_s": 30.0,
        "strokes_total": 10,
        "strokes_correct": 8,
        "mistakes": 2,
        "zombies_killed": 7,
    }

    # strokes_correct > strokes_total -> 422
    assert client.post(
        f"/players/{player_id}/runs",
        json={**base_run, "strokes_total": 5, "strokes_correct": 6},
    ).status_code == 422

    # level 0 and level 7 -> 422
    for invalid_level in (0, 7):
        assert client.post(
            f"/players/{player_id}/runs",
            json={**base_run, "level": invalid_level},
        ).status_code == 422

    # Invalid symbol_id (non-letters or too long) -> 422
    assert client.post(
        f"/players/{player_id}/runs",
        json={**base_run, "symbols": {"bad_1": {"correct": 1, "wrong": 0}}},
    ).status_code == 422
    assert client.post(
        f"/players/{player_id}/runs",
        json={**base_run, "symbols": {"a" * 17: {"correct": 1, "wrong": 0}}},
    ).status_code == 422

    # More than 32 symbols -> 422
    too_many = {f"sym{chr(65 + (i % 26))}{chr(97 + (i // 26))}": {"correct": 1, "wrong": 0} for i in range(33)}
    assert client.post(
        f"/players/{player_id}/runs",
        json={**base_run, "symbols": too_many},
    ).status_code == 422

    # Unknown player -> 404
    assert client.post("/players/unknown/runs", json=base_run).status_code == 404
    assert client.get("/players/unknown/stats").status_code == 404

    # Missing/wrong API key -> 401
    with TestClient(app) as public:
        assert public.post(f"/players/{player_id}/runs", json=base_run).status_code == 401
        assert public.get(f"/players/{player_id}/stats").status_code == 401
        assert public.get("/stats/overview").status_code == 401


def test_stats_overview_aggregates_and_sorts_symbols(client):
    p1 = client.post("/players", json={"nickname": "Alice"}).json()["player_id"]
    p2 = client.post("/players").json()["player_id"]

    client.post(f"/players/{p1}/runs", json={
        "level": 1,
        "won": True,
        "score": 200,
        "stars": 3,
        "duration_s": 40.0,
        "strokes_total": 10,
        "strokes_correct": 8,
        "mistakes": 2,
        "zombies_killed": 10,
        "symbols": {
            "circle": {"correct": 5, "wrong": 0},     # 1.0
            "triangle": {"correct": 1, "wrong": 3},   # 0.25
        },
    })
    client.post(f"/players/{p2}/runs", json={
        "level": 6,
        "won": False,
        "score": 50,
        "stars": 0,
        "duration_s": 20.0,
        "strokes_total": 10,
        "strokes_correct": 4,
        "mistakes": 6,
        "zombies_killed": 3,
        "symbols": {
            "square": {"correct": 2, "wrong": 2},     # 0.5
            "triangle": {"correct": 1, "wrong": 1},   # combined 2/6 = 0.333...
        },
    })

    response = client.get("/stats/overview")
    assert response.status_code == 200
    body = response.json()
    assert body["players"] == 2
    assert body["runs"] == 2
    assert body["wins"] == 1
    assert body["accuracy"] == pytest.approx(12 / 20)
    assert body["symbols"] == [
        {"symbol_id": "triangle", "correct": 2, "wrong": 4, "accuracy": pytest.approx(2 / 6)},
        {"symbol_id": "square", "correct": 2, "wrong": 2, "accuracy": pytest.approx(0.5)},
        {"symbol_id": "circle", "correct": 5, "wrong": 0, "accuracy": pytest.approx(1.0)},
    ]


def test_legacy_database_migrates_safely(tmp_path, monkeypatch):
    # Create an old-schema SQLite DB with scores and runs keyed by level
    db_file = tmp_path / "game.sqlite3"
    with sqlite3.connect(db_file) as conn:
        conn.executescript("""
            CREATE TABLE players (id TEXT PRIMARY KEY);
            CREATE TABLE scores (
                player_id TEXT NOT NULL REFERENCES players(id),
                level INTEGER NOT NULL CHECK (level BETWEEN 1 AND 6),
                score INTEGER NOT NULL,
                stars INTEGER NOT NULL,
                PRIMARY KEY (player_id, level)
            );
            CREATE TABLE runs (
                id INTEGER PRIMARY KEY AUTOINCREMENT, player_id TEXT NOT NULL REFERENCES players(id),
                level INTEGER NOT NULL CHECK (level BETWEEN 1 AND 6),
                won INTEGER NOT NULL, score INTEGER NOT NULL, stars INTEGER NOT NULL,
                duration_s REAL NOT NULL, strokes_total INTEGER NOT NULL,
                strokes_correct INTEGER NOT NULL, mistakes INTEGER NOT NULL,
                zombies_killed INTEGER NOT NULL, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            INSERT INTO players (id) VALUES ('legacy-player');
            INSERT INTO runs (player_id, level, won, score, stars, duration_s,
                              strokes_total, strokes_correct, mistakes, zombies_killed)
            VALUES ('legacy-player', 3, 1, 500, 3, 10, 2, 1, 1, 4);
            INSERT INTO scores (player_id, level, score, stars) VALUES ('legacy-player', 3, 500, 3);
        """)

    monkeypatch.setenv("SQLITE_DATA_DIR", str(tmp_path))
    monkeypatch.setenv("API_KEY", "pytest-key")
    with TestClient(app, headers={"X-API-Key": "pytest-key"}) as client:
        with sqlite3.connect(db_file) as conn:
            assert conn.execute("SELECT id, map, stage, level FROM runs").fetchall() == [(1, 1, 3, 3)]
            assert conn.execute("PRAGMA foreign_key_check").fetchall() == []

        # Old progress still readable
        prog = client.get("/players/legacy-player/progress")
        assert prog.status_code == 200
        assert prog.json() == {"levels": [{"level": 3, "map": 1, "stage": 3, "score": 500, "stars": 3}]}

        # New stats endpoint works on migrated player (nickname is None)
        stats = client.get("/players/legacy-player/stats")
        assert stats.status_code == 200
        assert stats.json() == {
            "player_id": "legacy-player",
            "nickname": None,
            "total_runs": 1,
            "wins": 1,
            "total_playtime_s": 10.0,
            "strokes_total": 2,
            "strokes_correct": 1,
            "accuracy": 0.5,
            "zombies_killed": 4,
            "best": [{"level": 3, "map": 1, "stage": 3, "score": 500, "stars": 3}],
            "symbols": [],
        }

        # Creating a new player with nickname works on the migrated DB
        created = client.post("/players", json={"nickname": "NewPlayer"})
        assert created.status_code == 201
        assert created.json()["nickname"] == "NewPlayer"


@pytest.mark.parametrize(("endpoint", "status"), [("scores", 200), ("runs", 201)])
def test_explicit_map_and_stage(client, player_id, endpoint, status):
    path = f"/players/{player_id}/{endpoint}"
    result = {
        "won": True, "score": 99, "stars": 2, "duration_s": 10.0,
        "strokes_total": 2, "strokes_correct": 2, "mistakes": 0, "zombies_killed": 1,
    }
    for fields in ({}, {"map": 1}, {"stage": 1}, {"level": 1, "map": 2},
                   {"map": 0, "stage": 1}, {"map": 6, "stage": 1},
                   {"map": 1, "stage": 7}, {"map": "1", "stage": 1},
                   {"map": 1, "stage": None}):
        assert client.post(path, json={**result, **fields}).status_code == 422
    assert client.post(path, json={**result, "level": 6}).status_code == status
    assert client.post(path, json={**result, "map": 5, "stage": 6, "level": 30}).status_code == status
    expected = [
        {"map": 1, "stage": 6, "level": 6, "score": 99, "stars": 2},
        {"map": 5, "stage": 6, "level": 30, "score": 99, "stars": 2},
    ]
    assert client.get(f"/players/{player_id}/progress").json()["levels"] == expected
    assert client.get(f"/players/{player_id}/stats").json()["best"] == expected


@pytest.fixture
def run_payload():
    return {
        "map": 1, "stage": 1, "won": True, "score": 20, "stars": 1,
        "duration_s": 5.0, "strokes_total": 2, "strokes_correct": 1,
        "mistakes": 1, "zombies_killed": 1,
    }


@pytest.mark.parametrize("headers", [{}, {"X-API-Key": "wrong"}], ids=["absent", "wrong"])
def test_auth_required_before_write_or_stats(client, player_id, run_payload, headers):
    prefix = f"/players/{player_id}"
    requests = [
        ("POST", "/players", {}),
        ("POST", f"{prefix}/scores", {"level": 1, "score": 0, "stars": 0}),
        ("POST", f"{prefix}/runs", run_payload),
        ("GET", f"{prefix}/stats", None),
        ("GET", "/stats/overview", None),
    ]
    for method, path, payload in requests:
        request = client.build_request(method, path, json=payload)
        request.headers.pop("X-API-Key", None)
        request.headers.update(headers)
        assert client.send(request).status_code == 401, path


def test_health_without_server_or_client_key(client, monkeypatch):
    monkeypatch.delenv("API_KEY")
    request = client.build_request("GET", "/health")
    request.headers.pop("X-API-Key")
    response = client.send(request)
    assert response.status_code == 200
    assert response.json() == {"status": "ok"}


@pytest.mark.parametrize(("field", "value"), [
    ("won", "true"), ("score", "20"), ("duration_s", "5"),
    ("score", -1), ("stars", -1), ("stars", 4), ("duration_s", -0.1),
    ("strokes_total", -1), ("strokes_correct", -1),
    ("mistakes", -1), ("zombies_killed", -1),
])
def test_reject_invalid_run_fields(client, player_id, run_payload, field, value):
    assert client.post(f"/players/{player_id}/runs", json={
        **run_payload, field: value,
    }).status_code == 422


def test_missing_required_fields(client, player_id, run_payload):
    prefix = f"/players/{player_id}"
    del run_payload["duration_s"]
    assert client.post(f"{prefix}/runs", json=run_payload).status_code == 422
    assert client.post(f"{prefix}/scores", json={"level": 1, "score": 0}).status_code == 422
    assert client.post("/players", json={"nickname": 42}).status_code == 422


def test_run_zero_and_large_sqlite_integer_boundaries(client, player_id, run_payload):
    prefix = f"/players/{player_id}"
    zero = dict.fromkeys(("score", "stars", "duration_s", "strokes_total",
                          "strokes_correct", "mistakes", "zombies_killed"), 0)
    assert client.post(f"{prefix}/runs", json={**run_payload, **zero}).status_code == 201
    large = MAX_INT32
    assert client.post(f"{prefix}/runs", json={
        **run_payload, "score": large, "stars": 3,
    }).status_code == 201
    assert client.get(f"{prefix}/progress").json()["levels"][0]["score"] == large
    assert client.post(f"{prefix}/runs", json={**run_payload, "score": large + 1}).status_code == 422


def test_scores_should_reject_negative_score(client, player_id):
    assert client.post(f"/players/{player_id}/scores", json={
        "level": 1, "score": -1, "stars": 0,
    }).status_code == 422


@pytest.mark.parametrize("score", [MAX_INT32 + 1, 1 << 63])
def test_runs_should_reject_scores_above_sqlite_limit(client, player_id, run_payload, score):
    assert client.post(f"/players/{player_id}/runs", json={
        **run_payload, "score": score,
    }).status_code == 422


@pytest.mark.parametrize("stars", [-1, 4])
def test_scores_reject_invalid_stars(client, player_id, stars):
    assert client.post(f"/players/{player_id}/scores", json={
        "level": 1, "score": 0, "stars": stars,
    }).status_code == 422


def test_scores_accept_maximum_score(client, player_id):
    path = f"/players/{player_id}"
    payload = {"level": 1, "score": MAX_INT32, "stars": 3}
    assert client.post(f"{path}/scores", json=payload).status_code == 200
    assert client.get(f"{path}/progress").json()["levels"][0]["score"] == MAX_INT32
    assert client.post(f"{path}/scores", json={**payload, "score": MAX_INT32 + 1}).status_code == 422


def test_run_duration_boundary(client, player_id, run_payload):
    path = f"/players/{player_id}/runs"
    assert client.post(path, json={**run_payload, "duration_s": MAX_RUN_DURATION_S}).status_code == 201
    assert client.post(path, json={**run_payload, "duration_s": MAX_RUN_DURATION_S + 0.001}).status_code == 422


@pytest.mark.parametrize("field", ["strokes_total", "strokes_correct", "mistakes", "zombies_killed"])
def test_run_counters_reject_values_above_maximum(client, player_id, run_payload, field):
    payload = {**run_payload, "strokes_total": MAX_INT32, field: MAX_INT32 + 1}
    response = client.post(f"/players/{player_id}/runs", json=payload)
    assert response.status_code == 422
    assert response.json()["detail"][0]["loc"] == ["body", field]


@pytest.mark.parametrize("field", ["correct", "wrong"])
def test_symbol_counters_reject_values_above_maximum(client, player_id, run_payload, field):
    payload = {**run_payload, "symbols": {"circle": {"correct": 0, "wrong": 0, field: MAX_INT32 + 1}}}
    assert client.post(f"/players/{player_id}/runs", json=payload).status_code == 422


def test_stats_aggregate_beyond_int32(client, player_id, run_payload):
    path = f"/players/{player_id}"
    payload = {
        **run_payload,
        "strokes_total": MAX_INT32,
        "strokes_correct": MAX_INT32,
        "mistakes": MAX_INT32,
        "zombies_killed": MAX_INT32,
        "symbols": {"circle": {"correct": MAX_INT32, "wrong": MAX_INT32}},
    }
    for _ in range(2):
        assert client.post(f"{path}/runs", json=payload).status_code == 201
    stats = client.get(f"{path}/stats").json()
    assert stats["strokes_total"] == stats["strokes_correct"] == stats["zombies_killed"] == 2 * MAX_INT32
    overview = client.get("/stats/overview").json()
    assert overview["accuracy"] == 1.0
    for body in (stats, overview):
        assert body["symbols"] == [
            {"symbol_id": "circle", "correct": 2 * MAX_INT32, "wrong": 2 * MAX_INT32, "accuracy": 0.5},
        ]


def test_duplicate_run_requests_are_counted_separately(client, player_id, run_payload):
    prefix = f"/players/{player_id}"
    run_payload["symbols"] = {"circle": {"correct": 1, "wrong": 0}}
    first = client.post(f"{prefix}/runs", json=run_payload)
    second = client.post(f"{prefix}/runs", json=run_payload)
    assert (first.status_code, second.status_code) == (201, 201)
    assert second.json()["run_id"] > first.json()["run_id"]
    stats = client.get(f"{prefix}/stats").json()
    assert stats["total_runs"] == stats["wins"] == 2
    assert len(stats["best"]) == 1
    assert stats["symbols"][0]["correct"] == 2


def test_empty_database_overview(client):
    response = client.get("/stats/overview")
    assert response.status_code == 200
    assert response.json() == {
        "players": 0, "runs": 0, "wins": 0, "accuracy": None, "symbols": [],
    }


def test_dashboard_is_public_and_does_not_embed_key(client):
    with TestClient(app) as public:
        response = public.get("/dashboard")
    assert response.status_code == 200
    assert response.headers["content-type"].startswith("text/html")
    assert response.headers["cache-control"] == "no-store"
    assert response.headers["x-robots-tag"] == "noindex"
    assert "Cloud Console" in response.text
    assert "pytest-key" not in response.text


def test_dashboard_declares_lane_commands_excluded_from_symbol_accuracy(client):
    with TestClient(app) as public:
        response = public.get("/dashboard")
    assert response.status_code == 200
    assert 'const LANE_COMMAND_SYMBOLS = new Set(["two", "three", "four", "five", "six"]);' in response.text
    assert "10 ký hiệu thấp nhất, không tính lệnh đổi làn 2–6" in response.text
    assert "pytest-key" not in response.text


@pytest.mark.parametrize("path", ["/admin/system", "/admin/levels", "/admin/runs/recent"])
def test_admin_requires_api_key(client, path):
    with TestClient(app) as public:
        assert public.get(path).status_code == 401


def test_admin_system(monkeypatch, client):
    monkeypatch.setenv("AZURE_IMDS", "0")
    monkeypatch.setattr("main.azure_metadata", AzureMetadata())
    response = client.get("/admin/system", headers={"Host": "cloud.example.test"})
    assert response.status_code == 200
    data = response.json()
    assert data["host"] == "cloud.example.test"
    assert data["azure"]["available"] is False
    assert "AZURE_IMDS=0" in data["azure"]["reason"]
    assert set(data["disk"]) == {"total", "used", "free"}
    assert data["sqlite_bytes"] > 0
    assert len(data["requests"]["per_minute"]) == 30
    assert set(data["requests"]["status"]) == {"2xx", "4xx", "5xx"}


def test_admin_game_data_and_request_privacy(monkeypatch, client):
    monkeypatch.setenv("AZURE_IMDS", "0")
    monkeypatch.setattr("main.azure_metadata", AzureMetadata())
    # The middleware already holds its metrics instance. Evict earlier recent entries
    # through ordinary traffic to exercise the same fixed bound used in production.
    pid = client.post("/players", json={"nickname": "<b>Hậu</b>"}).json()["player_id"]
    payload = {
        "map": 3, "stage": 5, "won": True, "score": 150, "stars": 2,
        "duration_s": 42.56, "strokes_total": 10, "strokes_correct": 6,
        "mistakes": 4, "zombies_killed": 5,
    }
    query_marker = "sensitive-query-marker"
    for _ in range(26):
        assert client.get(f"/unmatched/{pid}?q={query_marker}").status_code == 404
    assert client.post(f"/players/{pid}/runs?q={query_marker}", json=payload).status_code == 201
    assert client.get("/health").status_code == 200
    assert client.get("/dashboard").status_code == 200

    response = client.get("/admin/levels")
    assert response.status_code == 200
    assert response.json() == {"levels": [
        {"map": 3, "stage": 5, "runs": 1, "wins": 1, "average_duration_s": 42.6},
    ]}
    response = client.get("/admin/runs/recent", params={"limit": 1})
    assert response.status_code == 200
    run, = response.json()["runs"]
    assert run == {
        "created_at": run["created_at"], "nickname": "<b>Hậu</b>", "player_id": pid[:8],
        "map": 3, "stage": 5, "won": True, "score": 150, "stars": 2, "duration_s": 42.56,
        "strokes_correct": 6, "strokes_total": 10, "zombies_killed": 5,
    }
    assert client.get("/admin/runs/recent").json() == response.json()
    assert client.get("/admin/runs/recent?limit=0").status_code == 422
    assert client.get("/admin/runs/recent?limit=51").status_code == 422

    response = client.get("/admin/system")
    assert response.status_code == 200
    assert pid not in response.text
    assert query_marker not in response.text
    assert "pytest-key" not in response.text
    metrics = response.json()["requests"]
    assert len(metrics["recent"]) == 25
    assert metrics["recent"][0]["route"] == "/players/{player_id}/runs"
    assert metrics["recent"][0]["status"] == 201
    assert all(entry["route"] == "(không khớp)" for entry in metrics["recent"][1:])
    assert metrics["status"]["4xx"] >= 28
    assert any(item["route"] == "(không khớp)" for item in metrics["top_routes"])


def test_azure_metadata_filters_and_caches(monkeypatch):
    monkeypatch.delenv("AZURE_IMDS", raising=False)
    calls = []

    class FakeResponse:
        status = 200

        def read(self, size):
            return b'{"name":"game","zone":"1","vmId":"private","subscriptionId":"private","ip":"private"}'

    class FakeConnection:
        def __init__(self, host, timeout):
            calls.append((host, timeout))

        def request(self, method, path, headers):
            calls.append((method, path, headers))

        def getresponse(self):
            return FakeResponse()

        def close(self):
            pass

    monkeypatch.setattr("dashboard_metrics.HTTPConnection", FakeConnection)
    azure = AzureMetadata()
    assert azure.get() == {"available": True, "name": "game", "zone": "1"}
    assert azure.get() == {"available": True, "name": "game", "zone": "1"}
    monkeypatch.setenv("AZURE_IMDS", "0")
    assert azure.get()["available"] is False
    assert calls == [
        ("169.254.169.254", 1.5),
        ("GET", "/metadata/instance/compute?api-version=2021-02-01&format=json", {"Metadata": "true"}),
    ]
