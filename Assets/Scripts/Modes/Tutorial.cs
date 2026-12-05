using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>A "Chad" style popup card: coloured header, notes, NICE! button.</summary>
    public class Popup
    {
        public string title;
        public Color header = new Color(0.95f, 0.71f, 0.19f);
        public string badge;                         // e.g. "#1"
        public string art;                           // icon name for the round illustration
        public Color artColor = new Color(0.24f, 0.62f, 0.74f);
        public List<string> notes = new List<string>();
        public string button = "NICE!";
        public Action onClose;
    }

    /// <summary>
    /// The scripted first-time experience, recreated from the original intro:
    /// cut-scene, repairs, the Doomsday attack, collecting, roads, the gun nest, the bungalow,
    /// the bomb vs. the incoming ape, the world map, Mudtown, the mission and the reward house.
    /// Guide lines in CAPS are the original game's text; lines marked "// new" were written for this recreation.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        public static Tutorial I;
        public static bool Active { get { return I != null && I.running; } }

        GameManager gm { get { return GameManager.I; } }

        bool running;
        public bool ShowTray, ShowGlobe, ShowFriendsBar, ShowMission;

        // ---------------- intro cut-scene ----------------
        public bool inIntro;
        public float introT;
        Monster introApe;
        float introHallDownAt = -1f;
        readonly bool[] introFired = new bool[8];
        static readonly string[] IntroCaptions =
        {
            "BLOWOUT. A QUIET LITTLE TOWN WHERE NOTHING EVER HAPPENS.",               // new
            "UNTIL TODAY.",                                                          // new
            "OUR ENEMIES HAVE STARTED SENDING THEIR MONSTERS AFTER US!",             // new
            "SOMEBODY HAS TO STAND UP TO THEM, AND STRIKE BACK.",                    // new
            "BUT WHO? WE NEED A BRILLIANT MIND WITH A PASSION FOR ACTION.",          // original
            "...LIKE YOURS. WELCOME TO MONSTERMIND!",                                // new
        };
        const float CaptionTime = 3.6f;
        public string IntroCaption
        {
            get
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(introT / CaptionTime), 0, IntroCaptions.Length - 1);
                return IntroCaptions[i];
            }
        }
        float IntroLength { get { return IntroCaptions.Length * CaptionTime; } }

        // ---------------- steps ----------------
        class Step
        {
            public string say;
            public Func<string> sayFn;
            public Func<string> target;
            public Func<bool> done;
            public Action enter;
            public Action update;
            public Popup popup;
            public float minTime;
            public string name;
        }

        readonly List<Step> steps = new List<Step>();
        int index = -1;
        bool entered;
        float stepT;

        // ---------------- popups ----------------
        readonly List<Popup> popups = new List<Popup>();
        public Popup CurrentPopup { get { return popups.Count > 0 ? popups[0] : null; } }
        float lastWhoa = -99f;
        string sayOverride;
        float sayOverrideUntil;

        // state used by the steps
        bool missionOpened, friendClicked;
        Monster raidApe;
        float attackStartedAt = -1f;

        // ---------------- static helpers used by the rest of the game ----------------
        public static string Say
        {
            get
            {
                if (!Active) return null;
                if (I.sayOverride != null && Time.time < I.sayOverrideUntil) return I.sayOverride;
                var s = I.Cur;
                if (s == null) return null;
                return s.sayFn != null ? s.sayFn() : s.say;
            }
        }

        Step Cur { get { return index >= 0 && index < steps.Count ? steps[index] : null; } }

        public static string Target
        {
            get
            {
                if (!Active || I.inIntro || I.CurrentPopup != null) return null;
                var s = I.Cur;
                return s != null && s.target != null ? s.target() : null;
            }
        }

        public static bool Restricting { get { return Target != null; } }

        public static bool AllowsUi(string id)
        {
            if (!Active) return true;
            if (id != null && (id.StartsWith("online:") || id.StartsWith("login:") || id.StartsWith("rotate:"))) return true;   // login / friends window always works
            if (I.inIntro) return id == "btn:skipintro";
            if (I.CurrentPopup != null) return id == "btn:nice";
            if (id == "btn:skiptutorial" || id == "btn:gear" || (id != null && id.StartsWith("menu:"))) return true;
            // free to browse the shop: switching tabs and flipping pages is always fine (and the arrows lead back);
            // only buying / placing is limited to what the tutorial asks for
            if (id != null && (id.StartsWith("tab:") || id == "tray:prev" || id == "tray:next" || id == "col:prev" || id == "col:next" || id == "friends:prev" || id == "friends:next")) return true;
            string t = Target;
            if (t == null) return true;
            if (t == "deploy:any" && id != null && id.StartsWith("mcard:")) return true;
            return id != null && id == t;
        }

        public static bool AllowSelect(Building b)
        {
            if (!Restricting) return true;
            string t = Target;
            if (t == "bld:" + b.def.id) return true;
            return t.StartsWith("sel:") && I.gm.selected == b;
        }

        public static bool AllowPlace(BuildingDef d, int x, int z)
        {
            if (!Restricting) return true;
            string t = Target;
            return t == "place:any" || t == "cell:" + x + "," + z;
        }

        public static bool AllowDeploy(Town town, Vector3 spawn, Vector3 dir)
        {
            if (!Restricting) return true;
            int col;
            if (!TryLaneTarget(out col)) return Target == "deploy:any";
            Vector3 l = spawn - town.root.transform.position;
            return dir == Vector3.forward && Mathf.FloorToInt(l.x) == col;
        }

        /// <summary>The tutorial wants a monster released down this column (from the -Z side).</summary>
        public static bool TryLaneTarget(out int col)
        {
            col = -1;
            string t = Target;
            if (t == null || !t.StartsWith("lane:")) return false;
            return int.TryParse(t.Substring(5), out col);
        }

        public static void Whoa()
        {
            if (!Active || I.CurrentPopup != null) return;
            if (Time.time - I.lastWhoa < 1.5f) return;
            I.lastWhoa = Time.time;
            var p = new Popup { title = "WHOA THERE!", art = "arrow-down" };
            p.notes.Add("THESE ARROWS TEACH YOU WHAT TO CLICK. FOLLOW THEIR GUIDING POINTINESS.");
            p.notes.Add("INITIATIVE IS LOVELY, BUT FOR NOW, STICK TO CLICKING WHERE THE ARROWS TELL YOU!");
            I.popups.Insert(0, p);
        }

        public static void WrongSpot()
        {
            if (!Active) return;
            I.sayOverride = "HEY WATCH WHERE YOU PUT THAT...!";
            I.sayOverrideUntil = Time.time + 3f;
            Whoa();
        }

        public static void Notify(string evt)
        {
            if (!Active) return;
            if (evt == "friend:doomsday") I.friendClicked = true;
            if (evt == "mission") I.missionOpened = true;
        }

        public void ClosePopup()
        {
            if (popups.Count == 0) return;
            var p = popups[0];
            popups.RemoveAt(0);
            if (p.onClose != null) p.onClose();
        }

        public void Show(Popup p) { popups.Add(p); }

        // =====================================================================
        void Awake() { I = this; }

        public void Begin()
        {
            running = true;
            popups.Clear();
            index = -1;
            raidApe = null;
            ShowTray = ShowGlobe = ShowFriendsBar = ShowMission = false;
            BuildSteps();
            StartIntro();
        }

        // tutorial spots on the starter layout (see Town.CreateStarterHome)
        const int OX = Town.StarterOX, OZ = Town.StarterOZ;   // the starter layout's shift
        const int GapX = 11 + OX, GapZ = 14 + OZ;
        int nestsBefore, bungalowsBefore;

        int Count(string id)
        {
            int n = 0;
            foreach (var b in gm.home.buildings) if (b.def.id == id) n++;
            return n;
        }

        Building B(string id)
        {
            foreach (var b in gm.home.buildings) if (b.def.id == id) return b;
            return null;
        }

        // ---------------- intro ----------------
        void StartIntro()
        {
            inIntro = true;
            introT = 0f;
            for (int i = 0; i < introFired.Length; i++) introFired[i] = false;
            var hall = gm.home.townHall;
            gm.cam.Focus(gm.home);
            gm.cam.focus = hall.Center + new Vector3(-1f, 0, -1f);
            gm.cam.size = 6f;
            // The town has already been hit: the news stand and diner lie in ruins and the Town Hall hangs on by 1 HP.
            foreach (var id in new[] { "news_stand", "diner" })
            {
                var w = B(id);
                if (w != null && !w.destroyed) w.SetDestroyed(true, false);
            }
            hall.hp = 1;
            hall.RefreshVisual();
            // An ape stomps in from the top-right of the screen (+X), straight down the Town Hall's middle row, and finishes it off.
            var ape = Catalog.Monster("ape");
            float startX = Mathf.Min(gm.home.size - 1f, hall.x + hall.def.sizeX + Mathf.Max(4f, ape.speed * 5.5f));
            float laneZ = hall.z + hall.def.sizeZ * 0.5f;
            introApe = Monster.Spawn(ape, gm.home.root.transform.position + new Vector3(startX, 0, laneZ), Vector3.left, false);
            introApe.attackCd = 0.9f;   // stops at the hall and winds up before the big swing
            introHallDownAt = -1f;
        }

        void IntroEvent(int i, float at, Action a)
        {
            if (!introFired[i] && introT >= at) { introFired[i] = true; a(); }
        }

        void Wreck(string id)
        {
            var b = B(id);
            if (b == null || b.destroyed) return;
            Explosion.Spawn(b.Center + Vector3.up * 0.4f, 1.2f);
            b.SetDestroyed(true, false);
        }

        void UpdateIntro()
        {
            introT += Time.deltaTime;
            IntroEvent(1, 11f, () => Wreck("town_hall"));   // backup, in case the ape somehow doesn't get there
            var hall = gm.home.townHall;
            if (hall != null && !hall.destroyed)
            {
                // keep the hall on exactly 1 HP until the ape lands its punch
                if (hall.hp != 1) { hall.hp = 1; hall.RefreshVisual(); }
            }
            // once the hall is down, the ape stands over the wreck for a moment, then stomps straight on through town
            if (introApe != null && hall != null && hall.destroyed && !introApe.passThrough)
            {
                if (introHallDownAt < 0f) { introHallDownAt = introT; introApe.pauseFor = 1.2f; }
                else if (introT - introHallDownAt > 1.2f) introApe.passThrough = true;
            }
            if (introT >= IntroLength) EndIntro();
        }

        public void SkipIntro() { if (inIntro) EndIntro(); }

        void EndIntro()
        {
            inIntro = false;
            Wreck("town_hall"); Wreck("news_stand"); Wreck("diner");
            if (introApe != null) { gm.monsters.Remove(introApe); Destroy(introApe.gameObject); }
            introApe = null;
            gm.cam.Focus(gm.home);
            gm.cam.focus = gm.home.townHall.Center;
            gm.cam.size = 8f;
            index = 0; entered = false; stepT = 0f;
        }

        // ---------------- dotted outline round the cell the tutorial wants you to build on ----------------
        GameObject cellMarker;
        string cellMarkerKey;

        void LateUpdate()
        {
            string t = Target;
            string key = null;
            int cx = 0, cz = 0, sx = 1, sz = 1;
            if (t != null && t.StartsWith("cell:") && gm != null && gm.home != null)
            {
                var parts = t.Substring(5).Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], out cx) && int.TryParse(parts[1], out cz))
                {
                    var d = gm.build != null ? gm.build.placing : null;
                    if (d != null) { sx = d.sizeX; sz = d.sizeZ; }
                    key = cx + "," + cz + "," + sx + "," + sz;
                }
            }
            // the attack lane: highlight the first cell of the column the monster should go down
            Town markTown = gm != null ? gm.home : null;
            int laneCol;
            if (key == null && TryLaneTarget(out laneCol) && gm != null && gm.attack != null && gm.attack.town != null)
            {
                markTown = gm.attack.town;
                cx = laneCol; cz = 0; sx = sz = 1;
                key = "lane:" + laneCol + "@" + markTown.name;
            }
            if (key == cellMarkerKey) return;
            cellMarkerKey = key;
            if (cellMarker != null) Destroy(cellMarker);
            cellMarker = null;
            if (key == null) return;

            cellMarker = new GameObject("TutorialCellMarker");
            cellMarker.transform.SetParent(markTown.root.transform, false);
            const float y = 0.11f, w = 0.05f, dash = 0.2f, gap = 0.13f;
            var white = new Color(0.97f, 0.97f, 0.95f);
            // walk each edge of the footprint laying short dashes
            Vector2[] corners = { new Vector2(cx, cz), new Vector2(cx + sx, cz), new Vector2(cx + sx, cz + sz), new Vector2(cx, cz + sz) };
            for (int e = 0; e < 4; e++)
            {
                Vector2 a0 = corners[e], a1 = corners[(e + 1) % 4];
                float len = Vector2.Distance(a0, a1);
                Vector2 dir = (a1 - a0) / len;
                for (float u = 0f; u < len - 0.01f; u += dash + gap)
                {
                    float l = Mathf.Min(dash, len - u);
                    Vector2 c = a0 + dir * (u + l / 2f);
                    bool alongX = Mathf.Abs(dir.x) > 0.5f;
                    Placeholder.Box(cellMarker.transform, c.x, y, c.y, alongX ? l : w, 0.01f, alongX ? w : l, white, "Dash");
                }
            }
        }

        void OnDisable() { if (cellMarker != null) Destroy(cellMarker); cellMarker = null; cellMarkerKey = null; }

        // ---------------- main loop ----------------
        void Update()
        {
            if (!running) return;
            if (inIntro) { UpdateIntro(); return; }
            if (CurrentPopup != null) return;
            var s = Cur;
            if (s == null) { Finish(); return; }
            if (!entered)
            {
                entered = true;
                stepT = 0f;
                if (s.enter != null) s.enter();
                if (s.popup != null) Show(s.popup);
                return;
            }
            stepT += Time.deltaTime;
            if (s.update != null) s.update();
            if (Cur != s) return; // update jumped somewhere else
            if (stepT >= s.minTime && (s.done == null || s.done())) Next();
        }

        void Next() { index++; entered = false; }

        void JumpTo(string name)
        {
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].name == name) { index = i; entered = false; return; }
        }

        public void Skip()
        {
            popups.Clear();
            if (inIntro) EndIntro();
            if (gm.mode == GameMode.Attack) gm.EndAttack();
            if (gm.mode == GameMode.Map) gm.CloseMap();
            foreach (var b in gm.home.buildings) if (b.IsDamaged) b.Repair();
            if (raidApe != null) { gm.monsters.Remove(raidApe); Destroy(raidApe.gameObject); raidApe = null; }
            // put down everything the tutorial would have had you build, so a skipped town ends up the same
            PlaceIfEmpty("road", GapX, GapZ);
            PlaceIfEmpty("machine_gun_nest", 15 + OX, 12 + OZ);
            PlaceIfEmpty("budget_bungalow", 15 + OX, 16 + OZ);
            // anything still under construction from the tutorial finishes now
            foreach (var b in gm.home.buildings) if (!b.IsBuilt && !b.destroyed) b.buildRemaining = 0.0001f;
            // the reward house goes in your inventory, ready to place wherever you like
            if (!gaveRewardHouse && gm.state.GetItem("humble_home") < 1) gm.state.AddItem("humble_home", 1);
            if (raidApe != null) { gm.monsters.Remove(raidApe); Destroy(raidApe.gameObject); }
            Finish();
        }

        bool gaveRewardHouse;

        void PlaceIfEmpty(string id, int x, int z)
        {
            var d = Catalog.Building(id);
            if (d == null) return;
            for (int i = 0; i < d.sizeX; i++)
                for (int j = 0; j < d.sizeZ; j++)
                    if (gm.home.At(x + i, z + j) != null) return;
            gm.home.Place(d, x, z, true);
        }

        void Finish()
        {
            running = false;
            ShowTray = ShowGlobe = true;
            ShowFriendsBar = ShowMission = false;
            gm.state.tutorial = 2;
            gm.state.raidTimer = 300f;
            gm.Save();
        }

        // =====================================================================
        // Step helpers
        Func<string> BuildTarget(string tab, string defId, string where)
        {
            return () =>
            {
                if (gm.build.state == BuildController.State.Placing && gm.build.placing != null && gm.build.placing.id == defId) return where;
                if (gm.ui.CurrentTab != tab) return "tab:" + tab;
                return "card:" + defId;
            };
        }

        Func<string> RepairTarget(string id)
        {
            return () =>
            {
                var b = B(id);
                if (b == null || !b.destroyed) return null;
                return gm.selected == b ? "sel:repair" : "bld:" + id;
            };
        }

        Step Line(string say, float seconds, Func<bool> skipWhen = null)
        {
            return new Step { say = say, minTime = 0f, done = () => stepT >= seconds || (skipWhen != null && skipWhen()) };
        }

        bool MyMonstersGone()
        {
            if (gm.mode != GameMode.Attack || !gm.attack.started) return false;
            foreach (var m in gm.monsters) if (m != null && !m.Dead && m.playerOwned) return false;
            return true;
        }

        int LaneThroughHall()
        {
            var t = gm.attack.town;
            if (t == null) return 0;
            // the first attack goes in on the hot dog stand at the front edge of Doomsday's town
            foreach (var b in t.buildings) if (b.def.id == "hot_dog") return b.x;
            return t.townHall != null ? t.townHall.x : 0;
        }

        Func<string> DeployTarget()
        {
            return () => gm.attack.selectedMonster != "ape" ? "mcard:ape" : "lane:" + LaneThroughHall();
        }

        // =====================================================================
        void BuildSteps()
        {
            steps.Clear();

            // ---- 1. welcome + repairs ----
            var welcome = new Popup { title = "WELCOME!", badge = "#1", art = "arrow-down" };
            welcome.notes.Add("I'M CHAD. I'M THE MAYOR OF THIS LITTLE CITY!");
            welcome.notes.Add("THESE ARROWS TEACH YOU WHAT TO CLICK. FOLLOW THEIR GUIDING POINTINESS.");
            steps.Add(new Step
            {
                popup = welcome,
                say = "CLICK ON THE TOWN HALL THEN ON THE REPAIR ICON TO FIX IT UP. OUR CITY IS USELESS WITHOUT A FUNCTIONING TOWN HALL!",
                target = RepairTarget("town_hall"),
                done = () => !gm.home.townHall.destroyed,
            });
            steps.Add(new Step
            {
                say = "WHILE WE'RE AT IT, LET'S REPAIR THOSE TWO BUILDINGS TOO. DONE THE SAME WAY AS BEFORE.",
                target = () => { var n = B("news_stand"); return n != null && n.destroyed ? RepairTarget("news_stand")() : RepairTarget("diner")(); },
                done = () => !B("news_stand").destroyed && !B("diner").destroyed,
                enter = () => { gm.selected = null; },
            });

            // ---- 2. first attack: Doomsday's town ----
            steps.Add(new Step
            {
                say = "TIME TO STRIKE BACK! CLICK ON DOOMSDAY DOWN THERE TO PAY HIM A VISIT.", // new
                enter = () => { gm.selected = null; ShowFriendsBar = true; friendClicked = false; },
                target = () => "friend:doomsday",
                done = () => friendClicked,
            });
            var pan = new Popup { title = "DRAG TO PAN MAP", badge = "#4", art = "arrow-down" };
            pan.notes.Add("CAN'T SEE SOMETHING? PAN BY RIGHT-CLICK DRAGGING, OR WITH THE W A S D KEYS.");
            pan.notes.Add("SCROLL THE MOUSE WHEEL TO ZOOM IN AND OUT.");
            steps.Add(new Step
            {
                enter = () =>
                {
                    ShowFriendsBar = false;
                    if (gm.state.GetMonster("ape") < 1) gm.state.AddMonster("ape", 1);
                    gm.StartAttack(Catalog.Towns.Find(t => t.id == "littleville"));
                    attackStartedAt = -1f;
                },
                popup = pan,
                say = "SEND IN THE MONSTERS! (SOUNDS EPIC DOESN'T IT. IT'S AS EASY AS A CLICK ON THE HIGHLIGHTED TILE).",
                target = DeployTarget(),
                done = () => gm.attack.started,
            });
            steps.Add(new Step
            {
                say = "NOT THE FASTEST MONSTER YOU'LL BE ABLE TO BUY, BUT HE'S GOT GRIT. OH YEAH AND THOSE BIG FISTS!",
                enter = () => { attackStartedAt = Time.time; },
                target = () => "wait",
                done = () => gm.attack.buildingsDestroyed > 0 || stepT > 10f || MyMonstersGone(),
                update = KillApeIfStuck,
            });
            var drops = new Popup { title = "DROPS", badge = "#6", art = "coins", header = new Color(0.55f, 0.55f, 0.5f) };
            drops.notes.Add("XP - LEVEL UP! UNLOCK NEW STUFF!");
            drops.notes.Add("MONSTERBUCKS - BUY STUFF!");
            drops.notes.Add("COLLECTABLES - EARN FREE STUFF!");
            steps.Add(new Step { say = "HAH! DID YOU SEE THAT! THAT'S GOING TO COST A LOT TO REPAIR.", popup = drops, target = () => "wait", done = () => stepT > 3.5f || MyMonstersGone(), update = KillApeIfStuck });
            steps.Add(new Step { say = "I'M SURPRISED THERE AREN'T MORE TURRETS. THIS IS TOO EASY.", target = () => "wait", done = () => stepT > 3.5f || MyMonstersGone(), update = KillApeIfStuck });
            steps.Add(new Step { say = "WHEN I FIRST MET YOU, I THOUGHT \"PEACEFUL, CALM, FRIENDLY\". HOW WRONG I WAS...", target = () => "wait", done = () => stepT > 3.5f || MyMonstersGone(), update = KillApeIfStuck });
            steps.Add(new Step { say = "A MARVELOUS TRAIL OF DESTRUCTION, IF I WORE A HAT I'D TIP IT.", target = () => "wait", done = MyMonstersGone, update = KillApeIfStuck });
            var died = new Popup { title = "YOUR MONSTER HAS DIED!", art = "triangle-exclamation", header = new Color(0.45f, 0.72f, 0.25f), artColor = new Color(0.85f, 0.2f, 0.15f) };
            died.notes.Add("CLICK HOME TO RETURN TO YOUR CITY AND EARN MORE CASH!");
            steps.Add(new Step
            {
                popup = died,
                say = "GO HOME! I WONDER IF THE ICON WITH A HOUSE ON IT, LABELLED 'HOME' WILL BE ANY HELP.",
                target = () => "btn:home",
                done = () => gm.mode == GameMode.Home,
            });

            // ---- 3. back home: cash, roads, gun nest, bungalow ----
            steps.Add(new Step
            {
                enter = () =>
                {
                    ShowTray = true;
                    var hot = B("hot_dog");
                    if (hot != null) hot.incomeTimer = hot.def.incomeSeconds;
                    gm.cam.focus = gm.home.townHall.Center;
                },
                say = "WE'RE RUNNING LOW ON CASH. COLLECT FROM THAT HOT DOG STAND BY CLICKING ON IT!",
                target = () => "bld:hot_dog",
                done = () => { var h = B("hot_dog"); return h == null || h.incomeTimer < 1f; },
            });
            steps.Add(new Step
            {
                say = "REMEMBER HOW I SAID TOWN HALLS ARE ESSENTIAL TO A FUNCTIONING CITY? WELL, THEY MUST BE CONNECTED WITH ROADS TOO.",
                enter = () =>
                {
                    // the monster's rampage tore up a piece of road: the hot dog stand is cut off from the Town Hall
                    var road = gm.home.At(GapX, GapZ);
                    if (road != null && road.def.category == BuildingCategory.Road) gm.home.Remove(road);
                },
                target = BuildTarget("Roads", "road", "cell:" + GapX + "," + GapZ),
                done = () => { var r = gm.home.At(GapX, GapZ); return r != null && r.def.category == BuildingCategory.Road; },
                update = () => { if (gm.home.At(GapX, GapZ) != null && gm.build.state == BuildController.State.Placing) gm.build.Cancel(); },
            });
            steps.Add(new Step
            {
                enter = () => { gm.build.Cancel(); nestsBefore = Count("machine_gun_nest"); },
                say = "DEFENCE IS CRITICAL. BUILD A GUN NEST TO PROTECT OUR CITY!",
                target = BuildTarget("Defense", "machine_gun_nest", "cell:" + (15 + OX) + "," + (12 + OZ)),
                done = () => Count("machine_gun_nest") > nestsBefore,
            });
            steps.Add(new Step
            {
                sayFn = () =>
                {
                    var g = gm.home.At(15 + OX, 12 + OZ);
                    float k = g == null || g.def.buildSeconds <= 0 ? 1f : 1f - g.buildRemaining / g.def.buildSeconds;
                    return k < 0.34f ? "STARTING..." : k < 0.67f ? "PRETTY QUICK..." : "COMING ALONG NICELY...";
                },
                target = () => "wait",
                done = () => { var g = gm.home.At(15 + OX, 12 + OZ); return g == null || g.IsBuilt; },
            });
            steps.Add(new Step
            {
                say = "BUSINESSES AND WEAPONS NEED HIGH POPULATIONS, BUILD A BUNGALOW TO PROVIDE MORE!",
                enter = () => { bungalowsBefore = Count("budget_bungalow"); },
                target = BuildTarget("Homes", "budget_bungalow", "cell:" + (15 + OX) + "," + (16 + OZ)),
                done = () => Count("budget_bungalow") > bungalowsBefore,
            });

            // ---- 4. incoming attack + bomb ----
            steps.Add(new Step
            {
                enter = () =>
                {
                    gm.build.Cancel();
                    // walks in straight away from a few cells out, and stops just short of the bomb spot
                    raidApe = Monster.Spawn(Catalog.Monster("ape"), gm.home.root.transform.position + new Vector3(gm.home.areaMax + 4.5f, 0, 14.5f + OZ), Vector3.left, false);
                    raidApe.hold = 0f;
                    raidApeParked = false;
                    gm.cam.focus = gm.home.root.transform.position + new Vector3(19f + OX, 0, 14f + OZ);
                },
                say = "INCOMING ATTACK! LOOKS LIKE WE HAVE A MONSTER COMING OUR WAY!",
                target = () => "wait",
                done = () => stepT > 3.5f,
                update = ParkRaidApe,
            });
            steps.Add(new Step
            {
                say = "PLACE DOWN A BOMB! BE CAREFUL THOUGH, THEY'LL DAMAGE ANYTHING IN THEIR BLAST RADIUS.",
                target = BuildTarget("Bombs", "basic_bomb", "cell:" + (19 + OX) + "," + (14 + OZ)),
                done = () => B("basic_bomb") != null,
                update = ParkRaidApe,
            });
            steps.Add(new Step
            {
                enter = () => { gm.build.Cancel(); if (raidApe != null) raidApe.hold = 1.0f; },
                target = () => "wait",
                say = "PLACE DOWN A BOMB! BE CAREFUL THOUGH, THEY'LL DAMAGE ANYTHING IN THEIR BLAST RADIUS.",
                done = () => raidApe == null || raidApe.Dead || stepT > 25f,
                update = () => { if (stepT > 24f && raidApe != null && !raidApe.Dead) raidApe.TakeDamage(9999); },
            });
            var surrounded = new Popup { title = "WE ARE SURROUNDED!", art = "globe", header = new Color(0.85f, 0.25f, 0.2f) };
            surrounded.notes.Add("CLICK ON THE MAP ICON TO SEE THE WORLD MAP.");
            surrounded.notes.Add("HERE YOU WILL FIND ALL THE THREATS TO OUR DOMINANCE THAT NEED ELIMINATING. SHOW THEM NO MERCY!");
            steps.Add(new Step
            {
                enter = () => { ShowGlobe = true; },
                popup = surrounded,
                say = "WE CAN'T LET HIM GET AWAY WITH THIS. LET'S GO TO THE MAP TO GET REVENGE!",
                target = () => gm.mode == GameMode.Map ? (gm.ui.MapPick == "mudtown" ? "enter:mudtown" : "map:town:mudtown") : "btn:globe",
                done = () => gm.mode == GameMode.Attack,
                update = () => { if (gm.mode == GameMode.Map && gm.state.GetMonster("ape") < 3) gm.state.AddMonster("ape", 3 - gm.state.GetMonster("ape")); },
            });

            // ---- 5. Mudtown ----
            var fight = new Popup { title = "WELCOME TO THE FIGHT", art = "crosshairs", header = new Color(0.85f, 0.25f, 0.2f), artColor = new Color(0.35f, 0.7f, 0.25f) };
            fight.notes.Add("DESTROY THESE: BUILDINGS MARKED WITH A GREEN TARGET.");
            fight.notes.Add("GET BONUS POINTS FOR EXTRA DESTRUCTION!");
            fight.notes.Add("LAUNCHING A MONSTER STARTS THE TIMER.");
            steps.Add(new Step
            {
                name = "mudtown",
                popup = fight,
                say = "LET'S ATTACK, JUST LIKE BEFORE. THIS TIME GO FOR THE GREEN TARGET, HIS TOWN HALL!",
                target = DeployTarget(),
                done = () => gm.attack.started,
            });
            steps.Add(new Step
            {
                say = "THAT'S IT!! UNLEASH A WHOLE BUNCH OF APES AT THAT TOWN HALL! HAHA!",
                target = () => "deploy:any",
                done = () => gm.attack.finished,
            });
            steps.Add(new Step
            {
                sayFn = () => gm.attack.success ? "GREAT WORK. NOW LET'S TELL THE WORLD ABOUT YOUR VICTORY!" : "SO CLOSE! LET'S HAVE ANOTHER GO AT IT.", // second line new
                target = () => gm.attack.success ? "btn:share" : "btn:retry",
                update = () =>
                {
                    if (gm.mode == GameMode.Attack && !gm.attack.finished)
                    {
                        if (gm.state.GetMonster("ape") < 3) gm.state.AddMonster("ape", 3 - gm.state.GetMonster("ape"));
                        JumpTo("mudtown");
                    }
                },
                done = () => gm.mode == GameMode.Home && gm.state.beatenTowns.Contains("mudtown"),
            });

            // ---- 6. mission + reward house ----
            var mission = new Popup { title = "NEW MISSION!", art = "clipboard-list", header = new Color(0.2f, 0.62f, 0.62f) };
            mission.notes.Add("THERE IS A TASK WHICH REQUIRES YOUR SPECIAL TALENTS!");
            mission.notes.Add("CLICK THE MISSION ICON TO FIND OUT MORE.");
            steps.Add(new Step
            {
                enter = () => { ShowMission = true; missionOpened = false; gm.cam.Focus(gm.home); },
                popup = mission,
                say = "LOOKS LIKE THE GENERAL HAS A MISSION FOR US. LET'S CHECK IT OUT.",
                target = () => "btn:mission",
                done = () => missionOpened,
            });
            var missionInfo = new Popup { title = "MISSION: MORE PEOPLE!", art = "house", header = new Color(0.2f, 0.62f, 0.62f) }; // new wording
            missionInfo.notes.Add("PLACE THE HOUSE YOU WON IN MUDTOWN.");
            missionInfo.notes.Add("REWARD: 750 MONSTERBUCKS AND 200 XP.");
            steps.Add(new Step
            {
                popup = missionInfo,
                sayFn = () => gm.build.state == BuildController.State.Placing
                    ? "NOW PUT IT DOWN ANYWHERE YOU LIKE. MAKE SURE IT'S ATTACHED TO A ROAD OR THE TOWN HALL THOUGH!"
                    : "A GREAT IDEA WE NEED MORE POPULATION!",
                target = BuildTarget("Homes", "humble_home", "place:any"),
                enter = () => { gaveRewardHouse = true; if (gm.state.GetItem("humble_home") < 1) gm.state.AddItem("humble_home", 1); },
                done = () => gm.state.GetItem("humble_home") < 1,
            });
            var great = new Popup { title = "GREAT JOB!", art = "globe" };
            great.notes.Add("NOW YOU CAN RETURN TO THE CAMPAIGN TO DEAL WITH MORE OF OUR ENEMIES! CLICK THE GLOBE.");
            great.notes.Add("OR INVITE A FRIEND TO CREATE A CITY THEN DESTROY IT!!!");
            steps.Add(new Step
            {
                enter = () =>
                {
                    ShowMission = false;
                    gm.state.coins += 750;
                    gm.AddXp(200);
                    gm.Toast("Mission complete! +750 Monsterbucks, +200 XP");
                },
                popup = great,
                say = "GREAT WORK, I THINK YOU ARE READY TO TAKE ON MORE CITIES AND EVEN YOUR FRIENDS!",
                done = () => stepT > 0.2f,
            });
        }

        bool raidApeParked;

        /// <summary>The tutorial raider marches in, then waits a few cells short of the bomb cell (19,14) until the bomb is down.</summary>
        void ParkRaidApe()
        {
            if (raidApe == null || raidApe.Dead || raidApeParked) return;
            float x = raidApe.transform.position.x - gm.home.root.transform.position.x;
            if (x <= 19.5f + OX + 3f) { raidApe.hold = 9999f; raidApeParked = true; }
        }

        void KillApeIfStuck()
        {
            // The tutorial ape is meant to fall to Doomsday's defences; make sure it does.
            if (attackStartedAt > 0 && Time.time - attackStartedAt > 30f)
                for (int i = gm.monsters.Count - 1; i >= 0; i--)
                {
                    var m = gm.monsters[i];
                    if (m != null && !m.Dead && m.playerOwned) m.TakeDamage(9999);
                }
        }
    }
}
