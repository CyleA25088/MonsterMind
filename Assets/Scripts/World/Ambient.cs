using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Street life, like the original: red cars fade in, drive around the roads for a while and fade out;
    /// businessmen stroll along the sidewalks. Only uses standing roads of whichever town is on screen.
    /// </summary>
    public class Ambient : MonoBehaviour
    {
        class Mover
        {
            public Transform tr;
            public Vector2Int cell;
            public Vector2Int dir;
            public float life, age;
            public float speed;
            public float offset;     // sideways from the road centre (cars drive on the right, people on the sidewalk)
            public bool person;
            public float phase;
            // businessmen only: which side of the road tile their sidewalk is on, where they're heading, and the next leg
            public Vector2Int side, nCell, nSide, nDir;
            public Vector3 target;
            public readonly List<Vector3> path = new List<Vector3>();   // extra waypoints (round a curved corner)
        }

        const float CurbOff = 0.42f;   // centre line of the sidewalk strip (matches Placeholder.Road)

        static Vector2Int Neg(Vector2Int v) { return new Vector2Int(-v.x, -v.y); }
        static int Bit(Vector2Int d) { return d.x == 1 ? 1 : d.x == -1 ? 2 : d.y == 1 ? 4 : 8; }

        /// <summary>Does road tile c have a sidewalk along its edge facing s? (same rule the road model uses)</summary>
        bool Curb(Vector2Int c, Vector2Int s)
        {
            var b = town.At(c.x, c.y);
            if (b == null || b.def.category != BuildingCategory.Road || b.destroyed || b.LooksOffline) return false;   // no street life on offline roads
            if (b.roadMask >= 0) return (b.roadMask & Bit(s)) == 0;
            return !IsRoad(c + s);
        }

        Vector3 Walk(Vector2Int c, Vector2Int s, float sOff, Vector2Int d, float dOff)
        {
            return new Vector3(c.x + 0.5f + s.x * sOff + d.x * dOff, 0.06f, c.y + 0.5f + s.y * sOff + d.y * dOff);
        }

        /// <summary>End point of the current sidewalk leg, and which leg follows. People follow the curbs all the way round a block,
        /// so they never cut through the middle of a wide (2x2) road.</summary>
        void PlanLeg(Mover m)
        {
            Vector2Int c = m.cell, s = m.side, d = m.dir, n = c + d;
            if (Curb(c, d))
            {   // outer corner: follow the rounded curb round inside this tile
                var b = town.At(c.x, c.y);
                float R = Placeholder.RoadCornerRadius(b != null ? Mathf.Max(0, b.roadMask) : 0);
                if (R <= 0f)
                {   // square corner (dead end): just turn
                    m.target = Walk(c, s, CurbOff, d, CurbOff);
                    m.nCell = c; m.nSide = d; m.nDir = Neg(s);
                    return;
                }
                float r = R - Placeholder.CurbWidth / 2f;
                Vector3 centre = Walk(c, s, 0.5f - R, d, 0.5f - R);
                m.path.Clear();
                const int seg = 6;
                for (int k = 0; k <= seg; k++)
                {
                    float a = k / (float)seg * Mathf.PI * 0.5f;
                    m.path.Add(centre + new Vector3(s.x * Mathf.Cos(a) + d.x * Mathf.Sin(a), 0, s.y * Mathf.Cos(a) + d.y * Mathf.Sin(a)) * r);
                }
                m.target = m.path[0]; m.path.RemoveAt(0);
                m.nCell = c; m.nSide = d; m.nDir = Neg(s);
            }
            else if (Curb(n, s))
            {   // sidewalk carries straight on into the next tile
                m.target = Walk(c, s, CurbOff, d, 0.5f);
                m.nCell = n; m.nSide = s; m.nDir = d;
            }
            else if (IsRoad(n) && Curb(n + s, Neg(d)))
            {   // inner corner: the road widens, follow the curb round the block's corner
                m.target = Walk(c, s, CurbOff, d, 0.5f);
                m.nCell = n + s; m.nSide = Neg(d); m.nDir = s;
            }
            else
            {   // sidewalk just ends (e.g. against the town hall): turn round
                m.target = Walk(c, s, CurbOff, d, 0.3f);
                m.nCell = c; m.nSide = s; m.nDir = Neg(d);
            }
        }

        readonly List<Mover> movers = new List<Mover>();
        Town town;
        float spawnTimer;
        static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        GameManager gm { get { return GameManager.I; } }

        bool IsRoad(Vector2Int c)
        {
            var b = town.At(c.x, c.y);
            return b != null && b.def.category == BuildingCategory.Road && !b.destroyed && !b.LooksOffline;
        }

        void Update()
        {
            if (gm == null) return;
            var active = gm.mode == GameMode.Map ? null : gm.ActiveTown;
            if (active != town) { Clear(); town = active; }
            if (town == null) return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                spawnTimer = Random.Range(1.5f, 3.5f);
                int roads = 0;
                foreach (var b in town.buildings) if (b.def.category == BuildingCategory.Road) roads++;
                int cars = 0, people = 0;
                foreach (var m in movers) if (m.person) people++; else cars++;
                // busier towns have busier streets: how many people and cars, and how often they appear, follow the
                // town's population. Cars are a lot rarer than people. No population = empty streets.
                int pop = Mathf.Max(0, town.PopulationTotal);
                int maxPeople = Mathf.Min(Mathf.Clamp(roads / 6, 1, 12), pop / 12);
                int maxCars = Mathf.Min(Mathf.Clamp(roads / 12, 1, 4), pop / 60);
                float peopleChance = Mathf.Clamp01(pop / 120f);
                float carChance = Mathf.Clamp(pop / 400f, 0f, 0.3f);
                if (cars < maxCars && Random.value < carChance) Spawn(false);
                else if (people < maxPeople && Random.value < peopleChance) Spawn(true);
            }

            for (int i = movers.Count - 1; i >= 0; i--)
                if (!Step(movers[i])) { Destroy(movers[i].tr.gameObject); movers.RemoveAt(i); }
        }

        void Clear()
        {
            foreach (var m in movers) if (m.tr != null) Destroy(m.tr.gameObject);
            movers.Clear();
        }

        void SpawnPerson()
        {
            var spots = new List<KeyValuePair<Vector2Int, Vector2Int>>();
            foreach (var b in town.buildings)
            {
                if (b.def.category != BuildingCategory.Road || b.destroyed || b.LooksOffline) continue;
                var c = new Vector2Int(b.x, b.z);
                foreach (var d in Dirs) if (Curb(c, d)) spots.Add(new KeyValuePair<Vector2Int, Vector2Int>(c, d));
            }
            if (spots.Count == 0) return;
            var spot = spots[Random.Range(0, spots.Count)];
            var side = spot.Value;
            var dir = new Vector2Int(side.y, -side.x);
            if (Random.value < 0.5f) dir = Neg(dir);

            // about half the people out walking are businessmen, half are women in dresses
            bool woman = Random.value < 0.5f;
            var go = new GameObject(woman ? "Woman" : "Businessman");
            go.transform.SetParent(town.root.transform, false);
            if (woman) Placeholder.WomanModel(go.transform, Random.Range(0, 16));
            else Placeholder.PersonModel(go.transform);
            var m = new Mover
            {
                tr = go.transform, cell = spot.Key, side = side, dir = dir,
                life = Random.Range(20f, 40f), speed = Random.Range(0.25f, 0.35f),
                person = true, phase = Random.value * 10f,
            };
            m.tr.localPosition = Walk(m.cell, side, CurbOff, dir, Random.Range(-0.3f, 0.3f));
            m.tr.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y));
            m.tr.localScale = Vector3.zero;
            PlanLeg(m);
            movers.Add(m);
        }

        bool StepPerson(Mover m)
        {
            if (!Curb(m.cell, m.side)) m.life = Mathf.Min(m.life, m.age + 0.6f);   // sidewalk smashed or paved over: fade away
            Vector3 pos = m.tr.localPosition;
            Vector3 to = m.target - pos; to.y = 0;
            float stepLen = m.speed * Time.deltaTime;
            if (to.magnitude <= stepLen)
            {
                m.tr.localPosition = m.target;
                if (m.path.Count > 0) { m.target = m.path[0]; m.path.RemoveAt(0); }
                else { m.cell = m.nCell; m.side = m.nSide; m.dir = m.nDir; PlanLeg(m); }
            }
            else
            {
                m.tr.localPosition = pos + to.normalized * stepLen;
                m.tr.localRotation = Quaternion.Slerp(m.tr.localRotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 10f);
            }
            var model = m.tr.childCount > 0 ? m.tr.GetChild(0) : null;
            if (model != null) model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin((m.age + m.phase) * 10f)) * 0.02f, 0);
            return true;
        }

        void Spawn(bool person)
        {
            if (person) { SpawnPerson(); return; }
            var roads = new List<Building>();
            foreach (var b in town.buildings) if (b.def.category == BuildingCategory.Road && !b.destroyed && !b.LooksOffline) roads.Add(b);
            if (roads.Count == 0) return;
            var start = roads[Random.Range(0, roads.Count)];
            var cell = new Vector2Int(start.x, start.z);
            var options = new List<Vector2Int>();
            foreach (var d in Dirs) if (IsRoad(cell + d)) options.Add(d);
            if (options.Count == 0) return;

            var go = new GameObject(person ? "Businessman" : "Car");
            go.transform.SetParent(town.root.transform, false);
            if (person) Placeholder.PersonModel(go.transform);
            else Placeholder.CarModel(go.transform, new Color(0.82f, 0.12f, 0.1f));
            var m = new Mover
            {
                tr = go.transform,
                cell = cell,
                dir = options[Random.Range(0, options.Count)],
                life = person ? Random.Range(20f, 40f) : Random.Range(15f, 28f),
                speed = person ? Random.Range(0.25f, 0.35f) : Random.Range(1.1f, 1.6f),
                offset = person ? (Random.value < 0.5f ? 0.42f : -0.42f) : 0f,   // cars drive down the middle (they pass through each other)
                person = person,
                phase = Random.value * 10f,
            };
            m.tr.localPosition = Center(cell) + Side(m);
            m.tr.localScale = Vector3.zero;
            movers.Add(m);
        }

        Vector3 Center(Vector2Int c) { return new Vector3(c.x + 0.5f, 0.04f, c.y + 0.5f); }

        Vector3 Side(Mover m)
        {
            Vector3 d = new Vector3(m.dir.x, 0, m.dir.y);
            return Vector3.Cross(Vector3.up, d) * m.offset;
        }

        /// <summary>Moves one car/person; false = remove it.</summary>
        bool Step(Mover m)
        {
            if (m.tr == null) return false;
            m.age += Time.deltaTime;
            // fade in / out (by scale, so it works with any material)
            float fade = Mathf.Clamp01(m.age / 0.6f) * Mathf.Clamp01((m.life - m.age) / 0.6f);
            m.tr.localScale = Vector3.one * fade;
            if (m.age >= m.life) return false;
            if (m.person) return StepPerson(m);
            if (!IsRoad(m.cell)) return false; // road got smashed under it

            Vector3 target = Center(m.cell + m.dir) + Side(m);
            Vector3 pos = m.tr.localPosition;
            Vector3 to = target - pos; to.y = 0;
            float stepLen = m.speed * Time.deltaTime;
            if (to.magnitude <= stepLen)
            {
                m.tr.localPosition = target;
                m.cell += m.dir;
                // pick the next direction: keep going, or turn; never U-turn unless it's a dead end
                var options = new List<Vector2Int>();
                foreach (var d in Dirs)
                    if (d != new Vector2Int(-m.dir.x, -m.dir.y) && IsRoad(m.cell + d)) options.Add(d);
                if (options.Count == 0) { if (IsRoad(m.cell - m.dir)) m.dir = new Vector2Int(-m.dir.x, -m.dir.y); else return false; }
                else if (options.Contains(m.dir) && Random.value < 0.65f) { /* straight on */ }
                else m.dir = options[Random.Range(0, options.Count)];
            }
            else
            {
                m.tr.localPosition = pos + to.normalized * stepLen;
                m.tr.localRotation = Quaternion.Slerp(m.tr.localRotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 10f);
            }
            if (m.person)
            {
                var model = m.tr.childCount > 0 ? m.tr.GetChild(0) : null;
                if (model != null) model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin((m.age + m.phase) * 10f)) * 0.02f, 0);
            }
            return true;
        }
    }
}
