from __future__ import annotations

import math

Vec = tuple[float, float, float]


def dist(a: Vec, b: Vec) -> float:
    return math.dist(a, b)


def in_box(p: Vec, center: Vec, size: Vec) -> bool:
    return all(abs(p[i] - center[i]) <= size[i] / 2 for i in range(3))


def box_distance(p: Vec, center: Vec, size: Vec) -> float:
    """Distance from a point to an axis-aligned box (0 if inside)."""
    d = [max(abs(p[i] - center[i]) - size[i] / 2, 0.0) for i in range(3)]
    return math.sqrt(sum(v * v for v in d))


def quat_forward(q: list[float]) -> Vec:
    """Rotate Unity's forward axis (0, 0, 1) by quaternion [x, y, z, w]."""
    x, y, z, w = q
    return (
        2 * (x * z + w * y),
        2 * (y * z - w * x),
        1 - 2 * (x * x + y * y),
    )


def in_view(cam: Vec, forward: Vec, p: Vec, fov_deg: float, max_range: float) -> bool:
    """True if p is inside a cone in front of the camera. Ignores occlusion."""
    v = (p[0] - cam[0], p[1] - cam[1], p[2] - cam[2])
    d = math.sqrt(sum(c * c for c in v))
    if d == 0:
        return True
    if d > max_range:
        return False
    fn = math.sqrt(sum(c * c for c in forward)) or 1.0
    cos_angle = sum(v[i] * forward[i] for i in range(3)) / (d * fn)
    return cos_angle >= math.cos(math.radians(fov_deg / 2))
