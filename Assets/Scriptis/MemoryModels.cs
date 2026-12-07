using System;

[Serializable] public class Vec3D { public float x, y, z; }

[Serializable]
public class ObjRec
{
    public string object_id;
    public string label;
    public Vec3D position;
    public string place_name;
    public float confidence;
    public string status;
    public float age_s;
}

[Serializable] public class ObjList { public ObjRec[] items; }

[Serializable]
public class QueryRes
{
    public string query;
    public string normalised_label;
    public string match;
    public ObjRec[] results;
}