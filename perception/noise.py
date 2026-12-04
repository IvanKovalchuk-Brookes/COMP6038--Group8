import json, glob, statistics as st, collections
files = sorted(glob.glob("captures/*.detections.json"))[-83:]
for name, group in (("A", files[:42]), ("B", files[42:])):
    pts = collections.defaultdict(list)
    for f in group:
        for d in json.load(open(f)):
            pts[d["object"]].append(d["position"])
    print(f"--- clip {name}: {len(group)} frames")
    for obj, ps in pts.items():
        ok = [p for p in ps if p]
        line = f"{obj}: seen {len(ps)}/{len(group)}"
        if len(ok) > 1:
            xs, zs = [p[0] for p in ok], [p[2] for p in ok]
            line += f", x {st.mean(xs):.2f}±{st.stdev(xs):.2f}, z {st.mean(zs):.2f}±{st.stdev(zs):.2f}"
        print(line)
