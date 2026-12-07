using System.Collections.Generic;
using UnityEngine;

public class RealWorld : MonoBehaviour
{
    public static readonly Dictionary<string, GameObject> Items = new Dictionary<string, GameObject>();

    [Header("Optional realistic models (drag from the Project panel)")]
    public GameObject laptopModel;
    public GameObject keyboardModel;
    public GameObject scissorsModel;
    public float laptopYaw, keyboardYaw, scissorsYaw;

    static Material Mat(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        return m;
    }

    GameObject Root(string label, float x, float y, float z)
    {
        var g = new GameObject(label);
        g.transform.SetParent(transform);
        g.transform.position = new Vector3(x, y, z);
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

    // Puts a real model on the object: scales it to targetSize (longest side, metres)
    // and sits it on the surface at the object's position.
    void UseModel(GameObject root, GameObject prefab, float targetSize, float bottomOffset, float yaw)
    {
        var m = Instantiate(prefab, root.transform);
        m.transform.localPosition = Vector3.zero;
        m.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        m.transform.localScale = Vector3.one;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;

        Bounds bb = rs[0].bounds;
        foreach (var r in rs) bb.Encapsulate(r.bounds);
        float cur = Mathf.Max(bb.size.x, bb.size.z);
        if (cur > 0.0001f) m.transform.localScale = Vector3.one * (targetSize / cur);

        bb = rs[0].bounds;
        foreach (var r in rs) bb.Encapsulate(r.bounds);
        Vector3 p = root.transform.position;
        m.transform.position += new Vector3(p.x - bb.center.x, (p.y + bottomOffset) - bb.min.y, p.z - bb.center.z);
    }

    void Start()
    {
        Items.Clear();
        float b = -0.01f;
        GameObject g;

        g = Root("cell phone", -2.2f, 0.76f, 2.4f);
        Part(g, PrimitiveType.Cube, 0, b + 0.004f, 0, 0.07f, 0.008f, 0.14f, new Color(0.1f, 0.1f, 0.12f));

        g = Root("laptop", 0.1f, 0.76f, 2.5f);
        if (laptopModel != null) UseModel(g, laptopModel, 0.33f, b, laptopYaw);
        else
        {
            Part(g, PrimitiveType.Cube, 0, b + 0.008f, 0, 0.32f, 0.016f, 0.22f, new Color(0.6f, 0.6f, 0.65f));
            Part(g, PrimitiveType.Cube, 0, b + 0.12f, 0.1f, 0.32f, 0.22f, 0.01f, new Color(0.15f, 0.2f, 0.35f));
        }

        g = Root("mouse", 0.5f, 0.76f, 2.6f);
        Part(g, PrimitiveType.Cube, 0, b + 0.015f, 0, 0.06f, 0.03f, 0.1f, Color.black);

        g = Root("keyboard", 2.0f, 0.76f, 2.3f);
        if (keyboardModel != null) UseModel(g, keyboardModel, 0.44f, b, keyboardYaw);
        else Part(g, PrimitiveType.Cube, 0, b + 0.01f, 0, 0.44f, 0.02f, 0.15f, new Color(0.25f, 0.25f, 0.28f));

        g = Root("cup", 0.3f, 0.76f, 4.4f);
        Part(g, PrimitiveType.Cylinder, 0, b + 0.045f, 0, 0.08f, 0.045f, 0.08f, new Color(0.85f, 0.2f, 0.2f));

        g = Root("bottle", -3.7f, 1.05f, 2.0f);
        Part(g, PrimitiveType.Cylinder, 0, -0.05f + 0.11f, 0, 0.07f, 0.11f, 0.07f, new Color(0.2f, 0.5f, 0.9f));

        g = Root("backpack", -2.1f, 0.76f, 0.8f);
        Part(g, PrimitiveType.Cube, 0, b + 0.2f, 0, 0.3f, 0.4f, 0.2f, new Color(0.2f, 0.55f, 0.3f));

        g = Root("book", 3.6f, 1.3f, 0.4f);
        Part(g, PrimitiveType.Cube, 0, -0.025f + 0.015f, 0, 0.2f, 0.03f, 0.15f, new Color(0.9f, 0.55f, 0.15f));

        g = Root("scissors", -0.4f, 0.76f, 4.6f);
        if (scissorsModel != null) UseModel(g, scissorsModel, 0.17f, b, scissorsYaw);
        else
        {
            Part(g, PrimitiveType.Cube, 0, b + 0.004f, 0.03f, 0.02f, 0.008f, 0.14f, new Color(0.75f, 0.75f, 0.78f));
            Part(g, PrimitiveType.Cube, 0, b + 0.006f, -0.06f, 0.05f, 0.012f, 0.04f, new Color(0.85f, 0.2f, 0.2f));
        }

        g = Root("remote", 1.8f, 0.76f, 2.7f);
        Part(g, PrimitiveType.Cube, 0, b + 0.01f, 0, 0.05f, 0.02f, 0.18f, new Color(0.05f, 0.05f, 0.05f));
    }
}