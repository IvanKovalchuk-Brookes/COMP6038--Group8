using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class RequirementsPanel : MonoBehaviour
{
    static readonly bool[] done = new bool[11];
    public static float LastMs = -1f;
    public static void Mark(int fr) { if (fr >= 1 && fr <= 10) done[fr] = true; }

    bool open;
    int stored, errN;
    float meanErr, maxErr;
    readonly Dictionary<string, Vector3> last = new Dictionary<string, Vector3>();

    void Awake()
    {
        for (int i = 0; i < done.Length; i++) done[i] = false;
        LastMs = -1f;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !ARDemo.Typing && kb.rKey.wasPressedThisFrame) open = !open;

        var recs = FoundList.Current;
        stored = recs != null ? recs.Length : 0;
        if (stored == 0)
        {
            last.Clear();
            meanErr = 0f; maxErr = 0f; errN = 0;
            return;
        }
        done[3] = true;

        float sum = 0f;
        maxErr = 0f;
        errN = 0;
        foreach (var r in recs)
        {
            if (r == null || r.position == null) continue;
            var p = new Vector3(r.position.x, r.position.y, r.position.z);

            Vector3 prev;
            if (last.TryGetValue(r.label, out prev))
            {
                Vector3 d = p - prev;
                d.y = 0f;
                if (d.magnitude > 0.3f) done[4] = true;     // memory position moved
            }
            last[r.label] = p;

            if (r.confidence < 0.75f) done[8] = true;        // marker has faded

            GameObject real;
            if (RealWorld.Items.TryGetValue(r.label, out real) && real)
            {
                Vector3 e = p - real.transform.position;
                e.y = 0f;
                sum += e.magnitude;
                maxErr = Mathf.Max(maxErr, e.magnitude);
                errN++;
            }
        }
        meanErr = errN > 0 ? sum / errN : 0f;
    }

    void Row(float x, ref float y, string text, int state)
    {
        Color old = GUI.color;
        GUI.color = state == 1 ? new Color(0.3f, 0.85f, 0.4f)
                  : state == 2 ? new Color(1f, 0.75f, 0.2f)
                  : state == 3 ? new Color(1f, 0.3f, 0.3f)
                  : new Color(0.6f, 0.6f, 0.6f);
        GUI.DrawTexture(new Rect(x + 10, y + 7f, 10f, 10f), Texture2D.whiteTexture);
        GUI.color = old;

        var s = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        s.normal.textColor = Color.white;
        GUI.Label(new Rect(x + 28, y, 464, 24), text, s);
        y += 26f;
    }

    void OnGUI()
    {
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 15 };
        if (GUI.Button(new Rect(130, 10, 170, 30), open ? "Hide requirements" : "Requirements (R)", btn)) open = !open;
        if (!open) return;

        var head = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        head.normal.textColor = Color.white;

        float x = 10f, y0 = ARDemo.SearchOpen ? 230f : 50f;
        GUI.Box(new Rect(x, y0, 500f, 300f), "");
        GUI.Label(new Rect(x + 10, y0 + 4, 480, 24), "Requirements (Design Report)", head);
        float y = y0 + 32f;

        int s1 = stored >= 8 ? 1 : stored > 0 ? 2 : 0;
        Row(x, ref y, "FR1  Finds 80%+ of objects   (" + stored + "/10 remembered)", s1);

        int s2 = errN == 0 ? 0 : maxErr < 0.15f ? 1 : meanErr < 0.15f ? 2 : 3;
        string e2 = errN == 0 ? "" : "   (mean " + (meanErr * 100f).ToString("0") + " cm, max " + (maxErr * 100f).ToString("0") + " cm)";
        Row(x, ref y, "FR2  Position error under 15 cm" + e2, s2);

        Row(x, ref y, "FR3  Stores object, place and time   (" + stored + " stored)", done[3] ? 1 : 0);
        Row(x, ref y, "FR4  Moves after 2 sightings", done[4] ? 1 : 0);
        Row(x, ref y, "FR5  Natural-language query (stand-in, Will's module)", 2);
        Row(x, ref y, "FR6  Returns the best match", done[6] ? 1 : 0);

        int s7 = done[7] ? 1 : (LastMs >= 0f ? 3 : 0);
        string e7 = LastMs >= 0f ? "   (" + LastMs.ToString("0") + " ms)" : "";
        Row(x, ref y, "FR7  Marker, label, distance within 2 s" + e7, s7);

        Row(x, ref y, "FR8  Marker fades with age", done[8] ? 1 : 0);
        Row(x, ref y, "FR9  Confirm / correct a location", done[9] ? 1 : 0);
        Row(x, ref y, "FR10  None found: asks, never guesses", done[10] ? 1 : 0);
    }
}