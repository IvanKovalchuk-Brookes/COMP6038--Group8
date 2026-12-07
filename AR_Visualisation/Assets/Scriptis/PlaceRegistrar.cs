using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class PlaceRegistrar : MonoBehaviour
{
    const string Memory = "http://127.0.0.1:8001";
    static string F(float v) { return v.ToString("F3", CultureInfo.InvariantCulture); }

    IEnumerator Put(RoomLayout.Desk d)
    {
        string j = "{\"place_id\":\"" + d.id + "\",\"name\":\"" + d.name + "\","
                 + "\"center\":{\"x\":" + F(d.x) + ",\"y\":0.8,\"z\":" + F(d.z) + "},"
                 + "\"size\":{\"x\":" + F(d.w) + ",\"y\":0.3,\"z\":" + F(d.d) + "}}";
        using (var req = new UnityWebRequest(Memory + "/places", "PUT"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(j));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
        }
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(0.5f);
        foreach (var d in RoomLayout.Desks) StartCoroutine(Put(d));
    }
}