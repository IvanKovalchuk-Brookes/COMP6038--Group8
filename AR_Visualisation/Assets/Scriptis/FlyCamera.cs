using UnityEngine;
using UnityEngine.InputSystem;

public class FlyCamera : MonoBehaviour
{
    public float speed = 2f;
    public float lookSpeed = 0.1f;
    float yaw, pitch;

    void Start()
    {
        var e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x;
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null || ARDemo.Typing) return;

        if (mouse.rightButton.isPressed)
        {
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * lookSpeed;
            pitch = Mathf.Clamp(pitch - d.y * lookSpeed, -80f, 80f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += fwd;
        if (kb.sKey.isPressed) move -= fwd;
        if (kb.dKey.isPressed) move += right;
        if (kb.aKey.isPressed) move -= right;

        float boost = kb.leftShiftKey.isPressed ? 2f : 1f;
        transform.position += move * speed * boost * Time.deltaTime;
    }
}