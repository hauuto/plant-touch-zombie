from uuid import UUID

import pytest
from fastapi.testclient import TestClient

from main import app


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
    with TestClient(app) as public:
        assert public.post("/players").status_code == 401
    monkeypatch.delenv("API_KEY")
    assert client.post("/players").status_code == 401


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
    for level, score, stars in [(6, 20, 1), (1, 10, 3), (1, 30, 2), (1, 30, 3), (1, 25, 4)]:
        response = client.post(f"{path}/scores", json={
            "level": level, "score": score, "stars": stars,
        })
        assert response.status_code == 200
    response = client.get(f"{path}/progress")
    assert response.status_code == 200
    assert response.json() == {"levels": [
        {"level": 1, "score": 30, "stars": 3},
        {"level": 6, "score": 20, "stars": 1},
    ]}
    assert client.get("/players/unknown/progress").status_code == 404
    assert client.get(f"{path}/progress", headers={"X-API-Key": "wrong"}).status_code == 401
