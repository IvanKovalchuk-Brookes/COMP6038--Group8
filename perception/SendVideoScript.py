import sys, json, cv2, requests


META = {"position": [0, 0.30, 0],   
        "pitch_deg": 30,    
        "hfov_deg": 65,             
        "plane_y": 0.0}         

cap = cv2.VideoCapture(sys.argv[1])
i = 0
while True:
    ok, frame = cap.read()
    if not ok:
        break
    if i % 15 == 0:
        _, jpg = cv2.imencode(".jpg", frame)
        r = requests.post("http://127.0.0.1:8000/snapshot",
                          files={"image": ("f.jpg", jpg.tobytes(), "image/jpeg")},
                          data={"meta": json.dumps(META)})
        print(i, [(d["object"], d["position"]) for d in r.json()])
    i += 1
print("done:", i, "frames read")

