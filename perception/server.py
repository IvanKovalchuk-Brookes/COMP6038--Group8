import json, math, time
from pathlib import Path
import numpy as np
import requests
from fastapi import FastAPI, File, Form, UploadFile
from ultralytics import YOLO

app = FastAPI()
model = YOLO("yolo11s.pt")
Path("captures").mkdir(exist_ok=True)

MEMORY_URL = "http://127.0.0.1:8001"
DESK_OBJECTS = {"cup", "bottle", "mouse", "keyboard", "cell phone",
                "laptop", "book", "scissors", "remote"}

def rotate(q, v):
    u = np.array(q[:3])
    return v + 2 * np.cross(u, np.cross(u, v) + q[3] * v)

def pitch_quat(pitch_deg):
    a = math.radians(pitch_deg) / 2
    return [math.sin(a), 0, 0, math.cos(a)]     

def pixel_to_desk(u, v, w, h, m):
    fx = (w / 2) / math.tan(math.radians(m["hfov_deg"]) / 2)
    ray = np.array([(u - w / 2) / fx, -(v - h / 2) / fx, 1.0])
    ray = rotate(pitch_quat(m["pitch_deg"]), ray)
    cam = np.array(m["position"])
    if ray[1] >= 0:
        return None                             
    t = (m["plane_y"] - cam[1]) / ray[1]
    return (cam + t * ray).round(3).tolist()

def forward_to_memory(out, m):
    best = {}                                   
    for d in out:
        if d["position"] and d["confidence"] > best.get(d["object"], {"confidence": 0})["confidence"]:
            best[d["object"]] = d
    try:
        if best:
            requests.post(f"{MEMORY_URL}/observations/batch", timeout=5, json={"observations": [
                {"label": d["object"], "position": dict(zip("xyz", d["position"])),
                 "confidence": d["confidence"], "timestamp": d["timestamp"]}
                for d in best.values()]})
        requests.post(f"{MEMORY_URL}/views", timeout=5, json={
            "camera_position": dict(zip("xyz", m["position"])),
            "camera_rotation": pitch_quat(m["pitch_deg"]),
            "detected_labels": [d["object"] for d in out]})
    except requests.RequestException:
        pass                                    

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
                    "confidence": round(float(b.conf), 2), "timestamp": time.time()})
    Path(f"captures/{stamp}.detections.json").write_text(json.dumps(out, indent=2))
    forward_to_memory(out, m)
    return out
