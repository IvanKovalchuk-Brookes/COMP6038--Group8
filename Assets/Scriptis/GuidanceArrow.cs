using UnityEngine;

public class GuidanceArrow : MonoBehaviour
{
    GameObject arrow;
    Material mat;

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
        head.AddComponent<MeshFilter>().sharedMesh = ArrowMesh.Cone(16, 0.075f, 0.14f);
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
        if (flat.magnitude < 1.0f)
        {
            arrow.SetActive(false);   // you have arrived
            return;
        }

        bool wasOff = !arrow.activeSelf;
        arrow.SetActive(true);

        Vector3 aim = tp;
        if (PathGuide.Instance != null && PathGuide.Instance.HasPath)
            aim = new Vector3(PathGuide.Instance.Next.x, tp.y, PathGuide.Instance.Next.z);
        Vector3 dir = (aim - cam.transform.position).normalized;

        arrow.transform.position = cam.transform.position + cam.transform.forward * 1.0f - cam.transform.up * 0.35f;
        Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
        arrow.transform.rotation = wasOff ? want
            : Quaternion.Slerp(arrow.transform.rotation, want, 1f - Mathf.Exp(-10f * Time.deltaTime));

        Color c = t.status == "user_confirmed" ? new Color(0.2f, 0.5f, 1f)
                : t.status == "stale" ? new Color(1f, 0.7f, 0.1f)
                : t.status == "not_found" ? new Color(1f, 0.25f, 0.25f)
                : new Color(0.2f, 0.9f, 0.3f);
        mat.SetColor("_BaseColor", c);
    }
}