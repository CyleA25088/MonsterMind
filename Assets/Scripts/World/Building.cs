using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    public class Building : MonoBehaviour
    {
        public Town town;
        public BuildingDef def;
        public int x, z;
        public int hp;
        public float buildRemaining;
        public float incomeTimer;
        public bool connected = true;
        public bool destroyed;
        public bool staffed = true;     // false = not enough population, building is OFFLINE
        public int roadMask = -1;

        float cooldown;
        public float lastHit = -10f;   // when it last took a hit (drives the outline + squash)
        GameObject visual;
        public GameObject Visual { get { return visual; } }
        Transform turret;
        Transform payload;   // the missile sitting in a silo: hidden while it's flying / reloading
        bool darkened;
        static readonly Dictionary<Material, Material> dimOf = new Dictionary<Material, Material>();
        static readonly Dictionary<Material, Material> litOf = new Dictionary<Material, Material>();

        public bool IsBuilt { get { return buildRemaining <= 0f; } }
        public bool IsFunctional { get { return IsBuilt && !destroyed && (def.mobile || (connected && staffed)); } }   // tanks don't need roads or workers
        public bool IsOffline { get { return IsBuilt && !destroyed && (!connected || !staffed) && def.category != BuildingCategory.Road && def.category != BuildingCategory.Decoration && !def.trap && !def.mobile; } }
        public bool IncomeReady { get { return def.incomeSeconds > 0 && IsBuilt && !destroyed && incomeTimer >= def.incomeSeconds; } }
        public bool IsTargetable { get { return !destroyed && !def.trap && def.category != BuildingCategory.Road && (def.category != BuildingCategory.Decoration || def.wall); } }

        /// <summary>0 = fine, 1 = damaged, 2 = badly damaged, 3 = destroyed.</summary>
        public int DamageStage
        {
            get
            {
                if (destroyed) return 3;
                float f = (float)hp / def.maxHp;
                return f > 0.66f ? 0 : f > 0.33f ? 1 : 2;
            }
        }
        int shownStage;
        public bool IsDamaged { get { return destroyed || hp < def.maxHp; } }
        public Vector3 Center { get { return transform.position; } }
        public float Radius { get { return Mathf.Max(def.sizeX, def.sizeZ) * 0.5f; } }

        /// <summary>Ground distance from a point to the edge of this building's footprint (0 if inside).</summary>
        public float DistanceFrom(Vector3 p)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - Center.x) - def.sizeX * 0.5f);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - Center.z) - def.sizeZ * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
        public float Cooldown { get { return Mathf.Max(0, cooldown); } }
        public bool MissileReady { get { return def.manual && IsFunctional && cooldown <= 0f; } }

        public int RepairCost
        {
            get
            {
                if (!IsDamaged) return 0;
                float frac = destroyed ? 1f : 1f - (float)hp / def.maxHp;
                // Rebuilding is cheap (a tenth of the price for a full rebuild) and earns XP.
                int baseCost = def.costCoins > 0 ? def.costCoins / 10 : def.costBucks > 0 ? def.costBucks * 25 : 60;
                return Mathf.Max(2, Mathf.RoundToInt(baseCost * frac));
            }
        }

        public void Init(Town t, BuildingDef d, int cx, int cz, bool instant)
        {
            town = t; def = d; x = cx; z = cz;
            hp = d.maxHp;
            buildRemaining = instant ? 0f : d.buildSeconds;
            transform.position = t.CellToWorld(cx, cz, d);
            RefreshVisual();
        }

        /// <summary>XP earned for repairing: more for bigger jobs.</summary>
        public int RepairXp
        {
            get
            {
                if (!IsDamaged) return 0;
                float frac = destroyed ? 1f : 1f - (float)hp / def.maxHp;
                return Mathf.Max(1, Mathf.RoundToInt((2 + def.maxHp / 40f) * frac));
            }
        }

        public void RefreshVisual()
        {
            if (visual != null) Destroy(visual);
            turret = null;
            payload = null;
            darkened = false;
            shownStage = DamageStage;
            if (destroyed) visual = Placeholder.Ruin(def, transform, Mathf.Max(0, roadMask));
            else if (!IsBuilt) visual = Placeholder.Scaffold(def, transform);
            else
            {
                bool showDamage = shownStage > 0 && def.category != BuildingCategory.Road && !def.trap;
                visual = showDamage
                    ? Placeholder.Damaged(def, transform, Mathf.Max(0, roadMask), shownStage)
                    : Placeholder.BuildingModel(def, transform, Mathf.Max(0, roadMask));
                turret = visual.transform.Find("Turret");
                payload = visual.transform.Find("Payload");
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            float sim = Time.deltaTime * gm.SimSpeed;

            if (!IsBuilt)
            {
                buildRemaining -= sim;
                if (buildRemaining <= 0f)
                {
                    buildRemaining = 0f;
                    RefreshVisual();
                    town.RecomputeStaffing();
                    gm.OnBuildingFinished(this);
                }
                return;
            }
            if (destroyed) return;
            UpdateLook();

            if (town.isHome && def.incomeSeconds > 0 && IsFunctional && incomeTimer < def.incomeSeconds)
                incomeTimer = Mathf.Min(def.incomeSeconds, incomeTimer + sim);

            if (def.trap) { CheckTrap(gm); return; }

            FrostEffect();
            if (def.mobile) Drive();

            if (def.category == BuildingCategory.Defense)
            {
                cooldown -= Time.deltaTime * SlowFactor;   // frozen by Frostbite: reloads much slower
                if (!def.manual && IsFunctional) AutoFire(gm);
                if (payload != null) payload.gameObject.SetActive(cooldown <= 0f);   // empty pit until the next missile is ready
            }

            // Little squash when hit.
            if (visual != null)
            {
                float k = Mathf.Clamp01(1f - (Time.time - lastHit) / 0.25f);
                visual.transform.localScale = new Vector3(1f + 0.06f * k, 1f - 0.1f * k, 1f + 0.06f * k);
            }
        }

        // ---------- tank driving ----------
        // Sits still until monsters show up, then path-finds over empty ground and roads (compass directions only,
        // slow 90-degree turns) to the nearest spot where the monster is in range - or as close as it can get if
        // it's boxed in - and shoots from there.
        enum DriveState { Pause, Turn, Roll }
        DriveState driveState = DriveState.Pause;
        float driveTimer = 1f, yaw, targetYaw, nextStuckLog;
        Vector2Int heading = new Vector2Int(0, 1);
        Vector3 rollTo;
        const float TurnSpeed = 70f, RollSpeed = 0.7f;

        static float YawOf(Vector2Int h) { return Mathf.Atan2(h.x, h.y) * Mathf.Rad2Deg; }

        /// <summary>Tanks: the direction they face (saved with an enemy town so they come back the same way round).</summary>
        public float TankYaw
        {
            get { return yaw; }
            set
            {
                yaw = targetYaw = value;
                float r = value * Mathf.Deg2Rad;
                heading = new Vector2Int(Mathf.RoundToInt(Mathf.Sin(r)), Mathf.RoundToInt(Mathf.Cos(r)));
                if (heading == Vector2Int.zero) heading = new Vector2Int(0, 1);
                if (visual != null) visual.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            }
        }

        bool FreeCell(Vector2Int c) { return town.Drivable(c.x, c.y, this); }

        static readonly Vector2Int[] Compass = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        /// <summary>
        /// Breadth-first search over every cell the tank can reach (ground and roads). Goal: the nearest reachable cell
        /// from which the monster is in range; if none, the reachable cell closest to the monster. Returns the first
        /// step of the route, or false if the tank is already standing on the best spot (stuck as close as it gets).
        /// </summary>
        bool NextStepTowards(Vector3 worldTarget, out Vector2Int step)
        {
            step = Vector2Int.zero;
            int n = town.size;
            var cameFrom = new Vector2Int[n, n];
            var seen = new bool[n, n];
            var queue = new Queue<Vector2Int>();
            var start = new Vector2Int(x, z);
            seen[start.x, start.y] = true;
            queue.Enqueue(start);
            Vector3 origin = town.root.transform.position;
            Vector2 tgt = new Vector2(worldTarget.x - origin.x, worldTarget.z - origin.z);
            float reach = def.range * 0.8f;
            Vector2Int goal = start, inRange = new Vector2Int(-1, -1);
            float bestDist = Vector2.Distance(new Vector2(start.x + 0.5f, start.y + 0.5f), tgt);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                float d = Vector2.Distance(new Vector2(c.x + 0.5f, c.y + 0.5f), tgt);
                if (d <= reach) { inRange = c; break; }            // BFS order = fewest moves
                if (d < bestDist - 0.01f) { bestDist = d; goal = c; }
                foreach (var dir in Compass)
                {
                    var nb = c + dir;
                    if (!town.InBounds(nb.x, nb.y) || seen[nb.x, nb.y] || !FreeCell(nb)) continue;
                    seen[nb.x, nb.y] = true;
                    cameFrom[nb.x, nb.y] = c;
                    queue.Enqueue(nb);
                }
            }
            if (inRange.x >= 0) goal = inRange;
            if (goal == start) return false;

            // Several routes are often equally short. Pick the first step that (1) is still on a shortest route,
            // (2) goes along the axis with the LONGER distance left to cover, and (3) on a tie keeps the current
            // heading - so the tank drives long straight legs instead of zig-zagging and re-turning every tile.
            var distG = new int[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) distG[i, j] = -1;
            var q2 = new Queue<Vector2Int>();
            distG[goal.x, goal.y] = 0;
            q2.Enqueue(goal);
            while (q2.Count > 0)
            {
                var c = q2.Dequeue();
                if (c == start) break;
                foreach (var dir in Compass)
                {
                    var nb = c + dir;
                    if (!town.InBounds(nb.x, nb.y) || distG[nb.x, nb.y] >= 0) continue;
                    if (nb != start && !FreeCell(nb)) continue;
                    distG[nb.x, nb.y] = distG[c.x, c.y] + 1;
                    q2.Enqueue(nb);
                }
            }
            int here = distG[start.x, start.y];
            Vector2Int left = goal - start;
            Vector2Int best = Vector2Int.zero;
            float bestScore = float.MinValue;
            foreach (var dir in Compass)
            {
                var nb = start + dir;
                if (!town.InBounds(nb.x, nb.y) || !FreeCell(nb)) continue;
                if (here >= 0 && distG[nb.x, nb.y] != here - 1) continue;          // must stay on a shortest route
                float along = dir.x != 0 ? Mathf.Abs(left.x) : Mathf.Abs(left.y);   // how far there is to go this way
                float score = along * 10f + (dir == heading ? 1f : 0f);
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            if (best == Vector2Int.zero)
            {
                // fallback: first step of the BFS route
                var cur = goal;
                while (cameFrom[cur.x, cur.y] != start) cur = cameFrom[cur.x, cur.y];
                best = cur - start;
            }
            step = best;
            return true;
        }

        void Drive()
        {
            if (GameManager.I.build != null && GameManager.I.build.moving == this) { driveState = DriveState.Pause; driveTimer = 1f; return; }
            switch (driveState)
            {
                case DriveState.Pause:
                {
                    driveTimer -= Time.deltaTime;
                    if (driveTimer > 0f) break;
                    driveTimer = 0.25f;
                    // no Town Hall (wrecked or missing): the tank stays parked where it is
                    if (town.townHall == null || town.townHall.destroyed) break;
                    // only moves to chase monsters: sit still if there are none
                    Monster target = null;
                    float best = float.MaxValue;
                    foreach (var m in GameManager.I.monsters)
                    {
                        if (m == null || m.Dead || m.Waiting) continue;
                        float dist = Vector3.Distance(Flat(m.transform.position), Flat(Center));
                        if (dist < best) { best = dist; target = m; }
                    }
                    // nothing to chase, already in range, or the monster's still too far off to bother (more than 1.5x range)
                    // (measured edge to edge in cells, so a monster standing next to a big building still counts)
                    if (target == null || best <= def.range * 0.8f || best > def.range * 1.5f + 0.5f) break;
                    Vector2Int step;
                    if (!NextStepTowards(target.transform.position, out step))
                    {
                        // a monster's in reach but there's no free cell that gets closer: say why in the Console
                        if (Time.time > nextStuckLog)
                        {
                            nextStuckLog = Time.time + 5f;
                            Debug.Log("[Tank] at cell (" + x + "," + z + ") sees " + target.def.name + " " + best.ToString("0.0") +
                                      " away but every way closer is blocked (buildings all round?).");
                        }
                        break;
                    }
                    if (step == heading) { StartRoll(); break; }
                    heading = step;                     // turn slowly to face the new direction, then roll
                    targetYaw = YawOf(heading);
                    driveState = DriveState.Turn;
                    break;
                }

                case DriveState.Turn:
                    yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, TurnSpeed * Time.deltaTime * SlowFactor);
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 0.5f)
                    {
                        yaw = targetYaw;
                        if (FreeCell(new Vector2Int(x, z) + heading)) StartRoll();
                        else { driveState = DriveState.Pause; driveTimer = Random.Range(0.3f, 0.8f); }
                    }
                    break;

                case DriveState.Roll:
                    transform.position = Vector3.MoveTowards(transform.position, rollTo, RollSpeed * Time.deltaTime * SlowFactor);
                    if ((transform.position - rollTo).sqrMagnitude < 0.0001f)
                    {
                        transform.position = rollTo;
                        driveState = DriveState.Pause;
                        driveTimer = 0.05f;
                    }
                    break;
            }
            if (visual != null) visual.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        void StartRoll()
        {
            var next = new Vector2Int(x, z) + heading;
            if (!FreeCell(next)) { driveState = DriveState.Pause; driveTimer = 0.5f; return; }
            town.Relocate(this, next.x, next.y);   // claim the cell first so nothing else gets placed there
            rollTo = town.CellToWorld(next.x, next.y, def);
            driveState = DriveState.Roll;
        }

        // ---------- frost (Frostbite's breath) ----------
        /// <summary>Frozen defenses reload (and tanks drive) at 40% speed until the frost wears off.</summary>
        public float frozenUntil;
        float frostPuff;
        public bool Frozen { get { return Time.time < frozenUntil; } }
        float SlowFactor { get { return Frozen ? 0.4f : 1f; } }

        public void Freeze(float seconds)
        {
            if (destroyed) return;
            frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
        }

        void FrostEffect()
        {
            if (!Frozen || destroyed) return;
            frostPuff -= Time.deltaTime;
            if (frostPuff > 0f) return;
            frostPuff = 0.35f;
            Vector3 o = new Vector3(Random.Range(-0.3f, 0.3f) * def.sizeX, Random.Range(0.1f, Mathf.Max(0.3f, def.height)), Random.Range(-0.3f, 0.3f) * def.sizeZ);
            Puff.Spawn(Center + o, 0.12f, 0.35f, new Color(0.8f, 0.93f, 1f), 0.9f, 0.15f, 0.8f);
        }

        void AutoFire(GameManager gm)
        {
            Monster best = null;
            float bestD = def.range;
            foreach (var m in gm.monsters)
            {
                if (m == null || m.Dead || m.Waiting) continue;
                float d = Vector3.Distance(Flat(m.transform.position), Flat(Center));
                if (d <= bestD) { bestD = d; best = m; }
            }
            if (turret != null && best != null)
            {
                Vector3 dir = Flat(best.transform.position) - Flat(turret.position);
                if (dir.sqrMagnitude > 0.001f) turret.rotation = Quaternion.LookRotation(dir);
            }
            if (cooldown > 0f || best == null) return;
            cooldown = def.reload;
            Vector3 muzzle = turret != null ? turret.position + turret.forward * 0.5f + Vector3.up * 0.2f : Center + Vector3.up * 0.5f;
            switch (def.shot)
            {
                case "fire":
                    // a burst of flame that hits every monster in reach
                    foreach (var m in new List<Monster>(gm.monsters))
                        if (m != null && !m.Dead && !m.Waiting && DistanceFrom(m.transform.position) <= def.range) m.TakeDamage(def.damage);
                    for (int i = 0; i < 10; i++)
                    {
                        Vector3 o = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)) * (def.range * 0.8f + def.sizeX * 0.5f);
                        Puff.Spawn(Center + o + Vector3.up * 0.2f, 0.2f, 0.55f, Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.85f, 0.2f), Random.value), Random.Range(0.35f, 0.6f), 0.8f, 0.9f);
                    }
                    break;
                case "beam":
                    Beam.Spawn(muzzle, best.AimPoint, def.id == "ionray" ? new Color(0.35f, 0.85f, 1f) : def.id == "tesla_coil" ? new Color(0.9f, 0.95f, 1f) : new Color(0.85f, 0.45f, 1f));
                    best.TakeDamage(def.damage);
                    break;
                case "rocket":
                    Projectile.FireAt(muzzle, best, def.damage, 0.14f, new Color(0.9f, 0.9f, 0.88f), 7f);
                    Puff.Spawn(muzzle, 0.12f, 0.4f, new Color(0.8f, 0.8f, 0.78f), 0.6f, 0.3f, 0.7f);
                    break;
                case "shell":
                    Projectile.FireAt(muzzle, best, def.damage, 0.11f, new Color(0.15f, 0.15f, 0.15f), 10f);
                    Puff.Spawn(muzzle, 0.1f, 0.35f, new Color(0.85f, 0.85f, 0.82f), 0.5f, 0.3f, 0.7f);
                    break;
                default:
                    Projectile.FireAt(muzzle, best, def.damage, 0.07f);
                    break;
            }
        }

        /// <summary>Basic Bomb: blows up when a monster gets close and hurts every monster in the blast (never buildings).</summary>
        void CheckTrap(GameManager gm)
        {
            bool trigger = false;
            foreach (var m in gm.monsters)
                if (m != null && !m.Dead && !m.Waiting && (!def.airOnly || m.def.flying) && DistanceFrom(m.transform.position) <= def.range) { trigger = true; break; }
            if (!trigger) return;

            Explosion.Spawn(Center + (def.airOnly ? Vector3.up * 0.9f : Vector3.zero), def.splashRadius);
            foreach (var m in new List<Monster>(gm.monsters))
                if (m != null && !m.Dead && !m.Waiting && (!def.airOnly || m.def.flying) && Vector3.Distance(Flat(m.transform.position), Flat(Center)) <= def.splashRadius)
                    m.TakeDamage(def.damage);
            if (gm.selected == this) gm.selected = null;
            town.Remove(this);
        }

        /// <summary>Destructoids flatten roads they walk over.</summary>
        public void Crush()
        {
            if (destroyed || def.category != BuildingCategory.Road) return;
            SetDestroyed(true, true);
        }

        public bool LaunchMissile(Vector3 point)
        {
            if (!MissileReady) return false;
            cooldown = def.reload;
            Projectile.Missile(Center + Vector3.up * 1.2f, point, def.damage, def.splashRadius);
            return true;
        }

        public void TakeDamage(int dmg)
        {
            if (destroyed || !IsTargetable) return;
            hp -= dmg;
            lastHit = Time.time;
            GameManager.I.AddFloat(Center + Vector3.up * (def.height + 0.6f), dmg.ToString(), new Color(1f, 0.3f, 0.2f));
            if (hp <= 0) SetDestroyed(true, true);
            else if (DamageStage != shownStage) RefreshVisual();   // crumbles in stages
        }

        public void SetDestroyed(bool value, bool notify)
        {
            destroyed = value;
            if (value) { hp = 0; incomeTimer = 0; }
            if (def.mobile) { transform.position = town.CellToWorld(x, z, def); driveState = DriveState.Pause; driveTimer = 1f; }   // a tank wrecked mid-roll settles on its cell
            RefreshVisual();
            town.RecomputeRoads();
            if (value && notify) GameManager.I.OnBuildingDestroyed(this);
        }

        public void Repair()
        {
            hp = def.maxHp;
            if (destroyed) SetDestroyed(false, false);
            else RefreshVisual();
        }

        /// <summary>Offline buildings (no road / no workers / Town Hall down) are drawn dark, like the original.</summary>
        /// <summary>Drawn dark: offline buildings, and roads that aren't linked to a standing Town Hall.</summary>
        public bool LooksOffline
        {
            get
            {
                if (def.category == BuildingCategory.Road) return IsBuilt && !destroyed && !connected;
                return IsOffline;
            }
        }

        void UpdateLook()
        {
            bool want = LooksOffline;
            if (want == darkened || visual == null) return;
            darkened = want;
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name == "Outline" || r.gameObject.name == "Ghost") continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (want)
                    {
                        Material d;
                        if (!dimOf.TryGetValue(m, out d) || d == null)
                        {
                            d = new Material(m) { color = Color.Lerp(m.color, new Color(0.12f, 0.12f, 0.14f), 0.72f) };
                            dimOf[m] = d; litOf[d] = m;
                        }
                        mats[i] = d;
                    }
                    else
                    {
                        Material lit;
                        if (litOf.TryGetValue(m, out lit) && lit != null) mats[i] = lit;
                    }
                }
                r.sharedMaterials = mats;
            }
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0, v.z); }
    }
}
