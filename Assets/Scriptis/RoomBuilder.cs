using UnityEngine;

public class RoomBuilder : MonoBehaviour
{
    Material Mat(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        return m;
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(transform);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    void Desk(string name, Vector3 c, float w, float d, Material wood, Material leg)
    {
        Box(name + "_top", new Vector3(c.x, 0.725f, c.z), new Vector3(w, 0.05f, d), wood);
        float lx = w / 2 - 0.05f, lz = d / 2 - 0.05f;
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                Box(name + "_leg", new Vector3(c.x + sx * lx, 0.35f, c.z + sz * lz),
                    new Vector3(0.05f, 0.7f, 0.05f), leg);
    }

    void Start()
    {
        var floor = Mat(new Color(0.75f, 0.75f, 0.72f));
        var wall = Mat(new Color(0.92f, 0.92f, 0.9f));
        var wood = Mat(new Color(0.65f, 0.48f, 0.3f));
        var metal = Mat(new Color(0.35f, 0.35f, 0.38f));

        Box("Floor", new Vector3(0, -0.05f, 2.5f), new Vector3(8.2f, 0.1f, 7f), floor);
        Box("BackWall", new Vector3(0, 1.5f, 6.05f), new Vector3(8.2f, 3f, 0.1f), wall);
        Box("LeftWall", new Vector3(-4.05f, 1.5f, 2.5f), new Vector3(0.1f, 3f, 7f), wall);
        Box("RightWall", new Vector3(4.05f, 1.5f, 2.5f), new Vector3(0.1f, 3f, 7f), wall);

        Desk("Desk1", new Vector3(-2f, 0.8f, 2.5f), 1.4f, 0.7f, wood, metal);
        Desk("Desk2", new Vector3(0f, 0.8f, 2.5f), 1.4f, 0.7f, wood, metal);
        Desk("Desk3", new Vector3(2f, 0.8f, 2.5f), 1.4f, 0.7f, wood, metal);
        Desk("Desk4", new Vector3(-2f, 0.8f, 0.8f), 1.4f, 0.7f, wood, metal);
        Desk("TeacherDesk", new Vector3(0f, 0.8f, 4.5f), 1.6f, 0.8f, wood, metal);

        // windowsill
        Box("Windowsill", new Vector3(-3.7f, 0.975f, 2.5f), new Vector3(0.3f, 0.05f, 3f), wood);

        // shelf: three boards and two sides
        foreach (float y in new[] { 0.5f, 1.25f, 2.0f })
            Box("ShelfBoard", new Vector3(3.6f, y, 0.5f), new Vector3(0.4f, 0.05f, 1.2f), wood);
        foreach (float z in new[] { -0.1f, 1.1f })
            Box("ShelfSide", new Vector3(3.6f, 1.0f, z), new Vector3(0.4f, 2.0f, 0.05f), wood);

        // headset stand-in: start the camera inside the room
        Camera.main.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -0.5f), Quaternion.identity);
    }
}