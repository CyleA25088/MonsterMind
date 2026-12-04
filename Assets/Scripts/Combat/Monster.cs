using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// MonsterMind rules: a monster enters from outside the town along one row or column and walks in a
    /// STRAIGHT LINE. Every building in its lane gets smashed on the way; when the lane is clear it keeps walking.
    /// Walls stop walkers (they smash through) but flyers pass over them. Ranged monsters (Lizartor, UFO)
    /// attack from a distance with a ray. Road-chewers (Destructoid, Mutant Snail) wreck roads underfoot.
    /// Monsters never block each other, so a whole pack can pile onto the same building.
    /// Walking off the far side ends its run (player monsters go back to the tray).
    /// </summary>
    public class Monster : MonoBehaviour
    {
        public MonsterDef def;
        public int hp;
        public bool playerOwned;
        public Vector3 dir = Vector3.right;   // lane direction (unit X or Z axis)
        public float pauseFor;                // stand still for a moment (no clock shown, unlike hold)
        public bool passThrough;              // intro: walks on through buildings without attacking them
        public float hold;                    // seconds to wait before marching in (shown as a clock)
        /// <summary>Still waiting outside town (not walking yet): defenses and tanks ignore it until it moves.</summary>
        public bool Waiting { get { return hold > 0f; } }
        public int group;                     // monsters released together (e.g. 3 zombies) share a group id
        static int nextGroup = 1;

        public float attackCd;   // seconds until the next swing (set > 0 to make a monster wind up first)
        float walkPhase;
        float punchTime = -10f;
        Transform model;
        public Transform Model { get { return model; } }
        public float lastHit = -10f;          // drives the hit outline

        public bool Dead { get { return hp <= 0; } }
        float BaseY { get { return def.flying ? 0.9f : 0f; } }
        public Vector3 AimPoint { get { return transform.position + Vector3.up * (0.9f * def.scale + BaseY); } }
        float Radius { get { return 0.3f * def.scale; } }

        /// <summary>Releases one "unit": a single monster, or several separate ones (zombies come in threes).</summary>
        public static List<Monster> SpawnGroup(MonsterDef d, Vector3 pos, Vector3 laneDir, bool playerOwned)
        {
            var list = new List<Monster>();
            int g = nextGroup++;
            int n = Mathf.Max(1, d.groupSize);
            Vector3 side = Vector3.Cross(Vector3.up, laneDir.normalized);
            for (int i = 0; i < n; i++)
            {
                float across = n == 1 ? 0f : (i - (n - 1) * 0.5f) * 0.28f;
                var m = Spawn(d, pos + side * across - laneDir.normalized * (i % 2) * 0.35f, laneDir, playerOwned);
                m.group = g;
                list.Add(m);
            }
            return list;
        }

        public static Monster Spawn(MonsterDef d, Vector3 pos, Vector3 laneDir, bool playerOwned)
        {
            var go = new GameObject("Monster_" + d.id);
            Vector3 side = Vector3.Cross(Vector3.up, laneDir.normalized) * Random.Range(-0.18f, 0.18f);
            go.transform.position = new Vector3(pos.x, 0, pos.z) + side - laneDir.normalized * Random.Range(0f, 0.3f);
            go.transform.rotation = Quaternion.LookRotation(laneDir);
            var m = go.AddComponent<Monster>();
            m.def = d;
            m.hp = d.maxHp;
            m.playerOwned = playerOwned;
            m.dir = laneDir.normalized;
            m.model = Placeholder.MonsterModel(d, go.transform).transform;
            m.model.localPosition = new Vector3(0, m.BaseY, 0);
            GameManager.I.monsters.Add(m);
            return m;
        }

        void Update()
        {
            if (Dead) return;
            var town = GameManager.I.ActiveTown;
            if (town == null) return;
            if (hold > 0f) { hold -= Time.deltaTime; Idle(); return; }
            if (pauseFor > 0f) { pauseFor -= Time.deltaTime; Idle(); return; }

            Building ahead = BuildingAhead(town);
            if (ahead != null && ahead.DistanceFrom(transform.position) <= def.attackRange + Radius)
            {
                Attack(ahead);
                return;
            }

            transform.position += dir * def.speed * Time.deltaTime;
            walkPhase += Time.deltaTime * def.speed * 6f;
            if (def.flying)
            {
                model.localPosition = new Vector3(0, BaseY + Mathf.Sin(walkPhase * 0.6f) * 0.12f, 0);
                model.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(walkPhase * 0.6f) * 8f);
            }
            else
            {
                model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.12f, 0);
                model.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(walkPhase) * 6f);
            }

            if (def.destroysRoads)
            {
                var c = town.WorldToCell(transform.position);
                var under = town.At(c.x, c.y);
                if (under != null && under.def.category == BuildingCategory.Road && !under.destroyed) under.Crush();
            }

            // Walked off the far side of town?
            Vector3 local = transform.position - town.root.transform.position;
            const float margin = 2.5f;
            if (local.x < -margin || local.z < -margin || local.x > town.size + margin || local.z > town.size + margin)
                GameManager.I.OnMonsterLeft(this);
        }

        /// <summary>First standing building in this monster's lane, in front of it (flyers ignore walls).</summary>
        Building BuildingAhead(Town town)
        {
            if (passThrough) return null;
            Vector3 p = transform.position;
            for (float step = 0f; step <= def.attackRange + Radius + 0.6f; step += 0.25f)
            {
                var c = town.WorldToCell(p + dir * step);
                var b = town.At(c.x, c.y);
                if (b == null || !b.IsTargetable) b = town.TankAt(c.x, c.y);   // tanks sit on top of roads
                if (b == null || !b.IsTargetable) continue;
                if (b.def.wall && def.flying) continue;
                return b;
            }
            return null;
        }

        void Idle()
        {
            model.localPosition = Vector3.Lerp(model.localPosition, new Vector3(0, BaseY, 0), Time.deltaTime * 5f);
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.identity, Time.deltaTime * 5f);
        }

        /// <summary>Frostbite's breath frosts over defenses around where it lands, slowing them down for a while.</summary>
        void FrostBreath(Building hit)
        {
            const float Radius = 1.8f, Seconds = 6f;
            var town = hit.town;
            if (town == null) return;
            foreach (var b in town.buildings)
                if (b.def.category == BuildingCategory.Defense && !b.def.trap && !b.destroyed &&
                    Vector3.Distance(new Vector3(b.Center.x, 0, b.Center.z), new Vector3(hit.Center.x, 0, hit.Center.z)) <= Radius + Mathf.Max(b.def.sizeX, b.def.sizeZ) * 0.5f)
                    b.Freeze(Seconds);
            for (int i = 0; i < 6; i++)
                Puff.Spawn(hit.Center + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.1f, 0.6f), Random.Range(-0.6f, 0.6f)),
                    0.2f, 0.6f, new Color(0.85f, 0.95f, 1f), 1.2f, 0.1f, 0.85f);
        }

        void Attack(Building b)
        {
            attackCd -= Time.deltaTime;
            if (attackCd <= 0f)
            {
                attackCd = def.attackRate;
                punchTime = Time.time;
                if (def.beam) Beam.Spawn(AimPoint + transform.forward * 0.2f, b.Center + Vector3.up * 0.4f, def.id == "ufo" ? new Color(0.4f, 1f, 0.5f) : def.id == "frostbite" ? new Color(0.75f, 0.95f, 1f) : new Color(1f, 0.2f, 0.15f));   // frost breath is icy white-blue
                b.TakeDamage(def.damage);
                GameManager.I.OnMonsterDealtDamage(this, def.damage);
                if (def.id == "frostbite") FrostBreath(b);
            }
            float k = Mathf.Clamp01(1f - (Time.time - punchTime) / 0.3f);
            model.localPosition = new Vector3(0, BaseY, def.beam ? 0f : k * 0.25f);
            model.localRotation = Quaternion.Euler(def.beam ? 0f : k * 20f, 0, 0);
        }

        public void TakeDamage(int dmg)
        {
            if (Dead) return;
            hp -= dmg;
            lastHit = Time.time;
            GameManager.I.AddFloat(AimPoint + Vector3.up * 0.6f, dmg.ToString(), new Color(1f, 0.95f, 0.4f));
            if (hp <= 0)
            {
                GameManager.I.OnMonsterDied(this);
                Explosion.Spawn(transform.position + Vector3.up * BaseY, 0.6f);
                Destroy(gameObject);
            }
        }
    }

    /// <summary>A short-lived glowing ray (Lizartor's death-ray eyes, the UFO's zapper).</summary>
    public class Beam : MonoBehaviour
    {
        float t;

        public static void Spawn(Vector3 from, Vector3 to, Color c)
        {
            Vector3 d = to - from;
            var go = Placeholder.Prim(PrimitiveType.Cube, null, (from + to) * 0.5f, new Vector3(0.07f, 0.07f, d.magnitude), c, "Beam");
            go.transform.rotation = Quaternion.LookRotation(d.normalized);
            go.AddComponent<Beam>();
            Explosion.Spawn(to, 0.35f);
        }

        void Update()
        {
            t += Time.deltaTime;
            float w = Mathf.Lerp(0.09f, 0f, t / 0.35f);
            var s = transform.localScale;
            transform.localScale = new Vector3(w, w, s.z);
            if (t > 0.35f) Destroy(gameObject);
        }
    }
}
