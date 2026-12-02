using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Buildings standing in front of the one under the mouse (or the selected one) turn see-through,
    /// so you can always see what you're pointing at. Done by hiding the real parts and showing
    /// transparent copies of them; everything goes back to normal when the mouse moves on.
    /// </summary>
    public class Ghoster : MonoBehaviour
    {
        const float Alpha = 0.28f;
        const float FadeSpeed = 6f;

        class Entry
        {
            public Building b;
            public GameObject visual;              // the visual the copies were made for (rebuilt visuals get new copies)
            public readonly List<Renderer> hidden = new List<Renderer>();
            public readonly List<Renderer> ghosts = new List<Renderer>();
            public readonly List<Color> colors = new List<Color>();
            public float fade;                     // 0 = solid, 1 = fully ghosted
            public bool want;
        }

        readonly Dictionary<Building, Entry> entries = new Dictionary<Building, Entry>();
        readonly List<Building> done = new List<Building>();
        static Material mat;
        MaterialPropertyBlock mpb;
        static readonly HashSet<string> Skip = new HashSet<string> { "Smoke", "Flame", "FlameCore", "Caret", "Outline", "Ghost", "Beam", "Bullet" };

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("MonsterMindUI/MonsterMindGhost");
                if (sh == null) sh = Shader.Find("MonsterMind/Ghost");
                if (sh != null) mat = new Material(sh);
                else Debug.LogWarning("MonsterMind ghost shader not found - see-through buildings disabled.");
            }
        }

        static bool ScreenRect(Camera cam, Building b, out Rect rect)
        {
            rect = default(Rect);
            if (b.Visual == null) return false;
            bool any = false;
            Bounds bb = default(Bounds);
            foreach (var r in b.Visual.GetComponentsInChildren<Renderer>())
            {
                if (Skip.Contains(r.gameObject.name)) continue;
                if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
            }
            if (!any) return false;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            Vector3 mn = bb.min, mx = bb.max;
            for (int i = 0; i < 8; i++)
            {
                var p = cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z));
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
            }
            rect = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || mat == null) return;
            foreach (var e in entries.Values) e.want = false;

            var town = gm.mode == GameMode.Map ? null : gm.ActiveTown;
            Building focus = Highlighter.Hovered;
            if (focus == null && town != null && town.isHome) focus = gm.selected;
            if (town != null && focus != null && focus.town == town && focus.Visual != null && focus.def.category != BuildingCategory.Road)
            {
                var cam = gm.cam.GetComponent<Camera>();
                Rect fr;
                if (ScreenRect(cam, focus, out fr))
                {
                    // shrink a little so neighbours that only just touch the edge stay solid
                    fr = Rect.MinMaxRect(fr.xMin + fr.width * 0.12f, fr.yMin + fr.height * 0.12f, fr.xMax - fr.width * 0.12f, fr.yMax - fr.height * 0.12f);
                    Vector3 fwd = cam.transform.forward, cp = cam.transform.position;
                    float fDepth = Vector3.Dot(fwd, focus.Center - cp);
                    foreach (var b in town.buildings)
                    {
                        if (b == focus || b.Visual == null || b.def.category == BuildingCategory.Road || b.def.trap) continue;
                        if (Vector3.Dot(fwd, b.Center - cp) >= fDepth - 0.05f) continue;   // behind or level: can't cover it
                        Rect br;
                        if (!ScreenRect(cam, b, out br) || !br.Overlaps(fr)) continue;
                        Entry e;
                        if (!entries.TryGetValue(b, out e)) { e = new Entry { b = b }; entries[b] = e; }
                        e.want = true;
                    }
                }
            }

            done.Clear();
            foreach (var kv in entries)
            {
                var e = kv.Value;
                if (kv.Key == null || e.b.Visual == null) { Restore(e); done.Add(kv.Key); continue; }
                if (e.visual != e.b.Visual) { Restore(e); }   // building was rebuilt / wrecked: start over
                e.fade = Mathf.MoveTowards(e.fade, e.want ? 1f : 0f, Time.deltaTime * FadeSpeed);
                if (e.fade <= 0f && !e.want) { Restore(e); done.Add(kv.Key); continue; }
                if (e.visual == null) Build(e);
                float a = Mathf.Lerp(1f, Alpha, e.fade);
                for (int i = 0; i < e.ghosts.Count; i++)
                {
                    if (e.ghosts[i] == null) continue;
                    var c = e.colors[i]; c.a = a;
                    mpb.SetColor("_Color", c);
                    e.ghosts[i].SetPropertyBlock(mpb);
                }
            }
            foreach (var k in done) entries.Remove(k);
        }

        void Build(Entry e)
        {
            e.visual = e.b.Visual;
            foreach (var r in e.visual.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || Skip.Contains(r.gameObject.name)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.GetComponent<TextMesh>() != null) continue;
                Color c = Color.white;
                var m = r.sharedMaterial;
                if (m != null)
                {
                    if (m.HasProperty("_BaseColor")) c = m.GetColor("_BaseColor");
                    else if (m.HasProperty("_Color")) c = m.color;
                }
                var go = new GameObject("Ghost");
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var gr = go.AddComponent<MeshRenderer>();
                gr.sharedMaterial = mat;
                gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gr.receiveShadows = false;
                r.enabled = false;
                e.hidden.Add(r);
                e.ghosts.Add(gr);
                e.colors.Add(c);
            }
        }

        void Restore(Entry e)
        {
            foreach (var r in e.hidden) if (r != null) r.enabled = true;
            foreach (var g in e.ghosts) if (g != null) Destroy(g.gameObject);
            e.hidden.Clear(); e.ghosts.Clear(); e.colors.Clear();
            e.visual = null;
        }

        void OnDisable()
        {
            foreach (var e in entries.Values) Restore(e);
            entries.Clear();
        }
    }
}
