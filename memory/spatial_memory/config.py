from __future__ import annotations

from dataclasses import dataclass, field

SCHEMA_VERSION = "1.0"


@dataclass
class MemoryConfig:
    merge_radius_m: float = 0.15
    move_confirmations: int = 2
    min_detection_confidence: float = 0.35

    half_life_s: float | None = 30 * 60

    half_life_by_label: dict[str, float] = field(default_factory=dict)

    reinforce_gain: float = 0.5
    missing_factor: float = 0.5
    missing_limit: int = 2

    stale_threshold: float = 0.4
    not_here_confidence: float = 0.05

    max_instances: dict[str, int] = field(default_factory=dict)
    default_max_instances: int = 1

    place_snap_m: float = 0.75

    view_fov_deg: float = 70.0
    view_max_range_m: float = 3.0

    aliases: dict[str, str] = field(default_factory=lambda: {
        "phone": "cell phone",
        "mobile": "cell phone",
        "smartphone": "cell phone",
        "mug": "cup",
        "notebook": "book",
        "bag": "backpack",
        "rucksack": "backpack",
        "remote control": "remote",
    })

    def half_life_for(self, label: str) -> float | None:
        return self.half_life_by_label.get(label, self.half_life_s)

    def max_instances_for(self, label: str) -> int:
        return self.max_instances.get(label, self.default_max_instances)

    def normalise_label(self, label: str) -> str:
        key = label.strip().lower()
        return self.aliases.get(key, key)
