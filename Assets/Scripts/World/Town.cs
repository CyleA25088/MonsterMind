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

            // home: the land you don't own yet looks just like the field around it (no grid, no darker patch)
            var ground = Placeholder.Prim(PrimitiveType.Cube, root.transform, new Vector3(size * 0.5f, -0.05f, size * 0.5f),
                new Vector3(size, 0.1f, size), isHome ? FieldColor : Placeholder.Grass, "Ground");
            ground.transform.SetAsFirstSibling();
            areaMin = 0; areaMax = size - 1;
            if (isHome) BuildAreaGround();
            if (!isHome) PlantScenery();   // home plants its forest in SetArea, round the land you own
            SetSign(isHome ? "Blowout" : name, false);
        }

        // ---------- scenery ----------
        /// <summary>
        /// Random pine and oak trees on the land around the town (outside the grid, so they never get in the way of
        /// building or buying land). Just decoration: nobody can click, build on or attack them. Same layout every
        /// time for the same town. The strip where the town sign stands is kept clear.
        /// </summary>
        Transform sceneryHolder;

        void PlantScenery()
        {
            if (sceneryHolder != null) Object.Destroy(sceneryHolder.gameObject);
            var holder = new GameObject("Scenery").transform;
            holder.SetParent(root.transform, false);
            sceneryHolder = holder;
            int lo = OuterLo, hi = OuterHi;     // keep clear of these cells (your land + what you can buy)
            int seed = size;
            foreach (char ch in name ?? "") seed = seed * 31 + ch;   // stable across runs/platforms (string.GetHashCode isn't)
            var rnd = new System.Random(seed);
            var pine = Catalog.Building("pine_tree");
            var oak = Catalog.Building("oak_tree");
            if (pine == null || oak == null) return;

            // The forest runs well past what the camera can see even fully zoomed out, getting thicker (and the trees
            // a bit bigger) the further you go from town. Thousands of trees would be thousands of objects, so each
            // tree type is built once and every copy is merged into a handful of big meshes (one per material).
            const int Near = 14, Far = 46;                 // per-cell trees out to Near, then a coarser 2-cell grid
            var parts = new Dictionary<BuildingDef, List<TreePart>>();
            bool canMerge = TreeParts(pine, parts) & TreeParts(oak, parts);
            var batches = new Dictionary<Material, List<CombineInstance>>();
            var counts = new Dictionary<Material, int>();

            for (int z = lo - Far; z <= hi + Far; z++)
                for (int x = lo - Far; x <= hi + Far; x++)
                {
                    if (x >= lo - 1 && x <= hi + 1 && z >= lo - 1 && z <= hi + 1) continue;   // keep a 1-cell gap round it
                    if (z >= hi + 1 && z <= hi + 7 && Mathf.Abs(x + 0.5f - size * 0.5f) < 11f) continue;   // the town sign
                    int gap = Mathf.Max(Mathf.Max(lo - x, x - hi), Mathf.Max(lo - z, z - hi));
                    bool far = gap > Near;
                    if (far && (((x & 1) != 0) || ((z & 1) != 0))) continue;          // out there, one tree per 2x2
                    double keep = far ? 0.93 : Mathf.Min(0.92f, 0.3f + gap * 0.045f);   // thicker towards the outside
                    if (rnd.NextDouble() > keep) continue;

                    float jitter = far ? 1.3f : 0.5f;
                    float cell = far ? 1f : 0.5f;
                    var pos = new Vector3(x + cell + (float)(rnd.NextDouble() - 0.5) * jitter, 0, z + cell + (float)(rnd.NextDouble() - 0.5) * jitter);
                    var rot = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                    float sc = far ? 1.25f + (float)rnd.NextDouble() * 0.6f : 0.8f + (float)rnd.NextDouble() * 0.5f;
                    var kind = rnd.NextDouble() < (gap < 6 ? 0.4 : 0.15) ? oak : pine;   // mostly pines in the deep woods

                    if (!canMerge)
                    {
                        if (gap > 12) continue;   // can't merge (art meshes not readable): keep the old, smaller ring
                        var tree = new GameObject("Tree").transform;
                        tree.SetParent(holder, false);
                        tree.localPosition = pos; tree.localRotation = rot; tree.localScale = Vector3.one * sc;
                        Placeholder.BuildingModel(kind, tree, 0);
                        continue;
                    }
                    var m = Matrix4x4.TRS(pos, rot, Vector3.one * sc);
                    foreach (var part in parts[kind])
                    {
                        List<CombineInstance> list;
                        if (!batches.TryGetValue(part.mat, out list)) { list = new List<CombineInstance>(); batches[part.mat] = list; counts[part.mat] = 0; }
                        if (counts[part.mat] + part.mesh.vertexCount > 60000) { FlushTrees(holder, part.mat, list); counts[part.mat] = 0; }
                        list.Add(new CombineInstance { mesh = part.mesh, subMeshIndex = part.sub, transform = m * part.local });
                        counts[part.mat] += part.mesh.vertexCount;
                    }
                }
            foreach (var kv in batches) FlushTrees(holder, kv.Key, kv.Value);
        }

        struct TreePart { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 local; }

        /// <summary>Builds one tree of this kind, notes every mesh piece (with its material and offset), then throws it away.
        /// False if a piece can't be merged (an imported art mesh without Read/Write).</summary>
        static bool TreeParts(BuildingDef d, Dictionary<BuildingDef, List<TreePart>> into)
        {
            var proto = new GameObject("TreeProto");
            Placeholder.BuildingModel(d, proto.transform, 0);
            var list = new List<TreePart>();
            bool ok = true;
            foreach (var mf in proto.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (mr == null || mesh == null) continue;
                if (!mesh.isReadable) { ok = false; break; }
                var local = proto.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var mats = mr.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                    if (mats[s] != null) list.Add(new TreePart { mesh = mesh, sub = s, mat = mats[s], local = local });
            }
            if (proto.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0) ok = false;
            Object.Destroy(proto);
            into[d] = list;
            return ok && list.Count > 0;
        }

        static void FlushTrees(Transform holder, Material mat, List<CombineInstance> list)
        {
            if (list.Count == 0) return;
            var mesh = new Mesh { name = "Forest", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(list.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject("Forest");
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // a whole forest of shadows isn't worth the cost
            go.isStatic = true;
            list.Clear();
        }

        // ---------- buildable land (home only) ----------
        // You can only build inside [areaMin, areaMax] (inclusive cells). The rest of the grid is darker "outskirts";
        // clicking it offers to buy more land (2 more cells on every side).
        public static readonly Color Outskirts = new Color(0.33f, 0.44f, 0.22f);
        public static readonly Color FieldColor = new Color(0.37f, 0.49f, 0.26f);   // same as the big field under everything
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
            if (isHome) { BuildAreaGround(); PlantScenery(); }
            SetSign(signText ?? (isHome ? "Blowout" : name), false);
        }

        /// <summary>Home: how many rings round your land can still be bought (and clicked): 2, or 0 when it's full size.</summary>
        public int BuyRing { get { return isHome && AreaSize < size ? Mathf.Min(2, areaMin) : 0; } }
        /// <summary>The cells scenery has to keep clear of: your land plus the ring you can buy (enemy towns: the whole grid).</summary>
        int OuterLo { get { return isHome ? areaMin - BuyRing : 0; } }
        int OuterHi { get { return isHome ? areaMax + BuyRing : size - 1; } }
        float SignZ { get { return OuterHi + 1; } }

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
            // just beyond the land you can buy, so it moves back as your town grows
            sign = Placeholder.TownSign(root.transform, text, size * 0.5f, SignZ, caret);
        }

        /// <summary>Is this ground point on/behind the sign letters (click to edit)?</summary>
        public bool PointOnSign(Vector3 world)
        {
            Vector3 l = world - root.transform.position;
            float half = Mathf.Max(3, (signText ?? "").Length) * Placeholder.SignSpacing * 0.5f + 1.5f;
            float cx = size * 0.5f, edge = SignZ;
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
                    incomeTimer = b.incomeTimer, destroyed = b.destroyed, yaw = b.def.mobile ? b.TankYaw : 0f });
            return list;
        }

        public void Deserialize(List<SavedBuilding> list, float offlineSeconds)
        {
            // how long each building has been earning while the game was closed (a building that was still being
            // built only starts earning once its construction would have finished)
            var earning = new Dictionary<Building, float>();
            foreach (var s in list)
            {
                var d = Catalog.Building(s.defId);
                if (d == null) continue;
                var b = Place(d, s.x, s.z, true);
                if (b == null) continue;
                b.hp = s.hp;
                b.buildRemaining = Mathf.Max(0, s.buildRemaining - offlineSeconds);
                b.incomeTimer = s.incomeTimer;
                earning[b] = Mathf.Max(0f, offlineSeconds - Mathf.Max(0f, s.buildRemaining));
                if (b.def.mobile) b.TankYaw = s.yaw;
                if (s.destroyed) b.SetDestroyed(true, false);
                b.RefreshVisual();
            }
            RecomputeRoads();
            // Offline income only for buildings that were working.
            // Shops kept filling up while you were away: the timer moves on by the time that passed, and anything that
            // finished shows its money bubble ready to collect. Only for buildings that were working.
            foreach (var b in buildings)
            {
                float e;
                if (b.def.incomeSeconds > 0 && b.IsFunctional && earning.TryGetValue(b, out e))
                    b.incomeTimer = Mathf.Min(b.def.incomeSeconds, b.incomeTimer + e);
            }
        }

        // ---------- Generators ----------
        /// <summary>
        /// Blowout, the starting town (layout exported from the game by the creator, 2026-12-02).
        /// Hall 2x3 at (13,13) before the StarterOX/OZ shift. The intro wrecks the news stand and diner; the tutorial's
        /// cells (road gap, gun nest, bungalow, bomb) are in Tutorial.cs and get the same shift.
        /// </summary>
        public static Town CreateStarterHome()
        {
            var t = new Town("Home", HomeSize, true);
            var road = Catalog.Building("road");

            // ---------- Town Hall ----------
            Put(t, Catalog.Building("town_hall"), 13, 13);

            // ---------- Roads ----------
            for (int x = 11; x <= 14; x++) Put(t, road, x, 10);
            for (int x = 11; x <= 14; x++) Put(t, road, x, 12);
            for (int x = 11; x <= 14; x++) Put(t, road, x, 16);
            for (int z = 13; z <= 15; z++) Put(t, road, 12, z);
            for (int z = 17; z <= 18; z++) Put(t, road, 14, z);
            Put(t, road, 11, 11);
            Put(t, road, 14, 11);

            // ---------- Homes ----------
            Put(t, Catalog.Building("budget_bungalow"), 12, 17);
            Put(t, Catalog.Building("humble_home"), 11, 17);

            // ---------- Shops ----------
            Put(t, Catalog.Building("diner"), 12, 11);
            Put(t, Catalog.Building("hot_dog"), 15, 18);
            Put(t, Catalog.Building("news_stand"), 10, 16);

            // ---------- Defenses ----------
            Put(t, Catalog.Building("machine_gun_nest"), 10, 14);

            // ---------- Trees and decorations ----------
            Put(t, Catalog.Building("cherry_tree"), 12, 9);
            Put(t, Catalog.Building("oak_tree"), 10, 12);
            Put(t, Catalog.Building("pine_tree"), 10, 18);

            t.RecomputeRoads();
            return t;
        }

        /// <summary>How far the hand-made starter layout is shifted (the tutorial's cells use the same shift).</summary>
        // The home grid is the biggest the land can ever be (31x31). Land you own is centred in it; only the next
        // two rings round it can be clicked to buy, and everything beyond is just scenery (forest, the sign).
        // Old saves (30, 21 or 19 wide grids) are shifted so your land stays centred.
        public const int HomeSize = 31;
        /// <summary>How far to move a save's buildings (subtract from x and z) when it was made on a grid savedGridSize wide.</summary>
        public static int GridShift(int savedGridSize, int land)
        {
            int from = savedGridSize <= 0 ? 30 : savedGridSize;
            land = Mathf.Min(land, from);
            return (from - land) / 2 - (HomeSize - land) / 2;
        }
        // the hand-made starter layout was drawn for the old 30-wide grid (+1 on x); slide it onto this one
        public const int StarterOX = 1 + (HomeSize - 15) / 2 - 7, StarterOZ = 0 + (HomeSize - 15) / 2 - 7;
        static void Put(Town t, BuildingDef d, int x, int z) { t.Place(d, x + StarterOX, z + StarterOZ, true); }

        /// <summary>
        /// Littleville, Doomsday's town in the first tutorial attack (exported from the game by the creator, 2026-12-04).
        /// The export was made on the 30-wide home grid (cells 8..22 x 7..21); L() slides it onto this 15x15 town.
        /// </summary>
        static Town CreateLittleville(EnemyTownDef def)
        {
            var t = new Town(def.name, 15, false);
            var road = Catalog.Building("road");

            // ---------- Town Hall (1) ----------
            L(t, Catalog.Building("town_hall"), 18, 13);

            // ---------- Roads (71) ----------
            for (int x = 9; x <= 17; x++) L(t, road, x, 10);
            for (int x = 13; x <= 16; x++) L(t, road, x, 12);
            for (int x = 8; x <= 17; x++) L(t, road, x, 14);
            for (int x = 9; x <= 16; x++) L(t, road, x, 16);
            for (int x = 16; x <= 21; x++) L(t, road, x, 18);
            for (int x = 9; x <= 13; x++) L(t, road, x, 19);
            for (int x = 13; x <= 16; x++) L(t, road, x, 20);
            for (int z = 11; z <= 13; z++) L(t, road, 9, z);
            for (int z = 17; z <= 18; z++) L(t, road, 9, z);
            for (int z = 8; z <= 9; z++) L(t, road, 10, z);
            for (int z = 12; z <= 13; z++) L(t, road, 11, z);
            for (int z = 8; z <= 9; z++) L(t, road, 17, z);
            for (int z = 12; z <= 14; z++) L(t, road, 20, z);
            for (int z = 19; z <= 20; z++) L(t, road, 21, z);
            L(t, road, 18, 8);
            L(t, road, 13, 11);
            L(t, road, 16, 11);
            L(t, road, 13, 13);
            L(t, road, 21, 14);
            L(t, road, 9, 15);
            L(t, road, 13, 15);
            L(t, road, 16, 17);
            L(t, road, 16, 19);

            // ---------- Homes (9) ----------
            L(t, Catalog.Building("budget_bungalow"), 10, 17);

            L(t, Catalog.Building("hive_tower"), 8, 20);

            L(t, Catalog.Building("humble_home"), 10, 11);

            L(t, Catalog.Building("picket_house"), 18, 9);
            L(t, Catalog.Building("picket_house"), 12, 17);
            L(t, Catalog.Building("picket_house"), 14, 17);

            L(t, Catalog.Building("trailer"), 11, 11);
            L(t, Catalog.Building("trailer"), 10, 13);

            L(t, Catalog.Building("uptown_bungalow"), 19, 19);

            // ---------- Shops (4) ----------
            L(t, Catalog.Building("diner"), 14, 11);

            L(t, Catalog.Building("gas_station"), 17, 19);

            L(t, Catalog.Building("hot_dog"), 10, 7);

            L(t, Catalog.Building("news_stand"), 11, 15);

            // ---------- Defenses (13) ----------
            L(t, Catalog.Building("flame_thrower"), 21, 12);
            L(t, Catalog.Building("flame_thrower"), 21, 13);
            L(t, Catalog.Building("flame_thrower"), 21, 15);
            L(t, Catalog.Building("flame_thrower"), 14, 19);

            L(t, Catalog.Building("machine_gun_nest"), 19, 8);
            L(t, Catalog.Building("machine_gun_nest"), 8, 11);
            L(t, Catalog.Building("machine_gun_nest"), 12, 11);
            L(t, Catalog.Building("machine_gun_nest"), 17, 12);
            L(t, Catalog.Building("machine_gun_nest"), 17, 13);
            L(t, Catalog.Building("machine_gun_nest"), 15, 19);

            L(t, Catalog.Building("tank"), 21, 14);
            L(t, Catalog.Building("tank"), 21, 18);
            L(t, Catalog.Building("tank"), 21, 20);

            // ---------- Sandbag walls (48) ----------
            L(t, Catalog.Building("sandbag_wall"), 16, 7);
            L(t, Catalog.Building("sandbag_wall"), 17, 7);
            L(t, Catalog.Building("sandbag_wall"), 18, 7);
            L(t, Catalog.Building("sandbag_wall"), 19, 7);
            L(t, Catalog.Building("sandbag_wall"), 20, 7);
            L(t, Catalog.Building("sandbag_wall"), 8, 8);
            L(t, Catalog.Building("sandbag_wall"), 11, 8);
            L(t, Catalog.Building("sandbag_wall"), 12, 8);
            L(t, Catalog.Building("sandbag_wall"), 13, 8);
            L(t, Catalog.Building("sandbag_wall"), 14, 8);
            L(t, Catalog.Building("sandbag_wall"), 15, 8);
            L(t, Catalog.Building("sandbag_wall"), 16, 8);
            L(t, Catalog.Building("sandbag_wall"), 20, 8);
            L(t, Catalog.Building("sandbag_wall"), 20, 9);
            L(t, Catalog.Building("sandbag_wall"), 8, 10);
            L(t, Catalog.Building("sandbag_wall"), 20, 10);
            L(t, Catalog.Building("sandbag_wall"), 22, 10);
            L(t, Catalog.Building("sandbag_wall"), 17, 11);
            L(t, Catalog.Building("sandbag_wall"), 18, 11);
            L(t, Catalog.Building("sandbag_wall"), 19, 11);
            L(t, Catalog.Building("sandbag_wall"), 20, 11);
            L(t, Catalog.Building("sandbag_wall"), 22, 11);
            L(t, Catalog.Building("sandbag_wall"), 22, 12);
            L(t, Catalog.Building("sandbag_wall"), 22, 13);
            L(t, Catalog.Building("sandbag_wall"), 22, 14);
            L(t, Catalog.Building("sandbag_wall"), 22, 15);
            L(t, Catalog.Building("sandbag_wall"), 22, 16);
            L(t, Catalog.Building("sandbag_wall"), 17, 17);
            L(t, Catalog.Building("sandbag_wall"), 18, 17);
            L(t, Catalog.Building("sandbag_wall"), 19, 17);
            L(t, Catalog.Building("sandbag_wall"), 20, 17);
            L(t, Catalog.Building("sandbag_wall"), 21, 17);
            L(t, Catalog.Building("sandbag_wall"), 22, 17);
            L(t, Catalog.Building("sandbag_wall"), 8, 18);
            L(t, Catalog.Building("sandbag_wall"), 22, 18);
            L(t, Catalog.Building("sandbag_wall"), 8, 19);
            L(t, Catalog.Building("sandbag_wall"), 22, 19);
            L(t, Catalog.Building("sandbag_wall"), 22, 20);
            L(t, Catalog.Building("sandbag_wall"), 12, 21);
            L(t, Catalog.Building("sandbag_wall"), 14, 21);
            L(t, Catalog.Building("sandbag_wall"), 15, 21);
            L(t, Catalog.Building("sandbag_wall"), 16, 21);
            L(t, Catalog.Building("sandbag_wall"), 17, 21);
            L(t, Catalog.Building("sandbag_wall"), 18, 21);
            L(t, Catalog.Building("sandbag_wall"), 19, 21);
            L(t, Catalog.Building("sandbag_wall"), 20, 21);
            L(t, Catalog.Building("sandbag_wall"), 21, 21);
            L(t, Catalog.Building("sandbag_wall"), 22, 21);

            // ---------- Trees and decorations (12) ----------
            L(t, Catalog.Building("oak_tree"), 12, 9);
            L(t, Catalog.Building("oak_tree"), 14, 9);
            L(t, Catalog.Building("oak_tree"), 14, 13);
            L(t, Catalog.Building("oak_tree"), 15, 13);
            L(t, Catalog.Building("oak_tree"), 16, 13);
            L(t, Catalog.Building("oak_tree"), 14, 15);
            L(t, Catalog.Building("oak_tree"), 15, 15);
            L(t, Catalog.Building("oak_tree"), 16, 15);

            L(t, Catalog.Building("pine_tree"), 21, 11);
            L(t, Catalog.Building("pine_tree"), 18, 12);
            L(t, Catalog.Building("pine_tree"), 18, 16);
            L(t, Catalog.Building("pine_tree"), 21, 16);

            t.RecomputeRoads();
            return t;
        }
        static void L(Town t, BuildingDef d, int x, int z) { t.Place(d, x - 8, z - 7, true); }

        /// <summary>
        /// Mudtown, the second tutorial town (exported from the game by the creator, 2026-12-04).
        /// The export was made on the 30-wide home grid (cells 7..19 x 7..21); M() slides it onto this 15x15 town.
        /// </summary>
        static Town CreateMudtown(EnemyTownDef def)
        {
            var t = new Town(def.name, 15, false);
            var road = Catalog.Building("road");

            // ---------- Town Hall (1) ----------
            M(t, Catalog.Building("town_hall"), 14, 13);

            // ---------- Roads (42) ----------
            for (int x = 13; x <= 16; x++) M(t, road, x, 12);
            for (int x = 7; x <= 13; x++) M(t, road, x, 14);
            for (int x = 12; x <= 18; x++) M(t, road, x, 16);
            for (int x = 8; x <= 12; x++) M(t, road, x, 18);
            for (int z = 15; z <= 17; z++) M(t, road, 8, z);
            for (int z = 19; z <= 21; z++) M(t, road, 12, z);
            for (int z = 10; z <= 11; z++) M(t, road, 15, z);
            for (int z = 7; z <= 10; z++) M(t, road, 16, z);
            for (int z = 13; z <= 15; z++) M(t, road, 16, z);
            M(t, road, 13, 11);
            M(t, road, 13, 13);
            M(t, road, 13, 15);
            M(t, road, 12, 17);

            // ---------- Homes (8) ----------
            M(t, Catalog.Building("budget_bungalow"), 10, 15);

            M(t, Catalog.Building("humble_home"), 9, 15);

            M(t, Catalog.Building("picket_house"), 9, 12);
            M(t, Catalog.Building("picket_house"), 13, 17);

            M(t, Catalog.Building("trailer"), 9, 17);
            M(t, Catalog.Building("trailer"), 10, 17);

            M(t, Catalog.Building("uptown_bungalow"), 12, 9);
            M(t, Catalog.Building("uptown_bungalow"), 11, 12);

            // ---------- Shops (5) ----------
            M(t, Catalog.Building("barbers"), 17, 17);

            M(t, Catalog.Building("diner"), 18, 15);

            M(t, Catalog.Building("gas_station"), 15, 17);

            M(t, Catalog.Building("hot_dog"), 16, 11);
            M(t, Catalog.Building("hot_dog"), 19, 16);

            // ---------- Trees and decorations (4) ----------
            M(t, Catalog.Building("cherry_tree"), 12, 15);

            M(t, Catalog.Building("oak_tree"), 14, 11);

            M(t, Catalog.Building("pine_tree"), 17, 15);
            M(t, Catalog.Building("pine_tree"), 11, 17);

            t.RecomputeRoads();
            return t;
        }
        static void M(Town t, BuildingDef d, int x, int z) { t.Place(d, x - 6, z - 7, true); }

        /// <summary>An enemy town rebuilt exactly as you left it last time (see PlayerState.enemyTowns).</summary>
        public static Town CreateEnemyFromSave(EnemyTownDef def, SavedTown saved)
        {
            var t = new Town(def.name, saved.size > 0 ? saved.size : 15, false);
            t.Deserialize(saved.buildings, 0f);
            return t;
        }

        public static Town CreateEnemy(EnemyTownDef def)
        {
            if (def.id == "littleville") return CreateLittleville(def);
            if (def.id == "mudtown") return CreateMudtown(def);
            const int N = 15;                       // same as the player's starting land
            var t = new Town(def.name, N, false);
            var rnd = new System.Random(def.seed);
            int c = (N - 2) / 2;                    // hall (2x3) in the middle
            t.Place(Catalog.Building("town_hall"), c, c, true);

            // Main streets: a ring around the hall, plus two long avenues.
            var road = Catalog.Building("road");
            for (int i = 1; i <= N - 2; i++) { t.Place(road, i, c - 1, true); t.Place(road, i, c + 3, true); }
            for (int j = 1; j <= N - 2; j++) { t.Place(road, c - 1, j, true); t.Place(road, c + 2, j, true); }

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
            PlaceRandom(t, rnd, new[] { "pine_tree", "oak_tree", "cherry_tree" }, 8, 2);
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
