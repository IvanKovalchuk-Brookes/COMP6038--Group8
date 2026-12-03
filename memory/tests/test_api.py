import os

os.environ["MEMORY_DB"] = ":memory:"

from fastapi.testclient import TestClient

from spatial_memory.api import app

client = TestClient(app)


def test_mock_flow():
    assert client.post("/mock/reset").json()["objects"] == 10
    r = client.get("/find", params={"label": "phone"}).json()
    assert r["match"] == "one"
    rec = r["results"][0]
    assert rec["label"] == "cell phone" and rec["place_name"] == "desk 1"
    assert rec["schema_version"] == "1.0"

    oid = rec["object_id"]
    assert client.post(f"/objects/{oid}/confirm").json()["status"] == "user_confirmed"
    on_desk = client.get("/places/desk_2/objects").json()
    assert {o["label"] for o in on_desk} == {"laptop", "mouse"}

    obs = {"label": "laptop", "position": {"x": 0.12, "y": 0.76, "z": 2.5}, "confidence": 0.9}
    assert client.post("/observations", json=obs).json()["action"] == "merged"
    assert client.get(f"/objects/{oid}").json()["status"] == "user_confirmed"
