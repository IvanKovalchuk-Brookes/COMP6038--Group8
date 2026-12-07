using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class SimulatedScanner : MonoBehaviour
{
    const string Base = "http://127.0.0.1:8001";
    public float interval = 0.5f;
    public float fov = 70f;      // same cone the memory service uses
    public float range = 3f;
    public float noise = 0.015f;

    static string F(float v) { return v.ToString("F3", CultureInfo.InvariantCulture); }

    IEnumerator Send(string method, string path, string json)
    {
        using (var req = new UnityWebRequest(Base + path, method))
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
        StartCoroutine(Send("PUT", "/places", j));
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

        var wait = new WaitForSeconds(interval);
        while (true)
        {
            yield return wait;
            var cam = Camera.main;
            if (cam == null) continue;

            var seen = new List<string>();
            var obs = new StringBuilder("{\"observations\":[");
            foreach (var kv in RealWorld.Items)
            {
                Vector3 p = kv.Value.transform.position;
                Vector3 v = p - cam.transform.position;
                float d = v.magnitude;
                if (d > range || d < 0.01f) continue;
                if (Vector3.Angle(cam.transform.forward, v) > fov / 2f) continue;
                p += Random.insideUnitSphere * noise;
                if (seen.Count > 0) obs.Append(",");
                obs.Append("{\"label\":\"" + kv.Key + "\",\"position\":{\"x\":" + F(p.x) + ",\"y\":" + F(p.y)
                         + ",\"z\":" + F(p.z) + "},\"confidence\":0.9,\"source\":\"mock\"}");
                seen.Add(kv.Key);
            }
            obs.Append("]}");
            if (seen.Count > 0) StartCoroutine(Send("POST", "/observations/batch", obs.ToString()));

            var q = cam.transform.rotation;
            var labels = new StringBuilder();
            for (int i = 0; i < seen.Count; i++)
            {
                if (i > 0) labels.Append(",");
                labels.Append("\"" + seen[i] + "\"");
            }
            string view = "{\"camera_position\":{\"x\":" + F(cam.transform.position.x) + ",\"y\":" + F(cam.transform.position.y)
                        + ",\"z\":" + F(cam.transform.position.z) + "},\"camera_rotation\":[" + F(q.x) + "," + F(q.y)
                        + "," + F(q.z) + "," + F(q.w) + "],\"detected_labels\":[" + labels + "]}";
            StartCoroutine(Send("POST", "/views", view));
        }
    }
}