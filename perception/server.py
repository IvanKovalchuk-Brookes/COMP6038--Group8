import json 
import time
from pathlib import Path
from fastapi import FastAPI, File, Form, UploadFile
from ultralytics import YOLO

app = FastAPI()
model = YOLO("yolo11s.pt")
Path("captures").mkdir(exist_ok=True)

@app.post("/snapshot")
async def snapshot(image: UploadFile = File(...), meta: str = Form(...)):
    stamp = str(int(time.time() * 1000))
    path = Path(f"captures/{stamp}.jpg")
    path.write_bytes(await image.read())
    Path(f"captures/{stamp}.meta.json").write_text(meta)

    out = [{"object": model.names[int(b.cls)],
            "position": None,
            "place": "classroom",
            "confidence": round(float(b.conf), 2),
            "timestamp": time.time()}
           for b in model(str(path), conf=0.5)[0].boxes]
    Path(f"captures/{stamp}.detections.json").write_text(json.dumps(out, indent=2))
    return out
