using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class FoundList : MonoBehaviour
{
    const string Memory = "http://127.0.0.1:8001";
    public static ObjRec[] Current = new ObjRec[0];
    public bool resetOnStart = true;
    ObjRec[] recs = new ObjRec[0];

    IEnumerator Start()
    {
        if (resetOnStart) yield return StartCoroutine(ResetMemory());
        while (true)
        {
            using (var req = UnityWebRequest.Get(Memory + "/objects"))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var l = JsonUtility.FromJson<ObjList>("{\"items\":" + req.downloadHandler.text + "}");
                    if (l.items != null) { recs = l.items; Current = recs; }
                }
            }
            yield return new WaitForSeconds(1.5f);
        }
    }

    IEnumerator ResetMemory()
    {
        using (var req = new UnityWebRequest(Memory + "/reset", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}"));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
        }
        recs = new ObjRec[0];
        Current = recs;
    }

    void ClearData()
    {
        if (ARDemo.Instance != null) ARDemo.Instance.ClearAll();
        StartCoroutine(ResetMemory());
    }

    void MoveItems()
    {
        if (RealWorld.Instance != null) RealWorld.Instance.Respawn();
    }

    void OnGUI()
    {
        var head = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        head.normal.textColor = Color.white;
        var row = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
        var small = new GUIStyle(GUI.skin.button) { fontSize = 13 };

        float w = 380f, x = Screen.width - w - 10f, y = 100f;
        float top = 64f;
        float avail = Screen.height - y - 20f;
        int n = Mathf.Max(1, recs.Length);
        float rowH = Mathf.Clamp((avail - top) / n, 18f, 26f);
        float h = top + n * rowH;

        GUI.Box(new Rect(x, y, w, h), "");
        GUI.Label(new Rect(x + 10, y + 4, 250, 24), "Remembered (" + recs.Length + "/10)", head);

        float bw = (w - 40f) / 3f;
        if (GUI.Button(new Rect(x + 10, y + 32, bw, 24), "Item locations", small)) MoveItems();
        if (GUI.Button(new Rect(x + 20 + bw, y + 32, bw, 24), "Clear data", small)) ClearData();
        if (GUI.Button(new Rect(x + 30 + 2 * bw, y + 32, bw, 24), "Reset all", small))
        {
            MoveItems();
            ClearData();
        }

        var demo = ARDemo.Instance;
        Color old = GUI.color;
        for (int i = 0; i < recs.Length; i++)
        {
            var r = recs[i];
            float ry = y + top + i * rowH;
            bool selected = demo != null && demo.target != null && demo.target.object_id == r.object_id;

            GUI.color = r.status == "not_found" ? new Color(1f, 0.3f, 0.3f)
                      : r.status == "stale" ? new Color(1f, 0.75f, 0.2f)
                      : r.status == "user_confirmed" ? new Color(0.3f, 0.6f, 1f)
                      : new Color(0.3f, 0.85f, 0.4f);
            GUI.DrawTexture(new Rect(x + 10, ry + rowH / 2f - 4f, 8f, 8f), Texture2D.whiteTexture);
            GUI.color = old;

            string t = (selected ? "> " : "") + r.label + "  |  " + r.place_name + "  |  " + (r.confidence * 100f).ToString("0") + "%";
            if (GUI.Button(new Rect(x + 24, ry, w - 34, rowH - 2f), t, row) && demo != null)
            {
                if (selected) demo.Deselect();
                else demo.Pick(r);
            }
        }
    }
}