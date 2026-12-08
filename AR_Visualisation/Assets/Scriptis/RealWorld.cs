using System.Collections.Generic;
using UnityEngine;

public class RealWorld : MonoBehaviour
{
    public static readonly Dictionary<string, GameObject> Items = new Dictionary<string, GameObject>();
    public static RealWorld Instance;

    [Header("Models (leave empty to use simple shapes)")]
    public GameObject laptopModel, keyboardModel, scissorsModel, phoneModel, mouseModel,
                      cupModel, bottleModel, bookModel, remoteModel, backpackModel;

    [Header("Rotation fix in degrees if a model faces the wrong way")]
    public float laptopYaw, keyboardYaw, scissorsYaw, phoneYaw, mouseYaw,
                 cupYaw, bottleYaw, bookYaw, remoteYaw, backpackYaw;

    [Header("Tick if a flat model lies upside down")]
    public bool flipRemote, flipPhone, flipMouse, flipBook, flipKeyboard, flipScissors;

    [Header("0 = random layout every time, other number = repeatable layout")]
    public int seed = 0;

    [Header("Makes every object bigger (1 = normal size)")]
    public float sizeScale = 1.3f;

    class Def { public string label; public GameObject model; public float yaw, size; public bool byHeight; }

    static readonly Dictionary<string, Color> Tints = new Dictionary<string, Color>
    {
        { "cell phone", new Color(0.08f, 0.08f, 0.10f) },
        { "laptop",     new Color(0.65f, 0.65f, 0.70f) },
        { "mouse",      new Color(0.10f, 0.10f, 0.10f) },
        { "keyboard",   new Color(0.20f, 0.20f, 0.22f) },
        { "cup",        new Color(0.85f, 0.25f, 0.20f) },
        { "bottle",     new Color(0.20f, 0.50f, 0.90f) },
        { "backpack",   new Color(0.20f, 0.35f, 0.60f) },
        { "book",       new Color(0.70f, 0.20f, 0.20f) },
        { "scissors",   new Color(0.85f, 0.25f, 0.20f) },
        { "remote",     new Color(0.05f, 0.05f, 0.05f) },
    };

    static Material Mat(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        return m;
    }

    void Awake() { Instance = this; }
    void Start() { Spawn(); }

    public void Respawn()
    {
        if (seed != 0) seed++;
        Spawn();
    }

    // Moves one object to a random free desk spot, away from every other object
    // and away from where it is now. Can be called again to move it again.
    public bool MoveToFreeSpot(string label)
    {
        GameObject g;
        if (!Items.TryGetValue(label, out g) || g == null) return false;

        Vector2 here = new Vector2(g.transform.position.x, g.transform.position.z);
        var free = new List<Vector3>();
        foreach (var s in RoomLayout.Spots())
        {
            Vector2 sp = new Vector2(s.x, s.z);
            bool ok = Vector2.Distance(sp, here) > 0.5f;
            foreach (var kv in Items)
            {
                if (!ok) break;
                if (kv.Value == null || kv.Value == g) continue;
                Vector3 o = kv.Value.transform.position;
                if (Vector2.Distance(sp, new Vector2(o.x, o.z)) < 0.4f) ok = false;
            }
            if (ok) free.Add(s);
        }
        if (free.Count == 0) return false;
        g.transform.position = free[UnityEngine.Random.Range(0, free.Count)];
        return true;
    }

    static bool TooClose(Vector3 s, List<Vector3> placed)
    {
        foreach (var o in placed)
            if (Vector2.Distance(new Vector2(s.x, s.z), new Vector2(o.x, o.z)) < 0.4f) return true;
        return false;
    }

    GameObject Root(string label, Vector3 pos)
    {
        var g = new GameObject(label);
        g.transform.SetParent(transform);
        g.transform.position = pos;
        Items[label] = g;
        return g;
    }

    void Part(GameObject root, PrimitiveType t, float lx, float ly, float lz, float sx, float sy, float sz, Color c)
    {
        var p = GameObject.CreatePrimitive(t);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(root.transform, false);
        p.transform.localPosition = new Vector3(lx, ly, lz);
        p.transform.localScale = new Vector3(sx, sy, sz);
        p.GetComponent<Renderer>().sharedMaterial = Mat(c);
    }

    static Bounds AllBounds(Renderer[] rs)
    {
        Bounds bb = rs[0].bounds;
        foreach (var r in rs) bb.Encapsulate(r.bounds);
        return bb;
    }

    // models that arrived without textures get a plain colour instead of white
    void TintUntextured(GameObject m, string label)
    {
        Color c;
        if (!Tints.TryGetValue(label, out c)) return;
        foreach (var r in m.GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                var old = mats[i];
                if (old == null) { mats[i] = Mat(c); continue; }
                Texture tex = old.mainTexture;
                bool urp = old.HasProperty("_BaseColor");
                Color bc = urp ? old.GetColor("_BaseColor") : Color.white;
                bool plainWhite = bc.r > 0.85f && bc.g > 0.85f && bc.b > 0.85f;
                if (tex == null)
                {
                    // keep any real colour the model came with
                    if (!urp || plainWhite) mats[i] = Mat(c);
                }
                else if (!urp)
                {
                    var nm = Mat(Color.white);
                    nm.SetTexture("_BaseMap", tex);
                    mats[i] = nm;
                }
            }
            r.materials = mats;
        }
    }

    void UseModel(GameObject root, GameObject prefab, float target, float bottomOffset, float yaw, bool byHeight)
    {
        string n = root.name;
        bool flat = n == "cell phone" || n == "mouse" || n == "remote" || n == "book" || n == "keyboard" || n == "scissors";

        var m = Instantiate(prefab, root.transform);
        m.transform.localPosition = Vector3.zero;
        m.transform.localRotation = Quaternion.identity;
        m.transform.localScale = Vector3.one;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        TintUntextured(m, n);

        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;

        if (flat)
        {
            Vector3 s = AllBounds(rs).size;
            if (s.x <= s.y && s.x <= s.z) m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            else if (s.z <= s.x && s.z <= s.y) m.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        bool flip = (n == "remote" && flipRemote) || (n == "cell phone" && flipPhone) || (n == "mouse" && flipMouse)
                 || (n == "book" && flipBook) || (n == "keyboard" && flipKeyboard) || (n == "scissors" && flipScissors);
        if (flip) m.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * m.transform.localRotation;

        m.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * m.transform.localRotation;

        Bounds bb = AllBounds(rs);
        float cur = byHeight ? bb.size.y : Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z));
        if (cur > 0.0001f) m.transform.localScale = Vector3.one * (target / cur);

        bb = AllBounds(rs);
        Vector3 p = root.transform.position;
        m.transform.position += new Vector3(p.x - bb.center.x, (p.y + bottomOffset) - bb.min.y, p.z - bb.center.z);
    }

    void Fallback(GameObject g, string label)
    {
        float b = -0.01f;
        switch (label)
        {
            case "cell phone":
                Part(g, PrimitiveType.Cube, 0, b + 0.004f, 0, 0.07f, 0.008f, 0.14f, new Color(0.1f, 0.1f, 0.12f)); break;
            case "laptop":
                Part(g, PrimitiveType.Cube, 0, b + 0.008f, 0, 0.32f, 0.016f, 0.22f, new Color(0.6f, 0.6f, 0.65f));
                Part(g, PrimitiveType.Cube, 0, b + 0.12f, 0.1f, 0.32f, 0.22f, 0.01f, new Color(0.15f, 0.2f, 0.35f)); break;
            case "mouse":
                Part(g, PrimitiveType.Cube, 0, b + 0.015f, 0, 0.06f, 0.03f, 0.1f, Color.black); break;
            case "keyboard":
                Part(g, PrimitiveType.Cube, 0, b + 0.01f, 0, 0.44f, 0.02f, 0.15f, new Color(0.25f, 0.25f, 0.28f)); break;
            case "cup":
                Part(g, PrimitiveType.Cylinder, 0, b + 0.045f, 0, 0.08f, 0.045f, 0.08f, new Color(0.85f, 0.2f, 0.2f)); break;
            case "bottle":
                Part(g, PrimitiveType.Cylinder, 0, b + 0.11f, 0, 0.07f, 0.11f, 0.07f, new Color(0.2f, 0.5f, 0.9f)); break;
            case "backpack":
                Part(g, PrimitiveType.Cube, 0, b + 0.2f, 0, 0.3f, 0.4f, 0.2f, new Color(0.2f, 0.55f, 0.3f)); break;
            case "book":
                Part(g, PrimitiveType.Cube, 0, b + 0.015f, 0, 0.2f, 0.03f, 0.15f, new Color(0.9f, 0.55f, 0.15f)); break;
            case "scissors":
                Part(g, PrimitiveType.Cube, 0, b + 0.004f, 0.03f, 0.02f, 0.008f, 0.14f, new Color(0.75f, 0.75f, 0.78f));
                Part(g, PrimitiveType.Cube, 0, b + 0.006f, -0.06f, 0.05f, 0.012f, 0.04f, new Color(0.85f, 0.2f, 0.2f)); break;
            case "remote":
                Part(g, PrimitiveType.Cube, 0, b + 0.01f, 0, 0.05f, 0.02f, 0.18f, new Color(0.05f, 0.05f, 0.05f)); break;
        }
    }

    void Spawn()
    {
        foreach (var kv in Items) if (kv.Value) Destroy(kv.Value);
        Items.Clear();

        var defs = new List<Def>
        {
            new Def { label = "cell phone", model = phoneModel,    yaw = phoneYaw,    size = 0.15f, byHeight = false },
            new Def { label = "laptop",     model = laptopModel,   yaw = laptopYaw,   size = 0.33f, byHeight = false },
            new Def { label = "mouse",      model = mouseModel,    yaw = mouseYaw,    size = 0.10f, byHeight = false },
            new Def { label = "keyboard",   model = keyboardModel, yaw = keyboardYaw, size = 0.44f, byHeight = false },
            new Def { label = "cup",        model = cupModel,      yaw = cupYaw,      size = 0.10f, byHeight = true  },
            new Def { label = "bottle",     model = bottleModel,   yaw = bottleYaw,   size = 0.22f, byHeight = true  },
            new Def { label = "backpack",   model = backpackModel, yaw = backpackYaw, size = 0.40f, byHeight = true  },
            new Def { label = "book",       model = bookModel,     yaw = bookYaw,     size = 0.32f, byHeight = false },
            new Def { label = "scissors",   model = scissorsModel, yaw = scissorsYaw, size = 0.26f, byHeight = false },
            new Def { label = "remote",     model = remoteModel,   yaw = remoteYaw,   size = 0.18f, byHeight = false },
        };

        var rng = seed != 0 ? new System.Random(seed) : new System.Random();
        var spots = RoomLayout.Spots();
        var order = new List<int>();
        for (int i = 0; i < spots.Count; i++) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int t = order[i]; order[i] = order[j]; order[j] = t;
        }

        var used = new int[RoomLayout.Desks.Length];   // at most 2 objects per desk
        var placed = new List<Vector3>();              // keeps objects well apart
        int next = 0;
        foreach (var d in defs)
        {
            while (next < order.Count &&
                   (used[order[next] / RoomLayout.SpotsPerDesk] >= 2 || TooClose(spots[order[next]], placed)))
                next++;
            if (next >= order.Count) break;
            int idx = order[next++];
            used[idx / RoomLayout.SpotsPerDesk]++;
            placed.Add(spots[idx]);

            var g = Root(d.label, spots[idx]);
            if (d.model != null) UseModel(g, d.model, d.size * sizeScale, -0.01f, d.yaw, d.byHeight);
            else Fallback(g, d.label);
        }
    }
}