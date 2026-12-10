import os
import secrets
import sqlite3
from contextlib import closing
from pathlib import Path
from typing import Annotated
from uuid import uuid4

from fastapi import Depends, FastAPI, Header, HTTPException
from pydantic import BaseModel, Field

app = FastAPI()


class Score(BaseModel):
    level: int = Field(ge=1, le=6, strict=True)
    score: int = Field(strict=True)
    stars: int = Field(strict=True)


def require_api_key(x_api_key: Annotated[str | None, Header()] = None):
    expected = os.environ.get("API_KEY")
    if not expected or not x_api_key or not secrets.compare_digest(
        x_api_key.encode(), expected.encode()
    ):
        raise HTTPException(status_code=401, detail="Invalid API key")


def database():
    data_dir = Path(os.environ.get("SQLITE_DATA_DIR", "./data"))
    data_dir.mkdir(parents=True, exist_ok=True)
    with closing(sqlite3.connect(data_dir / "game.sqlite3", check_same_thread=False)) as db:
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA foreign_keys = ON")
        db.executescript("""
            CREATE TABLE IF NOT EXISTS players (id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS scores (
                player_id TEXT NOT NULL REFERENCES players(id),
                level INTEGER NOT NULL CHECK (level BETWEEN 1 AND 6),
                score INTEGER NOT NULL,
                stars INTEGER NOT NULL,
                PRIMARY KEY (player_id, level)
            );
        """)
        yield db


Database = Annotated[sqlite3.Connection, Depends(database)]


def require_player(db: sqlite3.Connection, player_id: str):
    if db.execute("SELECT 1 FROM players WHERE id = ?", (player_id,)).fetchone() is None:
        raise HTTPException(status_code=404, detail="Player not found")


@app.get("/health")
def health():
    return {"status": "ok"}


@app.post("/players", status_code=201, dependencies=[Depends(require_api_key)])
def create_player(db: Database):
    player_id = str(uuid4())
    with db:
        db.execute("INSERT INTO players (id) VALUES (?)", (player_id,))
    return {"player_id": player_id}


@app.post("/players/{player_id}/scores", dependencies=[Depends(require_api_key)])
def save_score(player_id: str, result: Score, db: Database):
    require_player(db, player_id)
    with db:
        db.execute("""
            INSERT INTO scores (player_id, level, score, stars) VALUES (?, ?, ?, ?)
            ON CONFLICT (player_id, level) DO UPDATE SET
                score = excluded.score, stars = excluded.stars
            WHERE excluded.score > scores.score
                OR (excluded.score = scores.score AND excluded.stars > scores.stars)
        """, (player_id, result.level, result.score, result.stars))
    return {"status": "ok"}


@app.get("/players/{player_id}/progress", dependencies=[Depends(require_api_key)])
def progress(player_id: str, db: Database):
    require_player(db, player_id)
    rows = db.execute(
        "SELECT level, score, stars FROM scores WHERE player_id = ? ORDER BY level",
        (player_id,),
    )
    return {"levels": [dict(row) for row in rows]}
