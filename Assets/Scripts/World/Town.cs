using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// A grid of cells holding buildings. Used for both the player's home town and generated enemy towns.
    /// Cell (x,z) covers world-space [x, x+1) x [z, z+1) relative to the town root.
    /// </summary>
    public class Town
    {
        public readonly string name;
        public readonly int size;
        public readonly bool isHome;
        public readonly GameObject root;
        public readonly List<Building> buildings = new List<Building>();
        public Building townHall;

        readonly Building[,] cells;
        readonly HashSet<Vector2Int> connectedRoads = new HashSet<Vector2Int>();

        public Town(string name, int size, bool isHome)
        {
            this.name = name;
            this.size = size;
            this.isHome = isHome;
            cells = new Building[size, size];
            root = new GameObject("Town_" + name);

            var ground = Placeholder.Prim(PrimitiveType.Cube, root.transform, new Vector3(size * 0.5f, -0.05f, size * 0.5f),
                new Vector3(size, 0.1f, size), isHome ? Outskirts : Placeholder.Grass, "Ground");
            ground.transform.SetAsFirstSibling();
            areaMin = 0; areaMax = size - 1;
            if (isHome) BuildAreaGround();
            SetSign(isHome ? "Blowout" : name, false);
        }

        // ---------- buildable land (home only) ----------
        // You can only build inside [areaMin, areaMax] (inclusive cells). The rest of the grid is darker "outskirts";
        // clicking it offers to buy more land (2 more cells on every side).
        public static readonly Color Outskirts = new Color(0.33f, 0.44f, 0.22f);
        public int areaMin, areaMax;
        public int AreaSize { get { return areaMax - areaMin + 1; } }
        GameObject areaGround;

        public bool InArea(int x, int z) { return x >= areaMin && z >= areaMin && x <= areaMax && z <= areaMax; }

        /// <summary>Sets the buildable square (centred on the grid) and redraws the lighter ground and the sign.</summary>
        public void SetArea(int areaSize)
        {
            areaSize = Mathf.Clamp(areaSize, 4, size);
            areaMin = (size - areaSize) / 2;
            areaMax = areaMin + areaSize - 1;
            if (isHome) BuildAreaGround();
            SetSign(signText ?? (isHome ? "Blowout" : name), false);
        }

        void BuildAreaGround()
        {
            if (areaGround != null) Object.Destroy(areaGround);
            int n = AreaSize;
            areaGround = Placeholder.Prim(PrimitiveType.Cube, root.transform, new Vector3(areaMin + n * 0.5f, -0.04f, areaMin + n * 0.5f),
                new Vector3(n, 0.1f, n), Placeholder.Grass, "BuildableGround");
            areaGround.transform.SetSiblingIndex(1);
        }

        GameObject sign;
        public string signText;

        /// <summary>Rebuilds the big letters on the hill (caret = blinking cursor while you type).</summary>
        public void SetSign(string text, bool caret)
        {
            if (sign != null) Object.Destroy(sign);
            signText = text;
            // centred, standing beyond the far (+Z) edge of the whole grid, so it's never on land you could buy
            sign = Placeholder.TownSign(root.transform, text, size * 0.5f, size, caret);
        }

        /// <summary>Is this ground point on/behind the sign letters (click to edit)?</summary>
        public bool PointOnSign(Vector3 world)
        {
            Vector3 l = world - root.transform.position;
            float half = Mathf.Max(3, (signText ?? "").Length) * Placeholder.SignSpacing * 0.5f + 1.5f;
            float cx = size * 0.5f, edge = size;
            return l.z > edge + 0.6f && l.z < edge + 7f && l.x > cx - half && l.x < cx + half;
        }

        public bool InBounds(int x, int z) { return x >= 0 && z >= 0 && x < size && z < size; }

        public Building At(int x, int z) { return InBounds(x, z) ? cells[x, z] : null; }

        public Vector3 CellToWorld(int x, int z, BuildingDef d)
        {
            return root.transform.position + new Vector3(x + d.sizeX * 0.5f, 0, z + d.sizeZ * 0.5f);
        }

        public Vector2Int WorldToCell(Vector3 w)
        {
            Vector3 l = w - root.transform.position;
            return new Vector2Int(Mathf.FloorToInt(l.x), Mathf.FloorToInt(l.z));
        }

        // ---------- tanks ----------
        // Tanks drive over roads, so they don't take a slot in the cell grid; they live in this list instead and
        // simply block other tanks (and new buildings) from their cell.
        public readonly List<Building> tanks = new List<Building>();

        public Building TankAt(int x, int z, Building ignore = null)
        {
            foreach (var t in tanks) if (t != ignore && t.x == x && t.z == z) return t;
            return null;
        }

        /// <summary>Can a tank be on / drive into this cell? Empty ground or road, inside your land, no other tank.</summary>
        public bool Drivable(int x, int z, Building self = null)
        {
            if (!InBounds(x, z)) return false;
            if (isHome && !InArea(x, z)) return false;
            var b = cells[x, z];
            if (b != null && b.def.category != BuildingCategory.Road) return false;
            return TankAt(x, z, self) == null;
        }

        public bool CanPlace(BuildingDef d, int x, int z, Building ignore = null)
        {
            if (d.mobile) return Drivable(x, z, ignore);
            for (int i = 0; i < d.sizeX; i++)
                for (int j = 0; j < d.sizeZ; j++)
                {
                    if (!InBounds(x + i, z + j)) return false;
                    if (isHome && !InArea(x + i, z + j)) return false;   // outside the land you own
                    var b = cells[x + i, z + j];
                    if (b != null && b != ignore) return false;
                    if (d.category != BuildingCategory.Road && TankAt(x + i, z + j, ignore) != null) return false;   // can't build on a tank (roads can go under one)
                }
            return true;
        }

        public Building Place(BuildingDef d, int x, int z, bool instant)
        {
            if (!CanPlace(d, x, z)) return null;
            var go = new GameObject(d.name);
            go.transform.SetParent(root.transform, false);
            var b = go.AddComponent<Building>();
            b.Init(this, d, x, z, instant);
            if (d.mobile) tanks.Add(b);
            else
                for (int i = 0; i < d.sizeX; i++)
                    for (int j = 0; j < d.sizeZ; j++)
                        cells[x + i, z + j] = b;
            buildings.Add(b);
            if (d.id == "town_hall") townHall = b;
            RecomputeRoads();
            return b;
        }

        public void Remove(Building b)
        {
            for (int i = 0; i < b.def.sizeX; i++)
                for (int j = 0; j < b.def.sizeZ; j++)
                    if (InBounds(b.x + i, b.z + j) && cells[b.x + i, b.z + j] == b) cells[b.x + i, b.z + j] = null;
            buildings.Remove(b);
            tanks.Remove(b);
            if (b == townHall) townHall = null;
            Object.Destroy(b.gameObject);
            RecomputeRoads();
        }

        /// <summary>Moves a building's grid claim only (no snapping, no road recompute) - used by tanks driving cell to cell.</summary>
        public void Relocate(Building b, int nx, int nz)
        {
            if (b.def.mobile) { b.x = nx; b.z = nz; return; }
            for (int i = 0; i < b.def.sizeX; i++)
                for (int j = 0; j < b.def.sizeZ; j++)
                    if (InBounds(b.x + i, b.z + j) && cells[b.x + i, b.z + j] == b) cells[b.x + i, b.z + j] = null;
            b.x = nx; b.z = nz;
            for (int i = 0; i < b.def.sizeX; i++)
                for (int j = 0; j < b.def.sizeZ; j++)
                    cells[nx + i, nz + j] = b;
        }

        public void Move(Building b, int nx, int nz)
        {
            if (b.def.mobile) { b.x = nx; b.z = nz; b.transform.position = CellToWorld(nx, nz, b.def); return; }
            for (int i = 0; i < b.def.sizeX; i++)
                for (int j = 0; j < b.def.sizeZ; j++)
                    cells[b.x + i, b.z + j] = null;
            b.x = nx; b.z = nz;
            for (int i = 0; i < b.def.sizeX; i++)
                for (int j = 0; j < b.def.sizeZ; j++)
                    cells[nx + i, nz + j] = b;
            b.transform.position = CellToWorld(nx, nz, b.def);
            RecomputeRoads();
        }

        static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        bool IsWall(int x, int z)
        {
            var b = At(x, z);
            return b != null && b.def.wall && !b.destroyed;
        }

        bool RoadShape(int x, int z)
        {
            var b = At(x, z);
            return b != null && b.def.category == BuildingCategory.Road;
        }

        bool IsRoad(int x, int z)
        {
            var b = At(x, z);
            return b != null && b.def.category == BuildingCategory.Road && !b.destroyed;
        }

        /// <summary>Flood-fills roads touching the town hall. A building is "connected" if any road next to it is in that set.</summary>
        public void RecomputeRoads()
        {
            connectedRoads.Clear();
            var queue = new Queue<Vector2Int>();
            if (townHall != null && !townHall.destroyed)
                foreach (var n in Neighbours(townHall))
                    if (IsRoad(n.x, n.y) && connectedRoads.Add(n)) queue.Enqueue(n);

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (IsRoad(n.x, n.y) && connectedRoads.Add(n)) queue.Enqueue(n);
                }
            }

            foreach (var b in buildings)
            {
                if (b.def.category == BuildingCategory.Road)
                {
                    b.connected = connectedRoads.Contains(new Vector2Int(b.x, b.z));
                    // the road SHAPE counts wrecked roads too, so a smashed tile doesn't reshape its neighbours
                    int mask = (RoadShape(b.x + 1, b.z) ? 1 : 0) | (RoadShape(b.x - 1, b.z) ? 2 : 0) | (RoadShape(b.x, b.z + 1) ? 4 : 0) | (RoadShape(b.x, b.z - 1) ? 8 : 0)
                             // diagonals (for rounded sidewalk corners): 16 = +X+Z, 32 = -X+Z, 64 = -X-Z, 128 = +X-Z
                             | (RoadShape(b.x + 1, b.z + 1) ? 16 : 0) | (RoadShape(b.x - 1, b.z + 1) ? 32 : 0)
                             | (RoadShape(b.x - 1, b.z - 1) ? 64 : 0) | (RoadShape(b.x + 1, b.z - 1) ? 128 : 0);
                    if (mask != b.roadMask) { b.roadMask = mask; b.RefreshVisual(); }
                }
                else if (b.def.category == BuildingCategory.Special || b.def.category == BuildingCategory.Decoration || b.def.trap)
                {
                    b.connected = true;
                    if (b.def.wall)
                    {
                        // sandbags join up with neighbouring sandbags, like roads
                        int mask = (IsWall(b.x + 1, b.z) ? 1 : 0) | (IsWall(b.x - 1, b.z) ? 2 : 0) | (IsWall(b.x, b.z + 1) ? 4 : 0) | (IsWall(b.x, b.z - 1) ? 8 : 0);
                        if (mask != b.roadMask && !b.destroyed) { b.roadMask = mask; b.RefreshVisual(); }
                    }
                }
                else
                {
                    bool ok = false;
                    bool hallUp = townHall != null && !townHall.destroyed;
                    foreach (var n in Neighbours(b))
                        if (connectedRoads.Contains(n) || (hallUp && At(n.x, n.y) == townHall)) { ok = true; break; }
                    b.connected = ok;
                }
            }
            RecomputeStaffing();
        }

        /// <summary>Cells orthogonally adjacent to a building's footprint.</summary>
        public IEnumerable<Vector2Int> Neighbours(Building b)
        {
            for (int i = 0; i < b.def.sizeX; i++)
            {
                yield return new Vector2Int(b.x + i, b.z - 1);
                yield return new Vector2Int(b.x + i, b.z + b.def.sizeZ);
            }
            for (int j = 0; j < b.def.sizeZ; j++)
            {
                yield return new Vector2Int(b.x - 1, b.z + j);
                yield return new Vector2Int(b.x + b.def.sizeX, b.z + j);
            }
        }

        // ---------- Stats ----------
        /// <summary>People living in working houses (built, standing, connected to the Town Hall).</summary>
        public int PopulationTotal
        {
            get
            {
                int p = 0;
                foreach (var b in buildings) if (b.def.popDelta > 0 && b.IsBuilt && !b.destroyed && b.connected) p += b.def.popDelta;
                return p;
            }
        }

        /// <summary>Workers wanted by every standing, road-connected shop/defense. Can exceed PopulationTotal (population goes negative).</summary>
        public int PopulationUsed
        {
            get
            {
                int p = 0;
                // Only shops/defenses that are standing AND connected by road to the Town Hall need workers.
                foreach (var b in buildings) if (b.def.popDelta < 0 && !b.destroyed && b.connected) p += -b.def.popDelta;
                return p;
            }
        }

        /// <summary>
        /// Hand out workers in build order. Whoever can't be staffed goes OFFLINE
        /// (so the newest shops/defenses switch off first when population goes negative).
        /// </summary>
        public void RecomputeStaffing()
        {
            int free = PopulationTotal;
            foreach (var b in buildings)
            {
                if (b.def.popDelta >= 0) { b.staffed = true; continue; }
                if (b.destroyed || !b.IsBuilt || !b.connected) { b.staffed = false; continue; }
                int need = -b.def.popDelta;
                b.staffed = free >= need;
                if (b.staffed) free -= need;
            }
        }

        public int CountDestroyed(BuildingCategory c)
        {
            int n = 0;
            foreach (var b in buildings) if (b.def.category == c && b.destroyed) n++;
            return n;
        }

        public void Show(bool visible) { root.SetActive(visible); }

        public void Dispose() { Object.Destroy(root); }

        // ---------- Persistence ----------
        public List<SavedBuilding> Serialize()
        {
            var list = new List<SavedBuilding>();
            foreach (var b in buildings)
                list.Add(new SavedBuilding { defId = b.def.id, x = b.x, z = b.z, hp = b.hp, buildRemaining = b.buildRemaining,
                    incomeTimer = b.incomeTimer, destroyed = b.destroyed });
            return list;
        }

        public void Deserialize(List<SavedBuilding> list, float offlineSeconds)
        {
            foreach (var s in list)
            {
                var d = Catalog.Building(s.defId);
                if (d == null) continue;
                var b = Place(d, s.x, s.z, true);
                if (b == null) continue;
                b.hp = s.hp;
                b.buildRemaining = Mathf.Max(0, s.buildRemaining - offlineSeconds);
                b.incomeTimer = s.incomeTimer;
                if (s.destroyed) b.SetDestroyed(true, false);
                b.RefreshVisual();
            }
            RecomputeRoads();
            // Offline income only for buildings that were working.
            foreach (var b in buildings)
                if (b.def.incomeSeconds > 0 && b.IsFunctional)
                    b.incomeTimer = Mathf.Min(b.def.incomeSeconds, b.incomeTimer + offlineSeconds);
        }

        // ---------- Generators ----------
        /// <summary>
        /// Blowout, the starting town (layout exported from the game by the creator, 2026-12-02).
        /// Hall 2x3 at (13,13). The intro wrecks the news stand and diner; the tutorial uses
        /// (14,17) road gap (cuts off the hot dog stand), (15,14) gun nest, (15,11) bungalow, (19,14) bomb.
        /// </summary>
        public static Town CreateStarterHome()
        {
            var t = new Town("Home", 30, true);
            var road = Catalog.Building("road");

            // ---------- Town Hall ----------
            t.Place(Catalog.Building("town_hall"), 13, 13, true);

            // ---------- Roads ----------
            for (int x = 11; x <= 14; x++) t.Place(road, x, 10, true);
            for (int x = 11; x <= 14; x++) t.Place(road, x, 12, true);
            for (int x = 11; x <= 14; x++) t.Place(road, x, 16, true);
            for (int z = 13; z <= 15; z++) t.Place(road, 12, z, true);
            for (int z = 17; z <= 18; z++) t.Place(road, 14, z, true);
            t.Place(road, 11, 11, true);
            t.Place(road, 14, 11, true);

            // ---------- Homes ----------
            t.Place(Catalog.Building("budget_bungalow"), 12, 17, true);
            t.Place(Catalog.Building("humble_home"), 11, 17, true);

            // ---------- Shops ----------
            t.Place(Catalog.Building("diner"), 12, 11, true);
            t.Place(Catalog.Building("hot_dog"), 15, 18, true);
            t.Place(Catalog.Building("news_stand"), 10, 16, true);

            // ---------- Defenses ----------
            t.Place(Catalog.Building("machine_gun_nest"), 10, 14, true);

            // ---------- Trees and decorations ----------
            t.Place(Catalog.Building("cherry_tree"), 12, 9, true);
            t.Place(Catalog.Building("oak_tree"), 10, 12, true);
            t.Place(Catalog.Building("pine_tree"), 10, 18, true);

            t.RecomputeRoads();
            return t;
        }

        public static Town CreateEnemy(EnemyTownDef def)
        {
            var t = new Town(def.name, 24, false);
            var rnd = new System.Random(def.seed);
            int c = 11;
            t.Place(Catalog.Building("town_hall"), c, c, true);

            // Main streets: a ring around the hall, plus two long avenues.
            var road = Catalog.Building("road");
            for (int i = 3; i <= 21; i++) { t.Place(road, i, c - 1, true); t.Place(road, i, c + 3, true); }
            for (int j = 3; j <= 21; j++) { t.Place(road, c - 1, j, true); t.Place(road, c + 2, j, true); }

            // Candidate lots: every cell next to a road.
            var houses = new[] { "humble_home", "budget_bungalow", "uptown_bungalow", "picket_house", "suburban_home" };
            var shops = new[] { "news_stand", "hot_dog", "gas_station", "diner", "barbers" };
            var guns = new[] { "machine_gun_nest", "machine_gun_nest", "basic_bomb" };

            PlaceRandom(t, rnd, houses, def.houses, 3);
            PlaceRandom(t, rnd, shops, def.shops, 3);
            PlaceRandom(t, rnd, guns, def.defenses, 6, c);
            // Sandbag walls ring defended towns (walkers must smash through; flyers pass over)
            if (def.defenses > 0)
            {
                var wall = Catalog.Building("sandbag_wall");
                int lo = 2, hi = t.size - 3;
                for (int i = lo; i <= hi; i++)
                {
                    if (rnd.NextDouble() < 0.85) t.Place(wall, i, lo, true);
                    if (rnd.NextDouble() < 0.85) t.Place(wall, i, hi, true);
                    if (rnd.NextDouble() < 0.85) t.Place(wall, lo, i, true);
                    if (rnd.NextDouble() < 0.85) t.Place(wall, hi, i, true);
                }
            }
            // Decoration
            PlaceRandom(t, rnd, new[] { "pine_tree", "oak_tree", "cherry_tree" }, 14, 4);
            t.RecomputeRoads();
            return t;
        }

        static void PlaceRandom(Town t, System.Random rnd, string[] pool, int count, int minX, int nearCenter = -1)
        {
            int placed = 0, guard = 0;
            while (placed < count && guard++ < 2000)
            {
                var d = Catalog.Building(pool[rnd.Next(pool.Length)]);
                int x, z;
                if (nearCenter >= 0)
                {
                    x = nearCenter - 3 + rnd.Next(9);
                    z = nearCenter - 3 + rnd.Next(9);
                }
                else
                {
                    x = minX + rnd.Next(t.size - minX - d.sizeX);
                    z = 1 + rnd.Next(t.size - 1 - d.sizeZ);
                }
                if (!t.CanPlace(d, x, z)) continue;
                bool nextToRoad = d.category == BuildingCategory.Decoration || d.trap;
                if (!nextToRoad)
                {
                    for (int i = -1; i <= d.sizeX && !nextToRoad; i++)
                        for (int j = -1; j <= d.sizeZ && !nextToRoad; j++)
                        {
                            bool corner = (i == -1 || i == d.sizeX) && (j == -1 || j == d.sizeZ);
                            bool inside = i >= 0 && i < d.sizeX && j >= 0 && j < d.sizeZ;
                            if (corner || inside) continue;
                            var n = t.At(x + i, z + j);
                            if (n != null && n.def.category == BuildingCategory.Road) nextToRoad = true;
                        }
                }
                if (!nextToRoad) continue;
                t.Place(d, x, z, true);
                placed++;
            }
        }
    }
}
