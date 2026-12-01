from __future__ import annotations

from .models import ObservationIn, Place, Vec3

PLACES = [
    Place(place_id="teacher_desk", name="teacher's desk",
          center=Vec3(x=0.0, y=0.80, z=4.5), size=Vec3(x=1.6, y=0.3, z=0.8)),
    Place(place_id="desk_1", name="desk 1", center=Vec3(x=-2.0, y=0.80, z=2.5),
          size=Vec3(x=1.4, y=0.3, z=0.7)),
    Place(place_id="desk_2", name="desk 2", center=Vec3(x=0.0, y=0.80, z=2.5),
          size=Vec3(x=1.4, y=0.3, z=0.7)),
    Place(place_id="desk_3", name="desk 3", center=Vec3(x=2.0, y=0.80, z=2.5),
          size=Vec3(x=1.4, y=0.3, z=0.7)),
    Place(place_id="desk_4", name="desk 4", center=Vec3(x=-2.0, y=0.80, z=0.8),
          size=Vec3(x=1.4, y=0.3, z=0.7)),
    Place(place_id="shelf", name="shelf", center=Vec3(x=3.6, y=1.2, z=0.5),
          size=Vec3(x=0.4, y=1.6, z=1.2)),
    Place(place_id="windowsill", name="windowsill", center=Vec3(x=-3.7, y=1.0, z=2.5),
          size=Vec3(x=0.3, y=0.2, z=3.0)),
]

OBJECTS = {
    "cell phone": (-2.2, 0.76, 2.4),
    "laptop": (0.1, 0.76, 2.5),
    "mouse": (0.5, 0.76, 2.6),
    "keyboard": (2.0, 0.76, 2.3),
    "cup": (0.3, 0.76, 4.4),
    "bottle": (-3.7, 1.05, 2.0),
    "backpack": (-2.1, 0.76, 0.8),
    "book": (3.6, 1.3, 0.4),
    "scissors": (-0.4, 0.76, 4.6),
    "remote": (1.8, 0.76, 2.7),
}


def mock_observations(t0: float) -> list[ObservationIn]:
    return [
        ObservationIn(label=label, position=Vec3(x=x, y=y, z=z), confidence=0.85,
                      timestamp=t0, source="mock")
        for label, (x, y, z) in OBJECTS.items()
    ]


def seed_places(mem) -> None:
    """Upsert the mock classroom places into a SpatialMemory instance."""
    for place in PLACES:
        mem.upsert_place(place)


def seed_classroom(mem, t0: float) -> int:
    """Load places + objects. Returns how many objects were ingested."""
    seed_places(mem)
    for obs in mock_observations(t0):
        mem.add_observation(obs)
    return len(OBJECTS)
