from __future__ import annotations

from typing import Literal

from pydantic import BaseModel, Field

from .config import SCHEMA_VERSION

Status = Literal["seen", "stale", "user_confirmed", "not_found"]
Source = Literal["perception", "user", "mock"]


class Vec3(BaseModel):
    x: float
    y: float
    z: float

    def as_tuple(self) -> tuple[float, float, float]:
        return (self.x, self.y, self.z)

class ObservationIn(BaseModel):
    """One detection from Perception (Peter)."""
    label: str = Field(examples=["cell phone"])
    position: Vec3
    confidence: float = Field(ge=0, le=1, description="Detector confidence 0..1")
    timestamp: float | None = Field(None, description="Unix seconds; server time if omitted")
    track_id: int | None = Field(None, description="Optional YOLO tracker id")
    source: Source = "perception"


class ObservationBatchIn(BaseModel):
    observations: list[ObservationIn]


class ViewIn(BaseModel):
    camera_position: Vec3
    camera_rotation: list[float] = Field(description="Quaternion [x, y, z, w], Unity convention")
    detected_labels: list[str] = Field(default_factory=list)
    timestamp: float | None = None


class Place(BaseModel):
    place_id: str = Field(examples=["desk_3"])
    name: str = Field(examples=["desk 3"])
    center: Vec3
    size: Vec3 = Field(description="Box size in metres (axis-aligned)")


PlaceIn = Place


class MoveIn(BaseModel):
    position: Vec3


class HistoryEntry(BaseModel):
    place_name: str | None
    position: Vec3
    time: float
    kind: str


class ObjectRecord(BaseModel):
    """What Query (Will) and AR (Stipan) receive."""
    schema_version: str = SCHEMA_VERSION
    object_id: str
    label: str
    position: Vec3
    frame: str = "room_anchor"
    place_id: str | None
    place_name: str | None
    confidence: float = Field(description="Current confidence 0..1, already decayed by age")
    status: Status
    last_seen: float
    age_s: float = Field(description="Seconds since last sighting (for fading markers)")
    observation_count: int
    history: list[HistoryEntry] = Field(default_factory=list)


class IngestResult(BaseModel):
    object_id: str | None
    action: Literal["new", "merged", "move_pending", "moved", "ignored"]
    record: ObjectRecord | None = None


class QueryResult(BaseModel):
    schema_version: str = SCHEMA_VERSION
    query: str
    normalised_label: str
    match: Literal["none", "one", "several"]
    results: list[ObjectRecord]
