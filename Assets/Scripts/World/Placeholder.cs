using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Builds 1950s-suburbia style models out of simple shapes, so the game looks the part with zero imported art.
    ///
    /// REAL ART: put a prefab at  Assets/.../Resources/MonsterMindArt/&lt;id&gt;.prefab  (e.g. humble_home.prefab, ape.prefab)
    /// and it is used automatically instead of the generated model. Pivot = centre of the footprint, on the ground.
    /// </summary>
    public static class Placeholder
    {
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static Material baseMat;

        // Palette pulled from the original game's look.
        public static readonly Color Grass = new Color(0.45f, 0.58f, 0.29f);
        public static readonly Color Lawn = new Color(0.40f, 0.60f, 0.27f);
        public static readonly Color Asphalt = new Color(0.30f, 0.31f, 0.33f);
        public static readonly Color Sidewalk = new Color(0.74f, 0.74f, 0.71f);
        public static readonly Color Cream = new Color(0.93f, 0.86f, 0.66f);
        public static readonly Color White = new Color(0.95f, 0.95f, 0.93f);
        public static readonly Color Glass = new Color(0.22f, 0.32f, 0.45f);
        public static readonly Color Wood = new Color(0.45f, 0.29f, 0.17f);
        public static readonly Color Sand = new Color(0.69f, 0.58f, 0.40f);
        public static readonly Color Olive = new Color(0.36f, 0.40f, 0.20f);
        public static readonly Color Steel = new Color(0.25f, 0.26f, 0.27f);
        public static readonly Color Ink = new Color(0.1f, 0.1f, 0.1f);

        public static Material Mat(Color c)
        {
            Material m;
            if (mats.TryGetValue(c, out m) && m != null) return m;
            if (baseMat == null)
            {
                // A real material asset kept in Resources, so its shader is packed into builds (WebGL etc.).
                // MonsterMind > Build Setup creates it automatically in the editor.
                baseMat = Resources.Load<Material>("MonsterMindUI/MonsterMindBase");
                if (baseMat == null)
                {
                    // Editor fallback: the pipeline's default primitive material. (In a build this one can be stripped -> pink.)
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                    Kill(tmp);
                    Debug.LogWarning("MonsterMind: Resources/MonsterMindUI/MonsterMindBase.mat is missing - builds will show pink. Run MonsterMind > Build Setup.");
                }
            }
            m = new Material(baseMat) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            mats[c] = m;
            return m;
        }

        /// <summary>Destroy that also works in the editor (used by the "Make Editable Prefabs" menu).</summary>
        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Color c, string name = null)
        {
            var go = GameObject.CreatePrimitive(t);
            if (name != null) go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        public static GameObject Box(Transform p, float x, float y, float z, float sx, float sy, float sz, Color c, string n = null)
        {
            return Prim(PrimitiveType.Cube, p, new Vector3(x, y, z), new Vector3(sx, sy, sz), c, n);
        }

        static GameObject MeshObj(Mesh mesh, Transform p, Vector3 pos, Vector3 scale, Color c, float yaw = 0, string n = "Mesh")
        {
            var go = new GameObject(n);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c);
            return go;
        }

        /// <summary>Gable roof sitting at height y. ridgeAlongX turns the ridge left-right.</summary>
        static void Roof(Transform p, float x, float y, float z, float w, float h, float d, Color c, bool ridgeAlongX)
        {
            if (ridgeAlongX) MeshObj(MeshKit.Prism, p, new Vector3(x, y, z), new Vector3(d, h, w), c, 90f, "Roof");
            else MeshObj(MeshKit.Prism, p, new Vector3(x, y, z), new Vector3(w, h, d), c, 0f, "Roof");
        }

        static void Fence(Transform p, Vector3 from, Vector3 to, Color c)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector3 mid = (from + to) * 0.5f;
            var rail = Box(p, mid.x, 0.1f, mid.z, 0.025f, 0.025f, len, c, "Rail");
            rail.transform.localRotation = Quaternion.LookRotation(d.normalized);
            var rail2 = Box(p, mid.x, 0.05f, mid.z, 0.025f, 0.025f, len, c, "Rail");
            rail2.transform.localRotation = rail.transform.localRotation;
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 0.22f) + 1);
            for (int i = 0; i < posts; i++)
            {
                Vector3 q = Vector3.Lerp(from, to, i / (float)(posts - 1));
                Box(p, q.x, 0.075f, q.z, 0.035f, 0.15f, 0.035f, c, "Post");
            }
        }

        static void Window(Transform p, float x, float y, float z, float w, float h, bool facingX = false)
        {
            if (facingX)
            {
                Box(p, x, y, z, 0.02f, h + 0.04f, w + 0.04f, White);
                Box(p, x - 0.006f, y, z, 0.02f, h, w, Glass);
            }
            else
            {
                Box(p, x, y, z, w + 0.04f, h + 0.04f, 0.02f, White);
                Box(p, x, y, z - 0.006f, w, h, 0.02f, Glass);
            }
        }

        static void Umbrella(Transform p, float x, float z, Color c)
        {
            Box(p, x, 0.2f, z, 0.02f, 0.4f, 0.02f, White);
            Prim(PrimitiveType.Sphere, p, new Vector3(x, 0.42f, z), new Vector3(0.36f, 0.08f, 0.36f), c);
            Prim(PrimitiveType.Cylinder, p, new Vector3(x, 0.12f, z), new Vector3(0.22f, 0.01f, 0.22f), White);
        }

        /// <summary>A little 50s car, origin on the ground at its centre, facing +Z.</summary>
        public static GameObject CarModel(Transform parent, Color c)
        {
            var root = new GameObject("CarModel");
            root.transform.SetParent(parent, false);
            Car(root.transform, 0, 0, c, 0);
            root.transform.GetChild(0).localScale = new Vector3(1.8f, 1.4f, 1.5f);   // cartoon-big: fills the road
            return root;
        }

        /// <summary>A businessman in a suit and hat, ~0.3 units tall, facing +Z.</summary>
        public static GameObject PersonModel(Transform parent)
        {
            var root = new GameObject("Person");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            Color suit = new Color(0.18f, 0.2f, 0.24f), skin = new Color(0.93f, 0.78f, 0.65f);
            Box(t, -0.025f, 0.06f, 0, 0.035f, 0.12f, 0.04f, suit, "LegL");
            Box(t, 0.025f, 0.06f, 0, 0.035f, 0.12f, 0.04f, suit, "LegR");
            Box(t, 0, 0.17f, 0, 0.09f, 0.11f, 0.05f, suit, "Jacket");
            Box(t, 0, 0.19f, 0.026f, 0.02f, 0.07f, 0.005f, White, "Shirt");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.26f, 0), Vector3.one * 0.06f, skin, "Head");
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.3f, 0), new Vector3(0.07f, 0.015f, 0.07f), new Color(0.12f, 0.12f, 0.12f), "Hat");
            Box(t, 0.06f, 0.11f, 0, 0.03f, 0.05f, 0.07f, new Color(0.4f, 0.25f, 0.15f), "Briefcase");
            return root;
        }

        /// <summary>A woman out walking: flared skirt, blouse, hair in a bun and a handbag. Dress colour varies.</summary>
        public static GameObject WomanModel(Transform parent, int variant)
        {
            var root = new GameObject("Person");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            Color[] dresses = { new Color(0.75f, 0.2f, 0.25f), new Color(0.22f, 0.45f, 0.7f), new Color(0.3f, 0.55f, 0.35f), new Color(0.85f, 0.7f, 0.25f) };
            Color[] hairs = { new Color(0.25f, 0.16f, 0.1f), new Color(0.85f, 0.7f, 0.35f), new Color(0.12f, 0.1f, 0.1f), new Color(0.6f, 0.3f, 0.15f) };
            Color dress = dresses[Mathf.Abs(variant) % dresses.Length], hair = hairs[Mathf.Abs(variant / 4) % hairs.Length];
            Color skin = new Color(0.93f, 0.78f, 0.65f);
            Box(t, -0.02f, 0.04f, 0, 0.025f, 0.08f, 0.03f, skin, "LegL");
            Box(t, 0.02f, 0.04f, 0, 0.025f, 0.08f, 0.03f, skin, "LegR");
            MeshObj(MeshKit.Cone, t, new Vector3(0, 0.07f, 0), new Vector3(0.13f, 0.12f, 0.1f), dress, 0, "Skirt");
            Box(t, 0, 0.18f, 0, 0.075f, 0.09f, 0.045f, Color.Lerp(dress, Color.white, 0.55f), "Blouse");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.26f, 0), Vector3.one * 0.058f, skin, "Head");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.275f, -0.008f), new Vector3(0.064f, 0.05f, 0.064f), hair, "Hair");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.3f, -0.03f), Vector3.one * 0.035f, hair, "Bun");
            Box(t, 0.055f, 0.13f, 0, 0.025f, 0.045f, 0.055f, Color.Lerp(dress, Color.black, 0.35f), "Handbag");
            return root;
        }

        static void Car(Transform p, float x, float z, Color c, float yaw)
        {
            var root = new GameObject("Car").transform;
            root.SetParent(p, false);
            root.localPosition = new Vector3(x, 0, z);
            root.localRotation = Quaternion.Euler(0, yaw, 0);
            Box(root, 0, 0.07f, 0, 0.2f, 0.08f, 0.42f, c);
            Box(root, 0, 0.14f, -0.02f, 0.17f, 0.07f, 0.22f, Color.Lerp(c, White, 0.5f));
            Box(root, 0, 0.14f, -0.02f, 0.18f, 0.05f, 0.18f, Glass);
        }

        static void Label(Transform p, string text, Vector3 pos, float size, Color c, float yaw = 0)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.font = UIFont();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            tm.fontStyle = FontStyle.Bold;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }

        static Font font;
        public static Font UIFont()
        {
            if (font != null) return font;
#if UNITY_2022_2_OR_NEWER
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            return font;
        }

        // ---------- joining pieces (roads, sandbag walls) ----------
        // A joining piece looks different depending on which neighbours it connects to. Instead of one prefab it can
        // have one per SHAPE, each drawn in a fixed "standard" direction; the game turns it to fit:
        //   <id>_single   no neighbours
        //   <id>_end      one neighbour, towards +Z
        //   <id>_straight neighbours +Z and -Z
        //   <id>_corner   neighbours +Z and +X
        //   <id>_tee      neighbours +X, -X and +Z
        //   <id>_cross    all four
        // ...plus the same names ending in _damaged1, _damaged2 or _destroyed for each stage.
        // Any shape without a prefab falls back to the code-built version.
        public static readonly string[] JoinShapes = { "single", "end", "straight", "corner", "tee", "cross" };
        public static readonly int[] JoinShapeMasks = { 0, 4, 12, 5, 7, 15 };

        public static bool Joins(BuildingDef d) { return d.category == BuildingCategory.Road || d.wall; }

        /// <summary>Turns a 4-bit side mask a quarter turn clockwise (seen from above): +Z to +X, +X to -Z, -Z to -X, -X to +Z.</summary>
        static int RotMask(int m)
        {
            int r = 0;
            if ((m & 4) != 0) r |= 1;
            if ((m & 1) != 0) r |= 8;
            if ((m & 8) != 0) r |= 2;
            if ((m & 2) != 0) r |= 4;
            return r;
        }

        /// <summary>Which standard shape a mask is, and how far to turn it (degrees around Y).</summary>
        public static void ShapeOf(int mask, out string shape, out float yaw)
        {
            mask &= 15;
            for (int s = 0; s < JoinShapes.Length; s++)
            {
                int m = JoinShapeMasks[s];
                for (int r = 0; r < 4; r++)
                {
                    if (m == mask) { shape = JoinShapes[s]; yaw = r * 90f; return; }
                    m = RotMask(m);
                }
            }
            shape = "single"; yaw = 0f;
        }

        static GameObject JoinArt(BuildingDef d, int mask, string suffix, Transform parent)
        {
            string shape; float yaw;
            ShapeOf(mask, out shape, out yaw);
            var art = TryArt(d.id + "_" + shape + suffix, parent);
            if (art != null) art.transform.localRotation = Quaternion.Euler(0, yaw, 0) * art.transform.localRotation;
            return art;
        }

        // Buildings whose code model was redone after their prefab was saved: the old prefab is ignored so the new
        // model shows. Take an id out of this list once you've made a fresh prefab for it that you want to use.
        static readonly HashSet<string> StaleArt = new HashSet<string> { "picket_house", "barbers" };

        static GameObject TryArt(string id, Transform parent)
        {
            if (StaleArt.Contains(id)) return null;
            var prefab = Resources.Load<GameObject>("MonsterMindArt/" + id);
            if (prefab == null) return null;
            var inst = Object.Instantiate(prefab, parent, false);
            inst.name = "Model";
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Kill(c);
            return inst;
        }

        // =====================================================================================
        // Buildings
        // =====================================================================================

        /// <summary>Creates the visual for a building. Origin is the centre of the footprint on the ground.</summary>
        public static GameObject BuildingModel(BuildingDef d, Transform parent, int roadMask = 0, bool useArt = true)
        {
            if (useArt)
            {
                // roads and walls change shape with their neighbours: they use one prefab per shape (see JoinArt)
                var art = Joins(d) ? JoinArt(d, roadMask, "", parent) : TryArt(d.id, parent);
                if (art != null) return art;
            }

            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            var t = root.transform;

            switch (d.category)
            {
                case BuildingCategory.Road: Road(t, roadMask); break;
                case BuildingCategory.Special: TownHall(t, d); break;
                case BuildingCategory.Residential: House(t, d); break;
                case BuildingCategory.Commercial: Shop(t, d); break;
                case BuildingCategory.Defense: Defense(t, d); break;
                case BuildingCategory.Decoration: Decor(t, d, roadMask); break;
            }
            return root;
        }

        // roadMask bits: 1 = road at +X, 2 = road at -X, 4 = road at +Z, 8 = road at -Z
        //               16 = road at +X+Z, 32 = -X+Z, 64 = -X-Z, 128 = +X-Z (diagonals, for the rounded corners)
        public const float CurbWidth = 0.16f;

        public static int DiagBit(int sx, int sz) { return sx > 0 ? (sz > 0 ? 16 : 128) : (sz > 0 ? 32 : 64); }
        static int SideBitX(int sx) { return sx > 0 ? 1 : 2; }
        static int SideBitZ(int sz) { return sz > 0 ? 4 : 8; }

        /// <summary>Radius of the rounded outer corners of a road tile (where two curbs meet).
        /// Bends get the same soft corner as wide (2x2) roads; dead ends stay square (0).</summary>
        public static float RoadCornerRadius(int mask)
        {
            int roads = 0;
            for (int b = 1; b <= 8; b <<= 1) if ((mask & b) != 0) roads++;
            if (roads <= 1) return 0f;   // dead ends and lone tiles end flat
            return 0.22f;                // a tight corner: just a little wider than the curb
        }

        /// <summary>Builds flat-shaded meshes from triangles, each turned to face the given way.</summary>
        class MeshBuild
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<int> t = new List<int>();
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0) { var x = b; b = c; c = x; }
                int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing) { Tri(a, b, c, facing); Tri(a, c, d, facing); }
            public Mesh Make(string n)
            {
                var m = new Mesh { name = n };
                m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }

        static Vector3 P(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }

        /// <summary>A raised curved strip of sidewalk: ring segment between rIn and rOut around c, angles in degrees.</summary>
        static void CurbArc(MeshBuild mb, Vector2 c, float rIn, float rOut, float a0, float a1, float y0, float y1)
        {
            int seg = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 90f * rOut * 24f));
            for (int i = 0; i < seg; i++)
            {
                float t0 = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)seg), t1 = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (i + 1) / (float)seg);
                Vector2 d0 = new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)), d1 = new Vector2(Mathf.Cos(t1), Mathf.Sin(t1));
                Vector2 i0 = c + d0 * rIn, i1 = c + d1 * rIn, o0 = c + d0 * rOut, o1 = c + d1 * rOut;
                mb.Quad(P(i0, y1), P(o0, y1), P(o1, y1), P(i1, y1), Vector3.up);
                Vector3 mid = P((d0 + d1) * 0.5f, 0);
                mb.Quad(P(o0, y0), P(o1, y0), P(o1, y1), P(o0, y1), mid);            // outer face
                if (rIn > 0.001f) mb.Quad(P(i0, y0), P(i1, y0), P(i1, y1), P(i0, y1), -mid);   // face toward the road
            }
        }

        static void Road(Transform t, int mask)
        {
            const float w = CurbWidth, top = 0.06f, asphaltY = 0.03f;
            float R = RoadCornerRadius(mask);
            int[] cx = { 1, -1, -1, 1 }, cz = { 1, 1, -1, -1 };   // corners in counter-clockwise order (seen from above)
            float[] ca = { 45f, 135f, 225f, 315f };

            var asphalt = new MeshBuild();
            var curb = new MeshBuild();

            // asphalt: the tile with any outer corners (two curbs meeting) rounded off
            var outline = new List<Vector2>();
            bool[] outer = new bool[4];
            for (int i = 0; i < 4; i++)
            {
                outer[i] = R > 0f && (mask & SideBitX(cx[i])) == 0 && (mask & SideBitZ(cz[i])) == 0;
                if (outer[i])
                {
                    Vector2 c = new Vector2(cx[i] * (0.5f - R), cz[i] * (0.5f - R));
                    int seg = Mathf.Max(3, Mathf.CeilToInt(R * 24f));
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = Mathf.Deg2Rad * Mathf.Lerp(ca[i] - 45f, ca[i] + 45f, k / (float)seg);
                        outline.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R);
                    }
                }
                else outline.Add(new Vector2(cx[i] * 0.5f, cz[i] * 0.5f));
            }
            for (int i = 0; i < outline.Count; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Count];
                if ((a - b).sqrMagnitude < 1e-6f) continue;
                asphalt.Tri(new Vector3(0, asphaltY, 0), P(a, asphaltY), P(b, asphaltY), Vector3.up);
                Vector2 n = new Vector2(b.y - a.y, a.x - b.x);   // outward edge (skirt down to the ground)
                asphalt.Quad(P(a, 0), P(b, 0), P(b, asphaltY), P(a, asphaltY), P(n, 0));
            }
            MeshObj(asphalt.Make("Asphalt"), t, Vector3.zero, Vector3.one, Asphalt, 0, "Asphalt");

            // straight curbs, trimmed where they run into a rounded corner
            for (int side = 0; side < 4; side++)
            {
                // side 0 = +X, 1 = -X, 2 = +Z, 3 = -Z
                int bit = 1 << side;
                if ((mask & bit) != 0) continue;
                bool alongZ = side < 2;
                int sgn = side % 2 == 0 ? 1 : -1;
                // the two corners at the ends of this side: (low end, high end) along the strip
                int lo = alongZ ? (sgn > 0 ? 3 : 2) : (sgn > 0 ? 1 : 2);
                int hi = alongZ ? (sgn > 0 ? 0 : 1) : (sgn > 0 ? 0 : 3);
                float t0 = -0.5f + (outer[lo] ? R : 0f), t1 = 0.5f - (outer[hi] ? R : 0f);
                if (t1 - t0 < 0.001f) continue;
                float mid = (t0 + t1) * 0.5f, len = t1 - t0, off = sgn * (0.5f - w / 2);
                if (alongZ) Box(t, off, 0.035f, mid, w, top - 0.01f, len, Sidewalk, "Curb");
                else Box(t, mid, 0.035f, off, len, top - 0.01f, w, Sidewalk, "Curb");
            }

            for (int i = 0; i < 4; i++)
            {
                if (outer[i])
                {   // curved curb round the outside of the corner
                    Vector2 c = new Vector2(cx[i] * (0.5f - R), cz[i] * (0.5f - R));
                    CurbArc(curb, c, R - w, R, ca[i] - 45f, ca[i] + 45f, 0.01f, top);
                }
                if (!outer[i] && (mask & SideBitX(cx[i])) != 0 && (mask & SideBitZ(cz[i])) != 0 && (mask & DiagBit(cx[i], cz[i])) == 0)
                {   // roads both ways but not diagonally: round off the corner of the block across the junction
                    Vector2 c = new Vector2(cx[i] * 0.5f, cz[i] * 0.5f);
                    CurbArc(curb, c, 0f, w, ca[i] + 180f - 45f, ca[i] + 180f + 45f, 0.01f, top);
                }
            }
            // wide paved areas (2x2 or bigger): a round concrete island where four road tiles meet.
            // Each tile draws its quarter, so the four together make one circle. Not a roundabout, nobody walks on it.
            var island = new MeshBuild();
            for (int i = 0; i < 4; i++)
            {
                if ((mask & SideBitX(cx[i])) != 0 && (mask & SideBitZ(cz[i])) != 0 && (mask & DiagBit(cx[i], cz[i])) != 0)
                {
                    Vector2 c = new Vector2(cx[i] * 0.5f, cz[i] * 0.5f);
                    CurbArc(island, c, 0f, 0.26f, ca[i] + 180f - 45f, ca[i] + 180f + 45f, 0.01f, top);
                }
            }
            if (island.v.Count > 0) MeshObj(island.Make("Island"), t, Vector3.zero, Vector3.one, Sidewalk, 0, "Island");

            if (curb.v.Count > 0) MeshObj(curb.Make("CurbCorners"), t, Vector3.zero, Vector3.one, Sidewalk, 0, "Curb");

            // no centre line; zebra crossings on each narrow arm of a T or crossroads
            int roads = mask & 15, count = 0;
            for (int b = 1; b <= 8; b <<= 1) if ((roads & b) != 0) count++;
            if (count >= 3)   // T-junctions and crossroads only, not plain bends
            {
                var zebra = new Color(0.93f, 0.93f, 0.9f);
                for (int side = 0; side < 4; side++)
                {
                    if ((roads & (1 << side)) == 0) continue;
                    bool xSide = side < 2;
                    int sgn = side % 2 == 0 ? 1 : -1;
                    // only where the road leaving this side is one tile wide (no road beside it)
                    int d1 = xSide ? DiagBit(sgn, 1) : DiagBit(1, sgn), d2 = xSide ? DiagBit(sgn, -1) : DiagBit(-1, sgn);
                    if ((mask & d1) != 0 || (mask & d2) != 0) continue;
                    float band = sgn * (0.5f - 0.11f);
                    const int stripes = 5;
                    float span = 1f - 2f * w - 0.06f, step = span / stripes;
                    for (int k = 0; k < stripes; k++)
                    {
                        float across = -span / 2f + step * (k + 0.5f);
                        if (xSide) Box(t, band, 0.032f, across, 0.13f, 0.01f, step * 0.55f, zebra, "Crosswalk");
                        else Box(t, across, 0.032f, band, step * 0.55f, 0.01f, 0.13f, zebra, "Crosswalk");
                    }
                }
            }
        }

        /// <summary>
        /// Town Hall, 2 wide (X) x 3 long (Z), matching the original: orange brick with lilac corner stones and trim,
        /// teal hip roof, columned portico with a lilac clock pediment in the middle of the LONG (-X) side,
        /// three arched windows on the short (-Z) end, round lantern on the roof,
        /// black iron fence with lilac pillars and dark planting beds.
        /// </summary>
        static void TownHall(Transform t, BuildingDef d)
        {
            Color brick = new Color(0.80f, 0.54f, 0.30f);
            Color lilac = new Color(0.82f, 0.74f, 0.88f);
            Color cream = new Color(0.93f, 0.88f, 0.72f);
            Color teal = new Color(0.18f, 0.40f, 0.40f);
            Color bed = new Color(0.16f, 0.22f, 0.15f);
            Color green = new Color(0.36f, 0.58f, 0.36f);
            Color iron = new Color(0.10f, 0.10f, 0.10f);
            Color pave = new Color(0.66f, 0.66f, 0.63f);
            Color shrub = new Color(0.22f, 0.3f, 0.2f);

            // lot + planting beds (along the entrance side and the short front end)
            Box(t, 0, 0.03f, 0, 1.96f, 0.06f, 2.96f, pave, "Lot");
            Box(t, -0.65f, 0.07f, -0.95f, 0.26f, 0.05f, 0.7f, bed, "BedL1");
            Box(t, -0.65f, 0.07f, 0.95f, 0.26f, 0.05f, 0.7f, bed, "BedL2");
            Box(t, 0.2f, 0.07f, -1.27f, 1.2f, 0.05f, 0.22f, bed, "BedFront");
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Sphere, t, new Vector3(-0.2f + i * 0.3f, 0.12f, -1.27f), new Vector3(0.18f, 0.1f, 0.14f), shrub, "Shrub");
            for (int i = 0; i < 2; i++)
            {
                Prim(PrimitiveType.Sphere, t, new Vector3(-0.65f, 0.12f, -1.15f + i * 0.35f), new Vector3(0.14f, 0.1f, 0.18f), shrub, "Shrub");
                Prim(PrimitiveType.Sphere, t, new Vector3(-0.65f, 0.12f, 0.8f + i * 0.35f), new Vector3(0.14f, 0.1f, 0.18f), shrub, "Shrub");
            }

            // main block: long along Z
            float bx = 0.2f, bw = 1.2f, bd = 2.1f, h = 1.0f, y0 = 0.06f;
            float top = y0 + h;
            Box(t, bx, y0 + h / 2f, 0, bw, h, bd, brick, "Body");
            Box(t, bx, y0 + 0.03f, 0, bw + 0.06f, 0.06f, bd + 0.06f, lilac, "Plinth");
            Box(t, bx, y0 + 0.5f, 0, bw + 0.04f, 0.05f, bd + 0.04f, lilac, "FloorBand");
            Box(t, bx, top - 0.03f, 0, bw + 0.08f, 0.08f, bd + 0.08f, lilac, "Cornice");
            float qx0 = bx - bw / 2f, qx1 = bx + bw / 2f, qz = bd / 2f;
            foreach (var cx in new[] { qx0, qx1 })
                foreach (var cz in new[] { -qz, qz })
                    for (int k = 0; k < 6; k++)
                    {
                        float w = k % 2 == 0 ? 0.16f : 0.11f;
                        Box(t, cx, y0 + 0.1f + k * 0.15f, cz, w, 0.09f, w, lilac, "Quoin");
                    }

            // short front end (-Z): 3 green windows downstairs, 3 arched upstairs
            float fz = -bd / 2f - 0.012f;
            for (int i = 0; i < 3; i++)
            {
                float wx = bx - 0.38f + i * 0.38f;
                Box(t, wx, y0 + 0.27f, fz, 0.22f, 0.3f, 0.02f, lilac);
                Box(t, wx, y0 + 0.27f, fz - 0.006f, 0.16f, 0.24f, 0.02f, green);
                Box(t, wx, y0 + 0.72f, fz, 0.2f, 0.28f, 0.02f, lilac);
                Box(t, wx, y0 + 0.71f, fz - 0.006f, 0.14f, 0.24f, 0.02f, green);
                var arch = Prim(PrimitiveType.Cylinder, t, new Vector3(wx, y0 + 0.83f, fz - 0.004f), new Vector3(0.2f, 0.012f, 0.2f), lilac, "Arch");
                arch.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var archGlass = Prim(PrimitiveType.Cylinder, t, new Vector3(wx, y0 + 0.83f, fz - 0.012f), new Vector3(0.14f, 0.012f, 0.14f), green, "ArchGlass");
                archGlass.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            // long entrance side (-X): windows either side of the portico
            float ex = qx0 - 0.012f;
            foreach (var wz in new[] { -0.8f, -0.5f, 0.5f, 0.8f })
            {
                Window(t, ex, y0 + 0.27f, wz, 0.14f, 0.24f, true);
                Window(t, ex, y0 + 0.72f, wz, 0.14f, 0.22f, true);
            }

            // teal hip roof: main ridge along Z, crossed by a gable running out over the portico
            Roof(t, bx, top, 0, bw + 0.2f, 0.55f, bd + 0.2f, teal, false);
            Roof(t, bx, top, 0, bw + 0.2f, 0.5f, bw + 0.3f, teal, true);

            // portico in the middle of the -X side
            float px = qx0 - 0.22f;
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, t, new Vector3(px, y0 + 0.08f + 0.39f, -0.36f + i * 0.24f), new Vector3(0.09f, 0.39f, 0.09f), cream, "Column");
            Box(t, px + 0.08f, top - 0.06f, 0, 0.5f, 0.12f, 1.0f, lilac, "Entablature");
            Box(t, px + 0.1f, y0 + 0.04f, 0, 0.4f, 0.08f, 0.95f, lilac, "PorchFloor");
            Roof(t, px + 0.12f, top, 0, 0.62f, 0.42f, 1.1f, teal, true);
            MeshObj(MeshKit.Prism, t, new Vector3(px - 0.21f, top + 0.005f, 0), new Vector3(1.0f, 0.38f, 0.03f), lilac, 90f, "Pediment");
            var clock = Prim(PrimitiveType.Cylinder, t, new Vector3(px - 0.235f, top + 0.15f, 0), new Vector3(0.2f, 0.012f, 0.2f), Color.white, "Clock");
            clock.transform.localRotation = Quaternion.Euler(0, 0, 90);
            Box(t, px - 0.245f, top + 0.18f, 0, 0.01f, 0.07f, 0.015f, Ink, "HourHand");
            Box(t, px - 0.245f, top + 0.15f, 0.03f, 0.01f, 0.015f, 0.07f, Ink, "MinuteHand");
            for (int k = 0; k < 3; k++)
                Box(t, px - 0.1f - k * 0.09f, y0 + 0.08f - k * 0.03f, 0, 0.09f, 0.07f, 0.8f, lilac, "Step");
            Box(t, px - 0.2f, y0 + 0.1f, -0.48f, 0.26f, 0.2f, 0.14f, cream, "StepPlinth");
            Box(t, px - 0.2f, y0 + 0.1f, 0.48f, 0.26f, 0.2f, 0.14f, cream, "StepPlinth");

            // round lantern on the roof, just behind the pediment
            float lx = bx - 0.05f, lz = -0.55f, ly = top + 0.42f;
            Prim(PrimitiveType.Cylinder, t, new Vector3(lx, ly, lz), new Vector3(0.28f, 0.13f, 0.28f), lilac, "Lantern");
            Prim(PrimitiveType.Cylinder, t, new Vector3(lx, ly + 0.08f, lz), new Vector3(0.31f, 0.025f, 0.31f), new Color(0.85f, 0.65f, 0.35f), "LanternBand");
            Prim(PrimitiveType.Cylinder, t, new Vector3(lx, ly + 0.2f, lz), new Vector3(0.22f, 0.08f, 0.22f), lilac, "LanternTop");
            Prim(PrimitiveType.Sphere, t, new Vector3(lx, ly + 0.3f, lz), new Vector3(0.2f, 0.15f, 0.2f), teal, "Dome");
            Box(t, lx, ly + 0.42f, lz, 0.03f, 0.12f, 0.03f, teal, "Finial");

            // black iron fence with lilac pillars; gap in front of the steps
            float fx = 0.95f, fzz = 1.45f;
            Fence(t, new Vector3(-fx, 0, -fzz), new Vector3(fx, 0, -fzz), iron);
            Fence(t, new Vector3(-fx, 0, fzz), new Vector3(fx, 0, fzz), iron);
            Fence(t, new Vector3(fx, 0, -fzz), new Vector3(fx, 0, fzz), iron);
            Fence(t, new Vector3(-fx, 0, -fzz), new Vector3(-fx, 0, -0.5f), iron);
            Fence(t, new Vector3(-fx, 0, 0.5f), new Vector3(-fx, 0, fzz), iron);
            foreach (var p in new[] { new Vector2(-fx, -fzz), new Vector2(fx, -fzz), new Vector2(-fx, fzz), new Vector2(fx, fzz), new Vector2(-fx, -0.5f), new Vector2(-fx, 0.5f) })
            {
                Box(t, p.x, 0.13f, p.y, 0.11f, 0.26f, 0.11f, lilac, "Pillar");
                Prim(PrimitiveType.Sphere, t, new Vector3(p.x, 0.29f, p.y), Vector3.one * 0.1f, cream, "PillarCap");
            }
        }

        /// <summary>Generic tall building (towers, skyscrapers): stacked floors with window bands and a roof cap.</summary>
        static void Tower(Transform t, BuildingDef d)
        {
            float sx = d.sizeX, sz = d.sizeZ;
            Box(t, 0, 0.03f, 0, sx - 0.04f, 0.06f, sz - 0.04f, Sidewalk, "Lot");
            float w = sx * 0.62f, dd = sz * 0.62f, h = d.height;
            int floors = Mathf.Max(3, Mathf.RoundToInt(h / 0.22f));
            for (int f = 0; f < floors; f++)
            {
                float y = 0.06f + f * (h / floors);
                Box(t, 0, y + h / floors * 0.5f, 0, w, h / floors - 0.01f, dd, f % 2 == 0 ? d.color : Color.Lerp(d.color, Color.white, 0.12f), "Floor");
                Box(t, 0, y + h / floors * 0.55f, 0, w + 0.01f, h / floors * 0.35f, dd + 0.01f, Glass, "Windows");
            }
            Box(t, 0, h + 0.1f, 0, w * 0.8f, 0.08f, dd * 0.8f, Color.Lerp(d.color, Color.black, 0.3f), "Roof");
            Box(t, 0, h + 0.25f, 0, 0.04f, 0.25f, 0.04f, Steel, "Antenna");
        }

        /// <summary>Trailer (1x1): a rounded silver caravan on a little patch of gravel, with a door, windows,
        /// a teal stripe, a wheel each side and a tow hitch.</summary>
        static void Trailer(Transform t, BuildingDef d)
        {
            Box(t, 0, 0.02f, 0, 0.94f, 0.04f, 0.94f, new Color(0.62f, 0.6f, 0.55f), "Lot");
            var body = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.27f, 0), new Vector3(0.42f, 0.36f, 0.42f), d.color, "Body");
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Box(t, 0, 0.27f, 0, 0.42f, 0.3f, 0.5f, d.color, "Middle");
            Box(t, 0, 0.27f, 0.0f, 0.43f, 0.04f, 0.76f, new Color(0.25f, 0.7f, 0.7f), "Stripe");
            Box(t, 0.212f, 0.32f, -0.15f, 0.01f, 0.08f, 0.14f, Glass, "Window");
            Box(t, 0.212f, 0.32f, 0.2f, 0.01f, 0.08f, 0.12f, Glass, "Window");
            Box(t, 0.212f, 0.22f, 0.03f, 0.01f, 0.24f, 0.1f, new Color(0.55f, 0.58f, 0.62f), "Door");
            for (int side = -1; side <= 1; side += 2)
            {
                var wheel = Prim(PrimitiveType.Cylinder, t, new Vector3(side * 0.2f, 0.08f, -0.05f), new Vector3(0.14f, 0.03f, 0.14f), new Color(0.15f, 0.15f, 0.15f), "Wheel");
                wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            Box(t, 0, 0.1f, -0.44f, 0.03f, 0.03f, 0.14f, Steel, "Hitch");
            Box(t, 0, 0.47f, 0.05f, 0.12f, 0.04f, 0.12f, new Color(0.7f, 0.72f, 0.75f), "RoofVent");
        }

        static void House(Transform t, BuildingDef d)
        {
            if (d.height >= 1.5f) { Tower(t, d); return; }
            if (d.id == "humble_home") { HumbleHome(t, d); return; }
            if (d.id == "trailer") { Trailer(t, d); return; }
            if (d.id == "picket_house") { PicketHouse(t, d); return; }
            float sx = d.sizeX, sz = d.sizeZ;
            float hx = sx / 2 - 0.04f, hz = sz / 2 - 0.04f;
            bool twoStory = d.id == "suburban_home";
            float h = twoStory ? 0.95f : d.id == "humble_home" ? 0.42f : 0.5f;
            Color wall = d.id == "suburban_home" ? new Color(0.86f, 0.72f, 0.52f)
                       : d.id == "uptown_bungalow" ? new Color(0.72f, 0.83f, 0.88f)
                       : d.id == "budget_bungalow" ? new Color(0.82f, 0.86f, 0.7f) : Cream;

            Box(t, 0, 0.025f, 0, sx - 0.06f, 0.05f, sz - 0.06f, Lawn, "Lawn");
            // driveway + path
            Box(t, 0.55f, 0.055f, -0.55f, 0.36f, 0.02f, 0.85f, Sidewalk, "Driveway");
            Box(t, -0.25f, 0.055f, -0.7f, 0.14f, 0.02f, 0.55f, Sidewalk, "Path");

            // main body
            float bx = -0.2f, bz = 0.2f, bw = 1.05f, bd = 0.85f;
            Box(t, bx, 0.05f + h / 2, bz, bw, h, bd, wall, "Body");
            Roof(t, bx, 0.05f + h, bz, bw + 0.16f, 0.42f, bd + 0.16f, d.roofColor, true);
            Box(t, bx + 0.3f, 0.05f + h + 0.3f, bz + 0.2f, 0.1f, 0.3f, 0.1f, new Color(0.6f, 0.3f, 0.22f), "Chimney");

            if (d.id == "humble_home") { Prim(PrimitiveType.Sphere, t, new Vector3(-0.75f, 0.12f, -0.2f), new Vector3(0.22f, 0.18f, 0.22f), new Color(0.3f, 0.48f, 0.22f), "Bush"); }
            // garage wing with its own roof
            float gx = 0.55f, gz = 0.05f;
            Box(t, gx, 0.05f + 0.2f, gz, 0.5f, 0.4f, 0.55f, wall, "Garage");
            Roof(t, gx, 0.45f, gz, 0.6f, 0.28f, 0.62f, d.roofColor, false);
            Box(t, gx, 0.2f, gz - 0.28f, 0.36f, 0.3f, 0.02f, White, "GarageDoor");

            // front details (front faces -Z)
            float front = bz - bd / 2 - 0.011f;
            Window(t, bx - 0.32f, 0.3f, front, 0.2f, 0.18f);
            Window(t, bx + 0.25f, 0.3f, front, 0.2f, 0.18f);
            Box(t, bx - 0.05f, 0.2f, front, 0.14f, 0.28f, 0.02f, Wood, "Door");
            Window(t, bx - bw / 2 - 0.011f, 0.3f, bz, 0.25f, 0.18f, true);
            if (twoStory)
            {
                Window(t, bx - 0.32f, 0.75f, front, 0.2f, 0.18f);
                Window(t, bx + 0.25f, 0.75f, front, 0.2f, 0.18f);
                Window(t, bx - bw / 2 - 0.011f, 0.75f, bz, 0.25f, 0.18f, true);
            }
            if (d.id == "uptown_bungalow")
                for (int i = 0; i < 3; i++)
                    Prim(PrimitiveType.Cylinder, t, new Vector3(bx - 0.4f + i * 0.4f, 0.28f, front - 0.15f), new Vector3(0.06f, 0.24f, 0.06f), White, "PorchPost");

            // picket fence around the yard, with gaps for path and driveway
            Fence(t, new Vector3(-hx, 0, -hz), new Vector3(-0.36f, 0, -hz), White);
            Fence(t, new Vector3(-0.14f, 0, -hz), new Vector3(0.33f, 0, -hz), White);
            Fence(t, new Vector3(-hx, 0, -hz), new Vector3(-hx, 0, hz), White);
            if (d.id == "picket_house" || d.id == "suburban_home" || d.id == "uptown_bungalow") Fence(t, new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), White);
            // little bush
            Prim(PrimitiveType.Sphere, t, new Vector3(-0.75f, 0.12f, -0.2f), new Vector3(0.22f, 0.18f, 0.22f), new Color(0.3f, 0.48f, 0.22f), "Bush");
        }

        /// <summary>
        /// Picket Fenced House (2x2), after the original: a two-storey yellow house with a steep red gable roof whose
        /// front gable holds a third-storey attic window, a red porch roof along the front of the ground floor, a
        /// protruding side entrance with a blue door and its own little roof, a separate (detached) garage on the
        /// left with a red hip roof and a yellow door, a basketball half-court on the right, a concrete walk and
        /// a white picket fence round the yard. Front faces -Z.
        /// </summary>
        static void PicketHouse(Transform t, BuildingDef d)
        {
            Color wall = new Color(0.96f, 0.86f, 0.55f);
            Color trim = new Color(0.99f, 0.96f, 0.86f);
            Color red = d.roofColor;
            Color blue = new Color(0.30f, 0.42f, 0.72f);
            Color concrete = new Color(0.84f, 0.82f, 0.74f);
            Color court = new Color(0.55f, 0.62f, 0.56f);
            Color bush = new Color(0.30f, 0.50f, 0.22f);
            const float hx = 0.95f, hz = 0.95f;

            Box(t, 0, 0.025f, 0, 1.94f, 0.05f, 1.94f, Lawn, "Lawn");

            // ---- detached garage, far left ----
            float gx = -0.66f, gz = 0.05f, gw = 0.5f, gd = 0.58f, gh = 0.36f;
            Box(t, gx, 0.05f + gh / 2f, gz, gw, gh, gd, wall, "Garage");
            Roof(t, gx, 0.05f + gh, gz, gw + 0.1f, 0.24f, gd + 0.1f, red, true);     // hip roof: two crossed gables
            Roof(t, gx, 0.05f + gh, gz, gw - 0.04f, 0.22f, gd + 0.1f, red, false);
            Box(t, gx, 0.19f, gz - gd / 2f - 0.012f, 0.36f, 0.27f, 0.02f, new Color(0.95f, 0.78f, 0.25f), "GarageDoor");
            for (int i = 1; i < 4; i++)
                Box(t, gx, 0.05f + i * 0.068f, gz - gd / 2f - 0.024f, 0.36f, 0.008f, 0.004f, new Color(0.8f, 0.64f, 0.2f), "DoorLine");
            // driveway / walk from the garage and the porch out to the street
            Box(t, gx, 0.055f, -0.62f, 0.44f, 0.02f, 0.66f, concrete, "Driveway");
            Box(t, -0.2f, 0.056f, -0.55f, 0.5f, 0.02f, 0.14f, concrete, "Walk");
            Box(t, 0.02f, 0.055f, -0.72f, 0.16f, 0.02f, 0.46f, concrete, "Path");

            // ---- main house: two full storeys ----
            float bx = 0.02f, bz = 0.3f, bw = 0.72f, bd = 0.8f, h = 0.84f;
            float front = bz - bd / 2f;
            Box(t, bx, 0.05f + h / 2f, bz, bw, h, bd, wall, "Body");
            Box(t, bx, 0.47f, front - 0.008f, bw + 0.02f, 0.03f, 0.02f, trim, "FloorTrim");
            Box(t, bx - bw / 2f, 0.05f + h / 2f, front, 0.03f, h, 0.03f, trim, "Corner");
            Box(t, bx + bw / 2f, 0.05f + h / 2f, front, 0.03f, h, 0.03f, trim, "Corner");
            // windows: two per floor on the front, two per floor on the right side
            Window(t, bx - 0.17f, 0.27f, front - 0.02f, 0.16f, 0.16f);
            Window(t, bx + 0.17f, 0.27f, front - 0.02f, 0.16f, 0.16f);
            Window(t, bx - 0.17f, 0.68f, front - 0.02f, 0.16f, 0.16f);
            Window(t, bx + 0.17f, 0.68f, front - 0.02f, 0.16f, 0.16f);
            float rs = bx + bw / 2f + 0.011f;
            Window(t, rs, 0.27f, bz - 0.15f, 0.16f, 0.16f, true);
            Window(t, rs, 0.27f, bz + 0.2f, 0.16f, 0.16f, true);
            Window(t, rs, 0.68f, bz - 0.15f, 0.16f, 0.16f, true);
            Window(t, rs, 0.68f, bz + 0.2f, 0.16f, 0.16f, true);

            // porch roof running along the front of the ground floor, on white posts
            Box(t, bx + 0.08f, 0.46f, front - 0.13f, bw - 0.1f, 0.035f, 0.26f, red, "PorchRoof");
            for (int i = 0; i < 3; i++)
                Box(t, bx - 0.2f + i * 0.28f, 0.25f, front - 0.24f, 0.025f, 0.42f, 0.025f, White, "PorchPost");
            Box(t, bx + 0.08f, 0.065f, front - 0.12f, bw - 0.1f, 0.03f, 0.24f, concrete, "Porch");

            // steep red gable roof, gable to the street, with the attic (third-storey) window in it
            float ry = 0.05f + h;
            Roof(t, bx, ry, bz, bw + 0.12f, 0.5f, bd + 0.14f, red, false);
            MeshObj(MeshKit.Prism, t, new Vector3(bx, ry + 0.02f, front - 0.08f), new Vector3(0.44f, 0.32f, 0.03f), trim, 0f, "Gable");
            Box(t, bx, ry + 0.13f, front - 0.1f, 0.1f, 0.12f, 0.02f, Glass, "AtticWindow");
            Box(t, bx, ry + 0.13f, front - 0.105f, 0.13f, 0.15f, 0.015f, White, "AtticFrame");
            Box(t, bx + 0.2f, ry + 0.33f, bz + 0.25f, 0.09f, 0.28f, 0.09f, new Color(0.6f, 0.3f, 0.22f), "Chimney");

            // protruding side entrance on the left: a little box with a blue door and its own red roof
            float ex = bx - bw / 2f - 0.11f, ez = bz - 0.12f;
            Box(t, ex, 0.05f + 0.19f, ez, 0.22f, 0.38f, 0.3f, wall, "Entry");
            Roof(t, ex, 0.43f, ez, 0.3f, 0.16f, 0.38f, red, true);
            Box(t, ex, 0.2f, ez - 0.16f, 0.12f, 0.27f, 0.02f, blue, "SideDoor");
            Box(t, ex, 0.065f, ez - 0.22f, 0.18f, 0.03f, 0.1f, concrete, "Step");

            // ---- basketball half-court on the right ----
            float cx = 0.66f, cz = 0.2f, cw = 0.5f, cd = 1.0f;
            Box(t, cx, 0.056f, cz, cw, 0.02f, cd, court, "Court");
            const float lw = 0.015f, ly = 0.068f;
            Box(t, cx, ly, cz - cd / 2f + 0.03f, cw - 0.06f, 0.004f, lw, White, "Line");
            Box(t, cx, ly, cz + cd / 2f - 0.03f, cw - 0.06f, 0.004f, lw, White, "Line");
            Box(t, cx - cw / 2f + 0.03f, ly, cz, lw, 0.004f, cd - 0.06f, White, "Line");
            Box(t, cx + cw / 2f - 0.03f, ly, cz, lw, 0.004f, cd - 0.06f, White, "Line");
            Box(t, cx - 0.09f, ly, cz + 0.24f, lw, 0.004f, 0.46f, White, "Key");
            Box(t, cx + 0.09f, ly, cz + 0.24f, lw, 0.004f, 0.46f, White, "Key");
            Box(t, cx, ly, cz + 0.01f, 0.18f + lw, 0.004f, lw, White, "Key");
            var circle = Prim(PrimitiveType.Cylinder, t, new Vector3(cx, ly - 0.001f, cz + 0.01f), new Vector3(0.22f, 0.002f, 0.22f), White, "Circle");
            Prim(PrimitiveType.Cylinder, t, new Vector3(cx, ly, cz + 0.01f), new Vector3(0.19f, 0.003f, 0.19f), court, "CircleIn");
            // hoop at the back
            Box(t, cx, 0.3f, cz + cd / 2f - 0.02f, 0.025f, 0.5f, 0.025f, Steel, "Pole");
            Box(t, cx, 0.52f, cz + cd / 2f - 0.06f, 0.18f, 0.12f, 0.015f, White, "Backboard");
            Prim(PrimitiveType.Cylinder, t, new Vector3(cx, 0.48f, cz + cd / 2f - 0.11f), new Vector3(0.08f, 0.004f, 0.08f), new Color(0.9f, 0.4f, 0.12f), "Hoop");

            // white picket fence: front (gaps for drive and path), right side and back
            float fz = -hz + 0.02f;
            Fence(t, new Vector3(-0.4f, 0, fz), new Vector3(-0.08f, 0, fz), White);
            Fence(t, new Vector3(0.12f, 0, fz), new Vector3(hx, 0, fz), White);
            Fence(t, new Vector3(hx, 0, fz), new Vector3(hx, 0, hz), White);
            Fence(t, new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), White);
            Fence(t, new Vector3(-hx, 0, -0.3f), new Vector3(-hx, 0, hz), White);

            // bushes along the porch
            Prim(PrimitiveType.Sphere, t, new Vector3(bx - 0.3f, 0.1f, front - 0.3f), new Vector3(0.14f, 0.12f, 0.14f), bush, "Bush");
            Prim(PrimitiveType.Sphere, t, new Vector3(bx + 0.3f, 0.1f, front - 0.3f), new Vector3(0.14f, 0.12f, 0.14f), bush, "Bush");
        }

        /// <summary>
        /// Humble Home, 1 wide x 2 deep (matches the original): narrow two-storey house at the back of the lot,
        /// lilac sides + yellow front, red hip roof with an attic triangle, red porch awning,
        /// front lawn with a path, white picket fence at the front and a dark hedge round the sides.
        /// Front faces -Z (towards the camera).
        /// </summary>
        static void HumbleHome(Transform t, BuildingDef d)
        {
            Color lilac = new Color(0.80f, 0.72f, 0.86f);
            Color yellow = new Color(0.95f, 0.84f, 0.52f);
            Color hedge = new Color(0.20f, 0.33f, 0.18f);
            Color path = new Color(0.86f, 0.82f, 0.66f);
            Color red = d.roofColor;
            float hx = 0.47f, hz = 0.96f;

            // lot
            Box(t, 0, 0.025f, 0, 0.96f, 0.05f, 1.94f, Lawn, "Lawn");
            Box(t, 0.18f, 0.055f, -0.5f, 0.16f, 0.02f, 0.92f, path, "Path");

            // hedges round the sides and back
            Box(t, -hx, 0.08f, 0.0f, 0.07f, 0.12f, 1.9f, hedge, "HedgeL");
            Box(t, hx, 0.08f, 0.0f, 0.07f, 0.12f, 1.9f, hedge, "HedgeR");
            Box(t, 0, 0.08f, hz - 0.02f, 0.94f, 0.12f, 0.07f, hedge, "HedgeBack");
            // picket fence along the front, gap for the path
            Fence(t, new Vector3(-hx + 0.04f, 0, -hz + 0.02f), new Vector3(0.08f, 0, -hz + 0.02f), White);
            Fence(t, new Vector3(0.28f, 0, -hz + 0.02f), new Vector3(hx - 0.04f, 0, -hz + 0.02f), White);

            // house: lilac box with a yellow front facade
            float h = 0.85f, bw = 0.78f, bd = 0.82f, bz = 0.45f;
            float front = bz - bd / 2f;
            Box(t, 0, 0.05f + h / 2f, bz, bw, h, bd, lilac, "Body");
            Box(t, 0, 0.05f + h / 2f, front - 0.006f, bw + 0.01f, h, 0.02f, yellow, "Facade");
            Box(t, 0, 0.47f, front - 0.012f, bw + 0.02f, 0.03f, 0.02f, White, "FloorTrim");

            // windows: front (one + door downstairs, two upstairs), lilac side (two per floor)
            Window(t, -0.18f, 0.27f, front - 0.02f, 0.16f, 0.16f);
            Window(t, -0.18f, 0.68f, front - 0.02f, 0.16f, 0.16f);
            Window(t, 0.18f, 0.68f, front - 0.02f, 0.16f, 0.16f);
            Box(t, 0.18f, 0.2f, front - 0.02f, 0.13f, 0.28f, 0.02f, Wood, "Door");
            float side = -bw / 2f - 0.011f;
            Window(t, side, 0.27f, bz - 0.18f, 0.16f, 0.16f, true);
            Window(t, side, 0.27f, bz + 0.2f, 0.16f, 0.16f, true);
            Window(t, side, 0.68f, bz - 0.18f, 0.16f, 0.16f, true);
            Window(t, side, 0.68f, bz + 0.2f, 0.16f, 0.16f, true);

            // porch: red awning on two white posts, little step
            Box(t, 0.18f, 0.44f, front - 0.12f, 0.32f, 0.035f, 0.22f, red, "Awning");
            Box(t, 0.05f, 0.24f, front - 0.21f, 0.025f, 0.4f, 0.025f, White, "PorchPost");
            Box(t, 0.31f, 0.24f, front - 0.21f, 0.025f, 0.4f, 0.025f, White, "PorchPost");
            Box(t, 0.18f, 0.06f, front - 0.1f, 0.3f, 0.04f, 0.18f, Sidewalk, "Step");

            // red hip roof (two crossed gables) with overhang
            float ry = 0.05f + h;
            Roof(t, 0, ry, bz, bw + 0.16f, 0.34f, bd + 0.16f, red, false);
            Roof(t, 0, ry, bz, bw + 0.16f, 0.30f, bd - 0.1f, red, true);
            // attic triangle on the left (lilac) slope
            var tri = MeshObj(MeshKit.Prism, t, new Vector3(-0.34f, ry + 0.04f, bz), new Vector3(0.24f, 0.18f, 0.03f), White, 90f, "AtticFrame");
            tri.transform.localRotation = Quaternion.Euler(0, 90f, 0);
            MeshObj(MeshKit.Prism, t, new Vector3(-0.356f, ry + 0.065f, bz), new Vector3(0.15f, 0.11f, 0.03f), Glass, 90f, "AtticWindow");

            // bushes
            Prim(PrimitiveType.Sphere, t, new Vector3(-0.3f, 0.1f, front - 0.08f), new Vector3(0.18f, 0.15f, 0.18f), new Color(0.3f, 0.5f, 0.22f), "Bush");
            Prim(PrimitiveType.Sphere, t, new Vector3(0.36f, 0.1f, front - 0.06f), new Vector3(0.14f, 0.12f, 0.14f), new Color(0.3f, 0.5f, 0.22f), "Bush");
        }

        static void Shop(Transform t, BuildingDef d)
        {
            if (d.height >= 1.5f) { Tower(t, d); return; }
            float sx = d.sizeX, sz = d.sizeZ;
            Box(t, 0, 0.03f, 0, sx - 0.04f, 0.06f, sz - 0.04f, Sidewalk, "Lot");
            switch (d.id)
            {
                case "news_stand":
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.25f, 0.05f), new Vector3(0.5f, 0.22f, 0.5f), d.color, "Kiosk");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 0.47f, 0.05f), new Vector3(0.72f, 0.25f, 0.72f), new Color(0.2f, 0.42f, 0.28f), 0, "Roof");
                    Box(t, 0, 0.22f, -0.22f, 0.32f, 0.2f, 0.04f, new Color(0.95f, 0.9f, 0.75f), "Papers");
                    Label(t, "NEWS", new Vector3(0, 0.36f, -0.25f), 0.016f, Color.white);
                    break;

                case "hot_dog":
                    Box(t, 0, 0.18f, 0.1f, 0.6f, 0.3f, 0.45f, White, "Stand");
                    Box(t, 0, 0.18f, -0.13f, 0.6f, 0.08f, 0.02f, new Color(0.85f, 0.2f, 0.15f), "Stripe");
                    var bun = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.45f, 0.1f), new Vector3(0.2f, 0.32f, 0.2f), new Color(0.9f, 0.7f, 0.4f), "Bun");
                    bun.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    var dog = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.52f, 0.1f), new Vector3(0.12f, 0.4f, 0.12f), new Color(0.75f, 0.25f, 0.15f), "Sausage");
                    dog.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Umbrella(t, -0.32f, -0.32f, new Color(0.85f, 0.2f, 0.15f));
                    Umbrella(t, 0.32f, -0.32f, new Color(0.85f, 0.2f, 0.15f));
                    break;

                case "gas_station":
                    Box(t, 0.35f, 0.3f, 0.45f, 0.9f, 0.55f, 0.7f, White, "Office");
                    Box(t, 0.35f, 0.62f, 0.45f, 0.95f, 0.1f, 0.75f, new Color(0.9f, 0.45f, 0.15f), "Trim");
                    Window(t, 0.2f, 0.3f, 0.09f, 0.4f, 0.25f);
                    Label(t, "GAS", new Vector3(0.35f, 0.62f, 0.07f), 0.018f, Color.white);
                    // canopy + pumps
                    Box(t, -0.35f, 0.7f, -0.35f, 0.9f, 0.06f, 0.7f, White, "Canopy");
                    Box(t, -0.35f, 0.66f, -0.35f, 0.92f, 0.04f, 0.72f, new Color(0.85f, 0.2f, 0.15f));
                    Box(t, -0.7f, 0.35f, -0.35f, 0.05f, 0.7f, 0.05f, White);
                    Box(t, 0f, 0.35f, -0.35f, 0.05f, 0.7f, 0.05f, White);
                    for (int i = 0; i < 2; i++)
                        Box(t, -0.5f + i * 0.3f, 0.15f, -0.35f, 0.1f, 0.25f, 0.1f, new Color(0.85f, 0.2f, 0.15f), "Pump");
                    Box(t, -0.85f, 0.5f, 0.75f, 0.04f, 1.0f, 0.04f, White, "SignPole");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(-0.85f, 1.05f, 0.75f), new Vector3(0.3f, 0.02f, 0.3f), new Color(0.85f, 0.2f, 0.15f), "SignDisc").transform.localRotation = Quaternion.Euler(90, 45, 0);
                    break;

                case "diner":
                {
                    // 2x1: a long silver rail-car diner on a concrete lot, blue window band,
                    // a slanted roof sign with orange/yellow neon zigzags, and a patio umbrella at each end
                    Color silver = new Color(0.78f, 0.8f, 0.84f), silverD = new Color(0.55f, 0.58f, 0.63f);
                    Box(t, 0, 0.02f, 0, 1.94f, 0.04f, 0.94f, new Color(0.72f, 0.72f, 0.69f), "Lot");
                    Box(t, 0, 0.07f, 0.02f, 1.3f, 0.06f, 0.5f, new Color(0.25f, 0.27f, 0.3f), "Base");
                    var body = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.27f, 0.02f), new Vector3(0.46f, 0.68f, 0.46f), silver, "Body");
                    body.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Box(t, 0, 0.42f, 0.02f, 1.2f, 0.06f, 0.4f, silverD, "RoofRib");
                    Box(t, 0, 0.27f, -0.21f, 1.05f, 0.12f, 0.02f, Glass, "Windows");
                    for (int i = 0; i < 6; i++) Box(t, -0.45f + i * 0.18f, 0.27f, -0.222f, 0.02f, 0.12f, 0.01f, silver, "Mullion");
                    Box(t, 0, 0.16f, -0.215f, 1.2f, 0.04f, 0.02f, new Color(0.25f, 0.7f, 0.85f), "Stripe");
                    Box(t, 0.6f, 0.2f, -0.2f, 0.12f, 0.2f, 0.03f, new Color(0.85f, 0.2f, 0.15f), "Door");
                    // roof sign, tilted back a little, with neon zigzags
                    var sign = new GameObject("Sign").transform;
                    sign.SetParent(t, false);
                    sign.localPosition = new Vector3(0, 0.62f, 0.06f);
                    sign.localRotation = Quaternion.Euler(-20, 0, 0);
                    Box(sign, 0, 0, 0, 0.95f, 0.26f, 0.04f, new Color(0.93f, 0.9f, 0.82f), "Board");
                    Box(sign, 0, 0, 0.005f, 0.99f, 0.3f, 0.03f, silverD, "Frame");
                    for (int i = 0; i < 5; i++)
                    {
                        var zig = Box(sign, -0.36f + i * 0.18f, 0, -0.025f, 0.05f, 0.24f, 0.01f, i % 2 == 0 ? new Color(0.97f, 0.5f, 0.12f) : new Color(1f, 0.82f, 0.2f), "Neon");
                        zig.transform.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? 35f : -35f);
                    }
                    Box(sign, -0.25f, -0.17f, 0, 0.03f, 0.1f, 0.03f, silverD, "SignLeg");
                    Box(sign, 0.25f, -0.17f, 0, 0.03f, 0.1f, 0.03f, silverD, "SignLeg");
                    Umbrella(t, -0.82f, -0.28f, new Color(0.85f, 0.2f, 0.15f));
                    Umbrella(t, 0.82f, 0.28f, new Color(0.85f, 0.2f, 0.15f));
                    break;
                }

                case "barbers":
                {
                    // 2x1, like the diner: a long shopfront with two big windows, a striped awning,
                    // a door in the middle, the red/white/blue pole by the door and a bench out front
                    Color trim = new Color(0.25f, 0.35f, 0.6f);
                    Box(t, 0, 0.32f, 0.08f, 1.78f, 0.6f, 0.68f, d.color, "Shop");
                    Box(t, 0, 0.66f, 0.08f, 1.84f, 0.08f, 0.74f, trim, "Trim");
                    float fr = 0.08f - 0.34f - 0.011f;
                    Window(t, -0.5f, 0.3f, fr, 0.55f, 0.3f);
                    Window(t, 0.5f, 0.3f, fr, 0.55f, 0.3f);
                    Box(t, 0, 0.22f, fr, 0.16f, 0.36f, 0.02f, Wood, "Door");
                    // striped awning over the windows
                    for (int i = 0; i < 12; i++)
                        Box(t, -0.825f + i * 0.15f, 0.52f, fr - 0.1f, 0.15f, 0.03f, 0.2f, i % 2 == 0 ? new Color(0.85f, 0.15f, 0.15f) : White, "Awning");
                    // barber pole by the door
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0.18f, 0.3f, fr - 0.08f), new Vector3(0.07f, 0.26f, 0.07f), White, "Pole");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0.18f, 0.4f, fr - 0.08f), new Vector3(0.075f, 0.05f, 0.075f), new Color(0.85f, 0.15f, 0.15f), "Stripe");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0.18f, 0.25f, fr - 0.08f), new Vector3(0.075f, 0.05f, 0.075f), new Color(0.2f, 0.3f, 0.75f), "Stripe");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.18f, 0.58f, fr - 0.08f), Vector3.one * 0.08f, Steel, "Cap");
                    // bench under the left window
                    Box(t, -0.5f, 0.12f, fr - 0.16f, 0.4f, 0.03f, 0.1f, Wood, "Bench");
                    Box(t, -0.66f, 0.06f, fr - 0.16f, 0.03f, 0.1f, 0.08f, Steel, "BenchLeg");
                    Box(t, -0.34f, 0.06f, fr - 0.16f, 0.03f, 0.1f, 0.08f, Steel, "BenchLeg");
                    Label(t, "BARBER SHOP", new Vector3(0, 0.66f, 0.08f - 0.38f), 0.014f, Color.white);
                    break;
                }

                case "florists":
                    Box(t, 0.2f, 0.32f, 0.05f, 1.3f, 0.6f, 0.6f, d.color, "Shop");
                    Box(t, 0.2f, 0.55f, -0.33f, 1.35f, 0.04f, 0.25f, new Color(0.3f, 0.6f, 0.35f), "Awning");
                    Window(t, 0.2f, 0.3f, -0.26f, 0.8f, 0.3f);
                    for (int i = 0; i < 4; i++)
                    {
                        float fx = -0.7f + i * 0.18f;
                        Prim(PrimitiveType.Cylinder, t, new Vector3(fx, 0.08f, -0.33f), new Vector3(0.12f, 0.06f, 0.12f), new Color(0.6f, 0.35f, 0.2f));
                        Prim(PrimitiveType.Sphere, t, new Vector3(fx, 0.18f, -0.33f), Vector3.one * 0.14f, i % 2 == 0 ? new Color(0.95f, 0.35f, 0.5f) : new Color(0.95f, 0.85f, 0.3f));
                    }
                    Label(t, "FLORIST", new Vector3(0.2f, 0.68f, -0.26f), 0.016f, new Color(0.9f, 0.2f, 0.45f));
                    break;

                case "fish_market":
                    Box(t, 0, 0.2f, 0.1f, 1.6f, 0.35f, 0.5f, White, "Counter");
                    Box(t, 0, 0.4f, 0.1f, 1.5f, 0.06f, 0.4f, new Color(0.75f, 0.9f, 0.95f), "Ice");
                    for (int i = 0; i < 5; i++)
                        Prim(PrimitiveType.Capsule, t, new Vector3(-0.55f + i * 0.27f, 0.45f, 0.1f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.55f, 0.65f, 0.75f), "Fish").transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Box(t, 0, 0.8f, 0.1f, 1.7f, 0.05f, 0.7f, d.color, "Awning");
                    Box(t, -0.78f, 0.4f, 0.4f, 0.04f, 0.8f, 0.04f, White); Box(t, 0.78f, 0.4f, 0.4f, 0.04f, 0.8f, 0.04f, White);
                    Box(t, -0.78f, 0.4f, -0.2f, 0.04f, 0.8f, 0.04f, White); Box(t, 0.78f, 0.4f, -0.2f, 0.04f, 0.8f, 0.04f, White);
                    Label(t, "FISH", new Vector3(0, 0.95f, -0.25f), 0.02f, White);
                    break;

                case "shopping_mall":
                    Box(t, 0, 0.4f, 0.45f, 2.6f, 0.8f, 1.6f, d.color, "Mall");
                    Box(t, 0, 0.83f, 0.45f, 2.65f, 0.06f, 1.65f, new Color(0.9f, 0.4f, 0.2f), "Roofline");
                    Box(t, 0, 0.3f, -0.36f, 2.2f, 0.35f, 0.02f, Glass, "Storefronts");
                    Box(t, 0, 0.62f, -0.37f, 1.0f, 0.2f, 0.03f, new Color(0.9f, 0.4f, 0.2f), "Sign");
                    Label(t, "MALL", new Vector3(0, 0.62f, -0.4f), 0.025f, White);
                    Car(t, -0.9f, -1.0f, new Color(0.9f, 0.55f, 0.65f), 0);
                    Car(t, -0.3f, -1.0f, new Color(0.3f, 0.75f, 0.85f), 0);
                    Car(t, 0.6f, -1.0f, new Color(0.95f, 0.85f, 0.4f), 0);
                    break;

                case "cinema":
                    Box(t, 0, 0.6f, 0.2f, 2.6f, 1.2f, 1.4f, d.color, "Hall");
                    Box(t, 0, 0.55f, -0.62f, 1.8f, 0.3f, 0.3f, new Color(0.95f, 0.85f, 0.4f), "Marquee");
                    Label(t, "CINEMA", new Vector3(0, 0.55f, -0.78f), 0.03f, new Color(0.8f, 0.15f, 0.2f));
                    Box(t, 0.95f, 1.35f, -0.4f, 0.12f, 1.1f, 0.4f, new Color(0.95f, 0.85f, 0.4f), "Blade");
                    Box(t, 0, 0.2f, -0.5f, 1.0f, 0.35f, 0.02f, Glass, "Doors");
                    break;

                case "farm":
                    for (int r = 0; r < 4; r++)
                        Box(t, -0.6f, 0.06f, -1.1f + r * 0.32f, 1.4f, 0.06f, 0.22f, r % 2 == 0 ? new Color(0.55f, 0.42f, 0.25f) : new Color(0.55f, 0.7f, 0.3f), "Field");
                    Box(t, 0.55f, 0.45f, 0.6f, 1.0f, 0.8f, 1.0f, d.color, "Barn");
                    Roof(t, 0.55f, 0.85f, 0.6f, 1.1f, 0.5f, 1.1f, new Color(0.3f, 0.3f, 0.3f), false);
                    Box(t, 0.55f, 0.3f, 0.09f, 0.4f, 0.5f, 0.02f, White, "BarnDoor");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(-0.6f, 0.7f, 0.8f), new Vector3(0.45f, 0.7f, 0.45f), new Color(0.75f, 0.75f, 0.78f), "Silo");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.6f, 1.4f, 0.8f), new Vector3(0.45f, 0.3f, 0.45f), new Color(0.75f, 0.75f, 0.78f), "SiloTop");
                    break;

                default: // generic shop
                    Box(t, 0, d.height / 2, 0, d.sizeX * 0.75f, d.height, d.sizeZ * 0.65f, d.color, "Shop");
                    Window(t, 0, 0.3f, -d.sizeZ * 0.33f - 0.01f, d.sizeX * 0.5f, 0.25f);
                    break;
            }
        }

        static void Defense(Transform t, BuildingDef d)
        {
            if (d.airOnly) // Air Mine: a spiked mine floating on a tether above a little ground anchor
            {
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.03f, 0), new Vector3(0.22f, 0.03f, 0.22f), Steel, "Anchor");
                Box(t, 0, 0.42f, 0, 0.015f, 0.8f, 0.015f, new Color(0.75f, 0.75f, 0.72f), "Tether");
                Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.9f, 0), Vector3.one * 0.3f, new Color(0.16f, 0.17f, 0.19f), "Mine");
                for (int i = 0; i < 8; i++)
                {
                    var dir = Quaternion.Euler((i % 2 == 0 ? 35f : -35f), i * 45f, 0) * Vector3.forward;
                    var spike = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.9f, 0) + dir * 0.17f, new Vector3(0.03f, 0.06f, 0.03f), Steel, "Spike");
                    spike.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                }
                Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.07f, 0), Vector3.one * 0.07f, new Color(1f, 0.25f, 0.2f), "Light");
                return;
            }
            if (d.trap) // Basic Bomb
            {
                Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.18f, 0), Vector3.one * 0.34f, new Color(0.12f, 0.12f, 0.12f), "Bomb");
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.37f, 0), new Vector3(0.1f, 0.04f, 0.1f), Steel, "Cap");
                Box(t, 0.04f, 0.45f, 0, 0.02f, 0.12f, 0.02f, new Color(0.85f, 0.7f, 0.4f), "Fuse");
                Prim(PrimitiveType.Sphere, t, new Vector3(0.05f, 0.52f, 0), Vector3.one * 0.06f, new Color(1f, 0.6f, 0.1f), "Spark");
                return;
            }
            if (d.mobile) { TankModel(t, d.id == "missile_tank"); return; }
            if (d.id == "missile_silo") { MissileSilo(t); return; }
            if (d.manual) // B1 missile standing in a launch pit
            {
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.04f, 0), new Vector3(0.88f, 0.04f, 0.88f), new Color(0.55f, 0.55f, 0.52f), "Pad");
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.07f, 0), new Vector3(0.56f, 0.02f, 0.56f), new Color(0.32f, 0.33f, 0.33f), "PitRim");
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.075f, 0), new Vector3(0.44f, 0.02f, 0.44f), new Color(0.05f, 0.05f, 0.05f), "Pit");
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                    Box(t, Mathf.Cos(a) * 0.36f, 0.14f, Mathf.Sin(a) * 0.36f, 0.06f, 0.18f, 0.06f, new Color(0.85f, 0.7f, 0.15f), "Clamp");
                }
                var pay = new GameObject("Payload").transform;   // hidden while the missile is out / reloading
                pay.SetParent(t, false);
                Prim(PrimitiveType.Cylinder, pay, new Vector3(0, 0.6f, 0), new Vector3(0.24f, 0.45f, 0.24f), White, "Missile");
                MeshObj(MeshKit.Cone, pay, new Vector3(0, 1.05f, 0), new Vector3(0.24f, 0.28f, 0.24f), new Color(0.8f, 0.15f, 0.15f), 0, "Nose");
                for (int i = 0; i < 4; i++)
                {
                    var fin = Box(pay, 0, 0.3f, 0, 0.02f, 0.22f, 0.42f, new Color(0.8f, 0.15f, 0.15f), "Fin");
                    fin.transform.localRotation = Quaternion.Euler(0, i * 90, 0);
                }
                return;
            }
            if (d.id == "platoon_barracks") { Barracks(t); return; }
            if (d.id == "microwave_gun") { MicrowaveGun(t); return; }

            // Sandbag ring
            int bags = 10;
            for (int i = 0; i < bags; i++)
            {
                float a = i * Mathf.PI * 2f / bags;
                var bag = Prim(PrimitiveType.Capsule, t, new Vector3(Mathf.Cos(a) * 0.36f, 0.08f, Mathf.Sin(a) * 0.36f), new Vector3(0.14f, 0.12f, 0.14f), Sand, "Sandbag");
                bag.transform.localRotation = Quaternion.Euler(90, -a * Mathf.Rad2Deg, 0);
            }

            var turret = new GameObject("Turret").transform;
            turret.SetParent(t, false);
            if (d.id == "obliterator")
            {
                // squat armoured dome with a huge double barrel
                turret.localPosition = new Vector3(0, 0.2f, 0);
                Box(t, 0, 0.1f, 0, 0.7f, 0.2f, 0.7f, new Color(0.3f, 0.3f, 0.32f), "Base");
                Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.1f, 0), new Vector3(0.55f, 0.35f, 0.55f), d.color, "Dome");
                for (int i = -1; i <= 1; i += 2)
                {
                    var b = Prim(PrimitiveType.Cylinder, turret, new Vector3(i * 0.09f, 0.14f, 0.38f), new Vector3(0.1f, 0.25f, 0.1f), Steel, "Barrel");
                    b.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
            }
            else if (d.id == "sniper_tower")
            {
                // tall wooden lookout with a little cabin and a long rifle
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                    Box(t, Mathf.Cos(a) * 0.22f, 0.6f, Mathf.Sin(a) * 0.22f, 0.05f, 1.2f, 0.05f, Wood, "Leg");
                }
                Box(t, 0, 1.25f, 0, 0.5f, 0.08f, 0.5f, Wood, "Floor");
                Box(t, 0, 1.55f, 0, 0.5f, 0.06f, 0.5f, new Color(0.35f, 0.25f, 0.18f), "Roof");
                turret.localPosition = new Vector3(0, 1.3f, 0);
                Prim(PrimitiveType.Capsule, turret, new Vector3(0, 0.12f, 0), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.35f, 0.42f, 0.25f), "Sniper");
                Box(turret, 0, 0.15f, 0.25f, 0.025f, 0.025f, 0.5f, Steel, "Barrel");
            }
            else if (d.id == "tesla_coil")
            {
                // metal mast with copper rings and a glowing ball on top
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.05f, 0), new Vector3(0.5f, 0.05f, 0.5f), Steel, "Base");
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.55f, 0.12f), new Color(0.35f, 0.38f, 0.42f), "Mast");
                for (int i = 0; i < 4; i++)
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.35f + i * 0.2f, 0), new Vector3(0.3f - i * 0.04f, 0.02f, 0.3f - i * 0.04f), new Color(0.8f, 0.5f, 0.25f), "Coil");
                turret.localPosition = new Vector3(0, 1.25f, 0);
                Prim(PrimitiveType.Sphere, turret, Vector3.zero, Vector3.one * 0.25f, new Color(0.6f, 0.85f, 1f), "Orb");
            }
            else if (d.id == "flame_thrower")
            {
                // fuel tanks behind a squat nozzle turret
                for (int i = -1; i <= 1; i += 2)
                {
                    var tank = Prim(PrimitiveType.Capsule, t, new Vector3(i * 0.13f, 0.14f, -0.18f), new Vector3(0.18f, 0.2f, 0.18f), new Color(0.75f, 0.18f, 0.12f), "FuelTank");
                    tank.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
                turret.localPosition = new Vector3(0, 0.18f, 0.05f);
                Prim(PrimitiveType.Cylinder, turret, Vector3.zero, new Vector3(0.3f, 0.08f, 0.3f), new Color(0.42f, 0.44f, 0.36f));
                Box(turret, 0, 0.08f, 0.02f, 0.16f, 0.12f, 0.2f, new Color(0.42f, 0.44f, 0.36f), "Housing");
                Box(turret, 0, 0.1f, 0.24f, 0.06f, 0.06f, 0.3f, Steel, "Barrel");
                Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.1f, 0.4f), Vector3.one * 0.06f, new Color(1f, 0.55f, 0.1f), "Pilot");
            }
            else if (d.id == "rocket_turret")
            {
                turret.localPosition = new Vector3(0, 0.16f, 0);
                Box(t, 0, 0.08f, 0, 0.34f, 0.16f, 0.34f, Steel, "Base");
                Box(turret, 0, 0.18f, 0, 0.42f, 0.28f, 0.34f, Olive, "Pod");
                for (int r = 0; r < 2; r++)
                    for (int c = 0; c < 3; c++)
                        Prim(PrimitiveType.Cylinder, turret, new Vector3(-0.13f + c * 0.13f, 0.11f + r * 0.13f, 0.17f), new Vector3(0.09f, 0.01f, 0.09f), new Color(0.08f, 0.08f, 0.08f), "Tube")
                            .transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            else if (d.id == "cannon")
            {
                turret.localPosition = new Vector3(0, 0.12f, 0);
                for (int i = -1; i <= 1; i += 2)
                {
                    var wheel = Prim(PrimitiveType.Cylinder, turret, new Vector3(i * 0.17f, 0.04f, -0.02f), new Vector3(0.24f, 0.03f, 0.24f), Wood, "Wheel");
                    wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
                Box(turret, 0, 0.05f, -0.05f, 0.24f, 0.08f, 0.3f, Wood, "Carriage");
                var barrel = Prim(PrimitiveType.Cylinder, turret, new Vector3(0, 0.14f, 0.14f), new Vector3(0.13f, 0.24f, 0.13f), new Color(0.12f, 0.12f, 0.12f), "Barrel");
                barrel.transform.localRotation = Quaternion.Euler(75, 0, 0);
            }
            else if (d.id == "ionray")
            {
                turret.localPosition = new Vector3(0, 0.16f, 0);
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.08f, 0), new Vector3(0.5f, 0.08f, 0.5f), new Color(0.3f, 0.32f, 0.36f), "Base");
                Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.08f, -0.05f), new Vector3(0.3f, 0.22f, 0.34f), new Color(0.24f, 0.29f, 0.37f), "Body");
                var gun = Prim(PrimitiveType.Cylinder, turret, new Vector3(0, 0.1f, 0.25f), new Vector3(0.09f, 0.22f, 0.09f), new Color(0.2f, 0.22f, 0.25f), "Barrel");
                gun.transform.localRotation = Quaternion.Euler(90, 0, 0);
                for (int i = 0; i < 3; i++)
                {
                    var ring = Prim(PrimitiveType.Cylinder, turret, new Vector3(0, 0.1f, 0.12f + i * 0.11f), new Vector3(0.14f, 0.015f, 0.14f), new Color(0.35f, 0.85f, 1f), "Ring");
                    ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
            }
            else if (d.id == "tank")
            {
                Box(t, 0, 0.12f, 0, 0.5f, 0.16f, 0.62f, Olive, "Hull");
                Box(t, -0.27f, 0.08f, 0, 0.08f, 0.14f, 0.66f, Steel, "Tread");
                Box(t, 0.27f, 0.08f, 0, 0.08f, 0.14f, 0.66f, Steel, "Tread");
                turret.localPosition = new Vector3(0, 0.27f, 0);
                Box(turret, 0, 0, 0, 0.3f, 0.14f, 0.32f, Olive);
                Box(turret, 0, 0.01f, 0.32f, 0.06f, 0.06f, 0.45f, Steel, "Barrel");
            }
            else
            {
                // soldier with a rifle
                turret.localPosition = new Vector3(0, 0.0f, 0);
                Prim(PrimitiveType.Capsule, turret, new Vector3(0, 0.22f, 0), new Vector3(0.14f, 0.15f, 0.14f), new Color(0.35f, 0.42f, 0.25f), "Soldier");
                Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.4f, 0), new Vector3(0.12f, 0.08f, 0.12f), Olive, "Helmet");
                Box(turret, 0.05f, 0.27f, 0.15f, 0.025f, 0.025f, 0.3f, Wood, "Rifle");
                // the machine gun on a tripod in front of the soldier
                Box(turret, 0, 0.22f, 0.25f, 0.06f, 0.06f, 0.42f, Steel, "Barrel");
                Box(turret, 0, 0.11f, 0.2f, 0.03f, 0.22f, 0.03f, Steel, "Tripod");
            }
        }

        /// <summary>Tank: olive hull on two treads with road wheels, and a turret (named "Turret") that swings to aim.</summary>
        static void TankModel(Transform t, bool missiles = false)
        {
            Color hull = new Color(0.36f, 0.42f, 0.23f), dark = new Color(0.26f, 0.3f, 0.17f);
            Box(t, 0, 0.13f, 0, 0.42f, 0.14f, 0.62f, hull, "Hull");
            Box(t, 0, 0.21f, -0.04f, 0.36f, 0.04f, 0.46f, dark, "Deck");
            var glacis = Box(t, 0, 0.15f, 0.31f, 0.42f, 0.08f, 0.08f, hull, "Glacis");
            glacis.transform.localRotation = Quaternion.Euler(-35, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(t, side * 0.25f, 0.08f, 0, 0.1f, 0.14f, 0.7f, Steel, "Tread");
                for (int w = 0; w < 4; w++)
                {
                    var wheel = Prim(PrimitiveType.Cylinder, t, new Vector3(side * 0.305f, 0.07f, -0.24f + w * 0.16f), new Vector3(0.1f, 0.01f, 0.1f), new Color(0.18f, 0.18f, 0.18f), "Wheel");
                    wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
            }
            var turret = new GameObject("Turret").transform;
            turret.SetParent(t, false);
            turret.localPosition = new Vector3(0, 0.27f, -0.03f);
            Prim(PrimitiveType.Cylinder, turret, Vector3.zero, new Vector3(0.3f, 0.06f, 0.3f), hull, "TurretBase");
            Box(turret, 0, 0.06f, 0, 0.24f, 0.08f, 0.26f, hull, "TurretTop");
            if (missiles)
            {
                // a boxy launcher with two rows of rocket tubes instead of a gun
                var pod = Box(turret, 0, 0.14f, 0.04f, 0.3f, 0.18f, 0.32f, dark, "Pod");
                pod.transform.localRotation = Quaternion.Euler(-15, 0, 0);
                for (int r = 0; r < 2; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        var tube = Prim(PrimitiveType.Cylinder, pod.transform, new Vector3(-0.3f + c * 0.3f, -0.22f + r * 0.44f, 0.5f), new Vector3(0.22f, 0.04f, 0.22f), new Color(0.08f, 0.08f, 0.08f), "Tube");
                        tube.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    }
                return;
            }
            Prim(PrimitiveType.Cylinder, turret, new Vector3(-0.07f, 0.11f, -0.05f), new Vector3(0.08f, 0.02f, 0.08f), dark, "Hatch");
            var barrel = Prim(PrimitiveType.Cylinder, turret, new Vector3(0, 0.05f, 0.3f), new Vector3(0.05f, 0.2f, 0.05f), Steel, "Barrel");
            barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }

        /// <summary>Platoon Barracks (2x1): an olive half-pipe hut with a door, plus a soldier behind sandbags who does the shooting.</summary>
        static void Barracks(Transform t)
        {
            Box(t, 0, 0.02f, 0, 1.9f, 0.04f, 0.92f, new Color(0.55f, 0.5f, 0.4f), "Lot");
            var hut = Prim(PrimitiveType.Cylinder, t, new Vector3(-0.2f, 0.04f, 0), new Vector3(0.7f, 0.6f, 0.7f), Olive, "Hut");
            hut.transform.localRotation = Quaternion.Euler(0, 0, 90);
            Box(t, -0.2f, 0.0f, 0, 1.25f, 0.08f, 0.72f, new Color(0.55f, 0.5f, 0.4f), "HutFloor");
            for (int i = 0; i < 4; i++) Box(t, -0.72f + i * 0.35f, 0.2f, 0, 0.02f, 0.42f, 0.71f, new Color(0.28f, 0.31f, 0.16f), "Rib");
            Box(t, 0.41f, 0.13f, 0, 0.02f, 0.24f, 0.18f, new Color(0.3f, 0.22f, 0.12f), "Door");
            Box(t, -0.2f, 0.18f, -0.355f, 0.16f, 0.1f, 0.01f, Glass, "Window");
            var turret = new GameObject("Turret").transform;
            turret.SetParent(t, false);
            turret.localPosition = new Vector3(0.68f, 0, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6;
                var bag = Prim(PrimitiveType.Capsule, t, new Vector3(0.68f + Mathf.Cos(a) * 0.2f, 0.07f, Mathf.Sin(a) * 0.2f), new Vector3(0.1f, 0.09f, 0.1f), Sand, "Sandbag");
                bag.transform.localRotation = Quaternion.Euler(90, -a * Mathf.Rad2Deg, 0);
            }
            Prim(PrimitiveType.Capsule, turret, new Vector3(0, 0.2f, 0), new Vector3(0.12f, 0.13f, 0.12f), new Color(0.35f, 0.42f, 0.25f), "Soldier");
            Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.36f, 0), new Vector3(0.1f, 0.07f, 0.1f), Olive, "Helmet");
            Box(turret, 0.04f, 0.24f, 0.13f, 0.025f, 0.025f, 0.26f, Wood, "Rifle");
        }

        /// <summary>Microwave Gun: a tall lattice mast with a purple dish that swivels toward monsters.</summary>
        static void MicrowaveGun(Transform t)
        {
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.04f, 0), new Vector3(0.6f, 0.04f, 0.6f), new Color(0.5f, 0.5f, 0.48f), "Pad");
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3;
                var leg = Box(t, Mathf.Cos(a) * 0.12f, 0.35f, Mathf.Sin(a) * 0.12f, 0.03f, 0.7f, 0.03f, Steel, "Leg");
                leg.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 8f, 0, -Mathf.Cos(a) * 8f);
            }
            var turret = new GameObject("Turret").transform;
            turret.SetParent(t, false);
            turret.localPosition = new Vector3(0, 0.72f, 0);
            Prim(PrimitiveType.Sphere, turret, Vector3.zero, Vector3.one * 0.12f, Steel, "Hub");
            var dish = Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.05f, 0.08f), new Vector3(0.48f, 0.48f, 0.1f), new Color(0.62f, 0.52f, 0.82f), "Dish");
            dish.transform.localRotation = Quaternion.Euler(-15, 0, 0);
            Box(turret, 0, 0.08f, 0.2f, 0.02f, 0.02f, 0.18f, Steel, "Feed");
            Prim(PrimitiveType.Sphere, turret, new Vector3(0, 0.09f, 0.3f), Vector3.one * 0.06f, new Color(0.85f, 0.45f, 1f), "Emitter");
        }

        /// <summary>Missile Silo (2x2): fenced concrete pad, two hatch doors folded open, a big missile in the pit.</summary>
        static void MissileSilo(Transform t)
        {
            Color concrete = new Color(0.6f, 0.61f, 0.58f);
            Box(t, 0, 0.04f, 0, 1.9f, 0.08f, 1.9f, concrete, "Lot");
            for (int i = 0; i < 4; i++)
            {
                var stripe = Box(t, 0, 0.085f, 0.62f, 1.2f, 0.01f, 0.06f, new Color(0.9f, 0.75f, 0.15f), "Stripe");
                stripe.transform.RotateAround(t.position, Vector3.up, i * 90f);
            }
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.09f, 0), new Vector3(0.9f, 0.02f, 0.9f), new Color(0.35f, 0.36f, 0.36f), "PitRim");
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.095f, 0), new Vector3(0.74f, 0.02f, 0.74f), new Color(0.04f, 0.04f, 0.04f), "Pit");
            // hatch doors lying open on either side
            var dl = Box(t, -0.62f, 0.2f, 0, 0.05f, 0.34f, 0.8f, new Color(0.45f, 0.48f, 0.45f), "HatchL");
            dl.transform.localRotation = Quaternion.Euler(0, 0, 25);
            var dr = Box(t, 0.62f, 0.2f, 0, 0.05f, 0.34f, 0.8f, new Color(0.45f, 0.48f, 0.45f), "HatchR");
            dr.transform.localRotation = Quaternion.Euler(0, 0, -25);
            // low fence posts round the edge
            for (int i = 0; i < 8; i++)
            {
                float u = -0.85f + i * (1.7f / 7f);
                Box(t, u, 0.16f, -0.9f, 0.03f, 0.16f, 0.03f, Steel, "Post");
                Box(t, u, 0.16f, 0.9f, 0.03f, 0.16f, 0.03f, Steel, "Post");
            }
            Box(t, 0, 0.21f, -0.9f, 1.75f, 0.02f, 0.01f, Steel, "Rail");
            Box(t, 0, 0.21f, 0.9f, 1.75f, 0.02f, 0.01f, Steel, "Rail");
            var pay = new GameObject("Payload").transform;   // hidden while the missile is out / reloading
            pay.SetParent(t, false);
            Prim(PrimitiveType.Cylinder, pay, new Vector3(0, 0.55f, 0), new Vector3(0.36f, 0.5f, 0.36f), White, "Missile");
            Box(pay, 0, 0.75f, 0, 0.365f, 0.08f, 0.365f, new Color(0.15f, 0.15f, 0.15f), "Band");
            MeshObj(MeshKit.Cone, pay, new Vector3(0, 1.05f, 0), new Vector3(0.36f, 0.36f, 0.36f), new Color(0.15f, 0.15f, 0.15f), 0, "Nose");
            for (int i = 0; i < 4; i++)
            {
                var fin = Box(pay, 0, 0.22f, 0, 0.03f, 0.26f, 0.6f, new Color(0.15f, 0.15f, 0.15f), "Fin");
                fin.transform.localRotation = Quaternion.Euler(0, i * 90, 0);
            }
        }

        /// <summary>
        /// Sandbag wall piece. mask bits (like roads): 1 = wall at +X, 2 = -X, 4 = +Z, 8 = -Z.
        /// Each connected side gets an arm of stacked bags reaching the cell edge, so neighbours form one continuous wall.
        /// </summary>
        static void SandbagWall(Transform t, int mask)
        {
            Color a = Sand, b = new Color(0.55f, 0.45f, 0.3f);
            // centre stack (always there: joins the arms, or is the whole pile when alone)
            for (int row = 0; row < 3; row++)
            {
                var c = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.07f + row * 0.11f, 0), new Vector3(0.16f, 0.15f, 0.16f), row % 2 == 0 ? a : b, "Sandbag");
                c.transform.localRotation = Quaternion.Euler(0, row * 60f, 90);
            }
            if (mask == 0) // lone pile: a couple of extra bags around the base
            {
                for (int k = 0; k < 4; k++)
                {
                    float ang = k * 90f + 45f;
                    var p = Quaternion.Euler(0, ang, 0) * new Vector3(0.2f, 0, 0);
                    var bag = Prim(PrimitiveType.Capsule, t, new Vector3(p.x, 0.07f, p.z), new Vector3(0.14f, 0.15f, 0.14f), k % 2 == 0 ? a : b, "Sandbag");
                    bag.transform.localRotation = Quaternion.Euler(0, ang, 90);
                }
                return;
            }
            var dirs = new[] { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
            for (int i = 0; i < 4; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                Vector3 d = dirs[i];
                float yaw = Mathf.Abs(d.x) > 0 ? 0f : 90f;   // capsules lie along the arm
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 2; k++)
                    {
                        float along = 0.2f + k * 0.24f + (row % 2) * 0.05f;
                        var bag = Prim(PrimitiveType.Capsule, t, d * along + new Vector3(0, 0.07f + row * 0.11f, 0),
                            new Vector3(0.14f, 0.15f, 0.14f), (k + row) % 2 == 0 ? a : b, "Sandbag");
                        bag.transform.localRotation = Quaternion.Euler(0, yaw, 90);
                    }
            }
        }

        static void Decor(Transform t, BuildingDef d, int mask = 0)
        {
            if (d.wall) { SandbagWall(t, mask); return; }
            if (d.id == "billboard")
            {
                Box(t, -0.3f, 0.5f, 0.1f, 0.06f, 1.0f, 0.06f, Wood);
                Box(t, 0.3f, 0.5f, 0.1f, 0.06f, 1.0f, 0.06f, Wood);
                Box(t, 0, 0.9f, 0.05f, 0.95f, 0.55f, 0.05f, White, "Board");
                Box(t, 0, 0.9f, 0.02f, 0.88f, 0.48f, 0.02f, d.color, "Poster");
                Label(t, "MONSTER\nMIND", new Vector3(0, 0.9f, 0.0f), 0.014f, new Color(0.75f, 0.15f, 0.12f));
                return;
            }
            if (d.id == "irridium_ape")
            {
                // a shiny ape statue on a stone plinth
                Box(t, 0, 0.1f, 0, 0.7f, 0.2f, 0.7f, new Color(0.55f, 0.55f, 0.52f), "Plinth");
                var statue = new GameObject("Statue").transform;
                statue.SetParent(t, false);
                statue.localPosition = new Vector3(0, 0.2f, 0);
                statue.localScale = Vector3.one * 0.6f;
                MonsterModel(new MonsterDef { id = "ape", scale = 1f, color = d.color }, statue, false);
                return;
            }
            var trunk = new Color(0.4f, 0.27f, 0.15f);
            switch (d.id)
            {
                case "flower_bed":
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.05f, 0), new Vector3(0.8f, 0.05f, 0.8f), new Color(0.38f, 0.25f, 0.15f));
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 0.9f, r = i == 0 ? 0 : 0.22f;
                        Prim(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * r, 0.14f, Mathf.Sin(a) * r), Vector3.one * 0.18f,
                            i % 2 == 0 ? d.color : new Color(0.95f, 0.85f, 0.3f));
                    }
                    break;
                case "pine_tree":
                    Box(t, 0, 0.12f, 0, 0.08f, 0.24f, 0.08f, trunk);
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 0.2f, 0), new Vector3(0.8f, 0.7f, 0.8f), d.color, 0, "Lower");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 0.55f, 0), new Vector3(0.6f, 0.6f, 0.6f), d.color, 22, "Middle");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 0.88f, 0), new Vector3(0.4f, 0.5f, 0.4f), d.color, 45, "Top");
                    break;
                default: // oak / cherry: clustered blobs
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.3f, 0), new Vector3(0.09f, 0.3f, 0.09f), trunk);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.75f, 0), new Vector3(0.55f, 0.45f, 0.55f), d.color);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.18f, 0.62f, 0.05f), new Vector3(0.38f, 0.34f, 0.38f), Color.Lerp(d.color, Color.black, 0.1f));
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.15f, 0.65f, -0.1f), new Vector3(0.38f, 0.34f, 0.38f), Color.Lerp(d.color, Color.white, 0.1f));
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.02f, 0.95f, 0.05f), new Vector3(0.32f, 0.28f, 0.32f), Color.Lerp(d.color, Color.white, 0.15f));
                    break;
            }
        }

        static readonly Dictionary<Material, Material> charred = new Dictionary<Material, Material>();

        static Material Char(Material m)
        {
            Material c;
            if (charred.TryGetValue(m, out c) && c != null) return c;
            c = new Material(m) { color = Color.Lerp(m.color, new Color(0.11f, 0.11f, 0.11f), 0.82f) };
            charred[m] = c;
            return c;
        }

        /// <summary>
        /// The destroyed version of a building: its own model, charred black, partly collapsed, burning and smoking
        /// (like the original). Custom wreck art: Resources/MonsterMindArt/&lt;id&gt;_destroyed.prefab.
        /// </summary>
        /// <summary>
        /// The pieces of a model that can crack, tilt and collapse. For code-built models that's the direct children;
        /// for prefabs (which often wrap everything in one or two extra objects) it digs down to the individual
        /// mesh pieces, so a prefab building breaks apart properly instead of staying whole with fire on top.
        /// </summary>
        static List<Transform> BreakableParts(Transform model)
        {
            var parts = new List<Transform>();
            foreach (Transform c in model) parts.Add(c);
            if (parts.Count >= 4) return parts;
            parts.Clear();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.transform != model && r.GetComponent<TextMesh>() == null) parts.Add(r.transform);
            return parts;
        }

        public static GameObject Ruin(BuildingDef d, Transform parent, int roadMask = 0)
        {
            var custom = Joins(d) ? JoinArt(d, roadMask, "_destroyed", parent) : TryArt(d.id + "_destroyed", parent);
            if (custom != null) { custom.name = "Ruin"; return custom; }

            var root = new GameObject("Ruin");
            root.transform.SetParent(parent, false);
            var model = BuildingModel(d, root.transform, roadMask);
            model.name = "Wreck";
            bool road = d.category == BuildingCategory.Road;

            if (!road)
            {
                // collapse: everything above the ground plate sags, tilts and shifts a little
                var parts = BreakableParts(model.transform);
                foreach (var part in parts)
                {
                    string n = part.name;
                    if (n == "Lawn" || n == "Lot" || n == "Path" || n == "Driveway" || n == "Walk" || n == "Dirt" || n.StartsWith("Bed")) continue;
                    var lp = part.localPosition;
                    part.localPosition = new Vector3(lp.x + Random.Range(-0.06f, 0.06f), lp.y * Random.Range(0.35f, 0.6f), lp.z + Random.Range(-0.06f, 0.06f));
                    part.localRotation = Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(-25f, 25f), Random.Range(-20f, 20f)) * part.localRotation;
                    part.localScale = Vector3.Scale(part.localScale, new Vector3(1f, Random.Range(0.5f, 0.85f), 1f));
                }
            }

            // char every material, dim any sign text
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) if (mats[k] != null) mats[k] = Char(mats[k]);
                r.sharedMaterials = mats;
            }
            foreach (var tm in model.GetComponentsInChildren<TextMesh>()) tm.color = new Color(0.2f, 0.2f, 0.2f);

            if (road)
            {
                for (int k = 0; k < 3; k++)
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(Random.Range(-0.35f, 0.35f), 0.05f, Random.Range(-0.35f, 0.35f)),
                        new Vector3(0.18f, 0.06f, 0.14f), new Color(0.2f, 0.2f, 0.21f), "Chunk").transform.localRotation = Quaternion.Euler(0, Random.Range(0, 90), Random.Range(-15, 15));
                return root;
            }

            // a few loose chunks + fires with smoke columns (bigger buildings burn in more places)
            int chunks = 3 + d.sizeX * d.sizeZ;
            for (int k = 0; k < chunks; k++)
            {
                var c = Prim(PrimitiveType.Cube, root.transform,
                    new Vector3(Random.Range(-0.45f, 0.45f) * d.sizeX, 0.06f, Random.Range(-0.45f, 0.45f) * d.sizeZ),
                    Vector3.one * Random.Range(0.08f, 0.2f), new Color(0.16f, 0.15f, 0.14f), "Chunk");
                c.transform.localRotation = Quaternion.Euler(Random.Range(0, 90), Random.Range(0, 90), Random.Range(0, 90));
            }
            if (d.wall) return root;   // wrecked sandbags just lie there charred, no fire (like roads)
            int fires = d.sizeX * d.sizeZ >= 4 ? 2 : 1;
            for (int k = 0; k < fires; k++)
            {
                var at = new Vector3(Random.Range(-0.25f, 0.25f) * d.sizeX, Mathf.Min(d.height, 1f) * 0.35f, Random.Range(-0.25f, 0.25f) * d.sizeZ);
                Fire.Attach(root.transform, at, Mathf.Clamp(0.6f + d.sizeX * d.sizeZ * 0.08f, 0.6f, 1.1f));
            }
            return root;
        }

        /// <summary>
        /// Damaged (but standing) look: stage 1 = scuffed, a few parts knocked askew, a wisp of smoke;
        /// stage 2 = badly beaten, more parts scorched and broken, burning. Custom: &lt;id&gt;_damaged1/2 prefabs.
        /// </summary>
        public static GameObject Damaged(BuildingDef d, Transform parent, int roadMask, int stage)
        {
            var custom = Joins(d) ? JoinArt(d, roadMask, "_damaged" + stage, parent) : TryArt(d.id + "_damaged" + stage, parent);
            if (custom != null) return custom;
            var model = BuildingModel(d, parent, roadMask);
            var parts = BreakableParts(model.transform);
            float frac = stage == 1 ? 0.25f : 0.55f;
            float tilt = stage == 1 ? 8f : 18f;
            foreach (var part in parts)
            {
                string n = part.name;
                if (n == "Turret" || n == "Lawn" || n == "Lot" || n == "Path" || n == "Driveway" || n == "Walk") continue;
                if (Random.value > frac) continue;
                part.localRotation = Quaternion.Euler(Random.Range(-tilt, tilt), Random.Range(-tilt, tilt), Random.Range(-tilt, tilt)) * part.localRotation;
                if (stage == 2) part.localPosition += new Vector3(0, -part.localPosition.y * Random.Range(0f, 0.25f), 0);
                foreach (var r in part.GetComponentsInChildren<Renderer>())
                {
                    if (r.GetComponent<TextMesh>() != null) continue;
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) if (mats[k] != null) mats[k] = Char(mats[k]);
                    r.sharedMaterials = mats;
                }
            }
            if (!d.wall)   // damaged walls don't smoke or burn
                Fire.Attach(model.transform, new Vector3(Random.Range(-0.2f, 0.2f) * d.sizeX, Mathf.Min(d.height, 1f) * 0.6f, Random.Range(-0.2f, 0.2f) * d.sizeZ),
                    stage == 1 ? 0.35f : 0.6f, stage == 1);
            return model;
        }

        /// <summary>Old generic rubble (kept for reference; ruins now use <see cref="Ruin"/>).</summary>
        public static GameObject Rubble(BuildingDef d, Transform parent)
        {
            var root = new GameObject("Rubble");
            root.transform.SetParent(parent, false);
            return root;
        }

        public static GameObject Scaffold(BuildingDef d, Transform parent)
        {
            var root = new GameObject("Scaffold");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            Color c = new Color(0.9f, 0.7f, 0.2f);
            float hx = d.sizeX * 0.42f, hz = d.sizeZ * 0.42f, h = Mathf.Max(0.6f, d.height);
            Box(t, 0, 0.02f, 0, d.sizeX - 0.1f, 0.04f, d.sizeZ - 0.1f, new Color(0.55f, 0.45f, 0.3f), "Dirt");
            foreach (var sx in new[] { -hx, hx })
                foreach (var sz in new[] { -hz, hz })
                    Box(t, sx, h / 2, sz, 0.04f, h, 0.04f, c);
            for (int lvl = 1; lvl <= 2; lvl++)
            {
                float y = h * lvl / 2f;
                Box(t, 0, y, -hz, hx * 2, 0.03f, 0.03f, c);
                Box(t, -hx, y, 0, 0.03f, 0.03f, hz * 2, c);
                Box(t, 0, y, 0, hx * 2, 0.02f, hz * 2, new Color(0.6f, 0.45f, 0.25f, 1f));
            }
            Box(t, 0.1f, 0.15f, -0.1f, 0.25f, 0.25f, 0.25f, Wood, "Crate");
            return root;
        }

        // =====================================================================================
        // Monsters
        // =====================================================================================

        public static GameObject MonsterModel(MonsterDef d, Transform parent, bool useArt = true)
        {
            var art = useArt ? TryArt(d.id, parent) : null;
            if (art != null) return art;

            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            float s = d.scale;
            switch (d.id)
            {
                case "destructoid":
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 0.95f * s, 0), new Vector3(0.6f, 0.7f, 0.45f) * s, d.color, "Body");
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 1.48f * s, 0), new Vector3(0.38f, 0.32f, 0.34f) * s, d.color, "Head");
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 1.0f * s, 0.23f * s), new Vector3(0.3f, 0.3f, 0.02f) * s, new Color(0.9f, 0.8f, 0.3f), "Panel");
                    Prim(PrimitiveType.Cube, t, new Vector3(-0.17f * s, 0.3f * s, 0), new Vector3(0.18f, 0.6f, 0.2f) * s, Steel);
                    Prim(PrimitiveType.Cube, t, new Vector3(0.17f * s, 0.3f * s, 0), new Vector3(0.18f, 0.6f, 0.2f) * s, Steel);
                    Prim(PrimitiveType.Cube, t, new Vector3(-0.42f * s, 0.95f * s, 0), new Vector3(0.15f, 0.6f, 0.15f) * s, Steel);
                    Prim(PrimitiveType.Cube, t, new Vector3(0.42f * s, 0.95f * s, 0), new Vector3(0.15f, 0.6f, 0.15f) * s, Steel);
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.09f * s, 1.5f * s, 0.17f * s), Vector3.one * 0.09f * s, Color.red, "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.09f * s, 1.5f * s, 0.17f * s), Vector3.one * 0.09f * s, Color.red, "Eye");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.72f * s, 0), new Vector3(0.03f, 0.1f, 0.03f) * s, Steel, "Antenna");
                    break;
                case "zombie":
                    for (int i = 0; i <= 0; i++)
                    {
                        float zx = i * 0.35f * s, zz = (i == 0 ? 0.2f : 0f) * s;
                        Prim(PrimitiveType.Capsule, t, new Vector3(zx, 0.5f * s, zz), new Vector3(0.28f, 0.45f, 0.22f) * s, i == 0 ? new Color(0.55f, 0.3f, 0.5f) : d.color);
                        Prim(PrimitiveType.Sphere, t, new Vector3(zx, 1.05f * s, zz), Vector3.one * 0.24f * s, new Color(0.62f, 0.75f, 0.55f));
                        Prim(PrimitiveType.Cube, t, new Vector3(zx, 0.75f * s, zz + 0.2f * s), new Vector3(0.3f, 0.06f, 0.35f) * s, new Color(0.62f, 0.75f, 0.55f), "Arms");
                    }
                    break;
                case "snail":
                    var foot = Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.2f * s, 0.1f * s), new Vector3(0.45f, 0.7f, 0.4f) * s, new Color(0.75f, 0.68f, 0.5f), "Foot");
                    foot.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.75f * s, -0.15f * s), Vector3.one * 0.95f * s, d.color, "Shell");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.78f * s, -0.15f * s), new Vector3(1.0f, 0.5f, 0.5f) * s, Color.Lerp(d.color, Color.black, 0.25f), "Swirl");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(-0.1f * s, 0.65f * s, 0.7f * s), new Vector3(0.04f, 0.2f, 0.04f) * s, new Color(0.75f, 0.68f, 0.5f));
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0.1f * s, 0.65f * s, 0.7f * s), new Vector3(0.04f, 0.2f, 0.04f) * s, new Color(0.75f, 0.68f, 0.5f));
                    break;
                case "bird":
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.0f * s, 0), new Vector3(0.6f, 0.6f, 0.85f) * s, d.color, "Body");
                    Prim(PrimitiveType.Cube, t, new Vector3(-0.6f * s, 1.15f * s, 0), new Vector3(0.9f, 0.04f, 0.45f) * s, d.color, "WingL").transform.localRotation = Quaternion.Euler(0, 0, 15);
                    Prim(PrimitiveType.Cube, t, new Vector3(0.6f * s, 1.15f * s, 0), new Vector3(0.9f, 0.04f, 0.45f) * s, d.color, "WingR").transform.localRotation = Quaternion.Euler(0, 0, -15);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.35f * s, 0.45f * s), Vector3.one * 0.3f * s, new Color(0.85f, 0.85f, 0.8f), "Head");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 1.35f * s, 0.6f * s), new Vector3(0.12f, 0.3f, 0.12f) * s, new Color(0.95f, 0.75f, 0.2f), 0, "Beak").transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Prim(PrimitiveType.Cylinder, t, new Vector3(-0.12f * s, 0.35f * s, 0), new Vector3(0.05f, 0.35f, 0.05f) * s, new Color(0.95f, 0.75f, 0.2f));
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0.12f * s, 0.35f * s, 0), new Vector3(0.05f, 0.35f, 0.05f) * s, new Color(0.95f, 0.75f, 0.2f));
                    break;
                case "weeder": // thorny walking plant
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.6f * s, 0), new Vector3(0.35f, 0.6f, 0.35f) * s, d.color, "Stalk");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.25f * s, 0.05f * s), new Vector3(0.6f, 0.45f, 0.6f) * s, new Color(0.85f, 0.25f, 0.4f), "Bloom");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.22f * s, 0.25f * s), new Vector3(0.32f, 0.18f, 0.12f) * s, new Color(0.15f, 0.05f, 0.05f), "Mouth");
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f;
                        var thorn = MeshObj(MeshKit.Cone, t, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.18f * s, (0.4f + (k % 3) * 0.2f) * s, Mathf.Sin(a * Mathf.Deg2Rad) * 0.18f * s),
                            new Vector3(0.08f, 0.22f, 0.08f) * s, new Color(0.3f, 0.45f, 0.2f), 0, "Thorn");
                        thorn.transform.localRotation = Quaternion.Euler(0, -a, -80);
                    }
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.35f * s, 0.7f * s, 0), new Vector3(0.12f, 0.4f, 0.12f) * s, d.color, "VineL").transform.localRotation = Quaternion.Euler(0, 0, 40);
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.35f * s, 0.7f * s, 0), new Vector3(0.12f, 0.4f, 0.12f) * s, d.color, "VineR").transform.localRotation = Quaternion.Euler(0, 0, -40);
                    break;
                case "worm": // giant segmented worm rearing up
                    for (int k = 0; k < 6; k++)
                        Prim(PrimitiveType.Sphere, t, new Vector3(0, (0.22f + k * 0.2f) * s, (-0.5f + k * 0.12f) * s), Vector3.one * (0.5f - k * 0.03f) * s,
                            k % 2 == 0 ? d.color : Color.Lerp(d.color, Color.black, 0.15f), "Segment");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.3f * s, 0.32f * s), new Vector3(0.3f, 0.25f, 0.12f) * s, new Color(0.3f, 0.08f, 0.1f), "Mouth");
                    break;
                case "lizartor": // upright lizard with death-ray eyes
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.85f * s, 0), new Vector3(0.55f, 0.7f, 0.5f) * s, d.color, "Body");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 1.5f * s, 0.2f * s), new Vector3(0.35f, 0.22f, 0.5f) * s, d.color, "Head").transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.1f * s, 1.6f * s, 0.32f * s), Vector3.one * 0.1f * s, new Color(1f, 0.15f, 0.1f), "EyeL");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.1f * s, 1.6f * s, 0.32f * s), Vector3.one * 0.1f * s, new Color(1f, 0.15f, 0.1f), "EyeR");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.35f * s, -0.5f * s), new Vector3(0.22f, 0.5f, 0.22f) * s, d.color, "Tail").transform.localRotation = Quaternion.Euler(-60, 0, 0);
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.2f * s, 0.25f * s, 0), new Vector3(0.22f, 0.28f, 0.22f) * s, d.color, "LegL");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.2f * s, 0.25f * s, 0), new Vector3(0.22f, 0.28f, 0.22f) * s, d.color, "LegR");
                    for (int k = 0; k < 4; k++)
                        MeshObj(MeshKit.Cone, t, new Vector3(0, (0.7f + k * 0.25f) * s, -0.27f * s), new Vector3(0.12f, 0.18f, 0.12f) * s, new Color(0.85f, 0.6f, 0.2f), 0, "Spike");
                    break;
                case "ufo": // flying saucer
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.6f * s, 0), new Vector3(1.3f, 0.22f, 1.3f) * s, d.color, "Saucer");
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.6f * s, 0), new Vector3(1.35f, 0.02f, 1.35f) * s, new Color(0.35f, 0.4f, 0.45f), "Rim");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.75f * s, 0), new Vector3(0.55f, 0.45f, 0.55f) * s, new Color(0.55f, 0.9f, 0.75f), "Dome");
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f * Mathf.Deg2Rad;
                        Prim(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * 0.55f * s, 0.58f * s, Mathf.Sin(a) * 0.55f * s), Vector3.one * 0.1f * s, new Color(1f, 0.9f, 0.3f), "Light");
                    }
                    break;
                case "woman": // 49 1/2 ft woman
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.12f * s, 0.35f * s, 0), new Vector3(0.14f, 0.38f, 0.14f) * s, new Color(0.95f, 0.8f, 0.68f), "LegL");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.12f * s, 0.35f * s, 0), new Vector3(0.14f, 0.38f, 0.14f) * s, new Color(0.95f, 0.8f, 0.68f), "LegR");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 0.5f * s, 0), new Vector3(0.75f, 0.75f, 0.75f) * s, d.color, 0, "Dress");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 1.15f * s, 0), new Vector3(0.38f, 0.32f, 0.3f) * s, d.color, "Torso");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.62f * s, 0.04f * s), Vector3.one * 0.3f * s, new Color(0.95f, 0.8f, 0.68f), "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.7f * s, -0.05f * s), new Vector3(0.4f, 0.32f, 0.38f) * s, new Color(0.95f, 0.85f, 0.35f), "Hair");
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.3f * s, 1.15f * s, 0.1f * s), new Vector3(0.1f, 0.35f, 0.1f) * s, new Color(0.95f, 0.8f, 0.68f), "ArmL").transform.localRotation = Quaternion.Euler(-30, 0, 20);
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.3f * s, 1.15f * s, 0.1f * s), new Vector3(0.1f, 0.35f, 0.1f) * s, new Color(0.95f, 0.8f, 0.68f), "ArmR").transform.localRotation = Quaternion.Euler(-30, 0, -20);
                    break;
                case "arachnoid": // robot spider
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.75f * s, -0.1f * s), new Vector3(0.75f, 0.55f, 0.85f) * s, d.color, "Body");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.8f * s, 0.38f * s), Vector3.one * 0.38f * s, Steel, "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.08f * s, 0.86f * s, 0.55f * s), Vector3.one * 0.08f * s, Color.red, "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.08f * s, 0.86f * s, 0.55f * s), Vector3.one * 0.08f * s, Color.red, "Eye");
                    for (int k = 0; k < 8; k++)
                    {
                        float sideSign = k < 4 ? -1f : 1f;
                        float zz = (-0.35f + (k % 4) * 0.23f) * s;
                        var upper = Box(t, sideSign * 0.45f * s, 0.85f * s, zz, 0.5f * s, 0.05f * s, 0.05f * s, Steel, "Leg");
                        upper.transform.localRotation = Quaternion.Euler(0, 0, sideSign * -25f);
                        var lower = Box(t, sideSign * 0.72f * s, 0.42f * s, zz, 0.05f * s, 0.75f * s, 0.05f * s, Steel, "Leg");
                        lower.transform.localRotation = Quaternion.Euler(0, 0, sideSign * 12f);
                    }
                    break;
                case "pincertron": // crab robot with huge pincers
                    Box(t, 0, 0.65f * s, 0, 0.9f * s, 0.45f * s, 0.7f * s, d.color, "Body");
                    Box(t, 0, 0.95f * s, 0.05f * s, 0.5f * s, 0.2f * s, 0.4f * s, Steel, "Cockpit");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.15f * s, 1.1f * s, 0.25f * s), Vector3.one * 0.1f * s, new Color(1f, 0.9f, 0.2f), "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.15f * s, 1.1f * s, 0.25f * s), Vector3.one * 0.1f * s, new Color(1f, 0.9f, 0.2f), "Eye");
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Box(t, sx * 0.55f * s, 0.75f * s, 0.35f * s, 0.12f * s, 0.12f * s, 0.5f * s, Steel, "Arm");
                        Box(t, sx * 0.62f * s, 0.85f * s, 0.7f * s, 0.12f * s, 0.06f * s, 0.35f * s, d.color, "PincerTop").transform.localRotation = Quaternion.Euler(-15, 0, 0);
                        Box(t, sx * 0.62f * s, 0.68f * s, 0.7f * s, 0.12f * s, 0.06f * s, 0.35f * s, d.color, "PincerBottom").transform.localRotation = Quaternion.Euler(15, 0, 0);
                        for (int k = 0; k < 3; k++)
                            Box(t, sx * 0.5f * s, 0.25f * s, (-0.25f + k * 0.25f) * s, 0.06f * s, 0.5f * s, 0.06f * s, Steel, "Leg").transform.localRotation = Quaternion.Euler(0, 0, sx * 20f);
                    }
                    break;
                case "frostbite": // snowman: three snowballs, coal eyes, carrot nose, stick arms
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.4f * s, 0), Vector3.one * 0.8f * s, d.color, "Base");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.0f * s, 0), Vector3.one * 0.6f * s, d.color, "Middle");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.48f * s, 0), Vector3.one * 0.42f * s, d.color, "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.08f * s, 1.55f * s, 0.18f * s), Vector3.one * 0.06f * s, new Color(0.1f, 0.1f, 0.1f), "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.08f * s, 1.55f * s, 0.18f * s), Vector3.one * 0.06f * s, new Color(0.1f, 0.1f, 0.1f), "Eye");
                    MeshObj(MeshKit.Cone, t, new Vector3(0, 1.48f * s, 0.2f * s), new Vector3(0.07f, 0.22f, 0.07f) * s, new Color(0.95f, 0.5f, 0.15f), 0, "Nose")
                        .transform.localRotation = Quaternion.Euler(90, 0, 0);
                    foreach (var sx in new[] { -1f, 1f })
                        Box(t, sx * 0.45f * s, 1.1f * s, 0, 0.45f * s, 0.04f * s, 0.04f * s, Wood, "Arm").transform.localRotation = Quaternion.Euler(0, 0, sx * 25f);
                    break;
                case "mutant": // a giant brain with eyes on stubby legs
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.75f * s, 0), new Vector3(0.75f, 0.6f, 0.85f) * s, d.color, "Brain");
                    for (int k = 0; k < 5; k++)
                        Prim(PrimitiveType.Sphere, t, new Vector3((k - 2) * 0.13f * s, 0.98f * s, ((k % 2) * 0.2f - 0.1f) * s), new Vector3(0.18f, 0.12f, 0.5f) * s,
                            Color.Lerp(d.color, Color.white, 0.15f), "Fold");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.15f * s, 0.7f * s, 0.38f * s), Vector3.one * 0.16f * s, Color.white, "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.15f * s, 0.7f * s, 0.38f * s), Vector3.one * 0.16f * s, Color.white, "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.15f * s, 0.7f * s, 0.45f * s), Vector3.one * 0.07f * s, Color.black, "Pupil");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.15f * s, 0.7f * s, 0.45f * s), Vector3.one * 0.07f * s, Color.black, "Pupil");
                    foreach (var sx in new[] { -1f, 1f })
                        Prim(PrimitiveType.Capsule, t, new Vector3(sx * 0.2f * s, 0.25f * s, 0), new Vector3(0.14f, 0.25f, 0.14f) * s, Color.Lerp(d.color, Color.black, 0.2f), "Leg");
                    break;
                case "red_ant": // three body segments, six legs, jaws and antennae
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.45f * s, -0.45f * s), new Vector3(0.5f, 0.45f, 0.6f) * s, d.color, "Abdomen");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.45f * s, 0), new Vector3(0.3f, 0.3f, 0.4f) * s, d.color, "Thorax");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.55f * s, 0.35f * s), new Vector3(0.38f, 0.34f, 0.36f) * s, d.color, "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.12f * s, 0.62f * s, 0.48f * s), Vector3.one * 0.1f * s, new Color(0.4f, 0.9f, 0.3f), "Eye");
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Box(t, sx * 0.08f * s, 0.45f * s, 0.6f * s, 0.05f * s, 0.05f * s, 0.2f * s, new Color(0.3f, 0.1f, 0.08f), "Jaw").transform.localRotation = Quaternion.Euler(0, -sx * 25f, 0);
                        Box(t, sx * 0.1f * s, 0.85f * s, 0.5f * s, 0.02f * s, 0.4f * s, 0.02f * s, new Color(0.3f, 0.1f, 0.08f), "Antenna").transform.localRotation = Quaternion.Euler(30, 0, sx * 20f);
                        for (int k = 0; k < 3; k++)
                            Box(t, sx * 0.3f * s, 0.25f * s, (-0.15f + k * 0.15f) * s, 0.04f * s, 0.5f * s, 0.04f * s, new Color(0.35f, 0.75f, 0.3f), "Leg").transform.localRotation = Quaternion.Euler(0, 0, sx * 40f);
                    }
                    break;
                case "pink_wing": // round body with big bat-like wings
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.9f * s, 0), new Vector3(0.5f, 0.45f, 0.7f) * s, d.color, "Body");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.05f * s, 0.38f * s), Vector3.one * 0.3f * s, d.color, "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.08f * s, 1.1f * s, 0.52f * s), Vector3.one * 0.07f * s, Color.black, "Eye");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0.08f * s, 1.1f * s, 0.52f * s), Vector3.one * 0.07f * s, Color.black, "Eye");
                    foreach (var sx in new[] { -1f, 1f })
                        Box(t, sx * 0.55f * s, 1.0f * s, 0, 0.8f * s, 0.04f * s, 0.5f * s, Color.Lerp(d.color, Color.black, 0.15f), "Wing").transform.localRotation = Quaternion.Euler(0, 0, sx * 15f);
                    break;
                default: // giant ape
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.95f * s, 0), new Vector3(0.85f, 0.9f, 0.65f) * s, d.color, "Body");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.5f * s, 0.18f * s), Vector3.one * 0.42f * s, d.color, "Head");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.45f * s, 0.34f * s), new Vector3(0.28f, 0.2f, 0.14f) * s, new Color(0.4f, 0.36f, 0.36f), "Face");
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.0f * s, 0.25f * s), new Vector3(0.45f, 0.5f, 0.2f) * s, new Color(0.3f, 0.28f, 0.3f), "Chest");
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.5f * s, 0.65f * s, 0.15f * s), new Vector3(0.26f, 0.55f, 0.26f) * s, d.color, "ArmL");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.5f * s, 0.65f * s, 0.15f * s), new Vector3(0.26f, 0.55f, 0.26f) * s, d.color, "ArmR");
                    Prim(PrimitiveType.Capsule, t, new Vector3(-0.2f * s, 0.25f * s, 0), new Vector3(0.25f, 0.28f, 0.25f) * s, d.color, "LegL");
                    Prim(PrimitiveType.Capsule, t, new Vector3(0.2f * s, 0.25f * s, 0), new Vector3(0.25f, 0.28f, 0.25f) * s, d.color, "LegR");
                    break;
            }
            return root;
        }

        // =====================================================================================
        // Town sign ("BLOWOUT", "MUDTOWN"...) – Hollywood-style letters on the hill behind town
        // =====================================================================================
        public const float SignSpacing = 1.25f;

        /// <summary>Hollywood-style letters on the hill behind town. withCaret adds a blinking text cursor at the end.</summary>
        /// <summary>Big letters on the hill, centred on centerX, standing just beyond the far edge (edgeZ) of the town.</summary>
        public static GameObject TownSign(Transform townRoot, string name, float centerX, float edgeZ, bool withCaret = false)
        {
            var root = new GameObject("TownSign").transform;
            root.SetParent(townRoot, false);
            string text = (name ?? "").ToUpperInvariant();
            int size = Mathf.RoundToInt(edgeZ);
            float startX = centerX - (text.Length - 1) * SignSpacing * 0.5f;
            Color face = new Color(0.93f, 0.84f, 0.8f), side = new Color(0.55f, 0.45f, 0.42f);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') continue;
                var pos = new Vector3(startX + i * SignSpacing, 0.0f, size + 1.6f + (i % 2) * 0.25f);
                for (int k = 4; k >= 0; k--)
                    Label(root, text[i].ToString(), pos + new Vector3(0.025f * k, 1.1f - 0.02f * k, 0.03f * k), 0.2f, k == 0 ? face : side, 20f);
                Box(root, pos.x - 0.25f, 0.4f, pos.z + 0.15f, 0.05f, 0.8f, 0.05f, side);
                Box(root, pos.x + 0.25f, 0.4f, pos.z + 0.15f, 0.05f, 0.8f, 0.05f, side);
            }
            if (withCaret)
            {
                var cpos = new Vector3(startX + text.Length * SignSpacing - 0.45f, 1.1f, size + 1.6f + (text.Length % 2) * 0.25f);
                var caret = Box(root, cpos.x, cpos.y, cpos.z, 0.1f, 1.3f, 0.06f, face, "Caret");
                caret.transform.localRotation = Quaternion.Euler(0, 20f, 0);
                caret.AddComponent<Blink>();
            }
            return root.gameObject;
        }
    }

    /// <summary>
    /// Flickering flames with a tall black smoke column rising out of a wreck (no particle system needed).
    /// Puffs are pooled and recycled.
    /// </summary>
    public class Fire : MonoBehaviour
    {
        Transform flameOuter, flameInner;
        readonly List<Transform> puffs = new List<Transform>();
        readonly List<float> ages = new List<float>();
        float size = 1f;
        float phase;      // random offset so fires don't flicker in sync
        float spawn;
        int next;
        const int Puffs = 10;
        const float Life = 2.2f;

        bool smokeOnly;

        public static void Attach(Transform parent, Vector3 local, float size, bool smokeOnly = false)
        {
            var go = new GameObject("Fire");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var f = go.AddComponent<Fire>();
            f.size = size;
            f.smokeOnly = smokeOnly;
            f.Build();
        }

        void Build()
        {
            phase = Random.Range(0f, 100f);
            flameOuter = Placeholder.Prim(PrimitiveType.Sphere, transform, new Vector3(0, 0.12f * size, 0), new Vector3(0.22f, 0.4f, 0.22f) * size, new Color(1f, 0.45f, 0.08f), "Flame").transform;
            flameInner = Placeholder.Prim(PrimitiveType.Sphere, transform, new Vector3(0, 0.1f * size, 0), new Vector3(0.12f, 0.26f, 0.12f) * size, new Color(1f, 0.85f, 0.3f), "FlameCore").transform;
            for (int i = 0; i < Puffs; i++)
            {
                var p = Placeholder.Prim(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.zero, new Color(0.08f, 0.08f, 0.08f), "Smoke").transform;
                puffs.Add(p);
                ages.Add(Life * i / Puffs); // start staggered so the column is already there
            }
        }

        void Update()
        {
            float t = Time.time * 9f + phase;
            float f = 1f + Mathf.Sin(t) * 0.12f + Mathf.Sin(t * 2.3f) * 0.08f;
            float on = smokeOnly ? 0f : 1f;
            flameOuter.localScale = new Vector3(0.22f, 0.4f * f, 0.22f) * size * on;
            flameInner.localScale = new Vector3(0.12f, 0.26f * (2f - f), 0.12f) * size * on;

            for (int i = 0; i < puffs.Count; i++)
            {
                ages[i] += Time.deltaTime;
                if (ages[i] > Life) ages[i] -= Life;
                float k = ages[i] / Life;
                // thin column: small at the bottom, widest in the middle, thinning out at the top
                float w = Mathf.Sin(k * Mathf.PI) * 0.16f * size + 0.04f;
                puffs[i].localPosition = new Vector3(Mathf.Sin(k * 3f + i) * 0.04f, (0.25f + k * 2.6f) * size, 0);
                puffs[i].localScale = new Vector3(w, w * 1.4f, w);
            }
        }
    }

    /// <summary>Blinking text cursor.</summary>
    public class Blink : MonoBehaviour
    {
        Renderer r;
        void Awake() { r = GetComponent<Renderer>(); }
        void Update() { if (r != null) r.enabled = (Time.unscaledTime % 1f) < 0.55f; }
    }
}
