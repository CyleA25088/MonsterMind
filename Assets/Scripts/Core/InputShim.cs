using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace MonsterMindClone
{
    /// <summary>
    /// Works with either the old Input Manager or the new Input System package,
    /// so the project runs regardless of the "Active Input Handling" setting.
    /// </summary>
    public static class InputShim
    {
        // On a touch screen (see TouchInput): the "mouse" is the finger, a tap counts as a left click, and
        // finger drags pan the map instead of acting as a held mouse button.
        public static Vector2 MousePosition { get { return TouchInput.TouchMode ? TouchInput.Position : RawMouse; } }
        public static bool LeftDown { get { return TouchInput.TouchMode ? TouchInput.Tap : RawLeftDown; } }
        public static bool LeftUp { get { return TouchInput.TouchMode ? TouchInput.Tap : RawLeftUp; } }
        public static bool LeftHeld { get { return TouchInput.TouchMode ? false : RawLeftHeld; } }
        public static bool DragHeld { get { return TouchInput.TouchMode ? false : RawDragHeld; } }

        /// <summary>Screen rects (GUI space, top-left origin) covered by UI this frame.</summary>
        public static readonly List<Rect> UiBlockers = new List<Rect>();

        public static bool PointerOverUI
        {
            get
            {
                if (Online.I != null && Online.I.NeedsLogin) return true;   // the login screen covers everything
                if (Application.isMobilePlatform && Screen.height > Screen.width) return true;   // "turn your phone sideways" covers it
                Vector2 p = MousePosition;
                Vector2 gui = new Vector2(p.x, Screen.height - p.y);
                foreach (var r in UiBlockers) if (r.Contains(gui)) return true;
                return false;
            }
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static Vector2 RawMouse { get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; } }
        static bool RawLeftDown { get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; } }
        static bool RawLeftUp { get { return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame; } }
        static bool RawLeftHeld { get { return Mouse.current != null && Mouse.current.leftButton.isPressed; } }
        public static bool RightDown { get { return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame; } }
        static bool RawDragHeld { get { return Mouse.current != null && (Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed); } }
        public static float Scroll
        {
            get
            {
                if (Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                return Mathf.Approximately(y, 0f) ? 0f : Mathf.Sign(y);
            }
        }
        static bool K(Key a) { return Keyboard.current != null && Keyboard.current[a].isPressed; }
        static bool KD(Key a) { return Keyboard.current != null && Keyboard.current[a].wasPressedThisFrame; }
        public static Vector2 PanAxis
        {
            get
            {
                float x = (K(Key.D) || K(Key.RightArrow) ? 1 : 0) - (K(Key.A) || K(Key.LeftArrow) ? 1 : 0);
                float y = (K(Key.W) || K(Key.UpArrow) ? 1 : 0) - (K(Key.S) || K(Key.DownArrow) ? 1 : 0);
                return new Vector2(x, y);
            }
        }
        public static bool CancelDown { get { return KD(Key.Escape); } }
        /// <summary>Any key, mouse button or touch went down this frame (used to unlock browser audio).</summary>
        public static bool AnyDown { get { return (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) || RawLeftDown || RightDown
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame); } }
#else
        static Vector2 RawMouse { get { return Input.mousePosition; } }
        static bool RawLeftDown { get { return Input.GetMouseButtonDown(0); } }
        static bool RawLeftUp { get { return Input.GetMouseButtonUp(0); } }
        static bool RawLeftHeld { get { return Input.GetMouseButton(0); } }
        public static bool RightDown { get { return Input.GetMouseButtonDown(1); } }
        static bool RawDragHeld { get { return Input.GetMouseButton(1) || Input.GetMouseButton(2); } }
        public static float Scroll
        {
            get
            {
                float y = Input.mouseScrollDelta.y;
                return Mathf.Approximately(y, 0f) ? 0f : Mathf.Sign(y);
            }
        }
        public static Vector2 PanAxis
        {
            get
            {
                float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
                float y = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
                return new Vector2(x, y);
            }
        }
        public static bool CancelDown { get { return Input.GetKeyDown(KeyCode.Escape); } }
        /// <summary>Any key, mouse button or touch went down this frame (used to unlock browser audio).</summary>
        public static bool AnyDown { get { return Input.anyKeyDown || Input.touchCount > 0; } }
#endif
    }
}
