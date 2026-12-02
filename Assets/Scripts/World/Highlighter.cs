using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// The health indicator (there are no health bars): a glowing outline around hovered / selected / recently-hit
    /// buildings and monsters, green at full health fading through yellow to red.
    /// Works by drawing a slightly enlarged, back-face-only copy of each part in a flat colour.
    /// </summary>
    public class Highlighter : MonoBehaviour
    {
        const float Width = 0.03f;      // outline thickness in world units
        const float HitGlow = 1.5f;     // seconds a hit keeps the outline on

        class Entry
        {
            public GameObject root;
            public readonly List<Renderer> rims = new List<Renderer>();
            public bool used;
        }

        readonly Dictionary<GameObject, Entry> entries = new Dictionary<GameObject, Entry>();
        readonly List<GameObject> stale = new List<GameObject>();
        static Material mat;
        MaterialPropertyBlock mpb;
        static readonly HashSet<string> Skip = new HashSet<string> { "Smoke", "Flame", "FlameCore", "Caret", "Outline", "Beam", "Bullet" };

        /// <summary>The building under the mouse this frame (used by Ghoster to fade out what's in front of it).</summary>
        public static Building Hovered;

        public static Color HealthColor(float frac)
        {
            Color green = new Color(0.3f, 1f, 0.45f), yellow = new Color(1f, 0.85f, 0.15f), red = new Color(1f, 0.2f, 0.15f);
            frac = Mathf.Clamp01(frac);
            return frac > 0.5f ? Color.Lerp(yellow, green, (frac - 0.5f) * 2f) : Color.Lerp(red, yellow, frac * 2f);
        }

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("MonsterMindUI/MonsterMindOutline");
                if (sh == null) sh = Shader.Find("MonsterMind/Outline");
                if (sh != null) mat = new Material(sh);
                else Debug.LogWarning("MonsterMind outline shader not found - highlights disabled.");
            }
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || mat == null) return;
            foreach (var e in entries.Values) e.used = false;

            var town = gm.mode == GameMode.Map ? null : gm.ActiveTown;
            Hovered = null;
            if (town != null)
            {
                Building hovered = null;
                Monster hoverM = null;
                if (!InputShim.PointerOverUI)
                {
                    var cam = gm.cam.GetComponent<Camera>();
                    Vector2 mouse = InputShim.MousePosition;
                    float best = 40f * (Screen.height / 720f);
                    foreach (var m in gm.monsters)
                    {
                        if (m == null || m.Dead) continue;
                        Vector3 sp = cam.WorldToScreenPoint(m.AimPoint);
                        float d = Vector2.Distance(mouse, new Vector2(sp.x, sp.y));
                        if (sp.z > 0 && d < best) { best = d; hoverM = m; }
                    }
                    Vector3 w;
                    if (hoverM == null && gm.cam.ScreenToGround(mouse, out w))
                    {
                        var c = town.WorldToCell(w);
                        var b = town.At(c.x, c.y);
                        if (b != null && b.def.category != BuildingCategory.Road && !b.def.trap) hovered = b;
                    }
                }

                Hovered = hovered;
                foreach (var b in town.buildings)
                {
                    if (b.def.category == BuildingCategory.Road || b.Visual == null) continue;
                    bool hit = Time.time - b.lastHit < HitGlow && !b.destroyed;
                    bool sel = town.isHome && b == gm.selected;
                    if (b == hovered || sel || hit)
                    {
                        Color hc = b.destroyed ? new Color(0.6f, 0.6f, 0.6f) : HealthColor((float)b.hp / b.def.maxHp);
                        Mark(b.Visual, hc);
                        // defenses also show their reach on the ground, in the same colour
                        if ((b == hovered || sel) && b.def.category == BuildingCategory.Defense && b.def.range > 0.01f && !b.def.manual && !b.destroyed)   // missiles reach the whole map: no circle
                            RangeRing(b, hc);
                    }
                }
                foreach (var m in gm.monsters)
                {
                    if (m == null || m.Dead || m.Model == null) continue;
                    if (m == hoverM || Time.time - m.lastHit < HitGlow)
                        Mark(m.Model.gameObject, HealthColor((float)m.hp / m.def.maxHp));
                }
            }

            foreach (var kv in rings) if (kv.Value != null) kv.Value.SetActive(ringUsed.Contains(kv.Key));
            ringUsed.Clear();

            stale.Clear();
            foreach (var kv in entries)
                if (kv.Key == null || !kv.Value.used) stale.Add(kv.Key);
            foreach (var k in stale)
            {
                Entry e;
                if (entries.TryGetValue(k, out e))
                    foreach (var r in e.rims) if (r != null) Destroy(r.gameObject);
                entries.Remove(k);
            }
        }

        // ---- range rings: a faint filled circle with a brighter rim, lying on the ground round a defense
        readonly Dictionary<Building, GameObject> rings = new Dictionary<Building, GameObject>();
        readonly HashSet<Building> ringUsed = new HashSet<Building>();
        static readonly Dictionary<float, Mesh> ringMeshes = new Dictionary<float, Mesh>();
        static Material ringMat;

        void RangeRing(Building b, Color c)
        {
            if (ringMat == null)
            {
                var sh = Resources.Load<Shader>("MonsterMindUI/MonsterMindGhost");
                if (sh == null) sh = Shader.Find("MonsterMind/Ghost");
                if (sh == null) return;
                ringMat = new Material(sh);
            }
            float radius = b.def.range + Mathf.Max(b.def.sizeX, b.def.sizeZ) * 0.5f;
            GameObject go;
            if (!rings.TryGetValue(b, out go) || go == null)
            {
                go = new GameObject("RangeRing");
                go.transform.SetParent(b.transform, false);
                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(go.transform, false);
                fillGo.AddComponent<MeshFilter>().sharedMesh = RingMesh(radius, true);
                var rimGo = new GameObject("Rim");
                rimGo.transform.SetParent(go.transform, false);
                rimGo.AddComponent<MeshFilter>().sharedMesh = RingMesh(radius, false);
                foreach (var r in new[] { fillGo.AddComponent<MeshRenderer>(), rimGo.AddComponent<MeshRenderer>() })
                {
                    r.sharedMaterial = ringMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                rings[b] = go;
            }
            go.transform.position = new Vector3(b.Center.x, 0.09f, b.Center.z);
            go.transform.rotation = Quaternion.identity;
            var fill = go.transform.GetChild(0).GetComponent<Renderer>();
            var rim = go.transform.GetChild(1).GetComponent<Renderer>();
            Color lc = Color.Lerp(c, Color.white, 0.25f);   // a touch lighter so it reads on the green grass
            mpb.SetColor("_Color", new Color(lc.r, lc.g, lc.b, 0.38f)); fill.SetPropertyBlock(mpb);
            mpb.SetColor("_Color", new Color(lc.r, lc.g, lc.b, 0.9f)); rim.SetPropertyBlock(mpb);
            ringUsed.Add(b);
        }

        /// <summary>Flat disc (fill) or thin band at its edge (rim), facing up, in world units.</summary>
        static Mesh RingMesh(float radius, bool fill)
        {
            float key = fill ? -radius : radius;
            Mesh m;
            if (ringMeshes.TryGetValue(key, out m) && m != null) return m;
            const int seg = 64;
            const float band = 0.12f;
            var v = new List<Vector3>(); var t = new List<int>();
            float rIn = fill ? 0f : radius - band, rOut = fill ? radius - band : radius;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * rIn); v.Add(d * rOut);
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                // clockwise seen from above = facing up
                t.Add(a0); t.Add(b0); t.Add(a1);
                t.Add(a1); t.Add(b0); t.Add(b1);
            }
            m = new Mesh { name = fill ? "RangeFill" : "RangeRim" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            var n = new List<Vector3>(); for (int i = 0; i < v.Count; i++) n.Add(Vector3.up);
            m.SetNormals(n); m.RecalculateBounds();
            ringMeshes[key] = m;
            return m;
        }

        void Mark(GameObject root, Color c)
        {
            Entry e;
            if (!entries.TryGetValue(root, out e))
            {
                e = new Entry { root = root };
                Build(e);
                entries[root] = e;
            }
            e.used = true;
            mpb.SetColor("_Color", c);
            foreach (var r in e.rims) if (r != null) r.SetPropertyBlock(mpb);
        }

        void Build(Entry e)
        {
            foreach (var mf in e.root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || Skip.Contains(mf.gameObject.name)) continue;
                if (mf.GetComponent<TextMesh>() != null) continue;
                var mesh = mf.sharedMesh;
                Vector3 size = Vector3.Scale(mesh.bounds.size, mf.transform.lossyScale);
                Vector3 f = new Vector3(
                    1f + 2f * Width / Mathf.Max(Mathf.Abs(size.x), 0.01f),
                    1f + 2f * Width / Mathf.Max(Mathf.Abs(size.y), 0.01f),
                    1f + 2f * Width / Mathf.Max(Mathf.Abs(size.z), 0.01f));
                var go = new GameObject("Outline");
                go.transform.SetParent(mf.transform, false);
                Vector3 c = mesh.bounds.center;
                go.transform.localPosition = c - Vector3.Scale(c, f);   // grow around the part's centre
                go.transform.localScale = f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                e.rims.Add(r);
            }
        }
    }
}
