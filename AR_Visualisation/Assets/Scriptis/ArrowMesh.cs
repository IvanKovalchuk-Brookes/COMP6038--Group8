using System.Collections.Generic;
using UnityEngine;

public static class ArrowMesh
{
    // cone with its tip at +z
    public static Mesh Cone(int seg, float radius, float length)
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

    // flat swallow-tail arrow lying on the floor plane, pointing +z, centred on its middle
    public static Mesh Flat(float length, float width, float thickness)
    {
        float w = width * 0.2f, h = width * 0.5f;
        float s = length * 0.55f, n = length * 0.12f, t = thickness * 0.5f;
        float off = length * 0.5f;
        var p = new Vector2[]
        {
            new Vector2(-w, 0f), new Vector2(0f, n), new Vector2(w, 0f), new Vector2(w, s),
            new Vector2(h, s), new Vector2(0f, length), new Vector2(-h, s), new Vector2(-w, s)
        };
        var verts = new List<Vector3>();
        foreach (var q in p) verts.Add(new Vector3(q.x, t, q.y - off));
        foreach (var q in p) verts.Add(new Vector3(q.x, -t, q.y - off));

        var tris = new List<int>();
        int[] top = { 1, 2, 3, 1, 3, 7, 1, 7, 0, 6, 5, 4 };
        for (int i = 0; i < top.Length; i += 3)
        {
            tris.Add(top[i]); tris.Add(top[i + 1]); tris.Add(top[i + 2]);
            tris.Add(top[i] + 8); tris.Add(top[i + 2] + 8); tris.Add(top[i + 1] + 8);
        }
        for (int i = 0; i < 8; i++)
        {
            int j = (i + 1) % 8;
            tris.Add(i); tris.Add(j); tris.Add(j + 8);
            tris.Add(i); tris.Add(j + 8); tris.Add(i + 8);
        }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        return m;
    }

    public static Material Translucent(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }
}