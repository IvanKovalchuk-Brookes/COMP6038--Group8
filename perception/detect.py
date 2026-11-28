from ultralytics import YOLO

model = YOLO("yolo11m.pt")
source = "test1.mov" 

for frame_idx, result in enumerate(model(source, stream=True, save=True)):
    for box in result.boxes:
        name = model.names[int(box.cls)]
        conf = float(box.conf)
        x1, y1, x2, y2 = box.xyxy[0].tolist()
        print(f"frame {frame_idx}: {name} {conf:.2f} "
              f"at ({x1:.0f},{y1:.0f})-({x2:.0f},{y2:.0f})")


