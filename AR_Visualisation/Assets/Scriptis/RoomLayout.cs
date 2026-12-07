using System.Collections.Generic;
using UnityEngine;

public static class RoomLayout
{
    public struct Desk { public string id, name; public float x, z, w, d; }

    public static readonly Desk[] Desks =
    {
        new Desk { id = "desk_1", name = "desk 1", x = -2f, z = 2.5f, w = 1.4f, d = 0.7f },
        new Desk { id = "desk_2", name = "desk 2", x = 0f,  z = 2.5f, w = 1.4f, d = 0.7f },
        new Desk { id = "desk_3", name = "desk 3", x = 2f,  z = 2.5f, w = 1.4f, d = 0.7f },
        new Desk { id = "desk_4", name = "desk 4", x = -2f, z = 0.8f, w = 1.4f, d = 0.7f },
        new Desk { id = "desk_5", name = "desk 5", x = 0f,  z = 0.8f, w = 1.4f, d = 0.7f },
        new Desk { id = "desk_6", name = "desk 6", x = 2f,  z = 0.8f, w = 1.4f, d = 0.7f },
        new Desk { id = "teacher_desk", name = "teacher's desk", x = 0f, z = 4.5f, w = 1.6f, d = 0.8f },
        new Desk { id = "lab_desk_1", name = "lab desk 1", x = -5.3f, z = -2.3f, w = 1.4f, d = 0.7f },
        new Desk { id = "lab_desk_2", name = "lab desk 2", x = -3.2f, z = -2.3f, w = 1.4f, d = 0.7f },
        new Desk { id = "lab_desk_3", name = "lab desk 3", x = -4.2f, z = -5.0f, w = 1.4f, d = 0.7f },
    };

    public const int SpotsPerDesk = 6;

    // 6 candidate spots on every desk top (3 across, 2 deep)
    public static List<Vector3> Spots()
    {
        var list = new List<Vector3>();
        foreach (var dk in Desks)
            foreach (float fx in new[] { -0.33f, 0f, 0.33f })
                foreach (float fz in new[] { -0.22f, 0.22f })
                    list.Add(new Vector3(dk.x + fx * dk.w, 0.76f, dk.z + fz * dk.d));
        return list;
    }
}