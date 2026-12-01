import pytest

from spatial_memory import MemoryConfig, SpatialMemory
from spatial_memory.mock_data import seed_places
from spatial_memory.models import ObservationIn, Vec3, ViewIn


class Clock:
    def __init__(self, t=1_000_000.0):
        self.t = t

    def __call__(self):
        return self.t


@pytest.fixture
def setup():
    clock = Clock()
    mem = SpatialMemory(":memory:", MemoryConfig(), clock=clock)
    seed_places(mem)
    return mem, clock


def see(mem, clock, label, x, y=0.76, z=2.5, conf=0.8):
    return mem.add_observation(ObservationIn(
        label=label, position=Vec3(x=x, y=y, z=z), confidence=conf, timestamp=clock.t))


def test_new_object_gets_place(setup):
    mem, clock = setup
    r = see(mem, clock, "laptop", 0.1)
    assert r.action == "new"
    assert r.record.place_name == "desk 2"
    assert r.record.status == "seen"


def test_close_detections_merge(setup):
    mem, clock = setup
    a = see(mem, clock, "mouse", 0.50)
    b = see(mem, clock, "mouse", 0.58)
    assert b.action == "merged" and b.object_id == a.object_id
    assert len(mem.all_objects()) == 1
    assert b.record.confidence > a.record.confidence


def test_every_sighting_saved(setup):
    mem, clock = setup
    for _ in range(5):
        see(mem, clock, "cup", 0.3)
    n = mem.db.execute("SELECT COUNT(*) FROM observations").fetchone()[0]
    assert n == 5
    assert mem.find("cup").results[0].observation_count == 5


def test_move_needs_two_sightings(setup):
    mem, clock = setup
    a = see(mem, clock, "cell phone", -2.2)
    one = see(mem, clock, "cell phone", 2.0)
    assert one.action == "move_pending"
    assert mem.get(a.object_id).place_name == "desk 1"
    two = see(mem, clock, "cell phone", 2.05)
    assert two.action == "moved"
    rec = mem.get(a.object_id)
    assert rec.place_name == "desk 3"
    assert [h.place_name for h in rec.history] == ["desk 1", "desk 3"]


def test_disagreeing_sightings_do_not_move(setup):
    mem, clock = setup
    a = see(mem, clock, "book", 0.0)
    see(mem, clock, "book", 2.0)
    r = see(mem, clock, "book", -2.0)
    assert r.action == "move_pending"
    assert mem.get(a.object_id).place_name == "desk 2"


def test_confidence_decays_with_age(setup):
    mem, clock = setup
    a = see(mem, clock, "bottle", 0.0, conf=0.8)
    clock.t += 30 * 60  # one half-life
    rec = mem.get(a.object_id)
    assert rec.confidence == pytest.approx(0.4, abs=0.01)
    clock.t += 60
    assert mem.get(a.object_id).status == "stale"


def test_missing_lowers_then_not_found(setup):
    mem, clock = setup
    a = see(mem, clock, "scissors", 0.0, z=2.5)
    view = ViewIn(camera_position=Vec3(x=0, y=1.6, z=0.5),
                  camera_rotation=[0, 0, 0, 1], detected_labels=["laptop"], timestamp=clock.t)
    assert mem.report_view(view) == [a.object_id]
    assert mem.get(a.object_id).confidence == pytest.approx(0.4, abs=0.01)
    mem.report_view(view)
    assert mem.get(a.object_id).status == "not_found"
    r = see(mem, clock, "scissors", 2.0)
    assert r.action == "moved"


def test_object_behind_camera_not_penalised(setup):
    mem, clock = setup
    a = see(mem, clock, "remote", 0.0, z=2.5)
    behind = ViewIn(camera_position=Vec3(x=0, y=1.6, z=3.5),
                    camera_rotation=[0, 0, 0, 1], detected_labels=[], timestamp=clock.t)
    assert mem.report_view(behind) == []


def test_user_corrections(setup):
    mem, clock = setup
    a = see(mem, clock, "keyboard", 2.0, conf=0.6)
    assert mem.confirm(a.object_id).status == "user_confirmed"
    assert mem.get(a.object_id).confidence == 1.0
    moved = mem.move(a.object_id, Vec3(x=0.0, y=0.76, z=4.5))
    assert moved.place_name == "teacher's desk"
    gone = mem.not_here(a.object_id)
    assert gone.status == "not_found"


def test_aliases_and_several_matches(setup):
    mem, clock = setup
    mem.cfg.max_instances["cup"] = 2
    see(mem, clock, "cup", 0.0)
    see(mem, clock, "cup", 2.0)
    assert mem.find("mug").match == "several"
    assert mem.find("phone").match == "none"


def test_low_confidence_ignored(setup):
    mem, clock = setup
    r = see(mem, clock, "laptop", 0.0, conf=0.1)
    assert r.action == "ignored"
    assert mem.all_objects() == []
