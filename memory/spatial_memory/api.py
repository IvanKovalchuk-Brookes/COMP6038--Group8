from __future__ import annotations

import os
import time

from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware

from . import SCHEMA_VERSION
from .memory import SpatialMemory
from .mock_data import seed_classroom
from .models import (
    HistoryEntry,
    IngestResult,
    MoveIn,
    ObjectRecord,
    ObservationBatchIn,
    ObservationIn,
    Place,
    PlaceIn,
    QueryResult,
    ViewIn,
)

mem = SpatialMemory(os.environ.get("MEMORY_DB", "spatial_memory.db"))
mem.cfg.half_life_s = float(os.environ.get("MEMORY_HALF_LIFE", mem.cfg.half_life_s))
app = FastAPI(title="Spatial Memory AI — Memory service", version=SCHEMA_VERSION)
app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"])


def seed_mock() -> None:
    seed_classroom(mem, time.time())


if os.environ.get("MEMORY_MOCK") == "1" and not mem.all_objects():
    seed_mock()


def _or_404(rec):
    if rec is None:
        raise HTTPException(404, "object not found")
    return rec


@app.get("/health")
def health():
    return {"status": "ok", "schema_version": SCHEMA_VERSION, "objects": len(mem.all_objects())}


# ---------- Perception (Peter) ----------
@app.post("/observations", response_model=IngestResult, tags=["perception"])
def add_observation(obs: ObservationIn):
    return mem.add_observation(obs)


@app.post("/observations/batch", response_model=list[IngestResult], tags=["perception"])
def add_batch(batch: ObservationBatchIn):
    return [mem.add_observation(o) for o in batch.observations]


@app.post("/views", tags=["perception"])
def report_view(view: ViewIn):
    """Send after each scanned frame: objects in view but not detected lose confidence."""
    return {"penalised": mem.report_view(view)}


# ---------- Places (Stipan / MRUK or manual) ----------
@app.put("/places", response_model=Place, tags=["places"])
def upsert_place(p: PlaceIn):
    return mem.upsert_place(p)


@app.get("/places", response_model=list[Place], tags=["places"])
def list_places():
    return mem.list_places()


@app.get("/places/{place_id}/objects", response_model=list[ObjectRecord], tags=["query"])
def objects_in(place_id: str):
    return mem.objects_in(place_id)


# ---------- Query (Will) ----------
@app.get("/find", response_model=QueryResult, tags=["query"])
def find(label: str, include_not_found: bool = True):
    """Main lookup: all objects with this label, best first. match = none | one | several."""
    return mem.find(label, include_not_found)


@app.get("/objects", response_model=list[ObjectRecord], tags=["query"])
def all_objects():
    return mem.all_objects()


@app.get("/objects/{oid}", response_model=ObjectRecord, tags=["query"])
def get_object(oid: str):
    return _or_404(mem.get(oid))


@app.get("/objects/{oid}/history", response_model=list[HistoryEntry], tags=["query"])
def history(oid: str):
    _or_404(mem.get(oid))
    return mem.history(oid)


# ---------- AR corrections (Stipan) ----------
@app.post("/objects/{oid}/confirm", response_model=ObjectRecord, tags=["ar"])
def confirm(oid: str):
    return _or_404(mem.confirm(oid))


@app.post("/objects/{oid}/not_here", response_model=ObjectRecord, tags=["ar"])
def not_here(oid: str):
    return _or_404(mem.not_here(oid))


@app.post("/objects/{oid}/move", response_model=ObjectRecord, tags=["ar"])
def move(oid: str, body: MoveIn):
    return _or_404(mem.move(oid, body.position))


@app.post("/mock/reset", tags=["dev"])
def mock_reset():
    """Wipe and reload the mock classroom (for Will and Stipan while testing)."""
    mem.clear(keep_places=False)
    seed_mock()
    return {"objects": len(mem.all_objects())}


@app.post("/reset", tags=["dev"])
def reset():
    """Clear all objects and history but keep the places (used by the Unity Reset button)."""
    mem.clear(keep_places=True)
    return {"objects": len(mem.all_objects())}