using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Renders a little picture of every building / monster model for the build-tray cards,
    /// so the cards show the real thing (like the original game) without any hand-made icons.
    /// One thumbnail is rendered per frame; cards show nothing until theirs is ready.
    /// </summary>
    public static class Thumbs
    {
        const int Size = 192;
        static readonly Vector3 Stage = new Vector3(0, -500, 0);
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly Queue<string> queue = new Queue<string>();
        static readonly HashSet<string> queued = new HashSet<string>();
        static Camera cam;
        static readonly Dictionary<string, int> tries = new Dictionary<string, int>();

        static bool IsBlank(Texture2D t)
        {
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i += 7) if (px[i].a > 8) return false;
            return true;
        }

        /// <summary>Key format: "b:&lt;id&gt;" for buildings, "m:&lt;id&gt;" for monsters.</summary>
        public static Texture2D Get(string key)
        {
            Texture2D t;
            if (cache.TryGetValue(key, out t)) return t;
            if (queued.Add(key)) queue.Enqueue(key);
            return null;
        }

        public static Texture2D Building(string id) { return Get("b:" + id); }
        public static Texture2D Monster(string id) { return Get("m:" + id); }

        /// <summary>Call once per frame (from Update, not OnGUI).</summary>
        public static void Pump()
        {
            if (queue.Count == 0) return;
            string key = queue.Dequeue();
            queued.Remove(key);
            Texture2D tex = null;
            try { tex = Render(key); }
            catch (System.Exception e) { Debug.LogWarning("Thumbnail failed for " + key + ": " + e); }
            // a failed or empty render (e.g. the model wasn't ready yet) is tried again a few times instead of
            // leaving the card blank for the rest of the session
            if (tex == null || IsBlank(tex))
            {
                int n; tries.TryGetValue(key, out n);
                tries[key] = n + 1;
                if (n + 1 < 4) { if (tex != null) Object.Destroy(tex); return; }   // not cached: Get() queues it again
                Debug.LogWarning("Thumbnail for " + key + " came out empty " + (n + 1) + " times; giving up.");
            }
            cache[key] = tex;
        }

        static Texture2D Render(string key)
        {
            var holder = new GameObject("ThumbStage");
            holder.transform.position = Stage;
            float size, aimY;
            if (key.StartsWith("m:"))
            {
                var d = Catalog.Monster(key.Substring(2));
                Placeholder.MonsterModel(d, holder.transform);
                holder.transform.rotation = Quaternion.Euler(0, 200, 0);
                size = 1.0f * d.scale; aimY = 0.85f * d.scale;
            }
            else
            {
                var d = Catalog.Building(key.Substring(2));
                Placeholder.BuildingModel(d, holder.transform, 0);
                float span = Mathf.Max(d.sizeX, d.sizeZ);
                size = span * 0.62f + d.height * 0.25f;
                aimY = Mathf.Min(d.height, 1.2f) * 0.35f;
            }

            if (cam == null)
            {
                var cgo = new GameObject("ThumbCamera");
                cam = cgo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 60f;
                Object.DontDestroyOnLoad(cgo);
            }
            cam.orthographicSize = size;
            cam.transform.rotation = Quaternion.Euler(32f, 45f, 0f);
            cam.transform.position = Stage + Vector3.up * aimY - cam.transform.forward * 25f;

            var rt = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(holder);
            return tex;
        }
    }
}
