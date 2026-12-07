using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class YoloDet
{
    public string @object;
    public float confidence;
    public float[] position;
}

[Serializable]
public class YoloDetList { public YoloDet[] items; }

public class YoloBridge : MonoBehaviour
{
    const string Perception = "http://127.0.0.1:8000";
    const string Memory = "http://127.0.0.1:8001";
    public float interval = 1.5f;
    public int width = 960, height = 540;
    public float planeY = 0.75f;   // desk-top height

    Camera capCam;
    RenderTexture rt;
    Texture2D tex;
    string status = "YOLO: starting...";
    bool busy;

    static string F(float v) { return v.ToString("F4", CultureInfo.InvariantCulture); }

    IEnumerator Put(string path, string json)
    {
        using (var req = new UnityWebRequest(Memory + path, "PUT"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
        }
    }

    void Place(string id, string name, float cx, float cy, float cz, float sx, float sy, float sz)
    {
        string j = "{\"place_id\":\"" + id + "\",\"name\":\"" + name + "\","
                 + "\"center\":{\"x\":" + F(cx) + ",\"y\":" + F(cy) + ",\"z\":" + F(cz) + "},"
                 + "\"size\":{\"x\":" + F(sx) + ",\"y\":" + F(sy) + ",\"z\":" + F(sz) + "}}";
        StartCoroutine(Put("/places", j));
    }

    IEnumerator Start()
    {
        yield return null;
        Place("teacher_desk", "teacher's desk", 0f, 0.8f, 4.5f, 1.6f, 0.3f, 0.8f);
        Place("desk_1", "desk 1", -2f, 0.8f, 2.5f, 1.4f, 0.3f, 0.7f);
        Place("desk_2", "desk 2", 0f, 0.8f, 2.5f, 1.4f, 0.3f, 0.7f);
        Place("desk_3", "desk 3", 2f, 0.8f, 2.5f, 1.4f, 0.3f, 0.7f);
        Place("desk_4", "desk 4", -2f, 0.8f, 0.8f, 1.4f, 0.3f, 0.7f);
        Place("shelf", "shelf", 3.6f, 1.2f, 0.5f, 0.4f, 1.6f, 1.2f);
        Place("windowsill", "windowsill", -3.7f, 1.0f, 2.5f, 0.3f, 0.2f, 3.0f);

        var cam = Camera.main;
        var go = new GameObject("YoloCaptureCamera");
        go.transform.SetParent(cam.transform, false);
        capCam = go.AddComponent<Camera>();
        capCam.CopyFrom(cam);
        capCam.cullingMask = cam.cullingMask & ~(1 << LayerMask.NameToLayer("UI"));
        capCam.transform.localPosition = Vector3.zero;
        capCam.transform.localRotation = Quaternion.identity;
        rt = new RenderTexture(width, height, 24);
        capCam.targetTexture = rt;
        capCam.depth = cam.depth - 1;
        tex = new Texture2D(width, height, TextureFormat.RGB24, false);

        var wait = new WaitForSeconds(interval);
        while (true)
        {
            yield return wait;
            if (!busy) yield return Capture();
        }
    }

    IEnumerator Capture()
    {
        busy = true;
        yield return new WaitForEndOfFrame();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        byte[] jpg = tex.EncodeToJPG(85);

        Vector3 p = capCam.transform.position;
        Quaternion q = capCam.transform.rotation;
        float vfov = capCam.fieldOfView;
        float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov * Mathf.Deg2Rad / 2f) * ((float)width / height)) * Mathf.Rad2Deg;
        string meta = "{\"position\":[" + F(p.x) + "," + F(p.y) + "," + F(p.z) + "],"
                    + "\"rotation\":[" + F(q.x) + "," + F(q.y) + "," + F(q.z) + "," + F(q.w) + "],"
                    + "\"hfov_deg\":" + F(hfov) + ",\"plane_y\":" + F(planeY) + "}";

        var form = new List<IMultipartFormSection>();
        form.Add(new MultipartFormFileSection("image", jpg, "f.jpg", "image/jpeg"));
        form.Add(new MultipartFormDataSection("meta", meta));

        using (var req = UnityWebRequest.Post(Perception + "/snapshot", form))
        {
            req.timeout = 60;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                status = "YOLO server error: " + req.error;
            }
            else
            {
                var list = JsonUtility.FromJson<YoloDetList>("{\"items\":" + req.downloadHandler.text + "}");
                var sb = new StringBuilder("YOLO sees: ");
                if (list.items == null || list.items.Length == 0) sb.Append("nothing");
                else
                    foreach (var d in list.items)
                        sb.Append(d.@object + " " + d.confidence.ToString("0.00", CultureInfo.InvariantCulture) + "  ");
                status = sb.ToString();
            }
        }
        busy = false;
    }

    void OnGUI()
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
        s.normal.textColor = Color.white;
        GUI.Box(new Rect(Screen.width - 450, 10, 440, 80), "");
        GUI.Label(new Rect(Screen.width - 440, 15, 420, 70), status, s);
    }
}