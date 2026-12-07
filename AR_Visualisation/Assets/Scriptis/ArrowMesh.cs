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
}