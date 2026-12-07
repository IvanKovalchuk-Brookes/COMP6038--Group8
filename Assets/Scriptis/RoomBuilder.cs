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

    void Desk(RoomLayout.Desk dk, Material wood, Material leg)
    {
        Box(dk.id + "_top", new Vector3(dk.x, 0.725f, dk.z), new Vector3(dk.w, 0.05f, dk.d), wood);
        float lx = dk.w / 2 - 0.05f, lz = dk.d / 2 - 0.05f;
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                Box(dk.id + "_leg", new Vector3(dk.x + sx * lx, 0.35f, dk.z + sz * lz), new Vector3(0.05f, 0.7f, 0.05f), leg);
    }

    void Start()
    {
        var floor = Mat(new Color(0.75f, 0.75f, 0.72f));
        var wall = Mat(new Color(0.92f, 0.92f, 0.9f));
        var wood = Mat(new Color(0.65f, 0.48f, 0.3f));
        var metal = Mat(new Color(0.35f, 0.35f, 0.38f));

        // classroom
        Box("Floor", new Vector3(0, -0.05f, 2.5f), new Vector3(8.2f, 0.1f, 7f), floor);
        Box("BackWall", new Vector3(0, 1.5f, 6.05f), new Vector3(8.2f, 3f, 0.1f), wall);
        Box("LeftWall", new Vector3(-4.05f, 1.5f, 2.5f), new Vector3(0.1f, 3f, 7f), wall);
        Box("RightWall", new Vector3(4.05f, 1.5f, 2.5f), new Vector3(0.1f, 3f, 7f), wall);

        foreach (var dk in RoomLayout.Desks) Desk(dk, wood, metal);

        Box("Windowsill", new Vector3(-3.7f, 0.975f, 2.5f), new Vector3(0.3f, 0.05f, 3f), wood);
        foreach (float y in new[] { 0.5f, 1.25f, 2.0f })
            Box("ShelfBoard", new Vector3(3.6f, y, 0.5f), new Vector3(0.4f, 0.05f, 1.2f), wood);
        foreach (float z in new[] { -0.1f, 1.1f })
            Box("ShelfSide", new Vector3(3.6f, 1.0f, z), new Vector3(0.4f, 2.0f, 0.05f), wood);

        // hall with two doors: classroom (north) and lab (west)
        Box("FrontWallL", new Vector3(-2.35f, 1.5f, -1.05f), new Vector3(3.5f, 3f, 0.1f), wall);
        Box("FrontWallR", new Vector3(2.35f, 1.5f, -1.05f), new Vector3(3.5f, 3f, 0.1f), wall);
        Box("DoorLintelA", new Vector3(0f, 2.55f, -1.05f), new Vector3(1.2f, 0.9f, 0.1f), wall);
        Box("CorridorFloor", new Vector3(0f, -0.05f, -3.5f), new Vector3(3f, 0.1f, 5.2f), floor);
        Box("CorridorWallR", new Vector3(1.55f, 1.5f, -3.5f), new Vector3(0.1f, 3f, 5f), wall);
        Box("CorridorEnd", new Vector3(0f, 1.5f, -6.05f), new Vector3(3.2f, 3f, 0.1f), wall);
        Box("CorridorWallL1", new Vector3(-1.55f, 1.5f, -5.05f), new Vector3(0.1f, 3f, 1.9f), wall);
        Box("CorridorWallL2", new Vector3(-1.55f, 1.5f, -1.95f), new Vector3(0.1f, 3f, 1.9f), wall);
        Box("DoorLintelB", new Vector3(-1.55f, 2.55f, -3.5f), new Vector3(0.1f, 0.9f, 1.2f), wall);

        // lab room
        Box("LabFloor", new Vector3(-4.1f, -0.05f, -3.5f), new Vector3(5.3f, 0.1f, 5.1f), floor);
        Box("LabWest", new Vector3(-6.65f, 1.5f, -3.5f), new Vector3(0.1f, 3f, 5.1f), wall);
        Box("LabNorth", new Vector3(-5.375f, 1.5f, -1.05f), new Vector3(2.55f, 3f, 0.1f), wall);
        Box("LabSouth", new Vector3(-4.1f, 1.5f, -6.05f), new Vector3(5.2f, 3f, 0.1f), wall);

        Camera.main.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -5.5f), Quaternion.identity);
    }
}