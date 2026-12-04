using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Brains for the monsters that raid your town. Each raid picks an objective (Town Hall, defenses, homes or money),
    /// then every monster picks a target for that objective and the cheapest straight lane to it.
    /// A lane's cost = what's in the way (buildings/walls to smash, bombs) + how long it spends inside gun range.
    /// </summary>
    public static class RaidPlanner
    {
        public enum Plan { TownHall, Defenses, Homes, Money }

        public struct Lane
        {
            public Vector3 spawn;     // world position just outside the town
            public Vector3 dir;       // walking direction
            public Building target;
            public float cost;
        }

        public static string Describe(Plan p)
        {
            switch (p)
            {
                case Plan.TownHall: return "They're going for the Town Hall!";
                case Plan.Defenses: return "They're after our defenses!";
                case Plan.Homes: return "They're heading for our homes!";
                default: return "They're after our money!";
            }
        }

        /// <summary>Weighted choice, skipping objectives the town doesn't have.</summary>
        public static Plan PickPlan(Town t)
        {
            var weights = new Dictionary<Plan, float>
            {
                { Plan.TownHall, 0.35f }, { Plan.Defenses, 0.3f }, { Plan.Homes, 0.25f }, { Plan.Money, 0.1f },
            };
            float total = 0f;
            foreach (var kv in new List<KeyValuePair<Plan, float>>(weights))
                if (Targets(t, kv.Key).Count == 0) weights[kv.Key] = 0f;
            foreach (var w in weights.Values) total += w;
            if (total <= 0f) return Plan.TownHall;
            float r = Random.value * total;
            foreach (var kv in weights)
            {
                r -= kv.Value;
                if (r <= 0f && kv.Value > 0f) return kv.Key;
            }
            return Plan.TownHall;
        }

        public static List<Building> Targets(Town t, Plan p)
        {
            var list = new List<Building>();
            foreach (var b in t.buildings)
            {
                if (!b.IsTargetable || b.def.wall || b.def.mobile) continue;   // tanks roam (often out in the open): never a raid target
                switch (p)
                {
                    case Plan.TownHall: if (b == t.townHall) list.Add(b); break;
                    case Plan.Defenses: if (b.def.category == BuildingCategory.Defense) list.Add(b); break;
                    case Plan.Homes: if (b.def.category == BuildingCategory.Residential) list.Add(b); break;
                    case Plan.Money: if (b.def.category == BuildingCategory.Commercial) list.Add(b); break;
                }
            }
            return list;
        }

        /// <summary>Picks a target for this monster and one of the cheapest lanes to it.</summary>
        public static bool Choose(Town t, Plan plan, MonsterDef m, out Lane lane) { return Choose(t, plan, m, out lane, null); }

        /// <summary>As above, but lanes already taken by earlier raiders (counts in <paramref name="used"/>) cost more,
        /// so a big raid spreads out over many lanes instead of stacking every monster on the same spot.</summary>
        public static bool Choose(Town t, Plan plan, MonsterDef m, out Lane lane, Dictionary<Vector3, int> used)
        {
            lane = default(Lane);
            var targets = Targets(t, plan);
            if (targets.Count == 0) targets = Targets(t, Plan.TownHall);
            if (targets.Count == 0) return false;

            var all = new List<Lane>();
            foreach (var target in targets) all.AddRange(LanesTo(t, target, m));
            if (all.Count == 0) return false;
            if (used != null)
                for (int i = 0; i < all.Count; i++)
                {
                    int n;
                    if (used.TryGetValue(Key(all[i].spawn), out n)) { var l = all[i]; l.cost += n * 40f; all[i] = l; }
                }
            all.Sort((a, b) => a.cost.CompareTo(b.cost));
            // one of the best few, so raids aren't perfectly predictable
            int pick = Random.Range(0, Mathf.Min(3, all.Count));
            lane = all[pick];
            if (used != null)
            {
                int n; used.TryGetValue(Key(lane.spawn), out n);
                used[Key(lane.spawn)] = n + 1;
            }
            return true;
        }

        static Vector3 Key(Vector3 p) { return new Vector3(Mathf.Round(p.x * 2f) / 2f, 0, Mathf.Round(p.z * 2f) / 2f); }

        static IEnumerable<Lane> LanesTo(Town t, Building target, MonsterDef m)
        {
            var origin = t.root.transform.position;
            // Monsters start on the nearest land you haven't bought yet (one cell outside your area), or just outside
            // the map if you've bought all of it.
            int lo = t.areaMin - 1, hi = t.areaMax + 1;
            for (int x = target.x; x < target.x + target.def.sizeX; x++)
            {
                yield return Score(t, target, m, new Vector2Int(x, lo), new Vector2Int(0, 1), origin);          // from the -Z side
                yield return Score(t, target, m, new Vector2Int(x, hi), new Vector2Int(0, -1), origin);         // from the +Z side
            }
            for (int z = target.z; z < target.z + target.def.sizeZ; z++)
            {
                yield return Score(t, target, m, new Vector2Int(lo, z), new Vector2Int(1, 0), origin);          // from the -X side
                yield return Score(t, target, m, new Vector2Int(hi, z), new Vector2Int(-1, 0), origin);         // from the +X side
            }
        }

        static Lane Score(Town t, Building target, MonsterDef m, Vector2Int start, Vector2Int step, Vector3 origin)
        {
            float cost = 0f;
            float dps = m.damage / Mathf.Max(0.1f, m.attackRate);
            float hpLeft = m.maxHp;
            var seen = new HashSet<Building>();
            var cell = start;
            int cells = 0;
            for (int guard = 0; guard < t.size + 2; guard++)
            {
                cell += step;
                cells++;
                var b = t.At(cell.x, cell.y);
                if (b == target) break;
                if (b == null || seen.Contains(b)) continue;
                seen.Add(b);
                if (b.def.trap)
                {
                    cost += 300f;
                    hpLeft -= b.def.damage;          // a bomb on the path could kill it outright
                    continue;
                }
                if (!b.IsTargetable || (b.def.wall && m.flying)) continue;
                cost += b.hp;                        // has to smash its way through
                cells += Mathf.CeilToInt(b.hp / Mathf.Max(1f, dps) * m.speed); // standing still while it smashes = more time under fire
            }

            // time spent inside the range of working guns on the way in
            float incoming = 0f;
            foreach (var d in t.buildings)
            {
                if (d.def.category != BuildingCategory.Defense || d.def.manual || d.def.trap || !d.IsFunctional) continue;
                float gunDps = d.def.damage / Mathf.Max(0.1f, d.def.reload);
                int inRange = 0;
                var c = start;
                for (int i = 0; i < cells; i++)
                {
                    c += step;
                    Vector3 p = new Vector3(c.x + 0.5f, 0, c.y + 0.5f);
                    if (Vector3.Distance(p, new Vector3(d.Center.x - origin.x, 0, d.Center.z - origin.z)) <= d.def.range) inRange++;
                }
                incoming += gunDps * inRange / Mathf.Max(0.2f, m.speed);
            }
            hpLeft -= incoming;
            cost += incoming * 3f;
            if (hpLeft <= 0f) cost += 2000f;          // likely dies before arriving
            cost *= Random.Range(0.9f, 1.1f);

            var spawnCell = start;                    // the first cell outside your land
            return new Lane
            {
                spawn = origin + new Vector3(spawnCell.x + 0.5f, 0, spawnCell.y + 0.5f),
                dir = new Vector3(step.x, 0, step.y),
                target = target,
                cost = cost,
            };
        }
    }
}
