from __future__ import annotations

import sqlite3
import threading
import time
import uuid
from typing import Callable

from .config import MemoryConfig
from .geometry import box_distance, dist, in_box, in_view, quat_forward
from .models import (
    HistoryEntry,
    IngestResult,
    ObjectRecord,
    ObservationIn,
    Place,
    PlaceIn,
    QueryResult,
    Vec3,
    ViewIn,
)

SCHEMA = """
CREATE TABLE IF NOT EXISTS places (
    id TEXT PRIMARY KEY, name TEXT NOT NULL,
    cx REAL, cy REAL, cz REAL, sx REAL, sy REAL, sz REAL
);
CREATE TABLE IF NOT EXISTS objects (
    id TEXT PRIMARY KEY, label TEXT NOT NULL,
    x REAL, y REAL, z REAL, place_id TEXT,
    conf REAL NOT NULL,          -- confidence at conf_time (before decay)
    conf_time REAL NOT NULL,     -- when conf was last set
    last_seen REAL NOT NULL,
    status TEXT NOT NULL,        -- seen | user_confirmed | not_found (stale is computed)
    misses INTEGER NOT NULL DEFAULT 0,
    created REAL NOT NULL
);
CREATE TABLE IF NOT EXISTS observations (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    object_id TEXT, label TEXT NOT NULL,
    x REAL, y REAL, z REAL,
    det_conf REAL, source TEXT, kind TEXT NOT NULL, t REAL NOT NULL, track_id INTEGER
);
CREATE TABLE IF NOT EXISTS move_candidates (
    object_id TEXT PRIMARY KEY,
    x REAL, y REAL, z REAL, count INTEGER, first_t REAL, last_t REAL, best_conf REAL
);
CREATE INDEX IF NOT EXISTS idx_obj_label ON objects(label);
CREATE INDEX IF NOT EXISTS idx_obs_object ON observations(object_id);
"""

LOCATION_KINDS = ("new", "moved", "user_move")


class SpatialMemory:
    def __init__(
        self,
        db_path: str = "spatial_memory.db",
        config: MemoryConfig | None = None,
        clock: Callable[[], float] = time.time,
    ) -> None:
        self.cfg = config or MemoryConfig()
        self.clock = clock
        self._lock = threading.RLock()
        self.db = sqlite3.connect(db_path, check_same_thread=False)
        self.db.row_factory = sqlite3.Row
        self.db.executescript(SCHEMA)
        self.db.commit()

    def upsert_place(self, p: PlaceIn) -> Place:
        with self._lock:
            self.db.execute(
                "INSERT OR REPLACE INTO places VALUES (?,?,?,?,?,?,?,?)",
                (p.place_id, p.name, *p.center.as_tuple(), *p.size.as_tuple()),
            )
            for row in self.db.execute("SELECT id, x, y, z FROM objects").fetchall():
                pid = self._place_for((row["x"], row["y"], row["z"]))
                self.db.execute("UPDATE objects SET place_id=? WHERE id=?", (pid, row["id"]))
            self.db.commit()
        return p

    def list_places(self) -> list[Place]:
        rows = self.db.execute("SELECT * FROM places ORDER BY name").fetchall()
        return [self._place_from_row(r) for r in rows]

    def _place_from_row(self, r: sqlite3.Row) -> Place:
        return Place(
            place_id=r["id"], name=r["name"],
            center=Vec3(x=r["cx"], y=r["cy"], z=r["cz"]),
            size=Vec3(x=r["sx"], y=r["sy"], z=r["sz"]),
        )

    def _place_for(self, p: tuple[float, float, float]) -> str | None:
        best, best_d = None, self.cfg.place_snap_m
        for r in self.db.execute("SELECT * FROM places").fetchall():
            c, s = (r["cx"], r["cy"], r["cz"]), (r["sx"], r["sy"], r["sz"])
            if in_box(p, c, s):
                return r["id"]
            d = box_distance(p, c, s)
            if d <= best_d:
                best, best_d = r["id"], d
        return best

    def current_confidence(self, row: sqlite3.Row, now: float | None = None) -> float:
        now = self.clock() if now is None else now
        hl = self.cfg.half_life_for(row["label"])
        if hl is None or row["status"] == "not_found":
            return row["conf"]
        age = max(0.0, now - row["conf_time"])
        return row["conf"] * 0.5 ** (age / hl)

    def _status(self, row: sqlite3.Row, conf: float) -> str:
        if row["status"] == "not_found":
            return "not_found"
        if conf < self.cfg.stale_threshold:
            return "stale"
        return row["status"]

    def add_observation(self, obs: ObservationIn) -> IngestResult:
        with self._lock:
            result = self._add_observation(obs)
            self.db.commit()
            return result

    def _add_observation(self, obs: ObservationIn) -> IngestResult:
        now = obs.timestamp if obs.timestamp is not None else self.clock()
        label = self.cfg.normalise_label(obs.label)
        pos = obs.position.as_tuple()

        if obs.confidence < self.cfg.min_detection_confidence:
            self._log(None, label, pos, kind="ignored", t=now, obs=obs)
            return IngestResult(object_id=None, action="ignored")

        same = self.db.execute("SELECT * FROM objects WHERE label=?", (label,)).fetchall()

        near = sorted(
            (r for r in same if dist(pos, (r["x"], r["y"], r["z"])) <= self.cfg.merge_radius_m),
            key=lambda r: dist(pos, (r["x"], r["y"], r["z"])),
        )
        if near:
            r = near[0]
            c = self.current_confidence(r, now)
            c_new = max(obs.confidence, c + (1 - c) * obs.confidence * self.cfg.reinforce_gain)
            n = self._count(r["id"])
            w = 1 / min(n + 1, 10)
            new_pos = tuple(r[k] * (1 - w) + pos[i] * w for i, k in enumerate("xyz"))
            status = "user_confirmed" if r["status"] == "user_confirmed" else "seen"
            self.db.execute(
                "UPDATE objects SET x=?,y=?,z=?,place_id=?,conf=?,conf_time=?,last_seen=?,"
                "status=?,misses=0 WHERE id=?",
                (*new_pos, self._place_for(new_pos), min(c_new, 1.0), now, now, status, r["id"]),
            )
            self.db.execute("DELETE FROM move_candidates WHERE object_id=?", (r["id"],))
            self._log(r["id"], label, pos, kind="merged", t=now, obs=obs)
            return IngestResult(object_id=r["id"], action="merged", record=self._record(r["id"], now))

        if len(same) < self.cfg.max_instances_for(label):
            oid = f"obj_{uuid.uuid4().hex[:8]}"
            self.db.execute(
                "INSERT INTO objects VALUES (?,?,?,?,?,?,?,?,?,?,?,?)",
                (oid, label, *pos, self._place_for(pos), obs.confidence, now, now, "seen", 0, now),
            )
            self._log(oid, label, pos, kind="new", t=now, obs=obs)
            return IngestResult(object_id=oid, action="new", record=self._record(oid, now))

        target = min(same, key=lambda r: self.current_confidence(r, now))
        cand = self.db.execute(
            "SELECT * FROM move_candidates WHERE object_id=?", (target["id"],)
        ).fetchone()
        needed = 1 if target["status"] == "not_found" else self.cfg.move_confirmations
        agrees = cand is not None and dist(pos, (cand["x"], cand["y"], cand["z"])) <= self.cfg.merge_radius_m
        count = cand["count"] + 1 if agrees else 1
        best = max(obs.confidence, cand["best_conf"]) if agrees else obs.confidence
        if count >= needed:
            self.db.execute(
                "UPDATE objects SET x=?,y=?,z=?,place_id=?,conf=?,conf_time=?,last_seen=?,"
                "status='seen',misses=0 WHERE id=?",
                (*pos, self._place_for(pos), best, now, now, target["id"]),
            )
            self.db.execute("DELETE FROM move_candidates WHERE object_id=?", (target["id"],))
            self._log(target["id"], label, pos, kind="moved", t=now, obs=obs)
            return IngestResult(object_id=target["id"], action="moved",
                                record=self._record(target["id"], now))
        if agrees:
            self.db.execute(
                "UPDATE move_candidates SET count=?, last_t=?, best_conf=? WHERE object_id=?",
                (count, now, best, target["id"]),
            )
        else:
            self.db.execute(
                "INSERT OR REPLACE INTO move_candidates VALUES (?,?,?,?,?,?,?,?)",
                (target["id"], *pos, 1, now, now, obs.confidence),
            )
        self._log(target["id"], label, pos, kind="move_pending", t=now, obs=obs)
        return IngestResult(object_id=target["id"], action="move_pending",
                            record=self._record(target["id"], now))

    def _log(
        self,
        oid: str | None,
        label: str,
        pos: tuple[float, float, float],
        *,
        kind: str,
        t: float,
        obs: ObservationIn | None = None,
        det_conf: float | None = None,
        source: str | None = None,
        track_id: int | None = None,
    ) -> None:
        if obs is not None:
            det_conf = obs.confidence if det_conf is None else det_conf
            source = obs.source if source is None else source
            track_id = obs.track_id if track_id is None else track_id
        self.db.execute(
            "INSERT INTO observations (object_id,label,x,y,z,det_conf,source,kind,t,track_id)"
            " VALUES (?,?,?,?,?,?,?,?,?,?)",
            (oid, label, *pos, det_conf, source, kind, t, track_id),
        )

    def _count(self, oid: str) -> int:
        return self.db.execute(
            "SELECT COUNT(*) FROM observations WHERE object_id=? AND kind IN "
            "('new','merged','moved','user_move','user_confirm')", (oid,)
        ).fetchone()[0]

    def report_view(self, view: ViewIn) -> list[str]:
        """Lower confidence of objects that should have been visible but were not detected.

        Returns the ids of objects that were penalised. Occlusion is ignored, so this
        is only called for scans where the camera had a clear look at the area.
        """
        now = view.timestamp if view.timestamp is not None else self.clock()
        cam = view.camera_position.as_tuple()
        fwd = quat_forward(view.camera_rotation)
        seen = {self.cfg.normalise_label(l) for l in view.detected_labels}
        hit: list[str] = []
        with self._lock:
            for r in self.db.execute("SELECT * FROM objects WHERE status!='not_found'").fetchall():
                if r["label"] in seen:
                    continue
                if not in_view(cam, fwd, (r["x"], r["y"], r["z"]),
                               self.cfg.view_fov_deg, self.cfg.view_max_range_m):
                    continue
                misses = r["misses"] + 1
                c = self.current_confidence(r, now) * self.cfg.missing_factor
                status = "not_found" if misses >= self.cfg.missing_limit else r["status"]
                self.db.execute(
                    "UPDATE objects SET conf=?, conf_time=?, misses=?, status=? WHERE id=?",
                    (c, now, misses, status, r["id"]),
                )
                self._log(
                    r["id"], r["label"], (r["x"], r["y"], r["z"]),
                    kind="missing", t=now, source="perception",
                )
                hit.append(r["id"])
            self.db.commit()
        return hit

    def confirm(self, oid: str) -> ObjectRecord | None:
        return self._correct(oid, "user_confirm", None)

    def not_here(self, oid: str) -> ObjectRecord | None:
        return self._correct(oid, "user_not_here", None)

    def move(self, oid: str, pos: Vec3) -> ObjectRecord | None:
        return self._correct(oid, "user_move", pos.as_tuple())

    def _correct(self, oid: str, kind: str, pos) -> ObjectRecord | None:
        now = self.clock()
        with self._lock:
            r = self.db.execute("SELECT * FROM objects WHERE id=?", (oid,)).fetchone()
            if r is None:
                return None
            p = pos or (r["x"], r["y"], r["z"])
            if kind == "user_not_here":
                self.db.execute(
                    "UPDATE objects SET conf=?, conf_time=?, status='not_found' WHERE id=?",
                    (self.cfg.not_here_confidence, now, oid),
                )
            else:
                self.db.execute(
                    "UPDATE objects SET x=?,y=?,z=?,place_id=?,conf=1.0,conf_time=?,last_seen=?,"
                    "status='user_confirmed',misses=0 WHERE id=?",
                    (*p, self._place_for(p), now, now, oid),
                )
                self.db.execute("DELETE FROM move_candidates WHERE object_id=?", (oid,))
            self._log(oid, r["label"], p, kind=kind, t=now, det_conf=1.0, source="user")
            self.db.commit()
            return self._record(oid, now)

    def get(self, oid: str) -> ObjectRecord | None:
        return self._record(oid, self.clock())

    def find(self, query: str, include_not_found: bool = True) -> QueryResult:
        label = self.cfg.normalise_label(query)
        rows = self.db.execute("SELECT id FROM objects WHERE label=?", (label,)).fetchall()
        recs = [self._record(r["id"], self.clock()) for r in rows]
        recs = [r for r in recs if r and (include_not_found or r.status != "not_found")]
        recs.sort(key=lambda r: r.confidence, reverse=True)
        match = "none" if not recs else "one" if len(recs) == 1 else "several"
        return QueryResult(query=query, normalised_label=label, match=match, results=recs)

    def all_objects(self) -> list[ObjectRecord]:
        now = self.clock()
        rows = self.db.execute("SELECT id FROM objects ORDER BY label").fetchall()
        return [self._record(r["id"], now) for r in rows]

    def objects_in(self, place_id: str) -> list[ObjectRecord]:
        now = self.clock()
        rows = self.db.execute("SELECT id FROM objects WHERE place_id=?", (place_id,)).fetchall()
        return [self._record(r["id"], now) for r in rows]

    def history(self, oid: str) -> list[HistoryEntry]:
        rows = self.db.execute(
            f"SELECT * FROM observations WHERE object_id=? AND kind IN "
            f"({','.join('?' * len(LOCATION_KINDS))}, 'user_not_here') ORDER BY t",
            (oid, *LOCATION_KINDS),
        ).fetchall()
        names = {p.place_id: p.name for p in self.list_places()}
        out = []
        for r in rows:
            p = (r["x"], r["y"], r["z"])
            out.append(HistoryEntry(
                place_name=names.get(self._place_for(p)),
                position=Vec3(x=p[0], y=p[1], z=p[2]), time=r["t"], kind=r["kind"],
            ))
        return out

    def _record(self, oid: str, now: float) -> ObjectRecord | None:
        r = self.db.execute("SELECT * FROM objects WHERE id=?", (oid,)).fetchone()
        if r is None:
            return None
        conf = self.current_confidence(r, now)
        place = self.db.execute("SELECT name FROM places WHERE id=?", (r["place_id"],)).fetchone()
        return ObjectRecord(
            object_id=r["id"], label=r["label"],
            position=Vec3(x=r["x"], y=r["y"], z=r["z"]),
            place_id=r["place_id"], place_name=place["name"] if place else None,
            confidence=round(conf, 3), status=self._status(r, conf),
            last_seen=r["last_seen"], age_s=round(max(0.0, now - r["last_seen"]), 1),
            observation_count=self._count(oid), history=self.history(oid),
        )

    def clear(self, keep_places: bool = True) -> None:
        with self._lock:
            self.db.executescript(
                "DELETE FROM objects; DELETE FROM observations; DELETE FROM move_candidates;"
                + ("" if keep_places else "DELETE FROM places;")
            )
            self.db.commit()
