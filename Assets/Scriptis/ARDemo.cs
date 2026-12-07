using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

public class ARDemo : MonoBehaviour
{
    public static bool Typing;
    const string Base = "http://127.0.0.1:8001";

    Dictionary<string, GameObject> real { get { return RealWorld.Items; } }
    readonly List<ObjRec> choices = new List<ObjRec>();
    public ObjRec target;
    public static ARDemo Instance;
    void Awake() { Instance = this; }
    GameObject marker, zone;
    string query = "phone";
    string message = "Connecting to memory service...";
    string timing = "";
    bool correcting;
    float queryStart;
    Rect fieldRect = new Rect(20, 45, 300, 34);

    static Material Make(Color c, bool transparent)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        return m;
    }

    // ---------- talking to the memory service ----------
    IEnumerator Get(string path, Action<string> ok)
    {
        using (var req = UnityWebRequest.Get(Base + path))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                message = "Memory service not reachable: " + req.error;
                yield break;
            }
            ok(req.downloadHandler.text);
        }
    }

    IEnumerator Post(string path, string json, Action<string> ok)
    {
        using (var req = new UnityWebRequest(Base + path, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                message = "Memory service error: " + req.error;
                yield break;
            }
            ok(req.downloadHandler.text);
        }
    }

    void Start() { message = "Walk around the room. Objects are memorised when you see them."; }

    // simulated "real world" items, drawn as small grey cubes at their true places
    void LoadReal(string json)
    {
        var list = JsonUtility.FromJson<ObjList>("{\"items\":" + json + "}");
        foreach (var r in list.items)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = r.label;
            g.transform.position = new Vector3(r.position.x, r.position.y + 0.03f, r.position.z);
            g.transform.localScale = Vector3.one * 0.08f;
            g.GetComponent<Renderer>().sharedMaterial = Make(new Color(0.85f, 0.85f, 0.85f), false);
            real[r.object_id] = g;
        }
        message = "Memory loaded: " + list.items.Length + " objects. Type one and press Find.";
    }

    // ---------- query ----------
    void Find(string label)
    {
        queryStart = Time.realtimeSinceStartup;
        choices.Clear();
        ClearMarker();
        correcting = false;
        StartCoroutine(Get("/find?label=" + UnityWebRequest.EscapeURL(label), txt =>
        {
            var r = JsonUtility.FromJson<QueryRes>(txt);
            if (r.results == null || r.results.Length == 0)
                message = "I have no memory of '" + label + "'. I won't guess.";
            else if (r.match == "several")
            {
                choices.AddRange(r.results);
                message = "I found several '" + r.normalised_label + "'. Which one?";
            }
            else
            {
                Select(r.results[0]);
                timing = "Marker shown in " + ((Time.realtimeSinceStartup - queryStart) * 1000f).ToString("0") + " ms";
                message = "";
            }
        }));
    }

    void Select(ObjRec r)
    {
        target = r;
        choices.Clear();
        ShowMarker();
    }

    void ClearMarker()
    {
        if (marker) Destroy(marker);
        if (zone) Destroy(zone);
        marker = null; zone = null; target = null;
    }

    // ---------- marker: shape = status, opacity = confidence, big faint sphere = uncertainty ----------
    void ShowMarker()
    {
        if (marker) Destroy(marker);
        if (zone) Destroy(zone);
        if (target == null) return;

        PrimitiveType shape = target.status == "stale" ? PrimitiveType.Cube
                            : target.status == "not_found" ? PrimitiveType.Cylinder
                            : PrimitiveType.Sphere;
        Color col = target.status == "user_confirmed" ? new Color(0.2f, 0.5f, 1f)
                  : target.status == "stale" ? new Color(1f, 0.7f, 0.1f)
                  : target.status == "not_found" ? new Color(1f, 0.25f, 0.25f)
                  : new Color(0.2f, 0.9f, 0.3f);

        Vector3 p = new Vector3(target.position.x, target.position.y, target.position.z);

        col.a = Mathf.Clamp(target.confidence, 0.2f, 1f);
        marker = GameObject.CreatePrimitive(shape);
        Destroy(marker.GetComponent<Collider>());
        marker.name = "Marker";
        marker.transform.position = p + Vector3.up * 0.3f;
        marker.transform.localScale = Vector3.one * 0.14f;
        marker.GetComponent<Renderer>().sharedMaterial = Make(col, true);

        col.a = 0.15f;
        zone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(zone.GetComponent<Collider>());
        zone.name = "UncertaintyZone";
        zone.transform.position = p;
        zone.transform.localScale = Vector3.one * (0.2f + (1f - target.confidence) * 1.2f);
        zone.GetComponent<Renderer>().sharedMaterial = Make(col, true);
    }

    // ---------- user actions ----------
    void Confirm()
    {
        StartCoroutine(Post("/objects/" + target.object_id + "/confirm", "{}", txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            message = "Thanks, location confirmed.";
        }));
    }

    void NotHere()
    {
        StartCoroutine(Post("/objects/" + target.object_id + "/not_here", "{}", txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            correcting = true;
            message = "Marked as not here. Aim the crosshair at the real spot and press SPACE.";
        }));
    }

    void CorrectHere()
    {
        var cam = Camera.main;
        RaycastHit hit;
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 20f))
        {
            message = "Aim at a surface first.";
            return;
        }
        Vector3 p = hit.point + Vector3.up * 0.03f;
        string body = string.Format(CultureInfo.InvariantCulture,
            "{{\"position\":{{\"x\":{0:F3},\"y\":{1:F3},\"z\":{2:F3}}}}}", p.x, p.y, p.z);
        StartCoroutine(Post("/objects/" + target.object_id + "/move", body, txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            correcting = false;
            message = "Memory updated with the corrected location.";
        }));
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || Typing || target == null) return;

        if (kb.cKey.wasPressedThisFrame) correcting = !correcting;
        if (correcting && kb.spaceKey.wasPressedThisFrame) CorrectHere();

        // T = simulate someone moving the real object to the teacher's desk
        if (kb.tKey.wasPressedThisFrame && real.ContainsKey(target.label))
        {
            real[target.label].transform.position = new Vector3(0.6f, 0.8f, 4.6f);
            message = "(Simulated: someone moved the real " + target.label + ".)";
        }
    }

    static string Age(float s)
    {
        if (s < 90f) return s.ToString("0") + " s";
        if (s < 5400f) return (s / 60f).ToString("0") + " min";
        return (s / 3600f).ToString("0.0") + " h";
    }

    // ---------- on-screen interface ----------
    void OnGUI()
    {
        var big = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        big.normal.textColor = Color.white;
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 18 };
        var fld = new GUIStyle(GUI.skin.textField) { fontSize = 18 };

        if (Event.current.type == EventType.MouseDown && !fieldRect.Contains(Event.current.mousePosition))
            GUI.FocusControl(null);

        // top-left: query panel
        GUI.Box(new Rect(10, 10, 480, 190), "");
        GUI.Label(new Rect(20, 15, 440, 28), "Where is my...?", big);
        GUI.SetNextControlName("q");
        query = GUI.TextField(fieldRect, query, fld);
        Typing = GUI.GetNameOfFocusedControl() == "q";
        bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && Typing;
        if (GUI.Button(new Rect(330, 45, 150, 34), "Find", btn) || enter)
        {
            Find(query);
            if (enter) Event.current.Use();
        }
        GUI.Label(new Rect(20, 85, 460, 110), message + (timing != "" ? "\n" + timing : ""), big);

        for (int i = 0; i < choices.Count; i++)
        {
            var c = choices[i];
            string txt = c.label + " at " + c.place_name + " (" + (c.confidence * 100f).ToString("0") + "%)";
            if (GUI.Button(new Rect(10, 210 + i * 40, 480, 36), txt, btn)) Select(c);
        }

        var cam = Camera.main;

        // small labels on nearby real objects
        foreach (var kv in real)
        {
            if (!kv.Value) continue;
            if (Vector3.Distance(cam.transform.position, kv.Value.transform.position) > 2.5f) continue;
            Vector3 sp = cam.WorldToScreenPoint(kv.Value.transform.position + Vector3.up * 0.1f);
            if (sp.z > 0f) GUI.Label(new Rect(sp.x - 60, Screen.height - sp.y - 14, 120, 24), kv.Value.name, big);
        }

        if (target == null || marker == null) return;

        // distance + direction to the remembered location
        Vector3 tp = new Vector3(target.position.x, target.position.y, target.position.z);
        float dist = Vector3.Distance(cam.transform.position, tp);
        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        Vector3 to = Vector3.ProjectOnPlane(tp - cam.transform.position, Vector3.up);
        float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
        string dir = Mathf.Abs(ang) < 8f ? "straight ahead"
                   : Mathf.Abs(ang).ToString("0") + (ang > 0f ? " degrees right" : " degrees left");

        string info = target.label.ToUpper() + " - " + target.place_name + "\n"
                    + dist.ToString("0.0") + " m - " + dir + "\n"
                    + "Confidence " + (target.confidence * 100f).ToString("0") + "% - " + target.status
                    + " - last seen " + Age(target.age_s) + " ago";

        // floating label above the marker
        Vector3 ms = cam.WorldToScreenPoint(marker.transform.position + Vector3.up * 0.15f);
        if (ms.z > 0f) GUI.Label(new Rect(ms.x - 170, Screen.height - ms.y - 70, 340, 70), info, big);

        // bottom panel with controls
        float w = 640f;
        float x = (Screen.width - w) / 2f;
        GUI.Box(new Rect(x, Screen.height - 190, w, 180), "");
        GUI.Label(new Rect(x + 10, Screen.height - 185, w - 20, 80), info, big);
        if (GUI.Button(new Rect(x + 10, Screen.height - 95, 190, 40), "Found it", btn)) Confirm();
        if (GUI.Button(new Rect(x + 210, Screen.height - 95, 190, 40), "Not here", btn)) NotHere();
        if (GUI.Button(new Rect(x + 410, Screen.height - 95, 220, 40), correcting ? "Cancel correct" : "Correct (C)", btn)) correcting = !correcting;
        GUI.Label(new Rect(x + 10, Screen.height - 48, w - 20, 40), "Keys: C = correct location, T = simulate someone moving the object", big);

        if (correcting)
        {
            GUI.Label(new Rect(Screen.width / 2 - 8, Screen.height / 2 - 14, 30, 30), "+", big);
            GUI.Label(new Rect(Screen.width / 2 - 200, Screen.height / 2 + 20, 400, 30), "Aim at the real spot, press SPACE", big);
        }
    }
}