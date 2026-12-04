using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace MonsterMindClone
{
    /// <summary>
    /// Phone / tablet controls, worked out once at the very start of each frame:
    ///   one finger drag  = pan the map
    ///   two-finger pinch = zoom (squish to zoom out, spread to zoom in)
    ///   quick tap        = click (select a building, place, send a monster...)
    /// A touch that starts on the UI is left to the UI. The game switches into touch mode the moment a finger
    /// touches the screen, and back to mouse mode when a real mouse moves.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class TouchInput : MonoBehaviour
    {
        public static bool TouchMode { get; private set; }
        public static Vector2 PanDelta { get; private set; }      // screen pixels this frame
        public static float PinchRatio { get; private set; } = 1f; // >1 = fingers spreading (zoom in)
        public static bool Tap { get; private set; }               // a tap finished this frame
        public static Vector2 Position { get; private set; }       // where the finger is / was (screen pixels, bottom-left origin)
        public static int Fingers { get; private set; }

        Vector2 start, last, lastMid;
        float lastDist;
        bool moved, multi, onUI, wasTouching;
        Vector2 lastMouse;

        static float TapSlop { get { return Mathf.Max(10f, Screen.dpi > 0 ? Screen.dpi * 0.08f : 12f); } }

        static readonly List<Vector2> pts = new List<Vector2>();

        static void ReadTouches()
        {
            pts.Clear();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var ts = Touchscreen.current;
            if (ts == null) return;
            foreach (var t in ts.touches)
                if (t.press.isPressed) pts.Add(t.position.ReadValue());
#else
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) pts.Add(t.position);
            }
#endif
        }

        static Vector2 MouseNow()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        void Awake()
        {
            if (Application.isMobilePlatform) TouchMode = true;
            lastMouse = MouseNow();
        }

        void Update()
        {
            PanDelta = Vector2.zero; PinchRatio = 1f; Tap = false;
            ReadTouches();
            Fingers = pts.Count;

            // a real mouse moving with no fingers down = back to mouse controls
            Vector2 m = MouseNow();
            if (Fingers == 0 && !wasTouching && (m - lastMouse).sqrMagnitude > 4f && !Application.isMobilePlatform) TouchMode = false;
            lastMouse = m;

            if (Fingers == 0)
            {
                if (wasTouching && !moved && !multi && !onUI) Tap = true;   // released without dragging: it's a tap
                wasTouching = false;
                return;
            }
            TouchMode = true;

            if (!wasTouching)
            {
                // finger just went down
                start = last = pts[0];
                moved = false; multi = false;
                Vector2 gui = new Vector2(pts[0].x, Screen.height - pts[0].y);
                onUI = false;
                foreach (var r in InputShim.UiBlockers) if (r.Contains(gui)) { onUI = true; break; }
                wasTouching = true;
            }
            Position = pts[0];

            if (Fingers >= 2)
            {
                Vector2 a = pts[0], b = pts[1];
                Vector2 mid = (a + b) * 0.5f;
                float dist = Mathf.Max(1f, Vector2.Distance(a, b));
                if (!multi) { multi = true; lastDist = dist; lastMid = mid; }   // second finger just landed
                if (!onUI)
                {
                    PinchRatio = dist / lastDist;
                    PanDelta = mid - lastMid;
                }
                lastDist = dist; lastMid = mid;
                last = pts[0];
                return;
            }

            if (multi)
            {
                // back to one finger after a pinch: carry on panning from here, never a tap
                last = pts[0];
                multi = true;
                moved = true;
                return;
            }

            if (!moved && (pts[0] - start).magnitude > TapSlop) moved = true;
            if (moved && !onUI) PanDelta = pts[0] - last;
            last = pts[0];
        }
    }
}
