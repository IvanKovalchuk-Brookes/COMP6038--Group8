using UnityEngine;

public class GuidanceArrow : MonoBehaviour
{
    [Tooltip("Tick: arrow follows the route through the doors. Untick: points straight at the object.")]
    public bool followRoute = true;

    GameObject arrow;
    Material mat;

    void Start()
    {
        mat = ArrowMesh.Translucent(new Color(0.2f, 0.9f, 0.3f, 0.55f));

        arrow = new GameObject("GuidanceArrow");
        arrow.layer = LayerMask.NameToLayer("UI");

        var body = new GameObject("Body");
        body.transform.SetParent(arrow.transform, false);
        body.layer = arrow.layer;
        body.AddComponent<MeshFilter>().sharedMesh = ArrowMesh.Flat(0.34f, 0.26f, 0.03f);
        body.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
        Vector3 tp = new Vector3(t.position.x, t.position.y, t.position.z);
        Vector3 flat = Vector3.ProjectOnPlane(tp - cam.transform.position, Vector3.up);
        if (flat.magnitude < 1.0f)
        {
            arrow.SetActive(false);   // you have arrived
            return;
        }

        bool wasOff = !arrow.activeSelf;
        arrow.SetActive(true);

        Vector3 aim = tp;
        if (followRoute && PathGuide.Instance != null && PathGuide.Instance.HasPath) aim = PathGuide.Instance.Next;
        Vector3 dir = Vector3.ProjectOnPlane(aim - cam.transform.position, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        dir.Normalize();

        arrow.transform.position = cam.transform.position + cam.transform.forward * 1.0f - cam.transform.up * 0.40f;
        Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
        arrow.transform.rotation = wasOff ? want
            : Quaternion.Slerp(arrow.transform.rotation, want, 1f - Mathf.Exp(-10f * Time.deltaTime));
        arrow.transform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 4f));

        Color c = t.status == "user_confirmed" ? new Color(0.2f, 0.5f, 1f, 0.55f)
                : t.status == "stale" ? new Color(1f, 0.7f, 0.1f, 0.55f)
                : t.status == "not_found" ? new Color(1f, 0.25f, 0.25f, 0.55f)
                : new Color(0.2f, 0.9f, 0.3f, 0.55f);
        mat.SetColor("_BaseColor", c);
    }
}