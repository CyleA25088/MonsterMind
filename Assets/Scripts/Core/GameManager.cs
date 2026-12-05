using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    public enum GameMode { Home, Map, Attack }

    /// <summary>
    /// Root of the game. Boots itself automatically when you press Play in any scene
    /// (or add it to a GameObject yourself). Owns the player state, the towns and the mode switching.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        /// <summary>Set false if you want to place the GameManager in a scene manually.</summary>
        public static bool AutoBoot = true;

        public PlayerState state;
        public Town home;
        public Town enemy;
        public GameMode mode = GameMode.Home;
        public readonly List<Monster> monsters = new List<Monster>();

        /// <summary>Speeds up construction and income (debug / testing). Combat always runs in real time.</summary>
        public float SimSpeed = 1f;

        public IsoCamera cam;
        public BuildController build;
        public AttackController attack;
        public GameUI ui;
        public MusicPlayer music;

        public Building selected;

        // Raids on your town
        public bool raidActive;
        float raidElapsed;
        int raidKills;

        float autosave = 30f;

        public Town ActiveTown { get { return mode == GameMode.Attack ? enemy : home; } }
        public int PopAvailable { get { return home.PopulationTotal - home.PopulationUsed; } }

        // ---------- Floating text & toasts (drawn by GameUI) ----------
        public class FloatText { public Vector3 pos; public string text; public Color color; public float t; }
        public readonly List<FloatText> floats = new List<FloatText>();
        public readonly List<KeyValuePair<string, float>> toasts = new List<KeyValuePair<string, float>>();

        public void AddFloat(Vector3 pos, string text, Color c) { floats.Add(new FloatText { pos = pos, text = text, color = c }); }
        public void Toast(string msg) { toasts.Add(new KeyValuePair<string, float>(msg, Time.time + 3.5f)); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!AutoBoot || I != null) return;
            new GameObject("MonsterMind").AddComponent<GameManager>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.runInBackground = true;   // keep ticking when the window loses focus (browsers still throttle; CatchUpRealTime covers that)
            SetupScene();

            // Nothing loads until you've logged in (see Online): your world lives on the server, so a fresh browser
            // or computer picks up where you left off instead of starting the tutorial over it.
            // behind the login screen: the default starting town, just to look at (nothing runs on it)
            preview = Town.CreateStarterHome();
            preview.SetArea(StartLand);
            cam.Focus(preview);
            ui = gameObject.AddComponent<GameUI>();
            gameObject.AddComponent<Online>();
        }

        Town preview;

        /// <summary>Called by Online once you're signed in (playerId) with your cloud save (null if you have none),
        /// or with playerId null for "play offline". Picks the right save and builds the world.</summary>
        public void OnSignedIn(PlayerState cloud, string playerId)
        {
            var local = PlayerState.Load();
            bool localIsMine = local != null && (string.IsNullOrEmpty(local.ownerId) || local.ownerId == playerId || playerId == null);
            PlayerState pick;
            if (playerId == null) pick = local;                                   // offline: this device's save
            else if (cloud != null)
            {
                // this device's copy wins only if it's yours, newer (not uploaded yet) and past the tutorial
                bool localNewer = localIsMine && local.ownerId == playerId && local.tutorial != 1 && local.lastSaveTicks > cloud.lastSaveTicks;
                pick = localNewer ? local : cloud;
            }
            else pick = localIsMine ? local : null;                               // first login: bring this device's town along
            if (pick != null && playerId != null) pick.ownerId = playerId;
            if (preview != null) { preview.Dispose(); preview = null; }

            if (home == null) Boot(pick);
            else ReloadWorld(pick);
            if (state != null && playerId != null) state.ownerId = playerId;
            Save();
        }

        static bool IsNewGame(PlayerState s) { return s == null || s.buildings.Count == 0 || s.tutorial == 1; }   // quitting mid-tutorial restarts it

        Town BuildHome(PlayerState s, bool newGame)
        {
            if (newGame) return Town.CreateStarterHome();
            foreach (var mc in s.monsters) mc.id = Catalog.ResolveId(mc.id);
            float offline = s.OfflineSeconds();
            if (s.gridSize != Town.HomeSize)
            {
                // made on the old 30-wide grid: slide everything onto the smaller one (same spot on your land)
                int land = Mathf.Min(StartLand + LandStep * Mathf.Min(s.landExpansions, MaxLandExpansions), Town.HomeSize);
                int sh = Town.GridShift(s.gridSize, land);
                foreach (var b in s.buildings) { b.x -= sh; b.z -= sh; }
                s.gridSize = Town.HomeSize;
            }
            var t = new Town("Home", Town.HomeSize, true);
            t.Deserialize(s.buildings, offline);
            if (t.townHall == null) { t.Dispose(); return Town.CreateStarterHome(); }
            t.SetSign(s.townName, false);
            if (offline > 60) Toast("Welcome back! Your shops kept earning while you were away.");
            return t;
        }

        void Boot(PlayerState s)
        {
            bool newGame = IsNewGame(s);
            state = newGame ? new PlayerState { tutorial = 1, ownerId = s != null ? s.ownerId : null } : s;
            home = BuildHome(state, newGame);

            // drop anything in the save that isn't in the game any more (e.g. a monster that was taken out)
            state.monsters.RemoveAll(m => Catalog.Monster(m.id) == null);
            ApplyLand();
            build = gameObject.AddComponent<BuildController>();
            attack = gameObject.AddComponent<AttackController>();
            gameObject.AddComponent<Tutorial>();
            music = gameObject.AddComponent<MusicPlayer>();
            gameObject.AddComponent<Ambient>();
            gameObject.AddComponent<TouchInput>();
            gameObject.AddComponent<Highlighter>();
            gameObject.AddComponent<Ghoster>();
            cam.Focus(home);
            if (newGame) Tutorial.I.Begin();
        }

        /// <summary>Logged in as someone (else) after logging out: swap the whole world for theirs.</summary>
        void ReloadWorld(PlayerState s)
        {
            pickups.Clear();
            signEditing = false;
            if (mode == GameMode.Attack) { attack.finished = true; EndAttack(); }
            if (mode == GameMode.Map) CloseMap();
            mode = GameMode.Home;
            for (int i = monsters.Count - 1; i >= 0; i--) if (monsters[i] != null) Destroy(monsters[i].gameObject);
            monsters.Clear();
            raidActive = false;
            selected = null;
            build.Cancel();
            home.Dispose();
            bool newGame = IsNewGame(s);
            state = newGame ? new PlayerState { tutorial = 1, ownerId = s != null ? s.ownerId : null } : s;
            home = BuildHome(state, newGame);
            state.monsters.RemoveAll(m => Catalog.Monster(m.id) == null);
            ApplyLand();
            cam.Focus(home);
            if (newGame) Tutorial.I.Begin();
        }

        void SetupScene()
        {
            // Hide whatever else is in the open scene (tutorial boxes, other cameras, post-processing...)
            // only while playing – nothing in the scene file is changed.
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go != gameObject) go.SetActive(false);

            var cgo = new GameObject("MonsterMind Camera");
            cgo.tag = "MainCamera";
            var mainCam = cgo.AddComponent<Camera>();
            cgo.AddComponent<AudioListener>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.16f, 0.22f, 0.14f);
            cam = cgo.AddComponent<IsoCamera>();

            var lgo = new GameObject("Sun");
            var sun = lgo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            lgo.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.6f, 0.62f);
            // URP actually lights things from the ambient *probe*. The editor rebuilds it whenever the ambient colour
            // changes, but a build keeps whatever the scene baked (usually a bright skybox), which made web builds look
            // washed out. So fill the probe with the same flat colour ourselves.
            var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
            probe.AddAmbientLight(RenderSettings.ambientLight);
            RenderSettings.ambientProbe = probe;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.3f;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            QualitySettings.shadowDistance = 90f;

            // Big outer field so towns don't float in space.
            Placeholder.Prim(PrimitiveType.Cube, null, new Vector3(15, -0.2f, 15), new Vector3(200, 0.1f, 200), new Color(0.37f, 0.49f, 0.26f), "Field");
        }

        // ---- real-time catch-up ----
        // Unity stops (or the browser throttles) the game while it's in the background, and caps a long frame to a
        // fraction of a second. So we watch the real clock: any time the game "lost", we hand to the home town's
        // construction and shop timers so they keep going while you're tabbed out.
        System.DateTime lastRealUtc;
        bool haveRealClock;

        void CatchUpRealTime()
        {
            var now = System.DateTime.UtcNow;
            if (!haveRealClock) { lastRealUtc = now; haveRealClock = true; return; }
            double gap = (now - lastRealUtc).TotalSeconds - Time.deltaTime;   // real time the frames didn't account for
            lastRealUtc = now;
            if (gap < 0.5 || home == null) return;
            ApplyMissedTime((float)System.Math.Min(gap, 30 * 86400));
        }

        void ApplyMissedTime(float secs)
        {
            foreach (var b in home.buildings)
            {
                if (b == null || b.destroyed) continue;
                if (!b.IsBuilt)
                {
                    float left = b.buildRemaining - secs;
                    // leave a sliver so the building's own Update finishes it (visuals, staffing, XP) next frame
                    b.buildRemaining = left <= 0f ? 0.0001f : left;
                    continue;
                }
                if (b.def.incomeSeconds > 0 && b.IsFunctional && b.incomeTimer < b.def.incomeSeconds)
                    b.incomeTimer = Mathf.Min(b.def.incomeSeconds, b.incomeTimer + secs);
            }
        }

        void Update()
        {
            if (home == null) return;   // still on the login screen
            CatchUpRealTime();
            // floating text lifetime
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                floats[i].t += Time.deltaTime;
                floats[i].pos += Vector3.up * Time.deltaTime * 1.2f;
                if (floats[i].t > 1.1f) floats.RemoveAt(i);
            }
            toasts.RemoveAll(t => t.Value < Time.time);
            foreach (var p in pickups) p.age += Time.deltaTime;
            // backup for drops that are off-screen (the UI only flies the ones you can see)
            for (int i = pickups.Count - 1; i >= 0; i--)
                if (!pickups[i].flying && pickups[i].age > PickupAutoCollect + 1.5f) { Apply(pickups[i]); pickups.RemoveAt(i); }

            if (mode == GameMode.Home) UpdateRaids();

            autosave -= Time.unscaledDeltaTime;
            if (autosave <= 0f) { autosave = Application.platform == RuntimePlatform.WebGLPlayer ? 10f : 30f; if (mode == GameMode.Home && !raidActive && !Tutorial.Active) Save(); }
        }

        // ---------- Economy ----------
        public bool IsUnlocked(BuildingDef d) { return state.level >= d.unlockLevel; }

        public bool CanAfford(int coins, int bucks) { return state.coins >= coins && state.bucks >= bucks; }

        public void AddXp(int amount)
        {
            state.xp += amount;
            while (state.xp >= Catalog.XpForLevel(state.level))
            {
                state.xp -= Catalog.XpForLevel(state.level);
                state.level++;
                state.bucks += 2;
                Toast("LEVEL UP! You are now level " + state.level + ". New stuff unlocked! (+2 Credits)");
            }
        }

        /// <summary>Most items can be bought with coins OR Monsterbucks. Returns which currency a purchase will use.</summary>
        public bool UsesBucks(BuildingDef d, bool preferBucks)
        {
            if (d.costCoins <= 0) return true;
            if (d.costBucks <= 0) return false;
            return preferBucks;
        }

        public bool CanAffordDef(BuildingDef d, bool preferBucks)
        {
            return UsesBucks(d, preferBucks) ? state.bucks >= d.costBucks : state.coins >= d.costCoins;
        }

        /// <summary>Buy a building into your inventory (the number on its card). Placing it then uses it up.</summary>
        public bool BuyBuilding(BuildingDef d, bool preferBucks)
        {
            if (!IsUnlocked(d)) { Toast("Unlocks at level " + d.unlockLevel); return false; }
            if (d.costCoins <= 0 && d.costBucks <= 0) return false;   // reward-only: can't be bought
            bool bucks = UsesBucks(d, preferBucks);
            if (!CanAffordDef(d, preferBucks)) { Toast("Not enough " + (bucks ? "Credits" : "Monsterbucks") + "!"); return false; }
            if (bucks) state.bucks -= d.costBucks; else state.coins -= d.costCoins;
            state.AddItem(d.id, 1);
            return true;
        }

        public bool TryPlace(BuildingDef d, int x, int z, bool preferBucks)
        {
            if (!IsUnlocked(d) && state.GetItem(d.id) <= 0) { Toast("Unlocks at level " + d.unlockLevel); return false; }
            // reward-only things (no price) can only be placed while you own one: no free copies
            if (state.GetItem(d.id) <= 0 && d.costCoins <= 0 && d.costBucks <= 0) { Toast("You don't have any more of those."); return false; }
            bool bucks = UsesBucks(d, preferBucks);
            if (state.GetItem(d.id) <= 0 && !CanAffordDef(d, preferBucks)) { Toast("Not enough " + (bucks ? "Credits" : "Monsterbucks") + "!"); return false; }
            if (!home.CanPlace(d, x, z)) return false;
            if (state.GetItem(d.id) > 0) state.AddItem(d.id, -1);              // placing one you already own (bought or rewarded)
            else if (bucks) state.bucks -= d.costBucks; else state.coins -= d.costCoins;
            var b = home.Place(d, x, z, d.buildSeconds <= 0f);
            if (b == null) return false;
            AddXp(d.xpOnBuild);
            if (d.popDelta < 0 && PopAvailable < 0)
                Toast("Not enough population! Some shops or defenses are OFFLINE until you build more houses.");
            if (b.IsBuilt && d.category != BuildingCategory.Road && d.category != BuildingCategory.Decoration) OnBuildingFinished(b);
            return true;
        }

        public void OnBuildingFinished(Building b)
        {
            if (!b.town.isHome) return;
            if (!b.connected && b.def.category != BuildingCategory.Road)
                Toast(b.def.name + " isn't connected to the Town Hall by road. It won't work until it is!");
        }

        public void Collect(Building b)
        {
            if (!b.IncomeReady) return;
            b.incomeTimer = 0f;
            Drop(b.Center + Vector3.up * (b.def.height + 0.4f), Pickup.Money, b.def.income, null);
            Drop(b.Center + Vector3.up * (b.def.height + 0.4f), Pickup.Xp, 1, null);
        }

        public void CollectAll()
        {
            foreach (var b in home.buildings) if (b.IncomeReady) Collect(b);
        }

        /// <summary>What you get back for scrapping something: a tenth of its price (paid in the currency it was bought with).</summary>
        public int ScrapValue(Building b)
        {
            int price = b.def.costCoins > 0 ? b.def.costCoins : b.def.costBucks;
            return price > 0 ? Mathf.Max(1, price / 10) : 0;
        }

        public void Sell(Building b)
        {
            if (b.def.category == BuildingCategory.Special) { Toast("You can't sell the Town Hall!"); return; }
            if (b.def.costCoins > 0) state.coins += ScrapValue(b); else state.bucks += ScrapValue(b);
            if (selected == b) selected = null;
            home.Remove(b);
        }

        /// <summary>Your town is under attack right now (a raid, or enemy monsters loose at home): no repairs until it's over.</summary>
        public bool UnderAttack
        {
            get
            {
                if (raidActive) return true;
                if (mode != GameMode.Home) return false;
                foreach (var m in monsters) if (m != null && !m.Dead && !m.playerOwned) return true;
                return false;
            }
        }

        public void Repair(Building b)
        {
            if (UnderAttack && !Tutorial.Active) { Toast("Can't repair while your town is under attack!"); return; }
            if (b.def.mobile) { Toast("Tanks can't be repaired."); return; }
            int cost = Tutorial.Active ? 0 : b.RepairCost;   // repairs are free during the tutorial
            if (!b.IsDamaged) return;
            if (state.coins < cost) { Toast("Not enough Monsterbucks to repair."); return; }
            state.coins -= cost;
            int xp = b.RepairXp;
            b.Repair();
            AddXp(xp);
            AddFloat(b.Center + Vector3.up * (b.def.height + 1f), "+" + xp + " XP", new Color(0.45f, 0.75f, 1f));
        }

        public int RepairAllCost()
        {
            int c = 0;
            foreach (var b in home.buildings) if (b.IsDamaged && !b.def.mobile) c += b.RepairCost;   // tanks can't be repaired
            return c;
        }

        public void RepairAll()
        {
            if (UnderAttack && !Tutorial.Active) { Toast("Can't repair while your town is under attack!"); return; }
            int cost = Tutorial.Active ? 0 : RepairAllCost();
            bool any = false;
            foreach (var b in home.buildings) if (b.IsDamaged && !b.def.mobile) any = true;
            if (!any) return;
            if (state.coins < cost) { Toast("Not enough Monsterbucks to repair everything (" + cost + ")."); return; }
            state.coins -= cost;
            int xp = 0;
            foreach (var b in home.buildings) if (b.IsDamaged && !b.def.mobile) { xp += b.RepairXp; b.Repair(); }   // tanks can't be repaired
            AddXp(xp);
            Toast("City repaired! +" + xp + " XP");
        }

        public void BuyMonster(MonsterDef m)
        {
            if (!m.Buyable) { Toast(m.name + " isn't for sale. Complete its collection to get one!"); return; }
            if (state.level < m.unlockLevel) { Toast(m.name + " unlocks at level " + m.unlockLevel); return; }
            if (state.coins < m.costCoins) { Toast("Not enough Monsterbucks!"); return; }
            state.coins -= m.costCoins;
            state.AddMonster(m.id, 1);
            Toast("Bought a " + m.name + "!");
        }

        // ---------- Raids (monsters attacking your town) ----------
        void UpdateRaids()
        {
            if (Tutorial.Active) return;
            if (!raidActive)
            {
                state.raidTimer -= Time.deltaTime;
                if (state.raidTimer <= 0f) StartRaid();
                return;
            }
            raidElapsed += Time.deltaTime;
            bool anyAlive = false;
            foreach (var m in monsters) if (m != null && !m.Dead && !m.playerOwned) { anyAlive = true; break; }
            if (!anyAlive || raidElapsed > 90f) EndRaid(!anyAlive);
        }

        /// <summary>Your town's firepower: damage per second of every working defense, plus a little for each bomb.</summary>
        public float DefensePower()
        {
            float p = 0f;
            foreach (var b in home.buildings)
            {
                if (b.def.category != BuildingCategory.Defense || b.destroyed || !b.IsBuilt) continue;
                if (b.def.trap) { p += b.def.damage / 100f; continue; }
                if (b.def.manual || b.def.reload <= 0f) continue;
                // counted even if it's offline (no road / not enough workers): the raiders size up what they SEE
                p += b.def.damage / b.def.reload;
            }
            return p;
        }

        public void StartRaid()
        {
            if (raidActive || mode != GameMode.Home) return;
            raidActive = true;
            raidElapsed = 0f;
            raidKills = 0;
            build.Cancel();
            // Raids scale with how well you're defended: add up the damage-per-second of every working defense
            // (bombs count a bit too). More firepower = more monsters, tougher kinds, and kinds above your level.
            float defense = DefensePower();
            // ...and with how big the town is: one more raider for every 8 buildings (not counting roads, walls, trees)
            int size = 0;
            foreach (var b in home.buildings)
                if (!b.destroyed && b.def.category != BuildingCategory.Road && b.def.category != BuildingCategory.Decoration) size++;
            // Sized to the CITY, not to your level: a tiny or wrecked town gets one or two raiders, a big defended one a horde.
            // Your level only adds a little, and never more than the town itself could justify.
            int count = 1 + size / 3 + Mathf.FloorToInt(defense / 15f) + Mathf.Min(state.level / 6, size / 6);
            count = Mathf.Clamp(count, 1, 30);
            float tough = Mathf.Clamp01(defense / 60f);          // 0..1: how much to favour the beefy monsters
            // which kinds can show up: limited by level AND by how much town there is to fight over
            int maxUnlock = Mathf.Min(Mathf.Max(1, state.level - 1), 1 + size / 2) + Mathf.FloorToInt(defense / 20f);
            var pool = new List<MonsterDef>();
            foreach (var m in Catalog.Monsters) if (m.Buyable && m.unlockLevel <= maxUnlock) pool.Add(m);
            if (pool.Count == 0) pool.Add(Catalog.Monster("ape"));
            // The raiders have a plan: one objective for the whole raid, each monster picks its own best lane.
            var plan = RaidPlanner.PickPlan(home);
            var usedLanes = new Dictionary<Vector3, int>();   // spread raiders over many lanes
            // "count" is a head count: a monster that comes as a squad (groupSize) uses up that many places
            int left = count;
            for (int i = 0; left > 0 && i < 60; i++)
            {
                var md = pool[Random.Range(0, pool.Count)];
                if (Mathf.Max(1, md.groupSize) > left)
                {
                    // too big a squad for what's left: swap for a single monster if there is one
                    var single = pool.Find(x => Mathf.Max(1, x.groupSize) <= left);
                    if (single != null) md = single;
                }
                if (Random.value < tough)
                {
                    // well-defended town: of two picks, send the tougher one
                    var other = pool[Random.Range(0, pool.Count)];
                    if (other.maxHp > md.maxHp) md = other;
                }
                left -= Mathf.Max(1, md.groupSize);
                RaidPlanner.Lane lane;
                List<Monster> spawned = null;
                if (RaidPlanner.Choose(home, plan, md, out lane, usedLanes))
                    spawned = Monster.SpawnGroup(md, lane.spawn, lane.dir, false);
                else
                {
                    // nothing worth planning for: fall back to a random lane
                    // from the nearest unbought land (or just off the map) on a random row
                    float l = Random.Range(home.areaMin, home.areaMax + 1) + 0.5f;
                    spawned = Monster.SpawnGroup(md, home.root.transform.position + new Vector3(home.areaMin - 0.5f, 0, l), Vector3.right, false);
                }
                // arrive a little staggered, not all in the same instant
                if (spawned != null) foreach (var m in spawned) m.hold = i * Random.Range(1.5f, 3f);
            }
            Toast("INCOMING ATTACK! " + count + " MONSTERS. " + RaidPlanner.Describe(plan));
        }

        void EndRaid(bool repelled)
        {
            raidActive = false;
            state.raidTimer = Random.Range(240f, 420f);
            for (int i = monsters.Count - 1; i >= 0; i--)
                if (monsters[i] != null && !monsters[i].playerOwned) Destroy(monsters[i].gameObject);
            monsters.Clear();
            if (repelled)
            {
                int reward = 150 * Mathf.Max(1, raidKills);
                state.coins += reward;
                AddXp(15);
                Toast("Raid repelled! +" + reward + " Monsterbucks. Click damaged buildings to repair them.");
            }
            else Toast("The monsters wandered off. Repair your damaged buildings!");
            Save();
        }

        // ---------- Mode switching ----------
        public void OpenMap()
        {
            if (raidActive) { Toast("You're under attack! Deal with it first."); return; }
            build.Cancel();
            selected = null;
            CollectAllPickups();
            mode = GameMode.Map;
        }

        public void CloseMap() { mode = GameMode.Home; }

        public string CanAttack(EnemyTownDef t)
        {
            if (Tutorial.Active && t.id != "mudtown" && t.id != "littleville") return "Finish the tutorial first";
            if (state.level < t.unlockLevel) return "Requires level " + t.unlockLevel;
            foreach (var kv in t.requiredMonsters)
                if (state.GetMonster(kv.Key) < kv.Value)
                    return "Requires " + kv.Value + "x " + Catalog.Monster(kv.Key).name;
            int total = 0;
            foreach (var m in state.monsters) total += m.count;
            if (total == 0 && t.snapshot == null && !t.hidden) return "You have no monsters! Buy some at home.";   // friends' towns (and Doomsday's) you can always visit
            return null;
        }

        public void StartAttack(EnemyTownDef t)
        {
            string why = CanAttack(t);
            if (why != null) { Toast(why); return; }
            CollectAllPickups();
            home.Show(false);
            refundedGroups.Clear();
            // come back to the town exactly as you left it last time (wrecks, damage, tank positions)
            var saved = t.snapshot ?? state.GetEnemyTown(t.id);   // a friend's town comes straight from the server
            enemy = saved != null && saved.buildings.Count > 0 ? Town.CreateEnemyFromSave(t, saved) : Town.CreateEnemy(t);
            mode = GameMode.Attack;
            attack.Begin(t, enemy);
            attack.noAutoFinish = t.id == "littleville";
            attack.finishOnObjective = Tutorial.Active;
            cam.Focus(enemy);
        }

        /// <summary>Leave the enemy town and immediately attack it again (results screen "RETRY").</summary>
        public void RetryAttack()
        {
            var def = attack.def;
            EndAttack();
            if (def != null) StartAttack(def);
        }

        public void EndAttack()
        {
            CollectAllPickups();
            // Leaving early (HOME button): surviving monsters come back with you.
            if (!attack.finished)
                foreach (var m in monsters) if (m != null && !m.Dead && m.playerOwned) RefundMonster(m);
            for (int i = monsters.Count - 1; i >= 0; i--) if (monsters[i] != null) Destroy(monsters[i].gameObject);
            monsters.Clear();
            // leaving a friend's town: let them know (and how much you smashed)
            if (enemy != null && attack.def != null && attack.def.snapshot != null && Online.I != null)
            {
                int wrecked = 0;
                foreach (var b in enemy.buildings)
                    if (b.destroyed && b.def.category != BuildingCategory.Road && !b.def.wall) wrecked++;
                foreach (var sb in attack.def.snapshot.buildings) if (sb.destroyed) { var d = Catalog.Building(sb.defId); if (d != null && d.category != BuildingCategory.Road && !d.wall) wrecked--; }
                Online.I.OnLeftTown(Mathf.Max(0, wrecked));
            }
            // remember the town as you leave it; once you've beaten it, it's rebuilt fresh for next time
            if (enemy != null && attack.def != null && attack.def.snapshot == null)   // friends' towns aren't kept: next time you get their latest
            {
                if (attack.finished && attack.success) state.ClearEnemyTown(attack.def.id);
                else state.SetEnemyTown(new SavedTown { id = attack.def.id, size = enemy.size, buildings = enemy.Serialize() });
            }
            attack.Cleanup();
            if (enemy != null) enemy.Dispose();
            enemy = null;
            home.Show(true);
            mode = GameMode.Home;
            cam.Focus(home);
            Save();
        }

        // ---------- Events ----------
        public void OnBuildingDestroyed(Building b)
        {
            if (mode == GameMode.Attack && b.town == enemy)
            {
                attack.OnBuildingDestroyed(b);
                if (b.def.category != BuildingCategory.Road && !b.def.wall) DropLoot(b);
            }
            else if (b.town == home && b == home.townHall) Toast("The Town Hall is down! Everything is OFFLINE until you repair it.");
            if (mode == GameMode.Attack && b.town == enemy && b == enemy.townHall) Toast("Their Town Hall is down - the whole town is OFFLINE!");
        }

        public void OnMonsterDealtDamage(Monster m, int dmg)
        {
            if (mode == GameMode.Attack && m.playerOwned) attack.score += dmg;
        }

        /// <summary>A monster walked off the far edge of town.</summary>
        public void OnMonsterLeft(Monster m)
        {
            monsters.Remove(m);
            if (m.playerOwned && mode == GameMode.Attack && !attack.finished) RefundMonster(m);
            Destroy(m.gameObject);
        }

        // ================= drops / pickups =================
        public class Pickup
        {
            public const int Money = 0, Xp = 1, Item = 2;
            public int kind, amount;
            public string item;
            public Vector3 world;
            public float age;
            public bool flying;
            public float flyT;
            public Vector2 from;
            public Town town;
        }
        public readonly List<Pickup> pickups = new List<Pickup>();
        /// <summary>Drops fly to the HUD by themselves after this many seconds.</summary>
        public const float PickupAutoCollect = 5f;

        /// <summary>Leaving a town grabs everything still lying around in it.</summary>
        public void CollectAllPickups()
        {
            foreach (var p in pickups) Apply(p);
            pickups.Clear();
        }

        /// <summary>Spawns a pickup that bobs in place until you hover the mouse over it.</summary>
        public void Drop(Vector3 at, int kind, int amount, string item)
        {
            var off = new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0f, 0.3f), Random.Range(-0.45f, 0.45f));
            pickups.Add(new Pickup { kind = kind, amount = amount, item = item, world = at + off, town = ActiveTown });
        }

        void DropLoot(Building b)
        {
            Vector3 at = b.Center + Vector3.up * 0.6f;
            int value = b.def.costCoins > 0 ? b.def.costCoins : b.def.costBucks * 60;
            int money = Mathf.Max(5, Mathf.RoundToInt(value * 0.08f));
            Drop(at, Pickup.Money, money, null);
            Drop(at, Pickup.Xp, 2 + b.def.maxHp / 100, null);
            // houses are the best place to find collectables
            float chance = b.def.category == BuildingCategory.Residential ? 0.6f : 0.3f;
            if (Random.value < chance && Catalog.Items.Count > 0)
                Drop(at, Pickup.Item, 1, Catalog.Items[Random.Range(0, Catalog.Items.Count)].id);
        }

        /// <summary>Applies a pickup's reward (called when it lands in the HUD).</summary>
        public void Apply(Pickup p)
        {
            switch (p.kind)
            {
                case Pickup.Money: state.coins += p.amount; break;
                case Pickup.Xp: AddXp(p.amount); break;
                default:
                    state.AddCollectable(p.item, 1);
                    var it = Catalog.Item(p.item);
                    if (it != null) Toast("Found a collectable: " + it.name + "!");
                    break;
            }
        }

        // ================= collections =================
        public bool CanTrade(CollectionSet set)
        {
            foreach (var id in set.items) if (state.GetCollectable(id) < 1) return false;
            return true;
        }

        public void Trade(CollectionSet set)
        {
            if (!CanTrade(set)) return;
            foreach (var id in set.items) state.AddCollectable(id, -1);
            if (set.rewardIsMonster)
            {
                state.AddMonster(set.reward, set.rewardCount);
                Toast("Collection complete! You got a " + Catalog.Monster(set.reward).name + "!");
            }
            else
            {
                state.AddItem(set.reward, set.rewardCount);
                var d = Catalog.Building(set.reward);
                Toast("Collection complete! " + (set.rewardCount > 1 ? set.rewardCount + "x " : "") + d.name + " is in your build tray, free to place.");
            }
            AddXp(10);
            Save();
        }

        // ================= town sign typing =================
        public bool signEditing;
        /// <summary>A text box has the keyboard (town sign, login, add friend): keys shouldn't pan the camera.</summary>
        public bool Typing { get { return signEditing || home == null || (Online.I != null && (Online.I.typing || Online.I.NeedsLogin)); } }

        public void BeginSignEdit()
        {
            if (signEditing) return;
            signEditing = true;
            home.SetSign(state.townName, true);
            Toast("Type a new name for your town. Press Enter when you're done.");
        }

        public void SignType(char c)
        {
            if (state.townName.Length >= 16) return;
            state.townName += char.ToUpperInvariant(c);
            home.SetSign(state.townName, true);
        }

        public void SignBackspace()
        {
            if (state.townName.Length == 0) return;
            state.townName = state.townName.Substring(0, state.townName.Length - 1);
            home.SetSign(state.townName, true);
        }

        public void EndSignEdit()
        {
            if (!signEditing) return;
            signEditing = false;
            if (string.IsNullOrEmpty(state.townName.Trim())) state.townName = "Blowout";
            home.SetSign(state.townName, false);
            Save();
        }

        // ================= dev tools =================
        public void DevFinishConstruction()
        {
            foreach (var b in ActiveTown.buildings) if (!b.IsBuilt) b.buildRemaining = 0.0001f;
        }

        public void DevFillIncome()
        {
            foreach (var b in home.buildings) if (b.def.incomeSeconds > 0 && !b.destroyed) b.incomeTimer = b.def.incomeSeconds;
        }

        public void DevRepairFree()
        {
            foreach (var b in home.buildings) if (b.IsDamaged) b.Repair();
        }

        public void DevKillMonsters()
        {
            foreach (var m in new List<Monster>(monsters)) if (m != null && !m.Dead) m.TakeDamage(999999);
        }

        public void DevAllMonsters(int n)
        {
            foreach (var m in Catalog.Monsters) state.AddMonster(m.id, n);
        }

        public void DevLevelUp() { AddXp(Catalog.XpForLevel(state.level) - state.xp); }

        readonly HashSet<int> refundedGroups = new HashSet<int>();

        /// <summary>A surviving monster goes back to your tray. A group (3 zombies) only refunds one unit.</summary>
        public void RefundMonster(Monster m)
        {
            if (m.group != 0 && !refundedGroups.Add(m.group)) return;
            state.AddMonster(m.def.id, 1);
        }

        public void OnMonsterDied(Monster m)
        {
            monsters.Remove(m);
            if (!m.playerOwned && raidActive) raidKills++;
            // every monster that dies - yours or theirs - drops XP (tougher monsters give more)
            Drop(m.transform.position + Vector3.up * 0.8f, Pickup.Xp, Mathf.Max(1, 1 + m.def.maxHp / 30), null);
        }

        // ---------- Save ----------
        public void Save()
        {
            if (home == null) return;
            state.buildings = home.Serialize();
            state.gridSize = home.size;
            state.Save();
            if (Online.I != null && !Tutorial.Active) Online.I.QueueUpload();   // friends see your latest town
        }

        public void ResetSave()
        {
            pickups.Clear();
            signEditing = false;
            if (mode == GameMode.Attack) { attack.finished = true; EndAttack(); }
            mode = GameMode.Home;
            PlayerState.Delete();
            for (int i = monsters.Count - 1; i >= 0; i--) if (monsters[i] != null) Destroy(monsters[i].gameObject);
            monsters.Clear();
            raidActive = false;
            home.Dispose();
            string owner = state != null ? state.ownerId : null;
            state = new PlayerState { tutorial = 1, ownerId = owner };
            home = Town.CreateStarterHome();
            ApplyLand();
            selected = null;
            build.Cancel();
            cam.Focus(home);
            Tutorial.I.Begin();
        }

        // ---------- land ----------
        // Land starts 15x15 and each expansion adds two rings on every side: 15 -> 19 -> 23 -> 27 -> 31 (the max).
        // The last one costs what the original showed (1,000,000 / 29); the earlier ones are cheaper (EST).
        public const int StartLand = 15, LandStep = 4;
        public const int MaxLandExpansions = 4;
        static readonly int[] LandPrices = { 100000 /* EST */, 250000 /* EST */, 500000 /* EST */, 1000000 };
        static readonly int[] LandPricesCredits = { 8 /* EST */, 14 /* EST */, 20 /* EST */, 29 };
        public int LandPrice { get { return LandPrices[Mathf.Clamp(state.landExpansions, 0, LandPrices.Length - 1)]; } }
        public int LandPriceCredits { get { return LandPricesCredits[Mathf.Clamp(state.landExpansions, 0, LandPricesCredits.Length - 1)]; } }
        public int LandSize { get { return Mathf.Min(home != null ? home.size : Town.HomeSize, StartLand + LandStep * Mathf.Min(state.landExpansions, MaxLandExpansions)); } }
        public bool CanExpandLand { get { return home != null && state.landExpansions < MaxLandExpansions && LandSize < home.size; } }

        void ApplyLand() { if (home != null) home.SetArea(LandSize); }

        /// <summary>Buy 2 more cells of land on every side: 1,000,000 Monsterbucks or 29 Credits.</summary>
        public bool ExpandLand(bool credits)
        {
            if (!CanExpandLand) { Toast("Your town can't grow any bigger!"); return false; }
            if (credits)
            {
                if (state.bucks < LandPriceCredits) { Toast("Not enough Credits!"); return false; }
                state.bucks -= LandPriceCredits;
            }
            else
            {
                if (state.coins < LandPrice) { Toast("Not enough Monsterbucks!"); return false; }
                state.coins -= LandPrice;
            }
            state.landExpansions++;
            ApplyLand();
            Save();
            Toast("Your town grew! New land to build on.");
            return true;
        }

        void OnApplicationPause(bool paused) { if (paused && mode == GameMode.Home && !Tutorial.Active && !raidActive) Save(); }
        // switching browser tab / minimising: save now, the page may never come back
        void OnApplicationFocus(bool focused) { if (!focused && mode == GameMode.Home && !Tutorial.Active && !raidActive) Save(); }
        void OnApplicationQuit() { if (mode == GameMode.Home && !Tutorial.Active) Save(); }
    }
}
