import os
import re
import secrets
import sqlite3
from contextlib import asynccontextmanager, closing, contextmanager
from pathlib import Path
from typing import Annotated
from uuid import uuid4

from fastapi import Body, Depends, FastAPI, Header, HTTPException, Query, Request, Response
from fastapi.responses import FileResponse
from pydantic import BaseModel, Field, field_validator, model_validator

from dashboard_metrics import AzureMetadata, RequestMetrics, RequestMetricsMiddleware, system_snapshot

MAX_MAP = 5
MAX_STAGE = 6
MAX_INT32 = 2_147_483_647
MAX_RUN_DURATION_S = 86_400.0
SYMBOL_ID_PATTERN = re.compile(r"^[A-Za-z]{1,16}$")
MAX_SYMBOLS_PER_RUN = 32

@asynccontextmanager
async def lifespan(_app: FastAPI):
    with contextmanager(database)() as db:
        initialize_database(db)
    yield


app = FastAPI(lifespan=lifespan)
request_metrics = RequestMetrics()
azure_metadata = AzureMetadata()
app.add_middleware(RequestMetricsMiddleware, metrics=request_metrics)


class CreatePlayer(BaseModel):
    nickname: str | None = Field(default=None, min_length=1, max_length=24, strict=True)


class StageRequest(BaseModel):
    level: int | None = Field(default=None, ge=1, le=MAX_STAGE, strict=True)
    map: int | None = Field(default=None, ge=1, le=MAX_MAP, strict=True)
    stage: int | None = Field(default=None, ge=1, le=MAX_STAGE, strict=True)

    @model_validator(mode="before")
    @classmethod
    def resolve_stage(cls, data):
        if not isinstance(data, dict):
            return data
        if "map" in data or "stage" in data:
            if data.get("map") is None or data.get("stage") is None:
                raise ValueError("map and stage must be supplied together")
            return {key: value for key, value in data.items() if key != "level"}
        if data.get("level") is None:
            raise ValueError("Supply map and stage or legacy level")
        return {**data, "map": 1, "stage": data["level"]}


class Score(StageRequest):
    score: int = Field(ge=0, le=MAX_INT32, strict=True)
    stars: int = Field(ge=0, le=3, strict=True)


class SymbolCount(BaseModel):
    correct: int = Field(ge=0, le=MAX_INT32, strict=True)
    wrong: int = Field(ge=0, le=MAX_INT32, strict=True)


class RunCreate(StageRequest):
    won: bool = Field(strict=True)
    score: int = Field(ge=0, le=MAX_INT32, strict=True)
    stars: int = Field(ge=0, le=3, strict=True)
    duration_s: float = Field(ge=0, le=MAX_RUN_DURATION_S, allow_inf_nan=False, strict=True)
    strokes_total: int = Field(ge=0, le=MAX_INT32, strict=True)
    strokes_correct: int = Field(ge=0, le=MAX_INT32, strict=True)
    mistakes: int = Field(ge=0, le=MAX_INT32, strict=True)
    zombies_killed: int = Field(ge=0, le=MAX_INT32, strict=True)
    symbols: dict[str, SymbolCount] | None = None

    @field_validator("symbols")
    @classmethod
    def validate_symbols(
        cls, value: dict[str, SymbolCount] | None
    ) -> dict[str, SymbolCount] | None:
        if value is None:
            return None
        if len(value) > MAX_SYMBOLS_PER_RUN:
            raise ValueError(f"At most {MAX_SYMBOLS_PER_RUN} symbols are allowed")
        for symbol_id in value:
            if not SYMBOL_ID_PATTERN.fullmatch(symbol_id):
                raise ValueError(f"Invalid symbol_id: {symbol_id!r}")
        return value

    @model_validator(mode="after")
    def validate_strokes(self) -> "RunCreate":
        if self.strokes_correct > self.strokes_total:
            raise ValueError("strokes_correct cannot exceed strokes_total")
        return self


def require_api_key(x_api_key: Annotated[str | None, Header()] = None):
    expected = os.environ.get("API_KEY")
    if not expected or not x_api_key or not secrets.compare_digest(
        x_api_key.encode(), expected.encode()
    ):
        raise HTTPException(status_code=401, detail="Invalid API key")


def sqlite_data_dir() -> Path:
    return Path(os.environ.get("SQLITE_DATA_DIR", "./data"))


def database():
    data_dir = sqlite_data_dir()
    data_dir.mkdir(parents=True, exist_ok=True)
    with closing(sqlite3.connect(data_dir / "game.sqlite3", check_same_thread=False)) as db:
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA foreign_keys = ON")
        yield db


SCORES_SCHEMA = f"""
    CREATE TABLE IF NOT EXISTS scores (
        player_id TEXT NOT NULL REFERENCES players(id),
        map INTEGER NOT NULL CHECK (map BETWEEN 1 AND {MAX_MAP}),
        stage INTEGER NOT NULL CHECK (stage BETWEEN 1 AND {MAX_STAGE}),
        score INTEGER NOT NULL,
        stars INTEGER NOT NULL,
        PRIMARY KEY (player_id, map, stage)
    )
"""


def initialize_database(db: sqlite3.Connection) -> None:
    with db:
        # Serialize startup migrations across workers and roll back schema and data together.
        db.executescript(f"""
        BEGIN IMMEDIATE;
        CREATE TABLE IF NOT EXISTS players (
            id TEXT PRIMARY KEY,
            nickname TEXT
        );
        {SCORES_SCHEMA};
        CREATE TABLE IF NOT EXISTS runs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            player_id TEXT NOT NULL REFERENCES players(id),
            level INTEGER NOT NULL CHECK (level BETWEEN 1 AND {MAX_STAGE}),
            map INTEGER NOT NULL CHECK (map BETWEEN 1 AND {MAX_MAP}),
            stage INTEGER NOT NULL CHECK (stage BETWEEN 1 AND {MAX_STAGE}),
            won INTEGER NOT NULL CHECK (won IN (0, 1)),
            score INTEGER NOT NULL CHECK (score >= 0),
            stars INTEGER NOT NULL CHECK (stars BETWEEN 0 AND 3),
            duration_s REAL NOT NULL CHECK (duration_s >= 0),
            strokes_total INTEGER NOT NULL CHECK (strokes_total >= 0),
            strokes_correct INTEGER NOT NULL CHECK (strokes_correct >= 0),
            mistakes INTEGER NOT NULL CHECK (mistakes >= 0),
            zombies_killed INTEGER NOT NULL CHECK (zombies_killed >= 0),
            created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        CREATE TABLE IF NOT EXISTS symbol_stats (
            player_id TEXT NOT NULL REFERENCES players(id),
            symbol_id TEXT NOT NULL,
            correct INTEGER NOT NULL DEFAULT 0 CHECK (correct >= 0),
            wrong INTEGER NOT NULL DEFAULT 0 CHECK (wrong >= 0),
            PRIMARY KEY (player_id, symbol_id)
        );
        """)
        player_columns = {row["name"] for row in db.execute("PRAGMA table_info(players)")}
        if "nickname" not in player_columns:
            db.execute("ALTER TABLE players ADD COLUMN nickname TEXT")

        score_columns = {row["name"] for row in db.execute("PRAGMA table_info(scores)")}
        if "map" not in score_columns:
            db.execute("ALTER TABLE scores RENAME TO scores_legacy")
            db.execute(SCORES_SCHEMA)
            db.execute("""
                INSERT INTO scores (player_id, map, stage, score, stars)
                SELECT player_id, 1, level, score, stars FROM scores_legacy
            """)
            db.execute("DROP TABLE scores_legacy")

        run_columns = {row["name"] for row in db.execute("PRAGMA table_info(runs)")}
        if "map" not in run_columns:
            db.execute(f"""
                ALTER TABLE runs ADD COLUMN map INTEGER NOT NULL DEFAULT 1
                CHECK (map BETWEEN 1 AND {MAX_MAP})
            """)
        if "stage" not in run_columns:
            db.execute(f"""
                ALTER TABLE runs ADD COLUMN stage INTEGER NOT NULL DEFAULT 1
                CHECK (stage BETWEEN 1 AND {MAX_STAGE})
            """)
            db.execute("UPDATE runs SET stage = level")



Database = Annotated[sqlite3.Connection, Depends(database)]


def require_player(db: sqlite3.Connection, player_id: str) -> sqlite3.Row:
    row = db.execute(
        "SELECT id, nickname FROM players WHERE id = ?",
        (player_id,),
    ).fetchone()
    if row is None:
        raise HTTPException(status_code=404, detail="Player not found")
    return row


def upsert_best_score(
    db: sqlite3.Connection, player_id: str, map_number: int, stage: int, score: int, stars: int
) -> None:
    db.execute(
        """
        INSERT INTO scores (player_id, map, stage, score, stars) VALUES (?, ?, ?, ?, ?)
        ON CONFLICT (player_id, map, stage) DO UPDATE SET
            score = excluded.score, stars = excluded.stars
        WHERE excluded.score > scores.score
            OR (excluded.score = scores.score AND excluded.stars > scores.stars)
        """,
        (player_id, map_number, stage, score, stars),
    )


def compute_accuracy(correct: int, total: int) -> float | None:
    if total <= 0:
        return None
    return correct / total


@app.get("/health")
def health():
    return {"status": "ok"}


@app.post("/players", status_code=201, dependencies=[Depends(require_api_key)])
def create_player(
    db: Database,
    payload: CreatePlayer | None = Body(default=None),
):
    player_id = str(uuid4())
    nickname = payload.nickname if payload is not None else None
    with db:
        db.execute(
            "INSERT INTO players (id, nickname) VALUES (?, ?)",
            (player_id, nickname),
        )
    return {"player_id": player_id, "nickname": nickname}


@app.post("/players/{player_id}/scores", dependencies=[Depends(require_api_key)])
def save_score(player_id: str, result: Score, db: Database):
    require_player(db, player_id)
    with db:
        upsert_best_score(db, player_id, result.map, result.stage, result.score, result.stars)
    return {"status": "ok"}


@app.get("/players/{player_id}/progress", dependencies=[Depends(require_api_key)])
def progress(player_id: str, db: Database):
    require_player(db, player_id)
    rows = db.execute(
        f"""
        SELECT map, stage, (map - 1) * {MAX_STAGE} + stage AS level, score, stars
        FROM scores WHERE player_id = ? ORDER BY map, stage
        """,
        (player_id,),
    )
    return {"levels": [dict(row) for row in rows]}


@app.post(
    "/players/{player_id}/runs",
    status_code=201,
    dependencies=[Depends(require_api_key)],
)
def record_run(player_id: str, run: RunCreate, db: Database):
    require_player(db, player_id)
    with db:
        cur = db.execute(
            """
            INSERT INTO runs (
                player_id, level, map, stage, won, score, stars, duration_s,
                strokes_total, strokes_correct, mistakes, zombies_killed
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            """,
            (
                player_id,
                run.stage,  # Legacy SQLite column retains the stage within the map.
                run.map,
                run.stage,
                int(run.won),
                run.score,
                run.stars,
                float(run.duration_s),
                run.strokes_total,
                run.strokes_correct,
                run.mistakes,
                run.zombies_killed,
            ),
        )
        run_id = cur.lastrowid
        if run.symbols:
            for symbol_id, counts in run.symbols.items():
                db.execute(
                    """
                    INSERT INTO symbol_stats (player_id, symbol_id, correct, wrong)
                    VALUES (?, ?, ?, ?)
                    ON CONFLICT (player_id, symbol_id) DO UPDATE SET
                        correct = symbol_stats.correct + excluded.correct,
                        wrong = symbol_stats.wrong + excluded.wrong
                    """,
                    (player_id, symbol_id, counts.correct, counts.wrong),
                )
        if run.won:
            upsert_best_score(db, player_id, run.map, run.stage, run.score, run.stars)
    return {"run_id": run_id}


@app.get("/players/{player_id}/stats", dependencies=[Depends(require_api_key)])
def player_stats(player_id: str, db: Database):
    player = require_player(db, player_id)
    agg = db.execute(
        """
        SELECT
            COUNT(*) AS total_runs,
            COALESCE(SUM(won), 0) AS wins,
            COALESCE(SUM(duration_s), 0.0) AS total_playtime_s,
            COALESCE(SUM(strokes_total), 0) AS strokes_total,
            COALESCE(SUM(strokes_correct), 0) AS strokes_correct,
            COALESCE(SUM(zombies_killed), 0) AS zombies_killed
        FROM runs
        WHERE player_id = ?
        """,
        (player_id,),
    ).fetchone()
    best_rows = db.execute(
        f"""
        SELECT map, stage, (map - 1) * {MAX_STAGE} + stage AS level, score, stars
        FROM scores WHERE player_id = ? ORDER BY map, stage
        """,
        (player_id,),
    ).fetchall()
    symbol_rows = db.execute(
        """
        SELECT symbol_id, correct, wrong
        FROM symbol_stats
        WHERE player_id = ?
        ORDER BY symbol_id
        """,
        (player_id,),
    ).fetchall()
    symbols = [
        {
            "symbol_id": row["symbol_id"],
            "correct": row["correct"],
            "wrong": row["wrong"],
            "accuracy": compute_accuracy(row["correct"], row["correct"] + row["wrong"]),
        }
        for row in symbol_rows
    ]
    return {
        "player_id": player["id"],
        "nickname": player["nickname"],
        "total_runs": agg["total_runs"],
        "wins": agg["wins"],
        "total_playtime_s": agg["total_playtime_s"],
        "strokes_total": agg["strokes_total"],
        "strokes_correct": agg["strokes_correct"],
        "accuracy": compute_accuracy(agg["strokes_correct"], agg["strokes_total"]),
        "zombies_killed": agg["zombies_killed"],
        "best": [dict(row) for row in best_rows],
        "symbols": symbols,
    }


@app.get("/stats/overview", dependencies=[Depends(require_api_key)])
def stats_overview(db: Database):
    players_count = db.execute("SELECT COUNT(*) AS cnt FROM players").fetchone()["cnt"]
    agg = db.execute(
        """
        SELECT
            COUNT(*) AS runs,
            COALESCE(SUM(won), 0) AS wins,
            COALESCE(SUM(strokes_total), 0) AS strokes_total,
            COALESCE(SUM(strokes_correct), 0) AS strokes_correct
        FROM runs
        """
    ).fetchone()
    symbol_rows = db.execute(
        """
        SELECT symbol_id, SUM(correct) AS correct, SUM(wrong) AS wrong
        FROM symbol_stats
        GROUP BY symbol_id
        """
    ).fetchall()
    symbols = [
        {
            "symbol_id": row["symbol_id"],
            "correct": row["correct"],
            "wrong": row["wrong"],
            "accuracy": compute_accuracy(row["correct"], row["correct"] + row["wrong"]),
        }
        for row in symbol_rows
    ]
    symbols.sort(
        key=lambda item: (
            item["accuracy"] is None,
            item["accuracy"] if item["accuracy"] is not None else 0.0,
            item["symbol_id"],
        )
    )
    return {
        "players": players_count,
        "runs": agg["runs"],
        "wins": agg["wins"],
        "accuracy": compute_accuracy(agg["strokes_correct"], agg["strokes_total"]),
        "symbols": symbols,
    }


@app.get("/dashboard", include_in_schema=False)
def dashboard():
    return FileResponse(
        Path(__file__).with_name("dashboard.html"),
        media_type="text/html",
        headers={"Cache-Control": "no-store", "X-Robots-Tag": "noindex"},
    )


@app.get("/admin/system", dependencies=[Depends(require_api_key)])
def admin_system(request: Request, response: Response):
    response.headers["Cache-Control"] = "no-store"
    return system_snapshot(
        sqlite_data_dir(), request.headers.get("host"), request_metrics, azure_metadata,
    )


@app.get("/admin/levels", dependencies=[Depends(require_api_key)])
def admin_levels(db: Database, response: Response):
    response.headers["Cache-Control"] = "no-store"
    rows = db.execute("""
        SELECT map, stage, COUNT(*) AS runs, SUM(won) AS wins,
               ROUND(AVG(duration_s), 1) AS average_duration_s
        FROM runs
        GROUP BY map, stage
        ORDER BY map, stage
    """)
    return {"levels": [dict(row) for row in rows]}


@app.get("/admin/runs/recent", dependencies=[Depends(require_api_key)])
def admin_recent_runs(db: Database, response: Response, limit: Annotated[int, Query(ge=1, le=50)] = 15):
    response.headers["Cache-Control"] = "no-store"
    rows = db.execute("""
        SELECT runs.created_at, players.nickname, SUBSTR(runs.player_id, 1, 8) AS player_id,
               runs.map, runs.stage, runs.won, runs.score, runs.stars, runs.duration_s,
               runs.strokes_correct, runs.strokes_total, runs.zombies_killed
        FROM runs
        JOIN players ON players.id = runs.player_id
        ORDER BY runs.id DESC
        LIMIT ?
    """, (limit,))
    return {"runs": [{**dict(row), "won": bool(row["won"])} for row in rows]}
