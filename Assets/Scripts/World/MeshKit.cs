using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>Tiny procedural meshes Unity doesn't ship as primitives: a gable-roof prism and a cone.</summary>
    public static class MeshKit
    {
        static Mesh prism, cone;

        /// <summary>Triangular prism, base 1x1 at y=0, ridge at y=1 running along Z.</summary>
        public static Mesh Prism { get { if (prism == null) prism = BuildPrism(); return prism; } }

        /// <summary>8-sided cone, base radius 0.5 at y=0, tip at y=1.</summary>
        public static Mesh Cone { get { if (cone == null) cone = BuildCone(8); return cone; } }

        static void Face(List<Vector3> v, List<int> t, Vector3 outward, params Vector3[] pts)
        {
            // Unity front faces: normal = Cross(b - a, c - a). Flip order if it points inward.
            if (Vector3.Dot(Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]), outward) < 0)
                System.Array.Reverse(pts);
            int start = v.Count;
            v.AddRange(pts);
            for (int i = 1; i < pts.Length - 1; i++) { t.Add(start); t.Add(start + i); t.Add(start + i + 1); }
        }

        static Mesh Finish(List<Vector3> v, List<int> t, string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildPrism()
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 a0 = new Vector3(-0.5f, 0, -0.5f), b0 = new Vector3(0.5f, 0, -0.5f), c0 = new Vector3(0, 1, -0.5f);
            Vector3 a1 = new Vector3(-0.5f, 0, 0.5f), b1 = new Vector3(0.5f, 0, 0.5f), c1 = new Vector3(0, 1, 0.5f);
            Face(v, t, Vector3.back, a0, b0, c0);
            Face(v, t, Vector3.forward, a1, b1, c1);
            Face(v, t, new Vector3(-1, 0.5f, 0), a0, c0, c1, a1);
            Face(v, t, new Vector3(1, 0.5f, 0), b0, b1, c1, c0);
            Face(v, t, Vector3.down, a0, a1, b1, b0);
            return Finish(v, t, "Prism");
        }

        static Mesh BuildCone(int sides)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            var tip = new Vector3(0, 1, 0);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f);
            }
            for (int i = 0; i < sides; i++)
            {
                var p = ring[i]; var q = ring[(i + 1) % sides];
                Vector3 mid = (p + q) * 0.5f; mid.y = 0.3f;
                Face(v, t, mid, p, q, tip);
            }
            var basePts = new Vector3[sides];
            for (int i = 0; i < sides; i++) basePts[i] = ring[i];
            Face(v, t, Vector3.down, basePts);
            return Finish(v, t, "Cone");
        }
    }
}
