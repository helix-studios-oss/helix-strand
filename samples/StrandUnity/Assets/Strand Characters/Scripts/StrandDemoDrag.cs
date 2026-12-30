using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Demo helper: drag this object with the left mouse button. It moves on the plane facing the camera
/// through where it was grabbed, and never below <see cref="minHeight"/>.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class StrandDemoDrag : MonoBehaviour
{
    public float minHeight = 0.2f;

    Collider col;
    Camera cam;
    Plane plane;
    Vector3 offset;
    bool dragging;

    void Awake() => col = GetComponent<Collider>();

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (!Pointer(out var screen, out bool down, out bool held)) return;
        var ray = cam.ScreenPointToRay(screen);
        if (down && col.Raycast(ray, out var hit, 500f))
        {
            dragging = true;
            plane = new Plane(-cam.transform.forward, hit.point);
            offset = transform.position - hit.point;
        }
        if (!held) dragging = false;
        if (dragging && plane.Raycast(ray, out float d))
        {
            var p = ray.GetPoint(d) + offset;
            p.y = Mathf.Max(minHeight, p.y);
            transform.position = p;
        }
    }

    static bool Pointer(out Vector2 screen, out bool down, out bool held)
    {
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        screen = m != null ? m.position.ReadValue() : default;
        down = m != null && m.leftButton.wasPressedThisFrame;
        held = m != null && m.leftButton.isPressed;
        return m != null;
#else
        screen = Input.mousePosition;
        down = Input.GetMouseButtonDown(0);
        held = Input.GetMouseButton(0);
        return true;
#endif
    }
}
