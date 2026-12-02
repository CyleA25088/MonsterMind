using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>Bullets/shells home in on a monster; missiles arc to a ground point and deal splash damage.</summary>
    public class Projectile : MonoBehaviour
    {
        Monster target;
        Vector3 start, dest;
        int damage;
        float splash;
        bool arc;
        float t, duration;

        public static void FireAt(Vector3 from, Monster target, int damage, float size)
        {
            FireAt(from, target, damage, size, new Color(1f, 0.85f, 0.3f));
        }

        public static void FireAt(Vector3 from, Monster target, int damage, float size, Color color, float speed = 14f)
        {
            var go = Placeholder.Prim(PrimitiveType.Sphere, null, from, Vector3.one * size, color, "Bullet");
            var p = go.AddComponent<Projectile>();
            p.target = target;
            p.start = from;
            p.dest = target.AimPoint;
            p.damage = damage;
            p.duration = Mathf.Max(0.08f, Vector3.Distance(from, p.dest) / speed);
        }

        public static void Missile(Vector3 from, Vector3 point, int damage, float splash)
        {
            var go = new GameObject("Missile");
            go.transform.position = from;
            go.AddComponent<SkyMissile>().Init(from, point, damage, splash);
        }

        void Update()
        {
            t += Time.deltaTime;
            if (target != null && !target.Dead) dest = target.AimPoint;
            float k = Mathf.Clamp01(t / duration);
            Vector3 pos = Vector3.Lerp(start, dest, k);
            if (arc) pos.y += Mathf.Sin(k * Mathf.PI) * 5f;
            if (arc)
            {
                Vector3 vel = pos - transform.position;
                if (vel.sqrMagnitude > 0.0001f) transform.up = vel.normalized;
            }
            transform.position = pos;
            if (k < 1f) return;

            var gm = GameManager.I;
            if (arc)
            {
                for (int i = gm.monsters.Count - 1; i >= 0; i--)
                {
                    var m = gm.monsters[i];
                    if (m == null || m.Dead) continue;
                    Vector3 a = m.transform.position; a.y = 0;
                    Vector3 b = dest; b.y = 0;
                    if (Vector3.Distance(a, b) <= splash) m.TakeDamage(damage);
                }
                Explosion.Spawn(dest, splash);
            }
            else if (target != null && !target.Dead)
            {
                target.TakeDamage(damage);
            }
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// The B1 missile: blasts straight up out of the silo and off the top of the screen (the camera stays put),
    /// then it drops straight down out of the sky onto the spot, ending in a bright flash and a dark smoke cloud.
    /// </summary>
    public class SkyMissile : MonoBehaviour
    {
        const float RiseTime = 1.1f, HangTime = 0.55f, FallTime = 0.85f, Height = 30f;
        Vector3 from, dest;
        int damage;
        float splash, t, puffTimer;
        Transform body, flame;

        public void Init(Vector3 from, Vector3 dest, int damage, float splash)
        {
            this.from = from; this.dest = dest; this.damage = damage; this.splash = splash;
            // body: white tube, red nose cone, little grey fins; built pointing up (+Y)
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            Placeholder.Prim(PrimitiveType.Cylinder, body, new Vector3(0, 0, 0), new Vector3(0.14f, 0.22f, 0.14f), new Color(0.92f, 0.92f, 0.9f), "Tube");
            Placeholder.Prim(PrimitiveType.Sphere, body, new Vector3(0, 0.22f, 0), new Vector3(0.14f, 0.16f, 0.14f), new Color(0.82f, 0.15f, 0.12f), "Nose");
            Placeholder.Prim(PrimitiveType.Cube, body, new Vector3(0, -0.17f, 0), new Vector3(0.3f, 0.1f, 0.03f), new Color(0.45f, 0.47f, 0.48f), "FinA");
            Placeholder.Prim(PrimitiveType.Cube, body, new Vector3(0, -0.17f, 0), new Vector3(0.03f, 0.1f, 0.3f), new Color(0.45f, 0.47f, 0.48f), "FinB");
            flame = Placeholder.Prim(PrimitiveType.Sphere, body, new Vector3(0, -0.36f, 0), new Vector3(0.12f, 0.3f, 0.12f), new Color(1f, 0.62f, 0.12f), "Flame").transform;
            Placeholder.Prim(PrimitiveType.Sphere, flame, new Vector3(0, 0.1f, 0), new Vector3(0.6f, 0.6f, 0.6f), new Color(1f, 0.95f, 0.55f), "FlameCore");
        }

        void Update()
        {
            t += Time.deltaTime;
            flame.localScale = new Vector3(0.12f, 0.3f * Random.Range(0.8f, 1.25f), 0.12f);
            bool visible = true;
            if (t < RiseTime)
            {
                float k = t / RiseTime;
                transform.position = from + Vector3.up * (k * k * Height + k * 0.5f);   // slow lift-off, then away
                transform.rotation = Quaternion.identity;
            }
            else if (t < RiseTime + HangTime)
            {
                visible = false;   // off the top of the screen
            }
            else
            {
                float k = Mathf.Clamp01((t - RiseTime - HangTime) / FallTime);
                transform.position = dest + Vector3.up * ((1f - k * k) * Height);       // falls faster and faster
                transform.rotation = Quaternion.Euler(180f, 0, 0);                       // nose down
                if (k >= 1f) { Impact(); return; }
            }
            body.gameObject.SetActive(visible);

            // smoke trail behind the flame
            puffTimer -= Time.deltaTime;
            if (visible && puffTimer <= 0f)
            {
                puffTimer = 0.035f;
                Vector3 tail = transform.position + transform.rotation * new Vector3(0, -0.45f, 0);
                Puff.Spawn(tail + Random.insideUnitSphere * 0.05f, 0.18f, 0.55f, new Color(0.78f, 0.78f, 0.76f), 0.55f, 0.2f);
            }
        }

        void Impact()
        {
            var gm = GameManager.I;
            if (gm != null)
                for (int i = gm.monsters.Count - 1; i >= 0; i--)
                {
                    var m = gm.monsters[i];
                    if (m == null || m.Dead) continue;
                    Vector3 a = m.transform.position; a.y = 0;
                    Vector3 b = dest; b.y = 0;
                    if (Vector3.Distance(a, b) <= splash) m.TakeDamage(damage);
                }
            Explosion.Big(dest, splash);
            Destroy(gameObject);
        }
    }

    /// <summary>A soft see-through ball that grows, drifts up and fades: smoke trails, smoke clouds, flashes.</summary>
    public class Puff : MonoBehaviour
    {
        static Material mat;
        static MaterialPropertyBlock mpb;
        Renderer r;
        Color c;
        float t, life, startSize, endSize, rise, alpha;

        public static Puff Spawn(Vector3 at, float startSize, float endSize, Color c, float life, float rise, float alpha = 0.85f)
        {
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("MonsterMindUI/MonsterMindGhost");
                if (sh == null) sh = Shader.Find("MonsterMind/Ghost");
                mat = sh != null ? new Material(sh) : null;
                mpb = new MaterialPropertyBlock();
            }
            var go = Placeholder.Prim(PrimitiveType.Sphere, null, at, Vector3.one * startSize, c, "Smoke");
            var p = go.AddComponent<Puff>();
            p.r = go.GetComponent<Renderer>();
            if (mat != null) p.r.sharedMaterial = mat;
            p.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.c = c; p.life = life; p.startSize = startSize; p.endSize = endSize; p.rise = rise; p.alpha = alpha;
            p.Apply(0f);
            return p;
        }

        void Apply(float k)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(startSize, endSize, 1f - (1f - k) * (1f - k));
            if (mat != null)
            {
                mpb.SetColor("_Color", new Color(c.r, c.g, c.b, alpha * (1f - k)));
                r.SetPropertyBlock(mpb);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            transform.position += Vector3.up * rise * Time.deltaTime;
            Apply(k);
            if (k >= 1f) Destroy(gameObject);
        }
    }

    public class Explosion : MonoBehaviour
    {
        float t;
        float size;

        public static void Spawn(Vector3 at, float radius)
        {
            var go = Placeholder.Prim(PrimitiveType.Sphere, null, at, Vector3.one * 0.1f, new Color(1f, 0.55f, 0.1f), "Boom");
            go.AddComponent<Explosion>().size = radius * 2f;
        }

        /// <summary>Missile hit: a quick bright yellow flash, then a big dark smoke cloud that billows up and fades.</summary>
        public static void Big(Vector3 at, float radius)
        {
            at.y = Mathf.Max(at.y, 0.2f);
            Puff.Spawn(at + Vector3.up * 0.4f, radius * 0.6f, radius * 2.2f, new Color(1f, 0.92f, 0.3f), 0.28f, 0.5f, 1f);
            Puff.Spawn(at + Vector3.up * 0.3f, radius * 0.3f, radius * 1.4f, new Color(1f, 0.6f, 0.15f), 0.35f, 0.4f, 0.95f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 o = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 1f), Random.Range(-0.6f, 0.6f)) * radius;
                float g = Random.Range(0.12f, 0.24f);
                Puff.Spawn(at + o, radius * 0.4f, radius * Random.Range(1.1f, 1.6f), new Color(g, g, g * 1.05f), Random.Range(1.4f, 2.1f), Random.Range(0.5f, 0.9f), 0.9f);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / 0.4f;
            transform.localScale = Vector3.one * Mathf.Lerp(0.1f, size, k);
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
