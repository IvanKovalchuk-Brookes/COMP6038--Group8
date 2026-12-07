using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PathGuide : MonoBehaviour
{
    public static PathGuide Instance;
    public bool showLine = false;      // the arrow is the main guide; tick to also draw the route on the floor
    public float cell = 0.15f;
    public float clearance = 0.25f;    // keeps the route this far from walls and desks

    readonly Vector2 min = new Vector2(-7f, -6.5f);
    readonly Vector2 max = new Vector2(4.5f, 6.5f);
    int nx, nz;
    bool[] blocked;
    bool ready;

    public bool HasPath;
    public Vector3 Next;
    public float Length;
    string note = "";
    LineRenderer line;
    float nextUpdate;

    void Awake() { Instance = this; }

    Vector3 Centre(int ix, int iz) { return new Vector3(min.x + (ix + 0.5f) * cell, 0.06f, min.y + (iz + 0.5f) * cell); }

    bool CellOf(Vector3 w, out int ix, out int iz)
    {
        ix = Mathf.FloorToInt((w.x - min.x) / cell);
        iz = Mathf.FloorToInt((w.z - min.y) / cell);
        return ix >= 0 && iz >= 0 && ix < nx && iz < nz;
    }

    bool IsBlocked(Vector3 w)
    {
        int ix, iz;
        return !CellOf(w, out ix, out iz) || blocked[ix * nz + iz];
    }

    static bool HasFloor(Vector3 c, float r)
    {
        Vector3[] offs = { Vector3.zero, new Vector3(r, 0, r), new Vector3(-r, 0, r), new Vector3(r, 0, -r), new Vector3(-r, 0, -r) };
        foreach (var o in offs)
            if (Physics.Raycast(new Vector3(c.x + o.x, 0.5f, c.z + o.z), Vector3.down, 1f)) return true;
        return false;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);   // let the room finish building
        Physics.SyncTransforms();
        nx = Mathf.CeilToInt((max.x - min.x) / cell);
        nz = Mathf.CeilToInt((max.y - min.y) / cell);
        blocked = new bool[nx * nz];
        float half = cell * 0.5f + clearance;

        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                Vector3 c = Centre(ix, iz);
                bool floor = HasFloor(c, cell * 0.5f);
                bool wall = false;
                if (floor)
                    foreach (var h in Physics.OverlapBox(new Vector3(c.x, 1.0f, c.z), new Vector3(half, 0.5f, half)))
                        if (!(h is CharacterController)) { wall = true; break; }
                blocked[ix * nz + iz] = !floor || wall;
            }

        var go = new GameObject("RouteLine");
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.TransformZ;
        line.widthMultiplier = 0.12f;
        line.numCornerVertices = 4;
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", new Color(0.2f, 0.9f, 0.3f));
        m.SetFloat("_Cull", 0f);
        line.sharedMaterial = m;
        line.enabled = false;
        ready = true;
    }

    void Update()
    {
        if (!ready) return;
        var demo = ARDemo.Instance;
        var cam = Camera.main;
        if (demo == null || cam == null || demo.target == null || demo.target.position == null)
        {
            HasPath = false;
            line.enabled = false;
            note = "";
            return;
        }
        if (Time.time < nextUpdate) return;
        nextUpdate = Time.time + 0.25f;

        var t = demo.target;
        var path = Solve(cam.transform.position, new Vector3(t.position.x, 0f, t.position.z));
        if (path == null)
        {
            HasPath = false;
            line.enabled = false;
            note = "No route found, using straight line";
            return;
        }

        float len = 0f;
        for (int i = 1; i < path.Count; i++) len += Vector3.Distance(path[i - 1], path[i]);
        Length = len;

        Next = path[path.Count - 1];
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 d = path[i] - cam.transform.position;
            d.y = 0f;
            if (d.magnitude > 0.6f) { Next = path[i]; break; }
        }

        line.positionCount = path.Count;
        line.SetPositions(path.ToArray());
        line.enabled = showLine;
        HasPath = true;
        note = "Route: " + len.ToString("0.0") + " m, " + Mathf.Max(0, path.Count - 2) + " turns";
    }

    int NearestFree(Vector3 w)
    {
        int cx, cz;
        if (!CellOf(w, out cx, out cz)) return -1;
        for (int r = 0; r < 60; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    int jx = cx + dx, jz = cz + dz;
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    if (!blocked[jx * nz + jz]) return jx * nz + jz;
                }
        return -1;
    }

    float Heur(int a, int b)
    {
        float dx = (a / nz) - (b / nz);
        float dz = (a % nz) - (b % nz);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // A* over the grid, 8 directions, no corner cutting
    List<Vector3> Solve(Vector3 from, Vector3 to)
    {
        int s = NearestFree(from), g = NearestFree(to);
        if (s < 0 || g < 0) return null;
        int n = nx * nz;
        var gs = new float[n];
        var came = new int[n];
        var closed = new bool[n];
        for (int i = 0; i < n; i++) { gs[i] = float.MaxValue; came[i] = -1; }

        var open = new SortedSet<(float, int)>();
        gs[s] = 0f;
        open.Add((Heur(s, g), s));

        while (open.Count > 0)
        {
            var cur = open.Min;
            open.Remove(cur);
            int i = cur.Item2;
            if (closed[i]) continue;
            closed[i] = true;
            if (i == g) break;
            int ix = i / nz, iz = i % nz;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int jx = ix + dx, jz = iz + dz;
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int j = jx * nz + jz;
                    if (blocked[j] || closed[j]) continue;
                    bool diag = dx != 0 && dz != 0;
                    if (diag && (blocked[(ix + dx) * nz + iz] || blocked[ix * nz + iz + dz])) continue;
                    float ng = gs[i] + (diag ? 1.4142f : 1f);
                    if (ng < gs[j])
                    {
                        gs[j] = ng;
                        came[j] = i;
                        open.Add((ng + Heur(j, g), j));
                    }
                }
        }
        if (s != g && came[g] == -1) return null;

        var cells = new List<int>();
        for (int c = g; c != -1; c = came[c]) cells.Add(c);
        cells.Reverse();

        var pts = new List<Vector3>();
        pts.Add(new Vector3(from.x, 0.06f, from.z));
        foreach (int c in cells) pts.Add(Centre(c / nz, c % nz));
        return Smooth(pts);
    }

    bool Clear(Vector3 p, Vector3 q)
    {
        float d = Vector3.Distance(p, q);
        int steps = Mathf.CeilToInt(d / (cell * 0.5f));
        for (int i = 1; i <= steps; i++)
            if (IsBlocked(Vector3.Lerp(p, q, i / (float)steps))) return false;
        return true;
    }

    // drop waypoints that have a clear straight line between their neighbours
    List<Vector3> Smooth(List<Vector3> pts)
    {
        var res = new List<Vector3> { pts[0] };
        int a = 0;
        while (a < pts.Count - 1)
        {
            int b = pts.Count - 1;
            while (b > a + 1 && !Clear(pts[a], pts[b])) b--;
            res.Add(pts[b]);
            a = b;
        }
        return res;
    }

    void OnGUI()
    {
        if (!HasPath && note == "") return;
        var s = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        s.normal.textColor = Color.white;
        GUI.Label(new Rect(10, Screen.height - 50, 500, 40), note, s);
    }
}