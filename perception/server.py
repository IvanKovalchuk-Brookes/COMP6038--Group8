import json, math, time
from pathlib import Path
import cv2
import numpy as np
import requests
from fastapi import FastAPI, File, Form, UploadFile
from ultralytics import YOLO

app = FastAPI()
model = YOLO("yolo11s.pt")
Path("captures").mkdir(exist_ok=True)

MEMORY_URL = "http://127.0.0.1:8001"
DESK_OBJECTS = {"cup", "bottle", "mouse", "keyboard", "cell phone",
                "laptop", "book", "scissors", "remote", "backpack"}
HOLD = {}

def rotate(q, v):
    u = np.array(q[:3])
    return v + 2 * np.cross(u, np.cross(u, v) + q[3] * v)

def pitch_quat(pitch_deg):
    a = math.radians(pitch_deg) / 2
    return [math.sin(a), 0, 0, math.cos(a)]

def pixel_to_desk(u, v, w, h, m):
    fx = (w / 2) / math.tan(math.radians(m["hfov_deg"]) / 2)
    ray = np.array([(u - w / 2) / fx, -(v - h / 2) / fx, 1.0])
    ray = rotate(m.get("rotation") or pitch_quat(m["pitch_deg"]), ray)
    cam = np.array(m["position"])
    if ray[1] >= 0:
        return None
    t = (m["plane_y"] - cam[1]) / ray[1]
    return (cam + t * ray).round(3).tolist()

def forward_to_memory(out, m):
    """Send detections to the memory service. Returns ({label: action}, [labels not found])."""
    actions, missing, best = {}, [], {}
    for d in out:
        if d["position"] and d["confidence"] > best.get(d["object"], {"confidence": 0})["confidence"]:
            best[d["object"]] = d
    try:
        if best:
            r = requests.post(f"{MEMORY_URL}/observations/batch", timeout=5, json={"observations": [
                {"label": d["object"], "position": dict(zip("xyz", d["position"])),
                 "confidence": d["confidence"], "timestamp": d["timestamp"]}
                for d in best.values()]})
            if r.ok:
                for d, res in zip(best.values(), r.json()):
                    actions[d["object"]] = res["action"]
        requests.post(f"{MEMORY_URL}/views", timeout=5, json={
            "camera_position": dict(zip("xyz", m["position"])),
            "camera_rotation": m.get("rotation") or pitch_quat(m["pitch_deg"]),
            "detected_labels": [d["object"] for d in out]})
        objs = requests.get(f"{MEMORY_URL}/objects", timeout=5).json()
        missing = [o["label"] for o in objs if o["status"] == "not_found"]
    except requests.RequestException:
        pass
    return actions, missing

def annotate(img_path, out_path, out, actions, missing):
    img = cv2.imread(str(img_path))
    for lbl, a in actions.items():
        if a == "moved":
            HOLD[lbl] = 8
    seen = set()
    for d in sorted(out, key=lambda d: -d["confidence"]):
        lbl = d["object"]
        if not d["position"] or lbl in seen:
            continue
        seen.add(lbl)
        x1, y1, x2, y2 = d["box"]
        if HOLD.get(lbl, 0) > 0:
            colour, tag = (0, 0, 255), "MOVED"
        elif actions.get(lbl) == "move_pending":
            colour, tag = (0, 165, 255), "MOVING?"
        elif actions.get(lbl) == "new":
            colour, tag = (255, 200, 0), "NEW"
        else:
            colour, tag = (0, 200, 0), "OK"
        cv2.rectangle(img, (x1, y1), (x2, y2), colour, 5 if tag == "MOVED" else 2)
        cv2.putText(img, f"{lbl} {tag}", (x1, max(y1 - 10, 25)),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.9, colour, 2)
    if missing:
        cv2.putText(img, "NOT FOUND: " + ", ".join(missing), (20, 40),
                    cv2.FONT_HERSHEY_SIMPLEX, 1.0, (0, 0, 255), 3)
    for k in list(HOLD):
        HOLD[k] -= 1
        if HOLD[k] <= 0:
            del HOLD[k]
    cv2.imwrite(str(out_path), img)

@app.post("/snapshot")
async def snapshot(image: UploadFile = File(...), meta: str = Form(...)):
    stamp = str(int(time.time() * 1000))
    path = Path(f"captures/{stamp}.jpg")
    path.write_bytes(await image.read())
    Path(f"captures/{stamp}.meta.json").write_text(meta)
    m = json.loads(meta)

    result = model(str(path), conf=0.5)[0]
    h, w = result.orig_shape
    out = []
    for b in result.boxes:
        name = model.names[int(b.cls)]
        x1, y1, x2, y2 = b.xyxy[0].tolist()
        pos = pixel_to_desk((x1 + x2) / 2, y2, w, h, m) if name in DESK_OBJECTS else None
        out.append({"object": name, "position": pos, "place": "classroom",
                    "confidence": round(float(b.conf), 2), "timestamp": time.time(),
                    "box": [round(x1), round(y1), round(x2), round(y2)]})
    Path(f"captures/{stamp}.detections.json").write_text(json.dumps(out, indent=2))
    actions, missing = forward_to_memory(out, m)
    annotate(path, Path(f"captures/{stamp}.annotated.jpg"), out, actions, missing)
    return out
