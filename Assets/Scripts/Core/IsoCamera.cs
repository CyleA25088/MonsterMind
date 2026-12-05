using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>Orthographic isometric camera. WASD/arrows or right/middle-drag to pan, scroll to zoom; on touch screens drag to pan and pinch to zoom.</summary>
    [RequireComponent(typeof(Camera))]
    public class IsoCamera : MonoBehaviour
    {
        public Vector3 focus = new Vector3(15, 0, 15);
        public float size = 9f;
        public float minSize = 4f, maxSize = 20f;
        public float pitch = 35f;

        Camera cam;
        Vector2 lastMouse;
        bool dragging;
        bool panning; Vector3 panFrom, panTo; float panT, panDur, panDelay;

        /// <summary>Glide the view over to a point (e.g. following a missile to its target). Any manual pan cancels it.</summary>
        public void PanTo(Vector3 p, float duration, float delay = 0f)
        {
            panning = true; panFrom = focus; panTo = new Vector3(p.x, 0, p.z); panT = 0f; panDur = Mathf.Max(0.05f, duration); panDelay = delay;
        }

        Vector2 boundsMin = Vector2.zero, boundsMax = new Vector2(30, 30);

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
        }

        public void Focus(Town t)
        {
            boundsMin = Vector2.zero;
            boundsMax = new Vector2(t.size, t.size);
            focus = t.root.transform.position + new Vector3(t.size * 0.5f, 0, t.size * 0.5f);
            size = t.isHome ? 9f : 10f;
        }

        void LateUpdate()
        {
            transform.rotation = Quaternion.Euler(pitch, 45f, 0f);
            Vector3 right = transform.right; right.y = 0; right.Normalize();
            Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();

            Vector2 axis = GameManager.I != null && GameManager.I.Typing ? Vector2.zero : InputShim.PanAxis; // typing on the sign shouldn't pan
            focus += (right * axis.x + fwd * axis.y) * size * 1.2f * Time.unscaledDeltaTime;

            if (panning)
            {
                if (axis != Vector2.zero || InputShim.DragHeld) panning = false;
                else
                {
                    if (panDelay > 0f) { panDelay -= Time.unscaledDeltaTime; panFrom = focus; }
                    else
                    {
                        panT += Time.unscaledDeltaTime / panDur;
                        focus = Vector3.Lerp(panFrom, panTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(panT)));
                        if (panT >= 1f) panning = false;
                    }
                }
            }

            Vector2 mouse = InputShim.MousePosition;
            if (InputShim.DragHeld)
            {
                if (dragging)
                {
                    Vector2 d = mouse - lastMouse;
                    float worldPerPixel = 2f * cam.orthographicSize / Screen.height;
                    focus -= (right * d.x + fwd * d.y / Mathf.Sin(pitch * Mathf.Deg2Rad)) * worldPerPixel;
                }
                dragging = true;
            }
            else dragging = false;
            lastMouse = mouse;

            // touch: one-finger drag pans, pinch zooms
            if (TouchInput.TouchMode)
            {
                Vector2 td = TouchInput.PanDelta;
                if (td != Vector2.zero)
                {
                    panning = false;
                    float worldPerPixel = 2f * cam.orthographicSize / Screen.height;
                    focus -= (right * td.x + fwd * td.y / Mathf.Sin(pitch * Mathf.Deg2Rad)) * worldPerPixel;
                }
                if (!Mathf.Approximately(TouchInput.PinchRatio, 1f))
                    size = Mathf.Clamp(size / TouchInput.PinchRatio, minSize, maxSize);
            }

            if (!InputShim.PointerOverUI)
            {
                float s = InputShim.Scroll;
                if (s != 0f) size = Mathf.Clamp(size - s * 1.2f, minSize, maxSize);
            }

            focus.x = Mathf.Clamp(focus.x, boundsMin.x - 2, boundsMax.x + 2);
            focus.z = Mathf.Clamp(focus.z, boundsMin.y - 2, boundsMax.y + 2);
            focus.y = 0;

            // a phone held upright sees much less side to side: pull back so the town still fits across
            cam.orthographicSize = size * Mathf.Max(1f, 0.75f / Mathf.Max(0.1f, cam.aspect));
            transform.position = focus - transform.forward * 32f;
        }

        public bool ScreenToGround(Vector2 screen, out Vector3 point)
        {
            Ray r = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            float d;
            if (plane.Raycast(r, out d)) { point = r.GetPoint(d); return true; }
            point = Vector3.zero;
            return false;
        }

        public Vector2 WorldToGui(Vector3 world, out bool visible)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            visible = s.z > 0;
            return new Vector2(s.x, Screen.height - s.y);
        }
    }
}
