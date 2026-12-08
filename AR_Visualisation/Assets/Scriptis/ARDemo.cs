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
    public static bool SearchOpen = true;
    public static float SearchBottom = 170f;   // lets other panels sit right under the search panel
    public static ARDemo Instance;
    const string Base = "http://127.0.0.1:8001";

    Dictionary<string, GameObject> real { get { return RealWorld.Items; } }
    readonly List<ObjRec> choices = new List<ObjRec>();
    [NonSerialized] public ObjRec target;
    GameObject marker, zone;
    Vector3 markerBase;
    string query = "";
    string message = "";
    string timing = "";
    float queryStart, refreshAt;
    Rect fieldRect = new Rect(20, 80, 300, 34);

    // simple rule-based stand-in for the natural-language module
    static readonly KeyValuePair<string, string[]>[] vocab =
    {
        new KeyValuePair<string, string[]>("cell phone", new[] { "cell phone", "phone", "mobile", "smartphone", "iphone" }),
        new KeyValuePair<string, string[]>("laptop", new[] { "laptop", "computer", "macbook" }),
        new KeyValuePair<string, string[]>("mouse", new[] { "mouse" }),
        new KeyValuePair<string, string[]>("keyboard", new[] { "keyboard" }),
        new KeyValuePair<string, string[]>("cup", new[] { "cup", "mug" }),
        new KeyValuePair<string, string[]>("bottle", new[] { "bottle", "flask", "thermos" }),
        new KeyValuePair<string, string[]>("backpack", new[] { "backpack", "bag", "rucksack", "bookbag" }),
        new KeyValuePair<string, string[]>("book", new[] { "book", "diary", "textbook" }),
        new KeyValuePair<string, string[]>("scissors", new[] { "scissors" }),
        new KeyValuePair<string, string[]>("remote", new[] { "remote", "controller", "clicker" }),
    };
    static readonly HashSet<string> filler = new HashSet<string>
    {
        "where", "wheres", "is", "are", "was", "my", "the", "a", "an", "did", "do", "i", "leave", "left",
        "put", "find", "show", "me", "lost", "can", "you", "please", "it", "to", "of", "have", "know",
        "tell", "locate", "look", "for", "s", "whats", "what"
    };

    static string Extract(string input)
    {
        var sb = new StringBuilder(" ");
        foreach (char ch in input.ToLowerInvariant()) sb.Append(char.IsLetter(ch) ? ch : ' ');
        sb.Append(' ');
        string s = sb.ToString();

        int best = -1;
        string bestLabel = null;
        foreach (var v in vocab)
            foreach (var kw in v.Value)
            {
                int i1 = s.LastIndexOf(" " + kw + " ", StringComparison.Ordinal);
                int i2 = s.LastIndexOf(" " + kw + "s ", StringComparison.Ordinal);
                int i = Mathf.Max(i1, i2);
                if (i > best) { best = i; bestLabel = v.Key; }
            }
        if (bestLabel != null) return bestLabel;

        var rest = new List<string>();
        foreach (var w in s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            if (!filler.Contains(w)) rest.Add(w);
        return rest.Count == 0 ? null : string.Join(" ", rest);
    }

    void Awake() { Instance = this; SearchOpen = true; target = null; }

    static Material Make(Color c, bool transparent)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Cull", 0f);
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

    // ---------- query ----------
    void Find(string input)
    {
        string label = string.IsNullOrWhiteSpace(input) ? null : Extract(input);
        if (label == null)
        {
            message = "Type what you are looking for, e.g. cup.";
            return;
        }
        queryStart = Time.realtimeSinceStartup;
        choices.Clear();
        ClearMarker();
        StartCoroutine(Get("/find?label=" + UnityWebRequest.EscapeURL(label), txt =>
        {
            var r = JsonUtility.FromJson<QueryRes>(txt);
            if (r.results == null || r.results.Length == 0)
            {
                message = "I have no memory of '" + label + "'. I won't guess.";
                timing = "";
                RequirementsPanel.Mark(10);
            }
            else if (r.match == "several")
            {
                choices.AddRange(r.results);
                message = "I found several '" + r.normalised_label + "'. Which one?";
                RequirementsPanel.Mark(10);
            }
            else
            {
                Select(r.results[0]);
                float ms = (Time.realtimeSinceStartup - queryStart) * 1000f;
                timing = "Marker shown in " + ms.ToString("0") + " ms";
                message = "";
                RequirementsPanel.LastMs = ms;
                RequirementsPanel.Mark(6);
                if (ms <= 2000f) RequirementsPanel.Mark(7);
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

    public void ClearAll()
    {
        ClearMarker();
        choices.Clear();
        timing = "";
        message = "";
        query = "";
    }

    public void Deselect()
    {
        ClearMarker();
        timing = "";
        message = "";
    }

    public void Pick(ObjRec r)
    {
        timing = "";
        message = "";
        Select(r);
    }

    // ---------- marker: a small checkpoint arrow pointing down at the object ----------
    void ShowMarker()
    {
        if (marker) Destroy(marker);
        if (zone) Destroy(zone);
        marker = null; zone = null;
        if (target == null) return;

        Color col = target.status == "user_confirmed" ? new Color(0.2f, 0.5f, 1f)
                  : target.status == "stale" ? new Color(1f, 0.7f, 0.1f)
                  : target.status == "not_found" ? new Color(1f, 0.25f, 0.25f)
                  : new Color(0.2f, 0.9f, 0.3f);
        Vector3 p = new Vector3(target.position.x, target.position.y, target.position.z);

        col.a = Mathf.Clamp(target.confidence, 0.25f, 1f);
        var mat = Make(col, true);

        marker = new GameObject("Marker");
        markerBase = p + Vector3.up * 0.12f;
        marker.transform.position = markerBase;

        var tip = new GameObject("Tip");
        tip.transform.SetParent(marker.transform, false);
        tip.transform.localPosition = new Vector3(0f, 0.16f, 0f);
        tip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        tip.AddComponent<MeshFilter>().sharedMesh = ArrowMesh.Cone(20, 0.07f, 0.16f);
        tip.AddComponent<MeshRenderer>().sharedMaterial = mat;

        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(shaft.GetComponent<Collider>());
        shaft.transform.SetParent(marker.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.22f, 0f);
        shaft.transform.localScale = new Vector3(0.035f, 0.06f, 0.035f);
        shaft.GetComponent<Renderer>().sharedMaterial = mat;

        if (target.status == "stale" || target.status == "not_found")
        {
            var badge = GameObject.CreatePrimitive(target.status == "stale" ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(badge.GetComponent<Collider>());
            badge.transform.SetParent(marker.transform, false);
            badge.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            badge.transform.localScale = Vector3.one * 0.06f;
            if (target.status == "not_found") badge.transform.localRotation = Quaternion.Euler(0f, 45f, 45f);
            badge.GetComponent<Renderer>().sharedMaterial = mat;
        }

        if (target.confidence < 0.75f)
        {
            RequirementsPanel.Mark(8);
            Color zc = col;
            zc.a = 0.25f;
            zone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(zone.GetComponent<Collider>());
            zone.name = "UncertaintyZone";
            float d = 0.15f + (1f - target.confidence) * 1.0f;
            zone.transform.position = new Vector3(p.x, p.y - 0.004f, p.z);
            zone.transform.localScale = new Vector3(d, 0.002f, d);
            zone.GetComponent<Renderer>().sharedMaterial = Make(zc, true);
        }
    }

    // ---------- user actions ----------
    void Confirm()
    {
        StartCoroutine(Post("/objects/" + target.object_id + "/confirm", "{}", txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            message = "Thanks, location confirmed.";
            RequirementsPanel.Mark(9);
        }));
    }

    void NotHere()
    {
        StartCoroutine(Post("/objects/" + target.object_id + "/not_here", "{}", txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            message = "Marked as not here. Press Correct to jump to the real location.";
            RequirementsPanel.Mark(9);
        }));
    }

    // In the simulation we know where the real object is, so Correct takes that position
    // (it stands in for a real user pointing at the true spot).
    void CorrectHere()
    {
        if (target == null) return;
        GameObject realObj;
        if (!real.TryGetValue(target.label, out realObj) || realObj == null)
        {
            message = "No real " + target.label + " in the scene to read the position from.";
            return;
        }
        Vector3 p = realObj.transform.position + Vector3.up * 0.02f;
        string body = "{\"position\":{\"x\":" + p.x.ToString("F3", CultureInfo.InvariantCulture)
                    + ",\"y\":" + p.y.ToString("F3", CultureInfo.InvariantCulture)
                    + ",\"z\":" + p.z.ToString("F3", CultureInfo.InvariantCulture) + "}}";
        StartCoroutine(Post("/objects/" + target.object_id + "/move", body, txt =>
        {
            target = JsonUtility.FromJson<ObjRec>(txt);
            ShowMarker();
            message = "Memory corrected to the real location.";
            RequirementsPanel.Mark(9);
        }));
    }

    void Update()
    {
        if (marker != null)
            marker.transform.position = markerBase + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.04f);

        // keep the marker in step with the memory, so fading is visible live
        if (target != null && Time.time > refreshAt)
        {
            refreshAt = Time.time + 1.5f;
            var cur = FoundList.Current;
            if (cur != null)
                foreach (var r in cur)
                {
                    if (r == null || r.position == null || r.object_id != target.object_id) continue;
                    float dp = Vector3.Distance(new Vector3(r.position.x, r.position.y, r.position.z),
                                                new Vector3(target.position.x, target.position.y, target.position.z));
                    if (Mathf.Abs(r.confidence - target.confidence) > 0.02f || r.status != target.status || dp > 0.05f)
                    {
                        target = r;
                        ShowMarker();
                    }
                    else target.age_s = r.age_s;
                    break;
                }
        }

        var kb = Keyboard.current;
        if (kb == null || Typing || target == null) return;

        if (kb.cKey.wasPressedThisFrame) CorrectHere();

        // T = simulate someone moving the real object to a free spot (press again to move it again)
        if (kb.tKey.wasPressedThisFrame && RealWorld.Instance != null && RealWorld.Instance.MoveToFreeSpot(target.label))
            message = "(Simulated: someone moved the real " + target.label + ".)";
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
        var small = new GUIStyle(GUI.skin.button) { fontSize = 15 };
        var fld = new GUIStyle(GUI.skin.textField) { fontSize = 18 };
        var hint = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        hint.normal.textColor = new Color(0.6f, 0.6f, 0.6f);

        if (GUI.Button(new Rect(10, 10, 110, 30), SearchOpen ? "Hide search" : "Search", small))
            SearchOpen = !SearchOpen;

        if (Event.current.type == EventType.MouseDown && !(SearchOpen && fieldRect.Contains(Event.current.mousePosition)))
            GUI.FocusControl(null);

        if (SearchOpen)
        {
            bool hasText = message != "" || timing != "";
            float ph = hasText ? 175f : 125f;
            SearchBottom = 45f + ph;
            GUI.Box(new Rect(10, 45, 480, ph), "");
            GUI.Label(new Rect(20, 50, 440, 28), "Where is my...?", big);
            GUI.SetNextControlName("q");
            query = GUI.TextField(fieldRect, query, fld);
            Typing = GUI.GetNameOfFocusedControl() == "q";
            if (string.IsNullOrEmpty(query) && !Typing)
                GUI.Label(new Rect(26, 83, 280, 30), "e.g. cup, or where is my phone?", hint);
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && Typing;
            if (GUI.Button(new Rect(330, 80, 150, 34), "Find", btn) || enter)
            {
                Find(query);
                if (enter) Event.current.Use();
            }
            if (hasText)
                GUI.Label(new Rect(20, 120, 460, 95), message + (message != "" && timing != "" ? "\n" : "") + timing, big);

            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                string txt = c.label + " at " + c.place_name + " (" + (c.confidence * 100f).ToString("0") + "%)";
                if (GUI.Button(new Rect(10, 45 + ph + 10 + i * 40, 480, 36), txt, btn)) Select(c);
            }
        }
        else
        {
            Typing = false;
            SearchBottom = 40f;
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

        // distance + direction (follows the route when there is one)
        Vector3 tp = new Vector3(target.position.x, target.position.y, target.position.z);
        bool routed = PathGuide.Instance != null && PathGuide.Instance.HasPath;
        float dist = routed ? PathGuide.Instance.Length : Vector3.Distance(cam.transform.position, tp);
        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        Vector3 to = Vector3.ProjectOnPlane((routed ? PathGuide.Instance.Next : tp) - cam.transform.position, Vector3.up);
        float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
        string dir = Mathf.Abs(ang) < 8f ? "straight ahead"
                   : Mathf.Abs(ang).ToString("0") + (ang > 0f ? " degrees right" : " degrees left");

        string info = target.label.ToUpper() + " - " + target.place_name + "\n"
                    + dist.ToString("0.0") + " m - " + dir + "\n"
                    + "Confidence " + (target.confidence * 100f).ToString("0") + "% - " + target.status
                    + " - last seen " + Age(target.age_s) + " ago";

        // floating label above the marker
        Vector3 ms = cam.WorldToScreenPoint(marker.transform.position + Vector3.up * 0.45f);
        if (ms.z > 0f) GUI.Label(new Rect(ms.x - 170, Screen.height - ms.y - 70, 340, 70), info, big);

        // bottom panel with controls
        float w = 640f;
        float x = (Screen.width - w) / 2f;
        GUI.Box(new Rect(x, Screen.height - 190, w, 180), "");
        GUI.Label(new Rect(x + 10, Screen.height - 185, w - 20, 80), info, big);
        if (GUI.Button(new Rect(x + 10, Screen.height - 95, 190, 40), "Found it", btn)) Confirm();
        if (GUI.Button(new Rect(x + 210, Screen.height - 95, 190, 40), "Not here", btn)) NotHere();
        if (GUI.Button(new Rect(x + 410, Screen.height - 95, 220, 40), "Correct (C)", btn)) CorrectHere();
        GUI.Label(new Rect(x + 10, Screen.height - 48, w - 20, 40), "Keys: C = correct location, T = simulate someone moving the object", big);
    }
}