import cv2, glob
files = sorted(glob.glob("captures/*.annotated.jpg"))
h, w = cv2.imread(files[0]).shape[:2]
vid = cv2.VideoWriter("demo.mp4", cv2.VideoWriter_fourcc(*"mp4v"), 4, (w, h))
for f in files:
    vid.write(cv2.imread(f))
vid.release()
print(len(files), "frames -> demo.mp4")
