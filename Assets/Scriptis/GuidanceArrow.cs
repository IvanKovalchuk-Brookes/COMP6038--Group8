using System.Collections.Generic;
using UnityEngine;

public class GuidanceArrow : MonoBehaviour
{
    GameObject arrow;
    Material mat;

    static Mesh Cone(int seg, float radius, float length)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(0, 0, length));
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0));
        }
        verts.Add(Vector3.zero);
        for (int i = 0; i < seg; i++)
        {
            int j = (i + 1) % seg;
            tris.AddRange(new[] { 0, 1 + i, 1 + j });
            tris.AddRange(new[] { seg + 1, 1 + j, 1 + i });
        }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        return m;
    }

    void Start()
    {
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetFloat("_Cull", 0f);

        arrow = new GameObject("GuidanceArrow");
        arrow.layer = LayerMask.NameToLayer("UI");

        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(shaft.GetComponent<Collider>());
        shaft.transform.SetParent(arrow.transform, false);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shaft.transform.localScale = new Vector3(0.035f, 0.12f, 0.035f);
        shaft.GetComponent<Renderer>().sharedMaterial = mat;
        shaft.layer = arrow.layer;

        var head = new GameObject("Head");
        head.transform.SetParent(arrow.transform, false);
        head.transform.localPosition = new Vector3(0, 0, 0.12f);
        head.AddComponent<MeshFilter>().sharedMesh = Cone(16, 0.075f, 0.14f);
        head.AddComponent<MeshRenderer>().sharedMaterial = mat;
        head.layer = arrow.layer;
        arrow.SetActive(false);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        var demo = ARDemo.Instance;
        if (cam == null || demo == null || demo.target == null || demo.target.position == null)
        {
            arrow.SetActive(false);
            return;
        }
        var t = demo.target;
        Vector3 tp = new Vector3(t.position.x, t.position.y + 0.3f, t.position.z);
        Vector3 flat = Vector3.ProjectOnPlane(tp - cam.transform.position, Vector3.up);
        if (flat.magnitude < 0.7f)
        {
            arrow.SetActive(false);   // you have arrived
            return;
        }
        arrow.SetActive(true);
        Vector3 dir = (tp - cam.transform.position).normalized;
        arrow.transform.position = cam.transform.position + cam.transform.forward * 1.0f - cam.transform.up * 0.35f;
        arrow.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        Color c = t.status == "user_confirmed" ? new Color(0.2f, 0.5f, 1f)
                : t.status == "stale" ? new Color(1f, 0.7f, 0.1f)
                : t.status == "not_found" ? new Color(1f, 0.25f, 0.25f)
                : new Color(0.2f, 0.9f, 0.3f);
        mat.SetColor("_BaseColor", c);
    }
}