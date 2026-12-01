import cv2
import json
import requests

cap = cv2.VideoCapture("Test.mov")
i = 0
while True:
    ok, frame = cap.read()
    if not ok:
        print("Error")
        break
    if i % 15 == 0:     
        _, jpg = cv2.imencode(".jpg", frame)
        meta = json.dumps({"timestamp": i, "position": [0, 1.5, 0],
                           "rotation": [0, 0, 0, 1],
                           "intrinsics": {"fx": 500, "fy": 500, "cx": 320, "cy": 240}})
        r = requests.post("http://127.0.0.1:8000/snapshot",
                          files={"image": ("f.jpg", jpg.tobytes(), "image/jpeg")},
                          data={"meta": meta})
        print(i, r.json())
    i += 1




