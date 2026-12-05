using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// MonsterMind-style UI drawn with IMGUI (no Canvas/prefab setup).
    /// Layout is authored for a 1280x720 screen and scaled to fit.
    /// The build tray follows the creator's HTML replica exactly (650x155 panel, 65x30 tabs, colours, pills).
    /// Icons: Resources/MonsterMindUI/icons (Font Awesome, white, tinted at draw time). Font: Oswald.
    /// Optional: drop a "biff.png" into Resources/MonsterMindUI to replace the stand-in guide face.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        const float RefH = 720f;
        const float MinW = 880f;   // narrowest the UI can be laid out (tray 650 + the HOME/FRIENDS buttons beside it)
        float scale = 1f, W, H;

        // ---- palette (from the replica / original) ----
        static readonly Color PanelFill = Hex("DDE6CB"), PanelEdge = Hex("F4FAEC");
        static readonly Color CardA = Hex("BBCFB6"), CardB = Hex("C7CEAC"), Badge = Hex("585953");
        static readonly Color BuyFill = Hex("8FA85B"), BuyEdge = Hex("5F7435");
        static readonly Color MbFill = Hex("5AA9DA"), MbEdge = Hex("2D6E9B");
        static readonly Color LockFill = Hex("A4A69C"), LockEdge = Hex("74766D");
        static readonly Color TabStar = Hex("EABF59"), TabBomb = Hex("60B3D7"), TabMonster = Hex("C46564");
        static readonly Color HudDark = Hex("262626"), HudEdge = Hex("8E8E8E");
        static readonly Color Ink = new Color(0.12f, 0.12f, 0.1f);
        static readonly Color Paper = Hex("F6F0DE"), Header = Hex("D9562E");

        static Color Hex(string h) { Color c; ColorUtility.TryParseHtmlString("#" + h, out c); return c; }

        Font semi, bold;
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        readonly Dictionary<long, GUIStyle> styles = new Dictionary<long, GUIStyle>();
        Texture2D vignette, guideFace;
        bool ready;

        // tray state
        enum Tab { Featured, Homes, Shops, Defense, Roads, Bombs, Monsters }
        Tab tab = Tab.Homes;
        int page;
        bool gearOpen, devOpen, collectionsOpen;
        int collectionPage;

        GameManager gm { get { return GameManager.I; } }

        // ================================================================== setup
        void Init()
        {
            semi = Resources.Load<Font>("MonsterMindUI/Oswald-SemiBold");
            bold = Resources.Load<Font>("MonsterMindUI/Oswald-Bold");
            guideFace = Resources.Load<Texture2D>("MonsterMindUI/biff");
            AudioListener.volume = PlayerPrefs.GetFloat("mm_master", 1f);
            vignette = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d)) * 0.85f;
                    vignette.SetPixel(x, y, new Color(0.03f, 0.05f, 0.02f, a));
                }
            vignette.Apply();
            ready = true;
        }

        void Update() { Thumbs.Pump(); }

        Texture2D Icon(string name)
        {
            Texture2D t;
            if (!icons.TryGetValue(name, out t))
            {
                t = name == "mm-move" || name == "mm-demolish" ? ProcIcon(name) : Resources.Load<Texture2D>("MonsterMindUI/icons/" + name);
                icons[name] = t;
            }
            return t;
        }

        GUIStyle Style(int size, TextAnchor align, bool heavy, bool wrap = false, bool italic = false)
        {
            long key = size * 1000 + (int)align * 10 + (heavy ? 1 : 0) + (wrap ? 5 : 0) + (italic ? 100000000L : 0L);
            GUIStyle s;
            if (styles.TryGetValue(key, out s)) return s;
            s = new GUIStyle(GUI.skin.label)
            {
                font = heavy ? (bold ?? semi) : (semi ?? bold),
                fontSize = size,
                alignment = align,
                wordWrap = wrap,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                richText = false,
            };
            if (s.font == null) s.fontStyle = italic ? FontStyle.BoldAndItalic : FontStyle.Bold;
            else if (italic) s.fontStyle = FontStyle.Italic;
            styles[key] = s;
            return s;
        }

        // ================================================================== drawing helpers
        /// <summary>Flavour text for buildings/monsters/items: in quotes and italics, like the original.</summary>
        void Description(Rect r, string desc, int size, Color c)
        {
            if (string.IsNullOrEmpty(desc)) return;
            Text(r, "\u201C" + desc.Trim() + "\u201D", size, c, TextAnchor.UpperLeft, false, 0, true, true);
        }

        void Block(Rect r)
        {
            if (Event.current.type == EventType.Layout)
                InputShim.UiBlockers.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
        }

        static void Fill(Rect r, Color c, float radius = 0f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);
        }

        static void Fill(Rect r, Color c, Vector4 radii)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, Vector4.zero, radii);
        }

        /// <summary>Border ring. widths = (left, top, right, bottom), radii = (TL, TR, BR, BL).</summary>
        static void Border(Rect r, Color c, Vector4 widths, Vector4 radii)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, widths, radii);
        }

        static void Box(Rect r, Color fill, Color edge, float width, float radius)
        {
            Fill(r, fill, radius);
            if (width > 0) Border(r, edge, Vector4.one * width, Vector4.one * radius);
        }

        void DrawIcon(string name, Rect r, Color c)
        {
            var t = Icon(name);
            if (t == null) return;
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0, c, 0, 0);
        }

        void Text(Rect r, string s, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, bool heavy = false, float outline = 0f, bool wrap = false, bool italic = false)
        {
            var st = Style(size, align, heavy, wrap, italic);
            var old = GUI.color;
            if (outline > 0f)
            {
                GUI.color = new Color(0, 0, 0, c.a * 0.85f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    GUI.Label(new Rect(r.x + Mathf.Cos(a) * outline, r.y + Mathf.Sin(a) * outline, r.width, r.height), s, st);
                }
            }
            GUI.color = c;
            GUI.Label(r, s, st);
            GUI.color = old;
        }

        bool Hover(Rect r) { return r.Contains(Event.current.mousePosition); }

        /// <summary>Screen rects of clickable things by id (so tutorial arrows can point at them).</summary>
        public readonly Dictionary<string, Rect> targetRects = new Dictionary<string, Rect>();
        public string CurrentTab { get { return tab.ToString(); } }

        bool Click(Rect r, string id = null)
        {
            if (id != null) targetRects[id] = r;
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                e.Use();
                if (!Tutorial.AllowsUi(id)) { Tutorial.Whoa(); return false; }
                return true;
            }
            return false;
        }

        static string Fmt(float s)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0, s));
            if (t >= 3600) return string.Format("{0:00}:{1:00}:{2:00}", t / 3600, (t / 60) % 60, t % 60);
            return string.Format("{0:00}:{1:00}", t / 60, t % 60);
        }

        /// <summary>Raised rounded button with a lighter inner rim (the original's chunky buttons).</summary>
        bool BigButton(Rect r, Color fill, string icon, string label, Color iconColor, string id = null)
        {
            bool hover = Hover(r);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.35f), 9);
            Box(r, hover ? Color.Lerp(fill, Color.white, 0.12f) : fill, Color.Lerp(fill, Color.black, 0.45f), 2, 9);
            Border(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), new Color(1, 1, 1, 0.55f), Vector4.one * 1.5f, Vector4.one * 7);
            if (label != null)
            {
                DrawIcon(icon, new Rect(r.x, r.y + 8, r.width, r.height * 0.36f), iconColor);
                Text(new Rect(r.x, r.yMax - 24, r.width, 18), label, 13, Ink, TextAnchor.MiddleCenter, true);
            }
            else DrawIcon(icon, new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16), iconColor);
            Block(r);
            return Click(r, id);
        }

        // ================================================================== main
        void OnGUI()
        {
            if (gm == null) return;
            if (!ready) Init();
            if (Event.current.type == EventType.Layout) InputShim.UiBlockers.Clear();

            // Sized by the screen's height, but never so big that the shop tray + side buttons (about MinW wide)
            // won't fit across: on a phone held upright the UI shrinks to fit the width and the extra height is
            // just more room for the town.
            scale = Mathf.Min(Screen.height / RefH, Screen.width / MinW);
            W = Screen.width / scale; H = Screen.height / scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));

            // phone held upright: cover everything with "turn your phone sideways"
            if (PortraitPhone) { DrawRotateOverlay(); return; }

            // log in first: the default town sits blurred and dark behind the form, and nothing else runs or shows
            if (Online.I != null && Online.I.NeedsLogin) { DrawLoginScreen(); return; }
            EndBlur();
            if (gm.home == null) return;

            if (Event.current.type == EventType.Layout) targetRects.Clear();
            var tut = Tutorial.I;
            bool tutOn = Tutorial.Active;

            if (tutOn && tut.inIntro) { DrawIntro(tut); return; }
            HandleSignTyping();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1 && !gm.Typing)
            { devOpen = !devOpen; Event.current.Use(); }

            if (gm.mode != GameMode.Map) GUI.DrawTexture(new Rect(0, 0, W, H), vignette, ScaleMode.StretchToFill);
            DrawWorldLabels();

            switch (gm.mode)
            {
                case GameMode.Home:
                    DrawTopHud(false);
                    if (!tutOn || tut.ShowTray) { if (friendsOpen && !tutOn) DrawFriendsBar(); else DrawTray(); DrawSideButtons(); }
                    else if (tut.ShowFriendsBar) DrawFriendsBar();
                    if (scrapAsk == null && !expandAsk) DrawSelection();
                    DrawGuide();
                    if (!tutOn || tut.ShowGlobe) DrawGlobe();
                    if (tutOn && tut.ShowMission) DrawMissionIcon();
                    break;
                case GameMode.Map:
                    DrawTopHud(false);
                    DrawMap();
                    if (tutOn) DrawGuide();
                    break;
                case GameMode.Attack:
                    DrawTopHud(true);
                    DrawObjectives();
                    if (friendsOpen && !tutOn && !gm.attack.finished) DrawFriendsBar(); else DrawAttackTray();
                    DrawSideButtons();
                    DrawTaunt();
                    if (tutOn) DrawGuide();
                    if (gm.attack.finished) DrawResults();
                    break;
            }
            if (gm.mode != GameMode.Map) DrawPickups();
            if (gearOpen) DrawGearMenu();
            if (collectionsOpen) DrawCollections();
            {
                var devBtn = new Rect(8, H - 26, 42, 20);
                Fill(devBtn, devOpen ? Hex("F2C230") : new Color(0, 0, 0, 0.45f), 6);
                Text(devBtn, "DEV", 11, devOpen ? Ink : new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, true);
                Block(devBtn);
                if (Click(devBtn, "menu:devtoggle")) devOpen = !devOpen;
            }
            if (onlineOpen) DrawOnlinePanel();
            else if (Online.I != null) Online.I.typing = false;
            if (scrapAsk != null) DrawScrapConfirm();
            if (expandAsk) DrawExpandConfirm();
            if (devOpen) DrawDevMenu();
            DrawToasts();

            if (tutOn)
            {
                if (tut.CurrentPopup != null) DrawPopup(tut.CurrentPopup);
                else if (!onlineOpen) DrawTutorialArrow();
                var skip = new Rect(W - 128, 52, 112, 22);
                Fill(skip, new Color(0, 0, 0, 0.45f), 11);
                Text(skip, "SKIP TUTORIAL", 11, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, true);
                Block(skip);
                if (Click(skip, "btn:skiptutorial")) tut.Skip();
            }
        }

        // ================================================================== world-space labels
        void DrawWorldLabels()
        {
            var town = gm.ActiveTown;
            if (gm.mode == GameMode.Attack) DrawObjectivePins();
            if (town != null && gm.mode != GameMode.Map)
            {
                foreach (var b in town.buildings)
                {
                    if (b.def.category == BuildingCategory.Road || b.def.category == BuildingCategory.Decoration) continue;
                    bool vis;
                    Vector2 p = gm.cam.WorldToGui(b.Center + Vector3.up * (b.def.height + 0.8f), out vis) / scale;
                    if (!vis) continue;

                    if (!b.IsBuilt)
                    {
                        Fill(new Rect(p.x - 30, p.y - 10, 60, 20), new Color(0, 0, 0, 0.55f), 10);
                        DrawIcon("clock", new Rect(p.x - 26, p.y - 7, 14, 14), Color.white);
                        Text(new Rect(p.x - 10, p.y - 10, 40, 20), Fmt(b.buildRemaining), 13, Hex("8CE06A"), TextAnchor.MiddleLeft, true);
                        continue;
                    }
                    // Like the original: no text over wrecked/offline buildings. Enemy towns just go dark;
                    // at home a small warning sign marks what needs attention.
                    if (b.destroyed)
                    {
                        if (town.isHome) Warning(OnBuilding(b), null);
                        continue;
                    }
                    if (b.IsOffline)
                    {
                        if (town.isHome) Warning(OnBuilding(b), !b.connected ? "road" : "person-walking");
                        continue;
                    }
                    if (b.IncomeReady && town.isHome) BubbleIcon(p, "coins", Hex("3FA34D"));
                    if (b.def.manual && town.isHome && b.Cooldown > 0)
                        Text(new Rect(p.x - 40, p.y + 8, 80, 18), Fmt(b.Cooldown), 12, Color.white, TextAnchor.MiddleCenter, true, 1f);
                }
            }

            foreach (var m in gm.monsters)
            {
                if (m == null || m.Dead) continue;
                bool vis;
                Vector2 p = gm.cam.WorldToGui(m.AimPoint + Vector3.up * (1.0f * m.def.scale), out vis) / scale;
                if (vis && m.hold > 0f)
                {
                    var cr = new Rect(p.x + 14, p.y - 34, 30, 30);
                    Box(cr, Color.white, Hex("B08A2E"), 3, 15);
                    DrawIcon("clock", new Rect(cr.x + 6, cr.y + 6, 18, 18), Hex("6B4F12"));
                }
            }

            foreach (var f in gm.floats)
            {
                bool vis;
                Vector2 p = gm.cam.WorldToGui(f.pos, out vis) / scale;
                if (!vis) continue;
                var c = f.color; c.a = 1f - f.t / 1.1f;
                Text(new Rect(p.x - 40, p.y - 14, 80, 28), f.text, 22, c, TextAnchor.MiddleCenter, true, 1.5f);
            }
        }

        /// <summary>Round map-pin bubble over a building (the original's coin / repair markers).</summary>
        void DrawObjectivePins()
        {
            var a = gm.attack;
            if (a.def == null || a.town == null) return;
            foreach (var b in a.town.buildings)
            {
                if (b.destroyed) continue;
                bool target = a.def.objective == ObjectiveType.DestroyTownHall ? b == a.town.townHall
                            : a.def.objective == ObjectiveType.DestroyResidential ? b.def.category == BuildingCategory.Residential
                            : b.def.category == BuildingCategory.Commercial;
                if (!target) continue;
                bool vis;
                Vector2 p = gm.cam.WorldToGui(b.Center + Vector3.up * (b.def.height + 0.8f), out vis) / scale;
                if (vis) BubbleIcon(p, "crosshairs", Hex("5DB33A"));
            }
        }

        void BubbleIcon(Vector2 p, string icon, Color c)
        {
            float bob = Mathf.Sin(Time.time * 3f) * 3f;
            var r = new Rect(p.x - 16, p.y - 40 + bob, 32, 32);
            Fill(new Rect(r.x + 1, r.y + 3, 32, 32), new Color(0, 0, 0, 0.35f), 16);
            Box(r, c, Color.white, 3, 16);
            DrawIcon(icon, new Rect(r.x + 8, r.y + 8, 16, 16), Color.white);
        }

        /// <summary>Red warning triangle (+ optional reason icon: road = not connected, person = not enough population).</summary>
        /// <summary>Screen point at the middle of a building (for markers that sit on it).</summary>
        Vector2 OnBuilding(Building b)
        {
            bool vis;
            return gm.cam.WorldToGui(b.Center + Vector3.up * Mathf.Max(0.3f, b.def.height * 0.5f), out vis) / scale;
        }

        void Warning(Vector2 p, string reason)
        {
            // centred over the building: [!] alone, or [!][reason] as a pair
            float total = reason != null ? 26 + 2 + 18 : 26;
            float x = p.x - total / 2f, y = p.y - 12;
            var r = new Rect(x, y, 26, 24);
            DrawIcon("triangle-exclamation", new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0, 0, 0, 0.6f));
            DrawIcon("triangle-exclamation", r, Hex("E5452F"));
            if (reason != null)
            {
                var rr = new Rect(r.xMax + 2, r.y + 2, 18, 20);
                DrawIcon(reason, new Rect(rr.x - 1, rr.y - 1, rr.width + 2, rr.height + 2), new Color(0, 0, 0, 0.6f));
                DrawIcon(reason, rr, Hex("F2A33A"));
            }
        }

        void HpBar(Rect r, float frac)
        {
            Fill(r, new Color(0, 0, 0, 0.65f), 3);
            Color c = frac > 0.5f ? Hex("6BD24B") : frac > 0.25f ? Hex("F2C230") : Hex("E5452F");
            Fill(new Rect(r.x + 1, r.y + 1, (r.width - 2) * Mathf.Clamp01(frac), r.height - 2), c, 2);
        }

        // ================================================================== top HUD
        void Counter(Rect r, string value)
        {
            Fill(r, HudDark, 6);
            Border(r, HudEdge, Vector4.one * 2, Vector4.one * 6);
            // odometer cells
            int cells = Mathf.FloorToInt((r.width - 8) / 13f);
            for (int i = 1; i < cells; i++)
                Fill(new Rect(r.xMax - 4 - i * 13, r.y + 4, 1, r.height - 8), new Color(1, 1, 1, 0.08f));
            Text(new Rect(r.x, r.y, r.width - 8, r.height), value, 19, Color.white, TextAnchor.MiddleRight, true);
        }

        void DrawTopHud(bool attack)
        {
            var s = gm.state;
            float x0 = W / 2 - 356, y = 8;
            var hud = new Rect(x0 - 10, 2, 730, 40);
            Block(hud);

            if (!attack)
            {
                DrawIcon("coins", new Rect(x0, y, 30, 28), Hex("D8D8D0"));
                Counter(new Rect(x0 + 30, y + 1, 108, 26), s.coins.ToString());

                DrawIcon("money-check-dollar", new Rect(x0 + 146, y, 34, 28), Hex("F0A63A"));
                Counter(new Rect(x0 + 182, y + 1, 64, 26), s.bucks.ToString());
                var plus = new Rect(x0 + 248, y + 3, 22, 22);
                Box(plus, Hex("5AA9DA"), Color.white, 2, 4);
                DrawIcon("plus", new Rect(plus.x + 5, plus.y + 5, 12, 12), Color.white);
                if (Click(plus, "hud:plus")) gm.Toast("No shop for Credits here - you earn them by levelling up!");
            }
            else
            {
                // like the original: medal + score, stopwatch counting up from the first launch
                var a = gm.attack;
                DrawIcon("star", new Rect(x0 + 10, y, 28, 28), Hex("F2C230"));
                Counter(new Rect(x0 + 40, y + 1, 140, 26), a.score.ToString());
                DrawIcon("clock", new Rect(x0 + 192, y, 28, 28), Hex("D8D8D0"));
                float limit = a.def != null ? a.def.timeLimit : 0f;
                float elapsed = a.started ? Mathf.Clamp(limit - a.timeLeft, 0f, limit) : 0f;
                var tr = new Rect(x0 + 222, y + 1, 100, 26);
                Fill(tr, HudDark, 6);
                Border(tr, HudEdge, Vector4.one * 2, Vector4.one * 6);
                bool late = a.started && a.timeLeft < 10f;
                Text(new Rect(tr.x, tr.y, tr.width - 8, tr.height),
                    string.Format("{0:00}:{1:00.0}", Mathf.FloorToInt(elapsed / 60f), elapsed % 60f), 19,
                    late ? Hex("FF5A4A") : Color.white, TextAnchor.MiddleRight, true);
                if (Hover(tr)) Tip(new Rect(tr.x - 10, tr.yMax + 6, 150, 24), "Time limit " + Fmt(limit));
            }

            // level flask + xp bar
            float fx = attack ? x0 + 340 : x0 + 308;
            DrawIcon("flask", new Rect(fx, y - 2, 30, 32), Hex("5AA9DA"));
            Text(new Rect(fx + 22, y + 2, 20, 24), s.level.ToString(), 18, Color.white, TextAnchor.MiddleLeft, true, 1.2f);
            var xp = new Rect(fx + 40, y + 6, 104, 16);
            Fill(xp, HudDark, 4);
            Border(xp, HudEdge, Vector4.one * 2, Vector4.one * 4);
            Fill(new Rect(xp.x + 3, xp.y + 3, (xp.width - 6) * Mathf.Clamp01((float)s.xp / Catalog.XpForLevel(s.level)), xp.height - 6), Hex("3E8FD8"), 2);
            if (Hover(xp)) Tip(new Rect(xp.x - 20, xp.yMax + 6, 150, 24), s.xp + " / " + Catalog.XpForLevel(s.level) + " XP");

            if (!attack)
            {
                // population
                float px = fx + 170;
                int pop = gm.PopAvailable;
                DrawIcon("person-walking", new Rect(px, y - 1, 24, 30), Hex("47C65A"));
                Text(new Rect(px + 26, y, 70, 28), pop.ToString(), 19, pop < 0 ? Hex("FF5A4A") : Color.white, TextAnchor.MiddleLeft, true, 1.2f);
                var popR = new Rect(px, y, 70, 28);
                if (Hover(popR)) Tip(new Rect(px - 50, y + 32, 190, 40), "Free population: " + pop + "\nHouses " + gm.home.PopulationTotal + " / used " + gm.home.PopulationUsed);
            }

            // collections orb, mail, settings
            float rx = x0 + 600;
            var orb = new Rect(rx, y - 2, 32, 32);
            Fill(orb, Hex("7C55C9"), 16); Border(orb, Hex("C7B3F0"), Vector4.one * 2, Vector4.one * 16);
            DrawIcon("circle-dot", new Rect(orb.x + 8, orb.y + 8, 16, 16), Hex("E6DAFF"));
            if (Hover(orb)) Tip(new Rect(orb.x - 40, orb.yMax + 6, 110, 24), "Collections");
            if (Click(orb, "hud:orb")) { collectionsOpen = !collectionsOpen; gearOpen = false; }

            var mail = new Rect(rx + 44, y, 32, 28);
            DrawIcon("envelope", mail, Hex("EDEDED"));
            if (gm.raidActive)
            {
                Fill(new Rect(mail.xMax - 8, mail.y - 4, 14, 14), Hex("E5452F"), 7);
                Text(new Rect(mail.xMax - 8, mail.y - 5, 14, 14), "!", 11, Color.white, TextAnchor.MiddleCenter, true);
            }
            int requests = Online.I != null && !Tutorial.Active ? Online.I.incoming.Count : 0;
            if (requests > 0 && !gm.raidActive)
            {
                Fill(new Rect(mail.xMax - 8, mail.y - 4, 16, 16), Hex("3E8FD8"), 8);
                Text(new Rect(mail.xMax - 8, mail.y - 5, 16, 16), requests.ToString(), 10, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (Click(mail, "hud:mail"))
            {
                if (gm.raidActive) gm.Toast("Incoming attack! Defend your town!");
                else if (requests > 0) onlineOpen = true;
                else gm.Toast("Next raid in " + Fmt(s.raidTimer));
            }

            var gear = new Rect(rx + 88, y, 28, 28);
            DrawIcon("gear", gear, Hex("27B08A"));
            if (Click(gear, "btn:gear")) gearOpen = !gearOpen;
        }

        void Tip(Rect r, string text)
        {
            Fill(new Rect(r.x + 2, r.y + 2, r.width, r.height), new Color(0, 0, 0, 0.3f), 5);
            Box(r, Color.white, Hex("444444"), 1.5f, 5);
            Text(new Rect(r.x + 8, r.y, r.width - 16, r.height), text, 12, Ink, TextAnchor.MiddleLeft, false, 0, true);
        }

        /// <summary>The original's settings drop-down: sound + music sliders, mute toggles, zoom, full screen. Wrench = test tools.</summary>
        void DrawGearMenu()
        {
            float gx = W / 2 - 356 + 600 + 88;
            var r = new Rect(gx - 14, 40, 56, 262);
            Fill(new Rect(r.x + 3, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.3f), 10);
            Fill(r, new Color(0.05f, 0.06f, 0.06f, 0.88f), 10);
            Block(r);
            var teal = Hex("2ED19C");

            // sliders: left = sound (everything), right = music
            float master = PlayerPrefs.GetFloat("mm_master", 1f);
            float musicVol = gm.music != null ? gm.music.Volume : 0.6f;
            var s1 = new Rect(r.x + 10, r.y + 12, 14, 104);
            var s2 = new Rect(r.x + 32, r.y + 12, 14, 104);
            float v;
            if (VSlider(s1, master, teal, out v, "sound")) { PlayerPrefs.SetFloat("mm_master", v); AudioListener.volume = v; }
            if (VSlider(s2, musicVol, teal, out v, "music") && gm.music != null) gm.music.Volume = v;
            if (Hover(s1)) Tip(new Rect(r.x - 110, s1.y + 40, 104, 24), "Sound " + Mathf.RoundToInt(master * 100) + "%");
            if (Hover(s2)) Tip(new Rect(r.x - 110, s2.y + 40, 104, 24), "Music " + Mathf.RoundToInt(musicVol * 100) + "%");

            // mute toggles
            bool allMuted = master <= 0.001f;
            var mute = new Rect(r.x + 8, r.y + 124, 18, 18);
            DrawIcon(allMuted ? "volume-xmark" : "volume-high", mute, allMuted ? new Color(0.5f, 0.5f, 0.5f) : Color.white);
            if (Click(mute, "menu:mute"))
            {
                float back = PlayerPrefs.GetFloat("mm_master_last", 1f);
                if (allMuted) { PlayerPrefs.SetFloat("mm_master", back); AudioListener.volume = back; }
                else { PlayerPrefs.SetFloat("mm_master_last", master); PlayerPrefs.SetFloat("mm_master", 0f); AudioListener.volume = 0f; }
            }
            var note = new Rect(r.x + 31, r.y + 124, 18, 18);
            bool musicMuted = gm.music != null && gm.music.Muted;
            DrawIcon("music", note, musicMuted ? new Color(0.5f, 0.5f, 0.5f) : Color.white);
            if (Click(note, "menu:music") && gm.music != null) gm.music.Muted = !gm.music.Muted;

            // zoom
            var zin = new Rect(r.x + 7, r.y + 156, 20, 20);
            var zout = new Rect(r.x + 30, r.y + 156, 20, 20);
            DrawIcon("magnifying-glass-plus", zin, teal);
            DrawIcon("magnifying-glass-minus", zout, teal);
            if (Click(zin, "menu:zoomin")) gm.cam.size = Mathf.Clamp(gm.cam.size - 1.5f, gm.cam.minSize, gm.cam.maxSize);
            if (Click(zout, "menu:zoomout")) gm.cam.size = Mathf.Clamp(gm.cam.size + 1.5f, gm.cam.minSize, gm.cam.maxSize);

            // full screen (the little TV)
            var tv = new Rect(r.x + 8, r.y + 188, 40, 30);
            Box(tv, new Color(0, 0, 0, 0), teal, 2.5f, 4);
            DrawIcon("expand", new Rect(tv.x + 11, tv.y + 6, 18, 18), teal);
            if (Hover(tv)) Tip(new Rect(r.x - 110, tv.y, 104, 24), "Full screen");
            if (Click(tv, "menu:fullscreen")) ToggleFullscreen();

            // test tools
            var dev = new Rect(r.x + 18, r.y + 230, 20, 20);
            DrawIcon("wrench", dev, devOpen ? Hex("F2C230") : new Color(0.7f, 0.7f, 0.7f));
            if (Hover(dev)) Tip(new Rect(r.x - 110, dev.y, 104, 24), "Test tools");
            if (Click(dev, "menu:dev")) devOpen = !devOpen;

            if (Event.current.type == EventType.MouseDown && !r.Contains(Event.current.mousePosition)) gearOpen = false;
        }

        string activeSlider;   // the slider you pressed on keeps the mouse until you let go

        bool VSlider(Rect r, float value, Color c, out float newValue, string id)
        {
            newValue = value;
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0.15f, 0.15f, 0.15f), 3);
            float h = r.height * Mathf.Clamp01(value);
            Fill(new Rect(r.x, r.yMax - h, r.width, h), c, 2);
            var e = Event.current;
            if (e.button != 0) return false;
            // grab only when the press lands on THIS slider (a little padding above/below, none sideways so
            // neighbouring sliders can't steal each other's clicks)
            if (e.type == EventType.MouseDown && new Rect(r.x - 2, r.y - 6, r.width + 4, r.height + 12).Contains(e.mousePosition))
                activeSlider = id;
            if (e.type == EventType.MouseUp && activeSlider == id) { activeSlider = null; e.Use(); return false; }
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && activeSlider == id)
            {
                newValue = Mathf.Clamp01(1f - (e.mousePosition.y - r.y) / r.height);
                e.Use();
                return true;
            }
            return false;
        }

        /// <summary>Developer tools. Toggle with F1, the DEV button (bottom-left) or the wrench in settings.</summary>
        void DrawDevMenu()
        {
            var r = new Rect(8, 112, 214, 514);
            Fill(new Rect(r.x + 4, r.y + 4, r.width, r.height), new Color(0, 0, 0, 0.35f), 10);
            Fill(r, new Color(0.08f, 0.09f, 0.1f, 0.94f), 10);
            Border(r, Hex("F2C230"), Vector4.one * 2, Vector4.one * 10);
            Block(r);
            Text(new Rect(r.x + 12, r.y + 6, 150, 24), "DEV MENU", 16, Hex("F2C230"), TextAnchor.MiddleLeft, true);
            var x = new Rect(r.xMax - 26, r.y + 8, 18, 18);
            DrawIcon("xmark", x, Color.white);
            if (Click(x, "menu:devclose")) { devOpen = false; return; }

            float y = r.y + 34;
            System.Func<string, string, bool> item = (icon, label) =>
            {
                var ir = new Rect(r.x + 8, y, r.width - 16, 25);
                y += 26;
                if (Hover(ir)) Fill(ir, new Color(1, 1, 1, 0.12f), 5);
                DrawIcon(icon, new Rect(ir.x + 6, ir.y + 5, 15, 15), Hex("F2C230"));
                Text(new Rect(ir.x + 28, ir.y, ir.width - 28, ir.height), label, 13, Color.white, TextAnchor.MiddleLeft, true);
                return Click(ir, "menu:dev:" + label);
            };
            var st = gm.state;
            if (item("coins", "+100,000 Monsterbucks")) st.coins += 100000;
            if (item("money-check-dollar", "+100 Credits")) st.bucks += 100;
            if (item("flask", "+500 XP")) gm.AddXp(500);
            if (item("star", "Level up")) gm.DevLevelUp();
            if (item("lock", "Unlock everything (level 10)")) { while (st.level < 10) gm.DevLevelUp(); }
            if (item("dragon", "+5 of every monster")) gm.DevAllMonsters(5);
            if (item("circle-dot", "+1 of every collectable")) foreach (var it in Catalog.Items) st.AddCollectable(it.id, 1);
            if (item("clock", "Finish all construction")) gm.DevFinishConstruction();
            if (item("coins", "Fill all shop income")) gm.DevFillIncome();
            if (item("hammer", "Repair everything (free)")) gm.DevRepairFree();
            if (item("skull", "Raid now")) gm.StartRaid();
            if (item("xmark", "Kill all monsters")) gm.DevKillMonsters();
            if (item("gauge-high", "Game speed  x" + gm.SimSpeed)) gm.SimSpeed = gm.SimSpeed >= 60 ? 1 : gm.SimSpeed >= 10 ? 60 : 10;
            if (item("bolt", Tutorial.Active ? "Skip tutorial" : "Replay tutorial (resets save)"))
            {
                if (Tutorial.Active) Tutorial.I.Skip(); else { gm.ResetSave(); devOpen = false; }
            }
            if (item("floppy-disk", "Export town to code")) { string exportedTo = TownExporter.Export(gm.ActiveTown ?? gm.home); gm.Toast("Exported (also copied to clipboard)"); Debug.Log(exportedTo); }
            if (item("floppy-disk", "Save now")) { gm.Save(); gm.Toast("Saved!"); }
            if (item("rotate-left", "Reset save")) { gm.ResetSave(); devOpen = false; }
            Text(new Rect(r.x + 10, r.yMax - 22, r.width - 20, 18), "F1 toggles this menu", 11, new Color(1, 1, 1, 0.45f), TextAnchor.MiddleLeft);
        }

        // ================================================================== pickups (drops)
        /// <summary>Money / XP / collectables bob where they dropped. Hover the mouse over one and it flies up into the HUD.</summary>
        void DrawPickups()
        {
            bool repaint = Event.current.type == EventType.Repaint;
            Vector2 mouse = Event.current.mousePosition;
            float x0 = W / 2 - 356;
            bool attack = gm.mode == GameMode.Attack;
            Vector2 moneyTarget = attack ? new Vector2(x0 + 24, 22) : new Vector2(x0 + 84, 22);
            Vector2 xpTarget = new Vector2((attack ? x0 + 340 : x0 + 308) + 92, 22);
            Vector2 itemTarget = new Vector2(x0 + 616, 14);
            var done = new List<GameManager.Pickup>();
            foreach (var p in gm.pickups)
            {
                Vector2 pos;
                if (!p.flying)
                {
                    if (p.town != gm.ActiveTown) continue;
                    bool vis;
                    float bob = Mathf.Sin(Time.time * 3f + p.world.x * 3f) * 0.08f;
                    pos = gm.cam.WorldToGui(p.world + Vector3.up * bob, out vis) / scale;
                    if (!vis) continue;
                    if (repaint && (Vector2.Distance(mouse, pos) < 26f || p.age > GameManager.PickupAutoCollect))
                    {
                        p.flying = true;
                        p.from = pos;
                        p.flyT = 0f;
                    }
                }
                else
                {
                    if (repaint) p.flyT += Time.deltaTime / 0.55f;
                    Vector2 target = p.kind == GameManager.Pickup.Money ? moneyTarget : p.kind == GameManager.Pickup.Xp ? xpTarget : itemTarget;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p.flyT));
                    pos = Vector2.Lerp(p.from, target, k) + Vector2.up * -Mathf.Sin(k * Mathf.PI) * 60f;
                    if (p.flyT >= 1f) done.Add(p);
                }
                DrawPickup(p, pos);
            }
            foreach (var p in done) { gm.Apply(p); gm.pickups.Remove(p); }
        }

        void DrawPickup(GameManager.Pickup p, Vector2 c)
        {
            if (p.kind == GameManager.Pickup.Money)
            {
                // bigger amounts look richer: a coin, a stack of bills, a money bag
                int tier = p.amount < 100 ? 0 : p.amount < 400 ? 1 : 2;
                float size = tier == 0 ? 30f : tier == 1 ? 40f : 44f;
                GUI.DrawTexture(new Rect(c.x - size / 2, c.y - size / 2, size, size), MoneyIcon(tier), ScaleMode.ScaleToFit, true);
            }
            else if (p.kind == GameManager.Pickup.Xp)
            {
                var r = new Rect(c.x - 9, c.y - 12, 18, 24);
                DrawIcon("droplet", new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3, r.height + 3), Hex("0D2C5E"));
                DrawIcon("droplet", r, Hex("3E8FD8"));
            }
            else
            {
                var it = Catalog.Item(p.item);
                var r = new Rect(c.x - 16, c.y - 16, 32, 32);
                Fill(new Rect(r.x + 1, r.y + 2, 32, 32), new Color(0, 0, 0, 0.3f), 16);
                Box(r, Hex("1E5E4E"), Hex("2ED19C"), 3, 16);
                if (it != null) DrawIcon(it.icon, new Rect(r.x + 7, r.y + 7, 18, 18), it.color);
            }
        }

        // ---- money pickup art, painted once from simple shapes (coin / bill stack / money bag), with a teal glow edge
        static readonly Texture2D[] moneyIcons = new Texture2D[3];

        static Texture2D MoneyIcon(int tier)
        {
            if (moneyIcons[tier] != null) return moneyIcons[tier];
            const int N = 96;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "money" + tier, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            Color glow = new Color(0.22f, 0.86f, 0.68f), dark = new Color(0.1f, 0.16f, 0.15f);
            Color silver = new Color(0.88f, 0.9f, 0.88f), silverD = new Color(0.62f, 0.67f, 0.65f);
            Color bill = new Color(0.36f, 0.72f, 0.42f), billL = new Color(0.62f, 0.86f, 0.62f);
            Color sack = new Color(0.86f, 0.76f, 0.56f), sackD = new Color(0.6f, 0.47f, 0.3f);
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    var q = new Vector2((i + 0.5f) / N - 0.5f, (j + 0.5f) / N - 0.5f);
                    Color acc = new Color(0, 0, 0, 0);
                    float px1 = 1f / N;
                    if (tier == 0)
                    {
                        float d = Circ(q, Vector2.zero, 0.25f);
                        Over(ref acc, d - 0.08f, glow, px1);
                        Over(ref acc, d - 0.025f, dark, px1);
                        Over(ref acc, d, silver, px1);
                        Over(ref acc, Mathf.Abs(Circ(q, Vector2.zero, 0.17f)) - 0.014f, silverD, px1);
                        Over(ref acc, Circ(q, new Vector2(-0.08f, 0.08f), 0.05f), new Color(1, 1, 1, 0.7f), px1);
                    }
                    else if (tier == 1)
                    {
                        Over(ref acc, HexSdf(q, 0.43f), glow, px1);
                        Over(ref acc, HexSdf(q, 0.37f), new Color(0.12f, 0.24f, 0.24f, 0.92f), px1);
                        for (int k = 0; k < 3; k++)
                        {
                            var bc = new Vector2(-0.03f + k * 0.03f, -0.09f + k * 0.08f);
                            float d = RBox(q, bc, new Vector2(0.24f, 0.12f), 0.025f);
                            Over(ref acc, d - 0.022f, dark, px1);
                            Over(ref acc, d, bill, px1);
                            Over(ref acc, RBox(q, bc, new Vector2(0.19f, 0.075f), 0.02f) , new Color(billL.r, billL.g, billL.b, 0.35f), px1);
                            Over(ref acc, Circ(q, bc, 0.05f), billL, px1);
                        }
                    }
                    else
                    {
                        float body = Circ(q, new Vector2(0, -0.08f), 0.27f);
                        float neck = RBox(q, new Vector2(0, 0.19f), new Vector2(0.07f, 0.06f), 0.02f);
                        float tuft = Mathf.Min(Circ(q, new Vector2(-0.08f, 0.28f), 0.075f), Circ(q, new Vector2(0.08f, 0.28f), 0.075f));
                        float d = Mathf.Min(body, Mathf.Min(neck, tuft));
                        Over(ref acc, d - 0.08f, glow, px1);
                        Over(ref acc, d - 0.025f, dark, px1);
                        Over(ref acc, d, sack, px1);
                        Over(ref acc, Circ(q, new Vector2(-0.1f, -0.02f), 0.09f), new Color(1, 1, 1, 0.25f), px1);
                        Over(ref acc, RBox(q, new Vector2(0, 0.14f), new Vector2(0.11f, 0.025f), 0.015f), sackD, px1);
                        // a few coins spilling out at the bottom
                        foreach (var cc in new[] { new Vector2(0.17f, -0.3f), new Vector2(0.29f, -0.25f), new Vector2(-0.2f, -0.32f) })
                        {
                            Over(ref acc, Circ(q, cc, 0.075f) - 0.02f, dark, px1);
                            Over(ref acc, Circ(q, cc, 0.075f), silver, px1);
                            Over(ref acc, Mathf.Abs(Circ(q, cc, 0.045f)) - 0.008f, silverD, px1);
                        }
                    }
                    px[j * N + i] = acc;
                }
            tex.SetPixels(px);
            tex.Apply();
            moneyIcons[tier] = tex;
            return tex;
        }

        static float Circ(Vector2 p, Vector2 c, float r) { return (p - c).magnitude - r; }

        static float RBox(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
        }

        static float HexSdf(Vector2 p, float r)
        {
            // flat-sided hexagon (points left and right)
            p = new Vector2(Mathf.Abs(p.y), Mathf.Abs(p.x));
            Vector2 k = new Vector2(-0.8660254f, 0.5f);
            p -= 2f * Mathf.Min(Vector2.Dot(k, p), 0f) * k;
            p -= new Vector2(Mathf.Clamp(p.x, -0.5773503f * r, 0.5773503f * r), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        /// <summary>Paints colour c over acc wherever the shape distance d is inside (anti-aliased edge).</summary>
        static void Over(ref Color acc, float d, Color c, float px)
        {
            float a = Mathf.Clamp01(0.5f - d / px) * c.a;
            if (a <= 0f) return;
            float outA = a + acc.a * (1f - a);
            Color rgb = (c * a + acc * (acc.a * (1f - a))) / outA;
            acc = new Color(rgb.r, rgb.g, rgb.b, outA);
        }

        // ================================================================== collection book
        void DrawCollections()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));
            Block(new Rect(0, 0, W, H));
            int pages = Mathf.CeilToInt(Catalog.Sets.Count / 3f);
            collectionPage = Mathf.Clamp(collectionPage, 0, pages - 1);
            var r = new Rect(W / 2 - 230, H / 2 - 175, 460, 330);
            Fill(new Rect(r.x + 5, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.35f), 20);
            Box(r, Hex("D9DAEC"), Color.white, 6, 20);
            // dotted texture
            for (int yy = 0; yy < 14; yy++)
                for (int xx = 0; xx < 20; xx++)
                    if ((xx + yy) % 2 == 0) Fill(new Rect(r.x + 14 + xx * 22, r.y + 14 + yy * 22, 3, 3), new Color(0.6f, 0.62f, 0.8f, 0.25f), 1.5f);

            var close = new Rect(r.xMax - 26, r.y - 8, 30, 30);
            Box(close, Hex("D9452F"), Color.white, 3, 15);
            DrawIcon("xmark", new Rect(close.x + 8, close.y + 8, 14, 14), Color.white);
            if (Click(close, "col:close")) { collectionsOpen = false; return; }

            string tip = null; Rect tipAnchor = default(Rect);
            for (int row = 0; row < 3; row++)
            {
                int si = collectionPage * 3 + row;
                if (si >= Catalog.Sets.Count) break;
                var set = Catalog.Sets[si];
                float y = r.y + 24 + row * 96;
                for (int k = 0; k < 3; k++)
                {
                    var it = Catalog.Item(set.items[k]);
                    var c = new Rect(r.x + 40 + k * 86, y, 70, 70);
                    Box(c, Hex("A9B3CC"), Hex("8D97B5"), 2, 35);
                    if (it != null) DrawIcon(it.icon, new Rect(c.x + 16, c.y + 16, 38, 38), it.color);
                    int n = gm.state.GetCollectable(set.items[k]);
                    var badge = new Rect(c.xMax - 20, c.y - 2, 24, 22);
                    Box(badge, n > 0 ? Hex("2BA79A") : Hex("585953"), Color.white, 2, 11);
                    Text(badge, n.ToString(), 12, Color.white, TextAnchor.MiddleCenter, true);
                    if (Hover(c) && it != null) { tip = it.name; tipAnchor = c; }
                }
                Text(new Rect(r.x + 292, y + 16, 30, 36), "=", 34, Hex("5A5F7A"), TextAnchor.MiddleCenter, true);
                var rc = new Rect(r.x + 330, y - 4, 78, 78);
                bool can = gm.CanTrade(set);
                Box(rc, can ? Hex("F6E7A1") : Hex("A9B3CC"), can ? Hex("F2C230") : Hex("8D97B5"), can ? 4 : 2, 39);
                var thumb = set.rewardIsMonster ? Thumbs.Monster(set.reward) : Thumbs.Building(set.reward);
                if (thumb != null) GUI.DrawTexture(new Rect(rc.x + 6, rc.y + 6, rc.width - 12, rc.height - 12), thumb, ScaleMode.ScaleToFit);
                string rewardName = set.rewardIsMonster ? Catalog.Monster(set.reward).name : Catalog.Building(set.reward).name;
                if (set.rewardCount > 1) rewardName = set.rewardCount + "x " + rewardName;
                if (Hover(rc)) { tip = can ? "Trade in for: " + rewardName + "!" : rewardName + " - collect all three"; tipAnchor = rc; }
                if (can && Click(rc, "col:trade" + si)) gm.Trade(set);
            }

            // page arrows + dots
            var left = new Rect(r.x - 26, r.center.y - 26, 52, 52);
            var right = new Rect(r.xMax - 26, r.center.y - 26, 52, 52);
            foreach (var a in new[] { left, right })
            {
                bool isLeft = a == left;
                bool enabled = isLeft ? collectionPage > 0 : collectionPage < pages - 1;
                Box(a, Hex("C9CBE0"), Color.white, 4, 26);
                DrawIcon(isLeft ? "arrow-left" : "arrow-right", new Rect(a.x + 14, a.y + 14, 24, 24), enabled ? Hex("4A4F6A") : new Color(0.3f, 0.3f, 0.4f, 0.3f));
                if (enabled && Click(a, isLeft ? "col:prev" : "col:next")) collectionPage += isLeft ? -1 : 1;
            }
            for (int pgi = 0; pgi < pages; pgi++)
                Fill(new Rect(r.center.x - pages * 9 + pgi * 18, r.yMax - 22, 10, 10), pgi == collectionPage ? Hex("2A2D3E") : Hex("A9ABC4"), 5);

            if (tip != null) Tip(new Rect(tipAnchor.center.x - 90, tipAnchor.yMax + 4, 180, 24), tip);
        }

        // ================================================================== town sign typing
        void HandleSignTyping()
        {
            if (!gm.signEditing) return;
            if (gm.mode != GameMode.Home) { gm.EndSignEdit(); return; }
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape) { gm.EndSignEdit(); e.Use(); }
            else if (e.keyCode == KeyCode.Backspace) { gm.SignBackspace(); e.Use(); }
            else if (e.character != '\0' && (char.IsLetterOrDigit(e.character) || e.character == ' ' || "!?&'-.".IndexOf(e.character) >= 0))
            { gm.SignType(e.character); e.Use(); }
        }

        bool MenuItem(Rect r, string icon, string label)
        {
            if (Hover(r)) Fill(r, new Color(1, 1, 1, 0.5f), 5);
            DrawIcon(icon, new Rect(r.x + 6, r.y + 6, 16, 16), new Color(0, 0, 0, 0.7f));
            Text(new Rect(r.x + 30, r.y, r.width - 30, r.height), label, 14, Ink, TextAnchor.MiddleLeft, true);
            return Click(r, "menu:" + label);
        }

        void DrawGlobe()
        {
            var r = new Rect(16, 54, 50, 50);
            Fill(new Rect(r.x + 2, r.y + 3, 50, 50), new Color(0, 0, 0, 0.35f), 25);
            Box(r, Hex("B9D99A"), Hex("E8D9A8"), 4, 25);
            DrawIcon("globe", new Rect(r.x + 10, r.y + 10, 30, 30), Hex("3A86C8"));
            Block(r);
            if (Hover(r)) Tip(new Rect(r.xMax + 6, r.y + 12, 120, 24), "World Map");
            if (Click(r, "btn:globe")) gm.OpenMap();
        }

        // ================================================================== build tray (replica)
        const float PanelW = 650f, PanelH = 155f, TabH = 30f, Bd = 5f, CardW = 103f;

        static readonly string[] TabIcons = { "star", "house", "coins", "shield-halved", "road", "bomb", "dragon" };

        Color TabColor(int i) { return i == 0 ? TabStar : i == 5 ? TabBomb : i == 6 ? TabMonster : PanelFill; }

        Rect TabRect(float ox, float ty, int i)
        {
            float group = ox + (PanelW - (5 * 65 + 4 * 4)) * 0.5f;
            float x = i == 0 ? ox + 20 : i == 6 ? ox + PanelW - 20 - 65 : group + (i - 1) * 69;
            return new Rect(x, ty, 65, TabH);
        }

        void DrawTab(Rect r, int i, bool active)
        {
            if (active) r.height += Bd;
            if (!active) Border(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 2), new Color(0, 0, 0, 0.35f), new Vector4(2, 2, 2, 0), Vector4.zero);
            else Border(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height - Bd + 2), new Color(0, 0, 0, 0.35f), new Vector4(2, 2, 2, 0), Vector4.zero);
            Fill(r, TabColor(i));
            Border(r, PanelEdge, new Vector4(Bd, Bd, Bd, 0), Vector4.zero);
            DrawIcon(TabIcons[i], new Rect(r.x + r.width / 2 - 9, r.y + 7, 18, 18), new Color(0, 0, 0, active ? 0.85f : 0.58f));
        }

        List<BuildingDef> TabItems()
        {
            var list = new List<BuildingDef>();
            foreach (var d in Catalog.Buildings)
            {
                if (d.category == BuildingCategory.Special) continue;
                bool add = false;
                switch (tab)
                {
                    case Tab.Featured: add = gm.IsUnlocked(d) && d.category != BuildingCategory.Road && d.costCoins > 0 && d.costCoins <= Mathf.Max(600, gm.state.coins); break;
                    case Tab.Homes: add = d.category == BuildingCategory.Residential; break;
                    case Tab.Shops: add = d.category == BuildingCategory.Commercial; break;
                    case Tab.Defense: add = (d.category == BuildingCategory.Defense && !d.trap && !d.mobile) || d.wall; break;
                    case Tab.Roads: add = d.category == BuildingCategory.Road || (d.category == BuildingCategory.Decoration && !d.wall); break;
                    case Tab.Bombs: add = d.trap || d.mobile; break;
                }
                if (add && d.rewardOnly && gm.state.GetItem(d.id) <= 0) add = false;
                if (add) list.Add(d);
            }
            if (tab == Tab.Bombs)
            {
                var border = new List<string> { "basic_bomb", "tank", "missile_tank", "air_mine" };
                list.Sort((a, b) =>
                {
                    int ia = border.IndexOf(a.id), ib = border.IndexOf(b.id);
                    return (ia < 0 ? 999 : ia).CompareTo(ib < 0 ? 999 : ib);
                });
            }
            if (tab == Tab.Defense)
            {
                // same order as the original's defense tab; anything not listed goes at the end
                var order = new List<string> { "sandbag_wall", "machine_gun_nest", "b1_missile", "flame_thrower", "rocket_turret",
                    "cannon", "microwave_gun", "ionray", "platoon_barracks", "missile_silo" };
                list.Sort((a, b) =>
                {
                    int ia = order.IndexOf(a.id), ib = order.IndexOf(b.id);
                    return (ia < 0 ? 999 : ia).CompareTo(ib < 0 ? 999 : ib);
                });
            }
            return list;
        }

        void DrawTray()
        {
            float ox = (W - PanelW) * 0.5f, ty = H - PanelH - TabH + 1, py = H - PanelH;
            var panel = new Rect(ox, py, PanelW, PanelH);
            Block(new Rect(ox, ty - 4, PanelW, PanelH + TabH + 4));

            for (int i = 0; i < 7; i++) if (i != (int)tab) DrawTab(TabRect(ox, ty, i), i, false);

            // panel with soft shadow, 5px light rim, rounded top corners
            Fill(new Rect(panel.x + 5, panel.y - 5, panel.width, panel.height), new Color(0, 0, 0, 0.35f), new Vector4(10, 10, 0, 0));
            Fill(panel, PanelFill, new Vector4(10, 10, 0, 0));
            Border(panel, PanelEdge, new Vector4(Bd, Bd, Bd, 0), new Vector4(10, 10, 0, 0));

            DrawTab(TabRect(ox, ty, (int)tab), (int)tab, true);

            for (int i = 0; i < 7; i++)
                if (Click(new Rect(TabRect(ox, ty, i).x, ty, 65, TabH + Bd), "tab:" + ((Tab)i).ToString())) { tab = (Tab)i; page = 0; gm.build.Cancel(); }

            int count = tab == Tab.Monsters ? Catalog.Monsters.Count : TabItems().Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / 5f));
            page = Mathf.Clamp(page, 0, pages - 1);
            if (Arrow(new Vector2(ox + 26, py + 77), false, page > 0)) page--;
            if (Arrow(new Vector2(ox + PanelW - 26, py + 77), true, page < pages - 1)) page++;

            BuildingDef hovered = null; MonsterDef hoveredM = null; Rect hoveredRect = default(Rect);
            if (tab == Tab.Monsters)
            {
                for (int k = 0; k < 5; k++)
                {
                    int idx = page * 5 + k;
                    if (idx >= Catalog.Monsters.Count) break;
                    var r = new Rect(ox + 52 + k * 113, py + 10, CardW, 110);
                    if (MonsterCard(r, Catalog.Monsters[idx], k)) { hoveredM = Catalog.Monsters[idx]; hoveredRect = r; }
                }
            }
            else
            {
                var items = TabItems();
                for (int k = 0; k < 5; k++)
                {
                    int idx = page * 5 + k;
                    if (idx >= items.Count) break;
                    var r = new Rect(ox + 52 + k * 113, py + 10, CardW, 110);
                    if (BuildCard(r, items[idx], k)) { hovered = items[idx]; hoveredRect = r; }
                }
            }
            if (hovered != null) BuildingTooltip(hovered, hoveredRect);
            if (hoveredM != null) MonsterTooltip(hoveredM, hoveredRect);
        }

        bool Arrow(Vector2 c, bool right, bool enabled)
        {
            var r = new Rect(c.x - 11, c.y - 11, 22, 22);
            DrawIcon(right ? "circle-right" : "circle-left", r, enabled ? new Color(0, 0, 0, 0.62f) : new Color(0.27f, 0.29f, 0.23f, 0.42f));
            return enabled && Click(new Rect(r.x - 6, r.y - 20, 34, 62), right ? "tray:next" : "tray:prev");
        }

        void CountBadge(Vector2 pos, int n, Color cardColor)
        {
            string s = n.ToString();
            float w = Mathf.Max(24, 12 + s.Length * 7);
            var r = new Rect(pos.x - 4, pos.y - 4, w, 24);
            Fill(r, cardColor, 12);
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), Badge, 10);
            Text(r, s, 12, Color.white, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Returns true while hovered.</summary>
        string shakeId; float shakeAt = -10f;

        bool BuildCard(Rect r, BuildingDef d, int k)
        {
            // a little "nope" wiggle when you click a card you don't own any of
            if (shakeId == d.id)
            {
                float st = Time.unscaledTime - shakeAt;
                if (st < 0.4f) r.x += Mathf.Sin(st * 55f) * 5f * (1f - st / 0.4f);
            }
            Color cc = k % 2 == 0 ? CardA : CardB;
            bool active = gm.build.state == BuildController.State.Placing && gm.build.placing == d;
            Fill(r, cc);
            if (active) Border(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Hex("F2C230"), Vector4.one * 3, Vector4.one * 3);

            var thumb = Thumbs.Building(d.id);
            if (thumb != null) GUI.DrawTexture(new Rect(r.x + 4, r.y + 2, r.width - 8, 68), thumb, ScaleMode.ScaleToFit);
            // badge = how many you own but haven't placed yet (bought or rewarded); placing uses one up
            int owned = gm.state.GetItem(d.id);
            CountBadge(new Vector2(r.x, r.y), owned, cc);

            bool locked = !gm.IsUnlocked(d);
            if (locked)
            {
                LockPill(new Rect(r.x + 11, r.y + 72, 80, 22), d.unlockLevel);
                if (d.costCoins > 0 && d.costBucks > 0) LockPill(new Rect(r.x + 11, r.y + 97, 80, 22), d.unlockLevel);
            }
            else
            {
                float yy = r.y + 72;
                if (d.costCoins > 0)
                {
                    if (Pill(new Rect(r.x + 11, yy, 80, 22), BuyFill, BuyEdge, "coins", d.costCoins.ToString(), gm.state.coins >= d.costCoins, "card:" + d.id))
                        BuyAndPlace(d, false);
                    yy += 25;
                }
                if (d.costBucks > 0)
                {
                    if (Pill(new Rect(r.x + 11, yy, 80, 22), MbFill, MbEdge, "money-check-dollar", d.costBucks.ToString(), gm.state.bucks >= d.costBucks, "card:" + d.id))
                        BuyAndPlace(d, true);
                }
            }
            // clicking the picture places one you already own; with none owned it just shakes (use the buy button)
            if (Click(new Rect(r.x, r.y, r.width, 70), "card:" + d.id))
            {
                if (active) gm.build.Cancel();                 // clicking the one you're already placing puts it away
                else if (owned > 0) gm.build.BeginPlace(d, d.costCoins <= 0);
                else { shakeId = d.id; shakeAt = Time.unscaledTime; }
            }
            return Hover(r);
        }

        void BuyAndPlace(BuildingDef d, bool bucks)
        {
            // in the tutorial the free house is already in your inventory: just place it
            if (Tutorial.Active && gm.state.GetItem(d.id) > 0) { gm.build.BeginPlace(d, bucks); return; }
            if (gm.BuyBuilding(d, bucks)) gm.build.BeginPlace(d, bucks);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void MM_ToggleFullscreen();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void MM_GoLandscape();
#endif

        /// <summary>A phone held upright: the game is landscape-only, so ask to turn it (and offer full screen +
        /// sideways lock, which Android browsers allow).</summary>
        bool PortraitPhone { get { return Application.isMobilePlatform && Screen.height > Screen.width; } }

        void DrawRotateOverlay()
        {
            var full = new Rect(0, 0, W, H);
            Fill(full, Hex("16200F"));
            float cx = W / 2, cy = H * 0.38f;
            // a little phone turning sideways
            var old = GUI.matrix;
            float a = Mathf.Repeat(Time.unscaledTime, 2.4f);
            float ang = a < 0.8f ? 0f : a < 1.4f ? Mathf.SmoothStep(0f, -90f, (a - 0.8f) / 0.6f) : -90f;
            GUIUtility.RotateAroundPivot(ang, new Vector2(cx, cy) * scale);
            Box(new Rect(cx - 55, cy - 95, 110, 190), Hex("2B2B2B"), Hex("F2C230"), 6, 16);
            Fill(new Rect(cx - 44, cy - 78, 88, 150), Hex("8CC63F"), 4);
            Fill(new Rect(cx - 12, cy + 78, 24, 6), Hex("F2C230"), 3);
            GUI.matrix = old;

            Text(new Rect(0, cy + 150, W, 50), "TURN YOUR PHONE SIDEWAYS", 34, Hex("F2C230"), TextAnchor.MiddleCenter, true, 2f);
            Text(new Rect(40, cy + 200, W - 80, 60), "MONSTERMIND IS PLAYED IN LANDSCAPE.", 18, Color.white, TextAnchor.MiddleCenter, true, 1f, true);
            var b = new Rect(cx - 170, cy + 280, 340, 70);
            if (SmallButton(b, "TAP TO PLAY FULL SCREEN", Hex("3FA34D"), "rotate:full"))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                MM_GoLandscape();   // happens as your finger lifts (browsers need a real tap)
#endif
            }
            var e = Event.current;
            if (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel) e.Use();
        }
        /// <summary>In a web build, full screen goes through Plugins/WebGL/MonsterMindFullscreen.jslib (browsers are fussy).</summary>
        static void ToggleFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MM_ToggleFullscreen();
#else
            Screen.fullScreen = !Screen.fullScreen;
#endif
        }

        bool MonsterCard(Rect r, MonsterDef m, int k)
        {
            Color cc = k % 2 == 0 ? CardA : CardB;
            Fill(r, cc);
            var thumb = Thumbs.Monster(m.id);
            if (thumb != null) GUI.DrawTexture(new Rect(r.x + 4, r.y + 2, r.width - 8, 68), thumb, ScaleMode.ScaleToFit);
            CountBadge(new Vector2(r.x, r.y), gm.state.GetMonster(m.id), cc);
            if (!m.Buyable)
            {
                var np = new Rect(r.x + 11, r.y + 72, 80, 22);
                Box(np, LockFill, LockEdge, 2, 6);
                DrawIcon("circle-dot", new Rect(np.x + 7, np.y + 4, 14, 14), Hex("C7B3F0"));
                Text(new Rect(np.x + 24, np.y, np.width - 30, np.height), "N/A", 13, Color.white, TextAnchor.MiddleRight, true, 0.8f);
            }
            else if (gm.state.level < m.unlockLevel) LockPill(new Rect(r.x + 11, r.y + 72, 80, 22), m.unlockLevel);
            else if (Pill(new Rect(r.x + 11, r.y + 72, 80, 22), BuyFill, BuyEdge, "coins", m.costCoins.ToString(), gm.state.coins >= m.costCoins, "buy:" + m.id))
                gm.BuyMonster(m);
            return Hover(r);
        }

        bool Pill(Rect r, Color fill, Color edge, string icon, string value, bool affordable, string id = null)
        {
            bool hover = Hover(r);
            Color f = hover ? Color.Lerp(fill, Color.white, 0.15f) : fill;
            if (!affordable) f = Color.Lerp(f, Color.gray, 0.45f);
            Box(r, f, edge, 2, 6);
            Fill(new Rect(r.x + 3, r.y + 2, r.width - 6, 2), new Color(1, 1, 1, 0.3f), 1);
            // icon with dark outline like the replica's text-shadow
            var ir = new Rect(r.x + 7, r.y + 3, 18, 16);
            foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                DrawIcon(icon, new Rect(ir.x + o.x, ir.y + o.y, ir.width, ir.height), Color.black);
            DrawIcon(icon, ir, PanelEdge);
            Text(new Rect(r.x + 28, r.y, r.width - 36, r.height), value, 14, affordable ? Color.white : new Color(1, 0.8f, 0.8f), TextAnchor.MiddleRight, true, 0.8f);
            return Click(r, id);
        }

        void LockPill(Rect r, int level)
        {
            Box(r, LockFill, LockEdge, 2, 6);
            DrawIcon("lock", new Rect(r.x + 7, r.y + 4, 14, 14), Color.white);
            Text(new Rect(r.x + 24, r.y, r.width - 30, r.height), "LEVEL " + level, 13, Color.white, TextAnchor.MiddleRight, true, 0.8f);
        }

        // ---- original-style tooltip card (white, title, stat rows) ----
        /// <summary>Optional coloured bar behind a tooltip value, like the original: green health, orange population,
        /// red build time. frac (0..1) sets both the bar's length and how strong the colour is.</summary>
        struct StatBar { public Color light, strong; public float frac; }

        static StatBar? Bar(string kind, float frac)
        {
            frac = Mathf.Clamp01(frac);
            switch (kind)
            {
                case "hp": return new StatBar { light = Hex("DDF0C8"), strong = Hex("A9DC7E"), frac = frac };
                case "pop": return new StatBar { light = Hex("FBE6C4"), strong = Hex("F6B45C"), frac = frac };
                case "time": return new StatBar { light = Hex("F8D6D6"), strong = Hex("EE8A8A"), frac = frac };
            }
            return null;
        }

        void TooltipFrame(Rect anchor, string title, string desc, List<KeyValuePair<string, string>> rows, string note = null, List<StatBar?> bars = null)
        {
            float w = 190;
            string quoted = string.IsNullOrEmpty(desc) ? "" : "\u201C" + desc.Trim() + "\u201D";
            float descH = quoted.Length == 0 ? 0 : Style(11, TextAnchor.UpperLeft, false, true, true).CalcHeight(new GUIContent(quoted), w - 16) + 4;
            float noteH = string.IsNullOrEmpty(note) ? 0 : 16;
            float h = 26 + descH + noteH + rows.Count * 19 + 6;
            var r = new Rect(Mathf.Clamp(anchor.center.x - w / 2, 4, W - w - 4), anchor.y - h - 18, w, h);
            Fill(new Rect(r.x + 3, r.y + 3, w, h), new Color(0, 0, 0, 0.35f), 6);
            Box(r, Color.white, Hex("3C3C3C"), 2, 6);
            Fill(new Rect(r.x + 2, r.y + 2, w - 4, 20), Hex("E9E9E9"), new Vector4(5, 5, 0, 0));
            Text(new Rect(r.x, r.y + 2, w, 20), title.ToUpper(), 13, Ink, TextAnchor.MiddleCenter, true);
            Description(new Rect(r.x + 8, r.y + 24, w - 16, descH), desc, 11, new Color(0.3f, 0.3f, 0.3f));
            if (noteH > 0) Text(new Rect(r.x + 8, r.y + 24 + descH, w - 16, 16), note, 10, Header, TextAnchor.MiddleLeft, true);
            float y = r.y + 26 + descH + noteH;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var bar = bars != null && i < bars.Count ? bars[i] : null;
                if (bar.HasValue)
                {
                    var bv = bar.Value;
                    float textW = Style(13, TextAnchor.MiddleLeft, true).CalcSize(new GUIContent(row.Value)).x;
                    float maxW = w - 38;
                    float bw = Mathf.Clamp(Mathf.Lerp(textW + 10, maxW, bv.frac), textW + 10, maxW);
                    Fill(new Rect(r.x + 28, y + 1, bw, 17), Color.Lerp(bv.light, bv.strong, bv.frac), 2);
                }
                DrawIcon(row.Key, new Rect(r.x + 10, y + 2, 14, 14), new Color(0.15f, 0.15f, 0.15f));
                Text(new Rect(r.x + 32, y, w - 40, 18), row.Value, 13, Ink, TextAnchor.MiddleLeft, true);
                y += 19;
            }
        }

        void BuildingTooltip(BuildingDef d, Rect anchor)
        {
            var rows = new List<KeyValuePair<string, string>>();
            var bars = new List<StatBar?>();
            rows.Add(new KeyValuePair<string, string>("heart-crack", d.maxHp.ToString())); bars.Add(Bar("hp", d.maxHp / 1800f));
            if (d.income > 0) { rows.Add(new KeyValuePair<string, string>("coins", "$" + d.income + " / " + Fmt(d.incomeSeconds))); bars.Add(null); }
            if (d.damage > 0) { rows.Add(new KeyValuePair<string, string>("bolt", d.damage + (d.reload > 0 ? " / " + Fmt(d.reload) : ""))); bars.Add(null); }
            if (d.popDelta != 0) { rows.Add(new KeyValuePair<string, string>("person-walking", (d.popDelta > 0 ? "+" : "") + d.popDelta)); bars.Add(Bar("pop", Mathf.Abs(d.popDelta) / 50f)); }
            rows.Add(new KeyValuePair<string, string>("clock", Fmt(d.buildSeconds))); bars.Add(Bar("time", Mathf.Sqrt(d.buildSeconds / 21600f)));
            TooltipFrame(anchor, d.name, d.desc, rows, null, bars);
        }

        void MonsterTooltip(MonsterDef m, Rect anchor)
        {
            string extra = !m.Buyable ? "  (not for sale - complete a collection)" : m.groupSize > 1 ? "  (comes as a group of " + m.groupSize + ")" : "";
            var rows = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("heart-crack", m.maxHp.ToString()),
                new KeyValuePair<string, string>("bolt", m.damage + " / " + Fmt(m.attackRate)),
            };
            TooltipFrame(anchor, m.name, m.desc ?? "", rows, extra.Trim(), new List<StatBar?> { Bar("hp", m.maxHp / 2000f), null });
        }

        // ================================================================== right-side buttons
        void DrawSideButtons()
        {
            float x = (W + PanelW) * 0.5f + 14;
            if (BigButton(new Rect(x + 10, H - 210, 50, 46), Hex("A8CF45"), "comment", "TAUNT", Hex("2E5E12"), "btn:taunt")) gm.Toast("Taunts arrive with friends' towns.");
            if (BigButton(new Rect(x, H - 155, 70, 62), Hex("4FAEDB"), "house", "HOME", Ink, "btn:home"))
            {
                if (gm.mode == GameMode.Attack) gm.EndAttack();
                else gm.cam.Focus(gm.home);
            }
            // with the friends notebook open, this button takes you back: to the shop at home, to your monsters in an attack
            bool back = friendsOpen && !Tutorial.Active;
            string fIcon = !back ? "user-group" : gm.mode == GameMode.Attack ? "dragon" : "bag-shopping";
            string fLabel = !back ? "FRIENDS" : gm.mode == GameMode.Attack ? "MONSTERS" : "SHOP";
            if (BigButton(new Rect(x, H - 86, 70, 62), Hex("F4BC1C"), fIcon, fLabel, Ink, "btn:friends"))
            {
                if (Tutorial.Active) gm.Toast("Finish the tutorial first!");
                else { friendsOpen = !friendsOpen; if (gm.mode == GameMode.Home) gm.build.Cancel(); }
            }
        }

        // ================================================================== guide (speech bubble + "?")
        void DrawGuide()
        {
            string h = GuideText();
            var bubble = new Rect(16, H - 368, 230, 80);
            Fill(new Rect(bubble.x + 3, bubble.y + 3, bubble.width, bubble.height), new Color(0, 0, 0, 0.25f), 3);
            Box(bubble, Color.white, Hex("4A4A4A"), 2, 3);
            // tail
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45, new Vector2(bubble.x + 92, bubble.yMax));
            Fill(new Rect(bubble.x + 84, bubble.yMax - 8, 14, 14), Hex("4A4A4A"));
            Fill(new Rect(bubble.x + 86, bubble.yMax - 6, 10, 10), Color.white);
            GUI.matrix = m;
            Text(new Rect(bubble.x + 10, bubble.y + 6, bubble.width - 20, bubble.height - 12), h.ToUpper(), 12, Ink, TextAnchor.MiddleCenter, true, 0, true);
            Block(bubble);

            var face = new Rect(14, H - 290, 82, 82);
            if (guideFace != null) GUI.DrawTexture(face, guideFace, ScaleMode.ScaleToFit);
            else
            {
                // simple stand-in guide face (drop Resources/MonsterMindUI/biff.png to replace)
                Fill(new Rect(face.x + 3, face.y + 4, 76, 76), new Color(0, 0, 0, 0.3f), 38);
                Box(new Rect(face.x, face.y, 76, 76), Hex("FBF4E4"), Ink, 3, 38);
                Fill(new Rect(face.x + 6, face.y + 2, 64, 18), Ink, new Vector4(30, 30, 6, 6));
                Fill(new Rect(face.x + 20, face.y + 24, 15, 20), Color.white, 7); Border(new Rect(face.x + 20, face.y + 24, 15, 20), Ink, Vector4.one * 2, Vector4.one * 7);
                Fill(new Rect(face.x + 40, face.y + 24, 15, 20), Color.white, 7); Border(new Rect(face.x + 40, face.y + 24, 15, 20), Ink, Vector4.one * 2, Vector4.one * 7);
                Fill(new Rect(face.x + 26, face.y + 32, 6, 8), Ink, 3); Fill(new Rect(face.x + 46, face.y + 32, 6, 8), Ink, 3);
                Fill(new Rect(face.x + 24, face.y + 52, 30, 10), Ink, new Vector4(0, 0, 5, 5));
            }
            var help = new Rect(106, H - 258, 42, 42);
            Fill(new Rect(help.x + 2, help.y + 3, 42, 42), new Color(0, 0, 0, 0.35f), 21);
            Box(help, Hex("8CC63F"), Color.white, 3, 21);
            Text(help, "?", 26, Color.white, TextAnchor.MiddleCenter, true, 1f);
            Block(help);
            if (Click(help, "btn:help")) gm.Toast("Build homes for people, shops for money, defenses for safety. Everything needs a road to the Town Hall!");
        }

        string GuideText()
        {
            if (Tutorial.Active) { var say = Tutorial.Say; if (!string.IsNullOrEmpty(say)) return say; }
            if (gm.signEditing) return "Type a new name for your town! Press Enter when you're done.";
            var home = gm.home;
            if (gm.build.state == BuildController.State.Placing) return "Click to place it. Roads and trees can be painted by dragging. Right-click to cancel.";
            if (gm.build.state == BuildController.State.Moving) return "Click a free spot to move it there.";
            if (gm.build.state == BuildController.State.Targeting) return "Click where you want the missile to land!";
            if (gm.raidActive) return "Incoming attack! Looks like we have a monster coming our way!";
            if (home.townHall != null && home.townHall.destroyed) return "Click on the town hall then the repair icon to fix it up. Our city is useless without a functioning town hall!";
            foreach (var b in home.buildings)
                if (b.IsBuilt && !b.destroyed && !b.connected && b.def.category != BuildingCategory.Road && b.def.category != BuildingCategory.Decoration && !b.def.trap)
                    return "Remember how I said town halls are essential to a functioning city? Well, they must be connected with roads too.";
            if (gm.PopAvailable < 0) return "Uh oh, not enough people! Some of our shops and defenses are offline. Build more homes!";
            foreach (var b in home.buildings) if (b.IncomeReady) return "Cha-ching! Click the coin bubbles to collect your money.";
            return "Click the globe to send the monsters to smash someone else's town! Sounds epic, doesn't it?";
        }

        // ================================================================== selection menu
        /// <summary>Clicking a building, road or wall pops up a little stack of icon buttons beside it, like the original:
        /// move, repair, demolish (plus launch for missile silos).</summary>
        void DrawSelection()
        {
            var b = gm.selected;
            if (b == null) return;
            bool vis;
            Vector2 p = gm.cam.WorldToGui(b.Center + Vector3.up * Mathf.Max(0.3f, b.def.height * 0.6f), out vis) / scale;
            if (!vis) return;

            bool special = b.def.category == BuildingCategory.Special;
            bool hall = b.def.id == "town_hall";
            var buttons = new List<string>();
            if (!special || hall) buttons.Add("move");   // the Town Hall can move too, it just can't be sold
            buttons.Add("repair");
            if (hall && b.town != null && b.town.isHome) buttons.Add("repairall");
            if (b.def.manual && !b.destroyed) buttons.Add("launch");
            if (!special) buttons.Add("demolish");

            const float size = 46f, gap = 6f;
            float footprint = Mathf.Max(b.def.sizeX, b.def.sizeZ);
            float x = p.x + 26f + footprint * 14f;
            float total = buttons.Count * size + (buttons.Count - 1) * gap;
            float y = p.y - total / 2f;
            x = Mathf.Clamp(x, 8, W - size - 8);
            y = Mathf.Clamp(y, 60, H - 110 - total);

            string tip = null; Rect tipAt = default(Rect);
            foreach (var id in buttons)
            {
                var r = new Rect(x, y, size, size);
                y += size + gap;
                Block(r);
                bool enabled = true;
                string icon, label;
                switch (id)
                {
                    case "move": icon = "mm-move"; label = "Move"; break;
                    case "repair":
                        icon = "wrench";
                        enabled = b.IsDamaged && !b.def.mobile && (!gm.UnderAttack || Tutorial.Active);
                        label = b.def.mobile ? "Tanks can't be repaired"
                            : b.IsDamaged && !enabled ? "Can't repair during an attack"
                            : !enabled ? "Nothing to repair"
                            : "Repair: " + (Tutorial.Active || b.RepairCost <= 0 ? "FREE" : "$" + b.RepairCost) + (b.RepairXp > 0 ? "  (+" + b.RepairXp + " XP)" : "");
                        break;
                    case "repairall":
                    {
                        icon = "wrench";
                        int cost = gm.RepairAllCost();
                        bool any = false;
                        foreach (var hb in gm.home.buildings) if (hb.IsDamaged && !hb.def.mobile) { any = true; break; }
                        enabled = any && (!gm.UnderAttack || Tutorial.Active);
                        label = !any ? "Nothing to repair"
                            : !enabled ? "Can't repair during an attack"
                            : "Repair ALL buildings, roads & defenses: " + (Tutorial.Active || cost <= 0 ? "FREE" : "$" + cost);
                        break;
                    }
                    case "launch":
                        icon = "crosshairs";
                        enabled = b.MissileReady;
                        label = b.MissileReady ? "Launch missile!" : "Reloading: " + Fmt(b.Cooldown);
                        break;
                    default:
                        icon = "mm-demolish";
                        label = "Sell for scrap";
                        break;
                }
                if (SelButton(r, icon, enabled, "sel:" + (id == "demolish" ? "sell" : id)))
                {
                    if (id == "move") { gm.build.BeginMove(b); gm.selected = null; return; }
                    if (id == "repair" && enabled) gm.Repair(b);
                    if (id == "repairall" && enabled) gm.RepairAll();
                    if (id == "launch" && enabled) gm.build.BeginTarget(b);
                    if (id == "demolish") { scrapAsk = b; return; }
                }
                if (id == "repairall")
                {
                    var tr = new Rect(r.x, r.yMax - 17, r.width, 14);
                    Text(new Rect(tr.x + 1, tr.y + 1, tr.width, tr.height), "ALL", 11, new Color(0, 0, 0, 0.7f), TextAnchor.MiddleCenter, true);
                    Text(tr, "ALL", 11, enabled ? Hex("F2C230") : new Color(1, 1, 1, 0.35f), TextAnchor.MiddleCenter, true);
                }
                if (Hover(r)) { tip = label; tipAt = r; }
            }
            if (tip != null)
            {
                float tw = Mathf.Max(70, 18 + tip.Length * 6.6f);
                float tx = tipAt.xMax + 8; if (tx + tw > W - 4) tx = tipAt.x - tw - 8;
                Tip(new Rect(tx, tipAt.y + 10, tw, 26), tip);
            }
        }

        Building scrapAsk;   // building waiting on the "Sell for scrap?" box
        bool expandAsk;      // "Expand" bubble open
        Vector3 expandAt;    // ground point that was clicked (the bubble points at it)

        public void AskExpand(Vector3 world) { expandAsk = true; expandAt = world; }

        /// <summary>The original's EXPAND bubble: white tooltip with a grey header, the new size, and a
        /// Monsterbucks and a Credits buy pill, with a little tail pointing at the spot you clicked.</summary>
        void DrawExpandConfirm()
        {
            if (gm.mode != GameMode.Home || !gm.CanExpandLand) { expandAsk = false; return; }
            bool vis;
            Vector2 p = gm.cam.WorldToGui(expandAt, out vis) / scale;
            const float w = 110, h = 104;
            var r = new Rect(Mathf.Clamp(p.x - w / 2, 4, W - w - 4), Mathf.Clamp(p.y - h - 22, 4, H - h - 30), w, h);

            // click anywhere else closes it
            var e = Event.current;
            if (e.type == EventType.MouseDown && !r.Contains(e.mousePosition)) { expandAsk = false; return; }
            Block(r);

            Fill(new Rect(r.x + 3, r.y + 3, w, h), new Color(0, 0, 0, 0.35f), 6);
            Box(r, Color.white, Hex("3C3C3C"), 2, 6);
            // tail
            float tx = Mathf.Clamp(p.x, r.x + 14, r.xMax - 14);
            for (int i = 0; i < 10; i++) Fill(new Rect(tx - 10 + i, r.yMax - 1 + i, 20 - i * 2, 1.2f), Color.white);
            Fill(new Rect(r.x + 2, r.y + 2, w - 4, 20), Hex("E9E9E9"), new Vector4(5, 5, 0, 0));
            Text(new Rect(r.x, r.y + 2, w, 20), "EXPAND", 13, Ink, TextAnchor.MiddleCenter, true);
            int next = Mathf.Min(gm.home.size, gm.LandSize + GameManager.LandStep);
            Text(new Rect(r.x, r.y + 24, w, 20), next + "X" + next, 14, Ink, TextAnchor.MiddleCenter, true);

            if (Pill(new Rect(r.x + 10, r.y + 48, w - 20, 22), BuyFill, BuyEdge, "coins", gm.LandPrice.ToString(), gm.state.coins >= gm.LandPrice, "expand:coins"))
                { if (gm.ExpandLand(false)) expandAsk = false; }
            if (Pill(new Rect(r.x + 10, r.y + 74, w - 20, 22), MbFill, MbEdge, "money-check-dollar", gm.LandPriceCredits.ToString(), gm.state.bucks >= gm.LandPriceCredits, "expand:credits"))
                { if (gm.ExpandLand(true)) expandAsk = false; }
        }

        /// <summary>The "SELL FOR SCRAP?" confirm box: parchment card, money + amount, CANCEL / SCRAP, round close button.</summary>
        void DrawScrapConfirm()
        {
            var b = scrapAsk;
            if (b == null || b.town == null || gm.mode != GameMode.Home) { scrapAsk = null; return; }
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.25f));
            Block(new Rect(0, 0, W, H));

            var r = new Rect(W / 2 - 112, H / 2 - 82, 224, 164);
            Fill(new Rect(r.x + 5, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.45f), 4);
            Box(r, Hex("F1E9D2"), Hex("6B5D44"), 3, 4);
            Fill(new Rect(r.x + 3, r.y + 3, r.width - 6, 36), Hex("E4D9BC"), 2);
            Text(new Rect(r.x, r.y + 4, r.width, 34), "SELL FOR SCRAP?", 19, Hex("3A3326"), TextAnchor.MiddleCenter, true);

            // close button: red circle with an x, sitting on the corner
            var x = new Rect(r.xMax - 22, r.y - 6, 24, 24);
            bool xh = Hover(x);
            Box(x, xh ? Hex("E0524A") : Hex("C93A33"), Color.white, 2, 12);
            DrawIcon("xmark", new Rect(x.x + 6, x.y + 6, 12, 12), Color.white);
            if (Click(x, "scrap:close")) { scrapAsk = null; return; }

            // money + amount
            bool bucks = b.def.costCoins <= 0;
            int value = gm.ScrapValue(b);
            var ic = new Rect(r.x + 56, r.y + 52, 44, 36);
            DrawIcon("money-check-dollar", new Rect(ic.x + 1, ic.y + 2, ic.width, ic.height), new Color(0, 0, 0, 0.35f));
            DrawIcon("money-check-dollar", ic, Hex("3FB58E"));
            DrawIcon("coins", new Rect(ic.x + 20, ic.y + 18, 22, 18), Hex("E8EDEA"));
            Text(new Rect(r.x + 108, r.y + 48, 80, 44), value.ToString(), 28, Hex("1E1B16"), TextAnchor.MiddleLeft, true);

            // buttons
            if (SmallButton(new Rect(r.x + 18, r.y + 114, 82, 32), "CANCEL", Hex("D9452F"), "scrap:cancel")) { scrapAsk = null; return; }
            if (SmallButton(new Rect(r.xMax - 100, r.y + 114, 82, 32), "SCRAP", Hex("7BBF3A"), "scrap:ok"))
            {
                gm.Sell(b);
                scrapAsk = null;
            }
        }

        static readonly Color SelFill = new Color(0.06f, 0.08f, 0.08f, 0.94f);
        static readonly Color SelEdge = new Color(0.22f, 0.84f, 0.66f);

        bool SelButton(Rect r, string icon, bool enabled, string id)
        {
            bool hover = Hover(r);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.35f), 9);
            Box(r, hover && enabled ? new Color(0.14f, 0.2f, 0.19f, 0.96f) : SelFill, enabled ? SelEdge : new Color(0.35f, 0.4f, 0.38f), 3, 9);
            DrawIcon(icon, new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18), enabled ? Color.white : new Color(1, 1, 1, 0.35f));
            return Click(r, id);
        }

        // ---- procedurally drawn icons the icon set doesn't have (4-way move arrows, wrecking-ball crane)
        static Texture2D ProcIcon(string name)
        {
            const int N = 96;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    var q = new Vector2((i + 0.5f) / N - 0.5f, (j + 0.5f) / N - 0.5f);
                    float d = name == "mm-move" ? MoveSdf(q) : DemolishSdf(q);
                    float a = Mathf.Clamp01(0.5f - d * N);
                    px[j * N + i] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // convex polygon distance (approximate): biggest signed distance to the three edges
            float d = float.MinValue;
            Vector2[] v = { a, b, c };
            float sign = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            for (int k = 0; k < 3; k++)
            {
                Vector2 e0 = v[k], e1 = v[(k + 1) % 3];
                Vector2 n = new Vector2(e1.y - e0.y, e0.x - e1.x).normalized * sign;
                d = Mathf.Max(d, Vector2.Dot(p - e0, n));
            }
            return d;
        }

        static float BoxSdf(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
        }

        static float MoveSdf(Vector2 p)
        {
            float d = Mathf.Min(Seg(p, new Vector2(-0.3f, 0), new Vector2(0.3f, 0), 0.04f), Seg(p, new Vector2(0, -0.3f), new Vector2(0, 0.3f), 0.04f));
            Vector2[] dirs = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
            foreach (var u in dirs)
            {
                Vector2 side = new Vector2(-u.y, u.x);
                d = Mathf.Min(d, Tri(p, u * 0.46f, u * 0.27f + side * 0.12f, u * 0.27f - side * 0.12f));
            }
            return d;
        }

        static float DemolishSdf(Vector2 p)
        {
            float d = BoxSdf(p, new Vector2(-0.2f, -0.38f), new Vector2(0.2f, 0.05f), 0.05f);           // tracks
            d = Mathf.Min(d, BoxSdf(p, new Vector2(-0.22f, -0.22f), new Vector2(0.13f, 0.09f), 0.02f)); // cab
            d = Mathf.Min(d, Seg(p, new Vector2(-0.14f, -0.16f), new Vector2(0.3f, 0.4f), 0.035f));    // boom
            d = Mathf.Min(d, Seg(p, new Vector2(0.3f, 0.4f), new Vector2(0.3f, -0.06f), 0.014f));      // cable
            d = Mathf.Min(d, (p - new Vector2(0.3f, -0.17f)).magnitude - 0.11f);                        // wrecking ball
            return d;
        }

        bool SmallButton(Rect r, string label, Color fill, string id = null)
        {
            Box(r, Hover(r) ? Color.Lerp(fill, Color.white, 0.15f) : fill, Color.Lerp(fill, Color.black, 0.4f), 2, 6);
            Text(r, label, 13, Color.white, TextAnchor.MiddleCenter, true, 0.8f);
            return Click(r, id);
        }

        // ================================================================== world map
        // ================================================================== world map
        // An island ringed with clouds: grass, a lake, pine forests and snowy mountains, painted once into textures.
        // Towns sit on the island as little clusters: locked ones wear a red lock, the next one to attack gets a
        // bouncing arrow, beaten ones a green tick. Click a town for its card (objective, rewards, ENTER).
        static Texture2D mapBg, treeTex, mountainTex, arrowTex;
        string mapPick;   // town whose card is open
        public string MapPick { get { return mapPick; } }

        // town spots on the island, as fractions of the screen (first = the one the arrow points at)
        static readonly Vector2[] MapSpots =
        {
            new Vector2(0.30f, 0.64f), new Vector2(0.36f, 0.30f), new Vector2(0.48f, 0.26f), new Vector2(0.42f, 0.44f),
            new Vector2(0.56f, 0.36f), new Vector2(0.44f, 0.58f), new Vector2(0.66f, 0.52f), new Vector2(0.67f, 0.70f),
        };

        /// <summary>Signed distance-ish to the island's wobbly edge (negative = on land), in aspect-corrected units.</summary>
        static float IslandD(float u, float v)
        {
            var p = new Vector2((u - 0.5f) * 16f / 9f, v - 0.5f);
            float d = RBox(p, Vector2.zero, new Vector2(0.56f, 0.37f), 0.14f);
            float a = Mathf.Atan2(p.y, p.x);
            return d + 0.012f * Mathf.Sin(a * 7f) + 0.008f * Mathf.Sin(a * 13f + 1f);
        }

        static bool InLake(float u, float v)
        {
            float x = (u - 0.215f) / 0.045f, y = (v - 0.47f) / 0.2f;
            return x * x + y * y < 1f;
        }

        static void EnsureMapArt()
        {
            if (mapBg != null) return;
            const int MW = 640, MH = 360;
            mapBg = new Texture2D(MW, MH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "mapBg" };
            var px = new Color[MW * MH];
            Color grass = Hex("8FA65A"), grass2 = Hex("9DB566"), dirt = Hex("7B6446"), rim = Hex("5E5A48");
            Color water = Hex("8E9EA8"), water2 = Hex("A9B7BF"), cloud = Hex("F4F7F8"), cloudShade = Hex("BFD3DE"), sky = Hex("DCE8EE");
            for (int j = 0; j < MH; j++)
                for (int i = 0; i < MW; i++)
                {
                    float u = (i + 0.5f) / MW, v = 1f - (j + 0.5f) / MH;   // v = 0 at the top of the screen
                    float d = IslandD(u, v);
                    var p = new Vector2((u - 0.5f) * 16f / 9f, v - 0.5f);
                    float a = Mathf.Atan2(p.y, p.x);
                    float cloudEdge = 0.02f + 0.045f * (1f - Mathf.Abs(Mathf.Sin(a * 11f))) + 0.015f * Mathf.Sin(a * 5f + 2f);
                    Color c;
                    if (d > cloudEdge)
                    {
                        // puffy cloud ring, shaded blue on its inner side and in soft blotches; sky beyond
                        float k = Mathf.Clamp01((d - cloudEdge) / 0.03f);
                        float puff = 0.5f + 0.5f * Mathf.Sin(u * 70f) * Mathf.Sin(v * 55f + u * 9f);
                        c = Color.Lerp(cloudShade, cloud, Mathf.Clamp01(k * 0.8f + puff * 0.35f));
                        if (d > 0.3f) c = Color.Lerp(c, sky, Mathf.Clamp01((d - 0.3f) / 0.15f) * 0.5f);
                    }
                    else if (d > -0.006f) c = d > 0.004f ? rim : dirt;   // earthy shore under the clouds
                    else
                    {
                        float patch = Mathf.PerlinNoise(u * 9f, v * 9f);
                        c = Color.Lerp(grass, grass2, Mathf.SmoothStep(0.45f, 0.65f, patch));
                        if (InLake(u, v)) c = Color.Lerp(water, water2, Mathf.PerlinNoise(u * 30f, v * 30f) * 0.6f);
                    }
                    px[j * MW + i] = c;
                }
            mapBg.SetPixels(px);
            mapBg.Apply();

            treeTex = Sprite(48, 64, q =>
            {
                Color acc = new Color(0, 0, 0, 0);
                float px1 = 1f / 48f;
                Color dk = Hex("3F4A1E"), md = Hex("5A6A27"), lt = Hex("7C8E36");
                Over(ref acc, RBox(q, new Vector2(0, -0.42f), new Vector2(0.04f, 0.08f), 0.01f), Hex("4A3524"), px1);
                for (int k = 0; k < 3; k++)
                {
                    float cy = -0.22f + k * 0.2f, w = 0.36f - k * 0.08f;
                    float tri = Mathf.Max(q.y - (cy + 0.22f), Mathf.Abs(q.x) - (cy + 0.22f - q.y) * (w / 0.32f));
                    tri = Mathf.Max(tri, cy - 0.08f - q.y);
                    Over(ref acc, tri, k == 2 ? lt : md, px1);
                    Over(ref acc, Mathf.Max(tri, q.x), dk * new Color(1, 1, 1, 0.55f), px1);   // shaded half
                }
                return acc;
            });

            mountainTex = Sprite(96, 80, q =>
            {
                Color acc = new Color(0, 0, 0, 0);
                float px1 = 1f / 96f;
                Color rock = Hex("8C7F8C"), rockD = Hex("6A5E6C"), snow = Hex("F1F0F4"), snowD = Hex("C9C8D6");
                float tri = Mathf.Max(-0.42f - q.y, Mathf.Abs(q.x) * 1.25f + q.y - 0.4f);
                Over(ref acc, tri, rock, px1);
                Over(ref acc, Mathf.Max(tri, -q.x), rockD, px1);
                float cap = Mathf.Max(tri, 0.12f + 0.04f * Mathf.Sin(q.x * 40f) - q.y);
                Over(ref acc, cap, snow, px1);
                Over(ref acc, Mathf.Max(cap, -q.x), snowD, px1);
                return acc;
            });

            arrowTex = Sprite(128, 64, q =>
            {
                Color acc = new Color(0, 0, 0, 0);
                float px1 = 1f / 128f;
                // points left
                float shaft = RBox(q, new Vector2(0.14f, 0), new Vector2(0.3f, 0.11f), 0.03f);
                float head = Mathf.Max(Mathf.Max(-0.46f - q.x, q.x + 0.12f), Mathf.Abs(q.y) - (q.x + 0.46f) * 0.75f);
                float d = Mathf.Min(shaft, head);
                Over(ref acc, d - 0.03f, Hex("1E5E91"), px1);
                Over(ref acc, d, Hex("3F95D8"), px1);
                // white light-bulb dots running round the edge
                if (d < -0.012f && d > -0.05f && Mathf.Sin(q.x * 70f) * Mathf.Sin(q.y * 70f + 1f) > 0.25f)
                    Over(ref acc, -1f, Color.white, px1);
                return acc;
            });
        }

        /// <summary>Paints a small sprite from a shape function (q runs -0.5..0.5, y up).</summary>
        static Texture2D Sprite(int w, int h, System.Func<Vector2, Color> paint)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    px[j * w + i] = paint(new Vector2((i + 0.5f) / w - 0.5f, ((j + 0.5f) / h - 0.5f) * h / w));
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        struct MapProp { public Vector2 at; public bool mountain; public float size; }
        static List<MapProp> mapProps;

        void BuildMapProps()
        {
            if (mapProps != null) return;
            mapProps = new List<MapProp>();
            var rnd = new System.Random(4242);
            // mountains on the right and a pair at the bottom
            var peaks = new[] { new Vector2(0.64f, 0.26f), new Vector2(0.70f, 0.31f), new Vector2(0.75f, 0.27f), new Vector2(0.68f, 0.40f),
                                new Vector2(0.74f, 0.38f), new Vector2(0.71f, 0.47f), new Vector2(0.55f, 0.80f), new Vector2(0.60f, 0.77f) };
            foreach (var pk in peaks) mapProps.Add(new MapProp { at = pk, mountain = true, size = 1f + (float)rnd.NextDouble() * 0.35f });
            // pine forests, clustered, keeping clear of the lake, the peaks and the town spots
            var clusters = new[] { new Vector2(0.27f, 0.25f), new Vector2(0.28f, 0.45f), new Vector2(0.52f, 0.62f), new Vector2(0.62f, 0.60f),
                                   new Vector2(0.78f, 0.58f), new Vector2(0.47f, 0.80f), new Vector2(0.58f, 0.18f), new Vector2(0.77f, 0.75f) };
            foreach (var cl in clusters)
                for (int n = 0; n < 16; n++)
                {
                    var at = cl + new Vector2((float)(rnd.NextDouble() - 0.5) * 0.11f, (float)(rnd.NextDouble() - 0.5) * 0.14f);
                    if (IslandD(at.x, at.y) > -0.03f || InLake(at.x, at.y)) continue;
                    bool clear = true;
                    foreach (var sp in MapSpots) if (Vector2.Distance(at, sp) < 0.07f) { clear = false; break; }
                    foreach (var pk in peaks) if (Vector2.Distance(at, pk) < 0.05f) { clear = false; break; }
                    if (clear) mapProps.Add(new MapProp { at = at, size = 0.8f + (float)rnd.NextDouble() * 0.4f });
                }
            mapProps.Sort((a, b) => a.at.y.CompareTo(b.at.y));   // back to front
        }

        void DrawMap()
        {
            EnsureMapArt();
            BuildMapProps();
            var full = new Rect(0, 0, W, H);
            Block(full);
            GUI.DrawTexture(full, mapBg, ScaleMode.StretchToFill);
            foreach (var pr in mapProps)
            {
                Vector2 c = new Vector2(pr.at.x * W, pr.at.y * H);
                if (pr.mountain) { float w = 96 * pr.size, h = 80 * pr.size; GUI.DrawTexture(new Rect(c.x - w / 2, c.y - h * 0.8f, w, h), mountainTex); }
                else { float w = 22 * pr.size, h = 29 * pr.size; GUI.DrawTexture(new Rect(c.x - w / 2, c.y - h * 0.85f, w, h), treeTex); }
            }

            // towns
            var towns = new List<EnemyTownDef>();
            foreach (var t in Catalog.Towns) if (!t.hidden) towns.Add(t);
            EnemyTownDef next = null;
            foreach (var t in towns) if (gm.CanAttack(t) == null && !gm.state.beatenTowns.Contains(t.id)) { next = t; break; }
            if (next == null) foreach (var t in towns) if (gm.CanAttack(t) == null) { next = t; break; }

            Rect pickRect = default(Rect);
            for (int i = 0; i < MapSpots.Length; i++)
            {
                var sp = new Vector2(MapSpots[i].x * W, MapSpots[i].y * H);
                var node = new Rect(sp.x - 34, sp.y - 30, 68, 60);
                EnemyTownDef t = i < towns.Count ? towns[i] : null;
                bool locked = t == null || gm.CanAttack(t) != null;
                bool beaten = t != null && gm.state.beatenTowns.Contains(t.id);
                bool hover = Hover(node);

                // ground plate + a little cluster of buildings
                Fill(new Rect(node.x + 6, node.y + 30, 56, 26), new Color(0, 0, 0, 0.18f), 8);
                Fill(new Rect(node.x + 4, node.y + 26, 60, 26), hover ? Hex("A9C46E") : Hex("8FAA5C"), 8);
                var th = Thumbs.Building(TownIcon(t, i));
                if (th != null) GUI.DrawTexture(new Rect(node.x + 2, node.y - 6, 64, 58), th, ScaleMode.ScaleToFit);
                if (t == null) Fill(new Rect(node.x + 4, node.y - 4, 60, 56), new Color(0.55f, 0.65f, 0.4f, 0.45f), 8);

                if (locked)
                {
                    var lk = new Rect(sp.x - 14, sp.y - 12, 28, 28);
                    Box(lk, Hex("E1402F"), Color.white, 2.5f, 14);
                    DrawIcon("lock", new Rect(lk.x + 7, lk.y + 6, 14, 15), Color.white);
                }
                else if (beaten)
                {
                    var ck = new Rect(sp.x + 14, sp.y - 30, 24, 24);
                    Box(ck, Hex("6BBF3A"), Color.white, 2, 12);
                    DrawIcon("check", new Rect(ck.x + 6, ck.y + 6, 12, 12), Color.white);
                }
                if (hover && t != null) Text(new Rect(sp.x - 80, node.yMax - 2, 160, 18), t.name.ToUpper(), 13, Color.white, TextAnchor.MiddleCenter, true, 1.2f);
                if (hover && t == null) Text(new Rect(sp.x - 80, node.yMax - 2, 160, 18), "COMING SOON", 12, Color.white, TextAnchor.MiddleCenter, true, 1.2f);

                if (t != null && t == next)
                {
                    // bouncing dotted arrow pointing at the next town
                    float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 12f;
                    GUI.DrawTexture(new Rect(node.xMax + 4 + bob, sp.y - 26, 112, 56), arrowTex);
                }
                if (t != null && Click(node, "map:town:" + t.id)) mapPick = mapPick == t.id ? null : t.id;
                if (t != null && mapPick == t.id) pickRect = node;
            }

            // home pennant on the west shore
            var flag = new Rect(W * 0.205f, H * 0.62f, 46, 34);
            Box(flag, Hex("F5E46A"), Hex("C9A52C"), 2, 4);
            DrawIcon("house", new Rect(flag.x + 14, flag.y + 8, 18, 18), Hex("6B5A1E"));
            if (Click(flag, "map:flag")) { gm.CloseMap(); return; }

            if (mapPick != null)
            {
                EnemyTownDef pt = null;
                foreach (var t in towns) if (t.id == mapPick) pt = t;
                if (pt != null) { TownCard(pt, pickRect); }
            }

            if (BigButton(new Rect(W - 150, H - 96, 80, 70), Hex("4FAEDB"), "house", "HOME", Ink, "map:home")) { mapPick = null; gm.CloseMap(); }
        }

        string TownIcon(EnemyTownDef t, int i)
        {
            string[] looks = { "humble_home", "diner", "gas_station", "budget_bungalow", "barbers", "suburban_home", "cinema", "town_hall" };
            return t != null && t.id == "fort_fear" ? "town_hall" : looks[i % looks.Length];
        }

        /// <summary>The card that pops up beside a town: who owns it, objective, rewards, requirements, ENTER.</summary>
        void TownCard(EnemyTownDef t, Rect node)
        {
            const float w = 300, h = 186;
            float x = node.xMax + 12; if (x + w > W - 8) x = node.x - w - 12;
            var c = new Rect(x, Mathf.Clamp(node.center.y - h / 2, 60, H - h - 10), w, h);
            Fill(new Rect(c.x + 4, c.y + 5, w, h), new Color(0, 0, 0, 0.35f), 8);
            Box(c, Paper, PanelEdge, 3, 8);
            Block(c);
            bool beaten = gm.state.beatenTowns.Contains(t.id);
            Text(new Rect(c.x + 12, c.y + 6, w - 40, 24), t.name.ToUpper(), 18, Ink, TextAnchor.MiddleLeft, true);
            if (beaten) DrawIcon("check", new Rect(c.xMax - 30, c.y + 9, 18, 18), Hex("3FA34D"));
            Text(new Rect(c.x + 12, c.y + 28, w - 24, 16), t.owner, 12, new Color(0.35f, 0.35f, 0.3f), TextAnchor.MiddleLeft, true);
            Text(new Rect(c.x + 12, c.y + 48, w - 24, 18), "OBJECTIVE: " + t.ObjectiveText.ToUpper(), 12, Header, TextAnchor.MiddleLeft, true);
            DrawIcon("clock", new Rect(c.x + 12, c.y + 72, 14, 14), Ink);
            Text(new Rect(c.x + 30, c.y + 69, 60, 20), Fmt(t.timeLimit), 13, Ink);
            DrawIcon("coins", new Rect(c.x + 90, c.y + 72, 16, 14), Ink);
            Text(new Rect(c.x + 110, c.y + 69, 70, 20), t.rewardCoins.ToString(), 13, Ink);
            DrawIcon("flask", new Rect(c.x + 175, c.y + 71, 14, 16), Ink);
            Text(new Rect(c.x + 193, c.y + 69, 90, 20), t.rewardXp + " XP", 13, Ink);
            string req = "MONSTERS NEEDED: ";
            if (t.requiredMonsters.Count == 0) req += "NONE";
            foreach (var kv in t.requiredMonsters) req += kv.Value + "x " + Catalog.Monster(kv.Key).name.ToUpper() + " (" + gm.state.GetMonster(kv.Key) + ")  ";
            Text(new Rect(c.x + 12, c.y + 94, w - 24, 34), req, 11, new Color(0.3f, 0.3f, 0.25f), TextAnchor.UpperLeft, true, 0, true);

            string why = gm.CanAttack(t);
            var btn = new Rect(c.xMax - 132, c.yMax - 50, 120, 38);
            if (why == null) { if (SmallButton(btn, "ENTER", BuyFill, "enter:" + t.id)) { mapPick = null; gm.StartAttack(t); } }
            else
            {
                Box(btn, LockFill, LockEdge, 2, 6);
                DrawIcon("lock", new Rect(btn.x + 10, btn.y + 11, 16, 16), Color.white);
                Text(new Rect(btn.x + 26, btn.y, btn.width - 30, btn.height), "LOCKED", 14, Color.white, TextAnchor.MiddleCenter, true);
                Text(new Rect(c.x + 12, c.yMax - 52, w - 156, 44), why, 11, Header, TextAnchor.MiddleLeft, true, 0, true);
            }
        }

        // ================================================================== attack screen
        void DrawObjectives()
        {
            var a = gm.attack;
            if (a.def == null) return;
            var r = new Rect(14, 60, 170, 96);
            Fill(new Rect(r.x + 3, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.3f), 4);
            Box(r, Paper, Hex("CFC3A0"), 2, 4);
            Block(r);
            Text(new Rect(r.x + 10, r.y + 6, 150, 20), "OBJECTIVES:", 14, Header, TextAnchor.MiddleLeft, true);
            Text(new Rect(r.x + 10, r.y + 28, 120, 60), a.def.ObjectiveText.ToUpper(), 12, Ink, TextAnchor.UpperLeft, true, 0, true);
            var check = new Rect(r.xMax - 30, r.y + 32, 22, 22);
            Box(check, a.ObjectiveMet() ? Hex("6BBF3A") : Color.white, Hex("6BBF3A"), 2, 11);
            if (a.ObjectiveMet()) DrawIcon("check", new Rect(check.x + 5, check.y + 5, 12, 12), Color.white);
            Text(new Rect(r.x + 10, r.yMax - 22, 150, 18), a.def.name.ToUpper(), 11, new Color(0.4f, 0.4f, 0.35f), TextAnchor.MiddleLeft, true);
        }

        int attackPage;
        void DrawAttackTray()
        {
            var a = gm.attack;
            if (a.def == null) return;
            float ox = (W - PanelW) * 0.5f, py = H - 130;
            var panel = new Rect(ox, py, PanelW, 130);
            Block(panel);
            Fill(new Rect(panel.x + 5, panel.y - 5, panel.width, panel.height), new Color(0, 0, 0, 0.35f), new Vector4(10, 10, 0, 0));
            Fill(panel, PanelFill, new Vector4(10, 10, 0, 0));
            Border(panel, PanelEdge, new Vector4(Bd, Bd, Bd, 0), new Vector4(10, 10, 0, 0));

            // red monster tab on the right, like the original
            var tabR = new Rect(ox + PanelW - 85, py - TabH + 1, 65, TabH);
            Fill(tabR, TabMonster); Border(tabR, PanelEdge, new Vector4(Bd, Bd, Bd, 0), Vector4.zero);
            DrawIcon("dragon", new Rect(tabR.x + 23, tabR.y + 7, 18, 18), new Color(0, 0, 0, 0.7f));

            // only monsters you actually have, five to a page with arrows like the shop
            var owned = new List<MonsterDef>();
            foreach (var m in Catalog.Monsters) if (gm.state.GetMonster(m.id) > 0) owned.Add(m);
            int mPages = Mathf.Max(1, Mathf.CeilToInt(owned.Count / 5f));
            attackPage = Mathf.Clamp(attackPage, 0, mPages - 1);
            if (Arrow(new Vector2(ox + 26, py + 65), false, attackPage > 0)) attackPage--;
            if (Arrow(new Vector2(ox + PanelW - 26, py + 65), true, attackPage < mPages - 1)) attackPage++;

            int k = 0;
            for (int i = attackPage * 5; i < owned.Count && k < 5; i++)
            {
                var m = owned[i];
                int n = gm.state.GetMonster(m.id);
                var r = new Rect(ox + 52 + k * 113, py + 12, CardW, 106);
                Color cc = k % 2 == 0 ? CardA : CardB;
                Fill(r, cc);
                if (a.selectedMonster == m.id) Border(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Hex("F2C230"), Vector4.one * 3, Vector4.one * 4);
                var thumb = Thumbs.Monster(m.id);
                if (thumb != null) GUI.DrawTexture(new Rect(r.x + 4, r.y + 4, r.width - 8, 80), thumb, ScaleMode.ScaleToFit);
                CountBadge(new Vector2(r.x, r.y), n, cc);
                Text(new Rect(r.x, r.yMax - 22, r.width, 20), m.name.ToUpper(), 12, Ink, TextAnchor.MiddleCenter, true);
                if (Click(r, "mcard:" + m.id)) a.selectedMonster = a.selectedMonster == m.id ? null : m.id;   // click again to put it down
                k++;
            }
            if (k == 0) Text(new Rect(ox, py + 40, PanelW, 30), "NO MONSTERS LEFT", 18, new Color(0, 0, 0, 0.5f), TextAnchor.MiddleCenter, true);

            if (!a.finished)
            {
                Text(new Rect(ox, py - 52, PanelW, 20), "PICK A MONSTER, THEN CLICK JUST OUTSIDE THE TOWN - IT STOMPS STRAIGHT DOWN THAT ROW OR COLUMN",
                    12, Color.white, TextAnchor.MiddleCenter, true, 1.2f);
                // red "stop" button bottom-right = finish / retreat
                var stop = new Rect(W - 70, H - 70, 50, 50);
                Fill(new Rect(stop.x + 2, stop.y + 3, 50, 50), new Color(0, 0, 0, 0.35f), 25);
                Box(stop, Hex("E5452F"), Color.white, 4, 25);
                Fill(new Rect(stop.x + 11, stop.y + 22, 28, 6), Color.white, 2);
                Block(stop);
                if (Hover(stop)) Tip(new Rect(stop.x - 120, stop.y + 12, 112, 24), a.started ? "Finish attack" : "Retreat");
                if (Click(stop, "btn:stop")) { if (a.started) a.Finish(); else gm.EndAttack(); }
            }
        }

        void DrawResults()
        {
            var a = gm.attack;
            var r = new Rect(W / 2 - 270, H / 2 - 170, 540, 330);
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.4f));
            Block(new Rect(0, 0, W, H));
            Fill(new Rect(r.x + 6, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.4f), 12);
            Box(r, Paper, Hex("C9B98F"), 5, 12);
            Fill(new Rect(r.x + 5, r.y + 5, r.width - 10, 52), a.success ? Hex("C0392B") : Hex("6B6B6B"), new Vector4(8, 8, 0, 0));
            Text(new Rect(r.x + 20, r.y + 5, 320, 52), a.success ? "CITY COMPLETE!" : "CITY SURVIVED...", 28, Color.white, TextAnchor.MiddleLeft, true, 1.5f);
            Text(new Rect(r.x + 330, r.y + 5, 190, 52), "LEADERBOARD", 22, Color.white, TextAnchor.MiddleRight, true, 1.2f);

            // total score stamp + stars
            var stamp = new Rect(r.x + 24, r.y + 74, 120, 120);
            Box(stamp, new Color(1, 1, 1, 0), Hex("C0392B"), 5, 60);
            Text(stamp, "TOTAL\nSCORE", 18, Hex("C0392B"), TextAnchor.MiddleCenter, true);
            var sc = new Rect(r.x + 156, r.y + 78, 160, 54);
            Box(sc, Color.white, Hex("C9B98F"), 2, 4);
            Text(sc, a.score.ToString(), 30, Ink, TextAnchor.MiddleCenter, true);
            int stars = !a.success ? 0 : a.score > 4000 ? 3 : a.score > 1500 ? 2 : 1;
            for (int k = 0; k < 3; k++)
                DrawIcon("star", new Rect(sc.x + 18 + k * 44, sc.yMax + 8, 34, 34), k < stars ? Hex("F2C230") : new Color(0, 0, 0, 0.15f));

            Text(new Rect(r.x + 24, r.y + 206, 200, 20), "REWARDS:", 14, Header, TextAnchor.MiddleLeft, true);
            DrawIcon("flask", new Rect(r.x + 26, r.y + 230, 26, 30), Hex("3E8FD8"));
            Text(new Rect(r.x + 56, r.y + 230, 60, 30), a.rewardXp.ToString(), 20, Ink, TextAnchor.MiddleLeft, true);
            DrawIcon("coins", new Rect(r.x + 112, r.y + 230, 30, 30), Hex("8E8E86"));
            Text(new Rect(r.x + 146, r.y + 230, 80, 30), a.rewardCoins.ToString(), 20, Ink, TextAnchor.MiddleLeft, true);
            if (a.success && !string.IsNullOrEmpty(a.def.rewardItem))
            {
                var th = Thumbs.Building(a.def.rewardItem);
                if (th != null) GUI.DrawTexture(new Rect(r.x + 228, r.y + 214, 70, 56), th, ScaleMode.ScaleToFit);
                Text(new Rect(r.x + 292, r.y + 240, 30, 20), "X1", 13, Ink, TextAnchor.MiddleLeft, true);
            }

            // leaderboard (friends aren't in yet)
            for (int k = 0; k < 4; k++)
            {
                var row = new Rect(r.x + 340, r.y + 72 + k * 46, 176, 40);
                Fill(row, k % 2 == 0 ? Hex("EDE3C6") : Hex("F7F0DC"), 4);
                Box(new Rect(row.x + 6, row.y + 6, 28, 28), Hex("D8D2C0"), Hex("B5AE98"), 1, 3);
                DrawIcon("user-plus", new Rect(row.x + 11, row.y + 11, 18, 18), Hex("8A846F"));
                Text(new Rect(row.x + 44, row.y, 130, 40), "ADD FRIEND", 15, Ink, TextAnchor.MiddleLeft, true);
            }

            if (SmallButton(new Rect(r.x + 60, r.yMax - 52, 110, 36), "RETRY", Hex("D9452F"), "btn:retry")) { gm.RetryAttack(); return; }
            if (SmallButton(new Rect(r.x + 190, r.yMax - 52, 170, 36), a.success ? "SHARE THE LOVE!" : "GO HOME", BuyFill, "btn:share")) gm.EndAttack();
        }

        void ResultTile(Rect r, string icon, Color c, string value, string label)
        {
            Box(r, PanelFill, PanelEdge, 3, 8);
            DrawIcon(icon, new Rect(r.x + r.width / 2 - 12, r.y + 6, 24, 24), c);
            Text(new Rect(r.x, r.y + 30, r.width, 26), value, 20, Ink, TextAnchor.MiddleCenter, true);
            Text(new Rect(r.x, r.y + 56, r.width, 18), label, 11, new Color(0.35f, 0.35f, 0.3f), TextAnchor.MiddleCenter, true);
        }

        // ================================================================== tutorial pieces
        void DrawIntro(Tutorial tut)
        {
            // Old-TV frame: black all around a rounded screen, the live 3D scene showing through.
            var tv = new Rect(W / 2 - 300, 70, 600, 430);
            Border(new Rect(tv.x - 2000, tv.y - 2000, tv.width + 4000, tv.height + 4000), Color.black, Vector4.one * 2000, Vector4.one * 2060);
            Fill(tv, new Color(0.1f, 0.13f, 0.1f, 0.35f), 60);
            Block(new Rect(0, 0, W, H));
            // caption with the guide's face
            var face = new Rect(tv.x + 70, tv.yMax - 100, 60, 60);
            Box(face, Hex("FBF4E4"), Ink, 3, 30);
            Fill(new Rect(face.x + 15, face.y + 18, 10, 14), Ink, 5); Fill(new Rect(face.x + 33, face.y + 18, 10, 14), Ink, 5);
            Fill(new Rect(face.x + 18, face.y + 40, 24, 7), Ink, new Vector4(0, 0, 4, 4));
            Text(new Rect(tv.x + 145, tv.yMax - 110, 400, 80), tut.IntroCaption, 18, Color.white, TextAnchor.MiddleLeft, true, 1.2f, true);
            var skip = new Rect(W / 2 - 75, 34, 150, 30);
            if (SmallButton(skip, "SKIP THE ACTION", Hex("7BBF3A"), "btn:skipintro")) tut.SkipIntro();
        }

        void DrawPopup(Popup p)
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.45f));
            Block(new Rect(0, 0, W, H));
            var r = new Rect(W / 2 - 200, H / 2 - 150, 400, 290);
            Fill(new Rect(r.x + 6, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.4f), 6);
            Box(r, Hex("F3EBD3"), Hex("D8CBA8"), 4, 6);
            // header band
            var hb = new Rect(r.x + 14, r.y + 18, r.width - 28, 50);
            Fill(hb, p.header, 2);
            Text(new Rect(hb.x + 12, hb.y, hb.width - 70, hb.height), p.title, p.title.Length > 16 ? 24 : 30, Color.white, TextAnchor.MiddleLeft, true, 1.2f);
            if (!string.IsNullOrEmpty(p.badge))
            {
                var bc = new Rect(hb.xMax - 52, hb.y - 8, 52, 52);
                Box(bc, Hex("2BA79A"), Hex("1C7A70"), 3, 26);
                Text(bc, p.badge, 20, Color.white, TextAnchor.MiddleCenter, true, 1f);
            }
            // round illustration
            var ill = new Rect(r.x + 24, r.y + 92, 110, 110);
            Fill(ill, Hex("F5D36B"), 55);
            DrawIcon(p.art ?? "star", new Rect(ill.x + 25, ill.y + 25, 60, 60), p.artColor);
            if (p.art == "arrow-down")
            {
                Fill(new Rect(ill.x + 18, ill.y - 22, 26, 30), Hex("F2D12E"), 14);
                Fill(new Rect(ill.x + 62, ill.y - 22, 26, 30), Hex("3CC6B8"), 14);
                Fill(new Rect(ill.x + 40, ill.y - 14, 26, 30), Hex("D13FB0"), 14);
                Text(new Rect(ill.x + 40, ill.y - 14, 26, 30), "!", 18, Color.white, TextAnchor.MiddleCenter, true);
            }
            // notes
            float y = r.y + 86;
            for (int i = 0; i < p.notes.Count; i++)
            {
                var nr = new Rect(r.x + 150, y, 230, 52);
                Fill(nr, i % 2 == 0 ? Hex("DDE8C4") : Hex("F6E3B4"), 2);
                Text(new Rect(nr.x + 8, nr.y + 3, nr.width - 16, nr.height - 6), p.notes[i], 11, Ink, TextAnchor.MiddleCenter, true, 0, true);
                y += 58;
            }
            var nice = new Rect(r.xMax - 70, r.yMax - 18, 92, 34);
            if (SmallButton(nice, p.button, Hex("7BBF3A"), "btn:nice")) Tutorial.I.ClosePopup();
        }

        /// <summary>The bouncing balloon-and-arrow marker from the original, over whatever the tutorial wants clicked.</summary>
        void DrawTutorialArrow()
        {
            string t = Tutorial.Target;
            if (t == null || t == "wait" || t == "deploy:any" || t == "place:any") return;
            Vector2 tip;
            bool ok = false;
            Rect rr;
            if (targetRects.TryGetValue(t, out rr)) { tip = new Vector2(rr.center.x, rr.y + 4); ok = true; }
            else
            {
                Vector3 world = Vector3.zero;
                var town = gm.ActiveTown;
                if (t.StartsWith("bld:"))
                {
                    string id = t.Substring(4);
                    Building pick = null;
                    foreach (var b in gm.home.buildings)
                        if (b.def.id == id && (pick == null || (b.destroyed && !pick.destroyed))) pick = b;
                    if (pick != null) { world = pick.Center + Vector3.up * (pick.def.height + 0.3f); ok = true; }
                }
                else if (t.StartsWith("cell:"))
                {
                    var parts = t.Substring(5).Split(',');
                    int cx, cz;
                    if (parts.Length == 2 && int.TryParse(parts[0], out cx) && int.TryParse(parts[1], out cz))
                    {
                        float sx = 1, sz = 1;
                        if (gm.build.placing != null) { sx = gm.build.placing.sizeX; sz = gm.build.placing.sizeZ; }
                        world = gm.home.root.transform.position + new Vector3(cx + sx / 2f, 0.1f, cz + sz / 2f); ok = true;
                    }
                }
                else if (t.StartsWith("lane:") && town != null)
                {
                    int col;
                    if (int.TryParse(t.Substring(5), out col)) { world = town.root.transform.position + new Vector3(col + 0.5f, 0.1f, 0.5f); ok = true; }   // in the first cell of the lane
                }
                tip = Vector2.zero;
                if (ok)
                {
                    bool vis;
                    tip = gm.cam.WorldToGui(world, out vis) / scale;
                    ok = vis;
                }
            }
            if (!ok) return;
            float bob = Mathf.Sin(Time.time * 5f) * 6f;
            tip.y += bob;
            // dotted marquee arrow
            var arrow = new Rect(tip.x - 22, tip.y - 62, 44, 58);
            DrawIcon("arrow-down", new Rect(arrow.x - 3, arrow.y - 3, arrow.width + 6, arrow.height + 6), Color.white);
            DrawIcon("arrow-down", arrow, Hex("2E93C8"));
            for (int i = 0; i < 4; i++)
                Fill(new Rect(tip.x - 2, arrow.y + 6 + i * 9, 4, 4), new Color(1, 1, 1, ((int)(Time.time * 8) + i) % 2 == 0 ? 0.95f : 0.35f), 2);
            // balloons
            Fill(new Rect(tip.x - 1, arrow.y - 30, 2, 30), new Color(0.3f, 0.3f, 0.3f));
            Fill(new Rect(tip.x - 28, arrow.y - 66, 28, 34), Hex("F2D12E"), 14);
            Fill(new Rect(tip.x + 2, arrow.y - 64, 28, 34), Hex("3CC6B8"), 14);
            Fill(new Rect(tip.x - 14, arrow.y - 58, 28, 34), Hex("D13FB0"), 14);
            Text(new Rect(tip.x - 14, arrow.y - 58, 28, 34), "!", 20, Color.white, TextAnchor.MiddleCenter, true);
        }

        bool friendsOpen;   // the FRIENDS button swaps the build tray for the friends notebook

        /// <summary>The friends notebook, like the original: a little spiral-bound pad in the bottom-left corner,
        /// stacked pages, grey page arrows, Doomsday's card (black, angry eyes, a yellow "?" badge) and an
        /// ADD FRIEND card with a grey fedora silhouette. Used by the tutorial and by the FRIENDS button.</summary>
        // your friends, left to right: Doomsday, then everyone you've added online; the notebook grows to fit
        // them, then pages
        int friendsPage;
        List<FriendInfo> OnlineFriends { get { return Online.I != null && Online.I.status == Online.Status.SignedIn && !Tutorial.Active ? Online.I.friends : new List<FriendInfo>(); } }

        void DrawFriendsBar()
        {
            const float CardW = 64f, Step = 84f;
            float left = (W - PanelW) * 0.5f;                       // lines up with the shop tray's left edge
            var online = OnlineFriends;
            int slots = 1 + online.Count + 1;                        // Doomsday + online friends + the ADD FRIEND card
            int perPage = Mathf.Max(1, Mathf.FloorToInt((PanelW - 94f) / Step));
            int pages = Mathf.Max(1, Mathf.CeilToInt(slots / (float)perPage));
            friendsPage = Mathf.Clamp(friendsPage, 0, pages - 1);
            int shown = Mathf.Min(perPage, slots - friendsPage * perPage);
            int widthSlots = Mathf.Min(perPage, slots);              // keep the page the same size when flipping
            var r = new Rect(left, H - 118, widthSlots * Step + 94f, 110);

            Block(new Rect(r.x - 14, r.y - 6, r.width + 26, r.height + 12));
            // stacked pages behind, then the top sheet
            Fill(new Rect(r.x + 6, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.28f), 3);
            Box(new Rect(r.x + 8, r.y + 5, r.width, r.height), Hex("E9E4D4"), Hex("C9C2AE"), 1, 3);
            Box(new Rect(r.x + 4, r.y + 2, r.width, r.height), Hex("F0EBDD"), Hex("CFC8B4"), 1, 3);
            Box(r, Hex("F7F4EA"), Hex("D2CBB7"), 2, 3);
            for (int i = 0; i < 5; i++) Fill(new Rect(r.x + 18, r.y + 20 + i * 19, r.width - 30, 1), new Color(0.55f, 0.62f, 0.75f, 0.18f));
            // spiral rings on the left edge
            for (int i = 0; i < 4; i++)
            {
                var ring = new Rect(r.x - 12, r.y + 12 + i * 24, 26, 8);
                Fill(new Rect(ring.x + 1, ring.y + 2, ring.width, ring.height), new Color(0, 0, 0, 0.3f), 4);
                Box(ring, Hex("A9ADB0"), Hex("6E7377"), 1, 4);
                Fill(new Rect(ring.x + 3, ring.y + 1, ring.width - 8, 2), new Color(1, 1, 1, 0.45f), 1);
            }

            // page arrows: live only when there's more than one page of friends
            Color on = new Color(0, 0, 0, 0.55f), off = new Color(0.75f, 0.75f, 0.73f);
            var la = new Rect(r.x + 24, r.y + 40, 24, 24);
            var ra = new Rect(r.x + 60 + widthSlots * Step - 20 + 10, r.y + 40, 24, 24);
            DrawIcon("circle-left", la, friendsPage > 0 ? on : off);
            DrawIcon("circle-right", ra, friendsPage < pages - 1 ? on : off);
            if (friendsPage > 0 && Click(new Rect(la.x - 6, la.y - 16, 36, 56), "friends:prev")) friendsPage--;
            if (friendsPage < pages - 1 && Click(new Rect(ra.x - 6, ra.y - 16, 36, 56), "friends:next")) friendsPage++;

            for (int k = 0; k < shown; k++)
            {
                int idx = friendsPage * perPage + k;
                var card = new Rect(r.x + 60 + k * Step, r.y + 14, CardW, 66);
                if (idx == 0) FriendCard(card, "doomsday");
                else if (idx - 1 < online.Count) OnlineFriendCard(card, online[idx - 1], idx);
                else AddFriendCard(card);
            }
        }

        void FriendCard(Rect doom, string id)
        {
            // only Doomsday exists so far
            bool hd = Hover(doom);
            Fill(new Rect(doom.x + 2, doom.y + 3, doom.width, doom.height), new Color(0, 0, 0, 0.3f), 2);
            Fill(doom, hd ? Hex("1E1E1E") : Hex("0C0C0C"), 2);
            DoomEyes(new Rect(doom.x + 6, doom.y + 10, doom.width - 12, 30));
            Text(new Rect(doom.x, doom.y + 44, doom.width, 18), "DOOMSDAY", 11, Color.white, TextAnchor.MiddleCenter, true);
            var q = new Rect(doom.xMax - 14, doom.y - 9, 22, 22);
            Fill(new Rect(q.x + 1, q.y + 2, q.width, q.height), new Color(0, 0, 0, 0.3f), 11);
            Box(q, Hex("F2C230"), Hex("9C7A12"), 2, 11);
            Text(q, "?", 13, Ink, TextAnchor.MiddleCenter, true);
            if (Click(doom, "friend:" + id))
            {
                if (Tutorial.Active) Tutorial.Notify("friend:" + id);
                else
                {
                    friendsOpen = false;
                    var town = Catalog.Towns.Find(t => t.id == "littleville");
                    if (town != null)
                    {
                        if (gm.mode == GameMode.Attack) gm.EndAttack();   // hopping between friends ends the current attack
                        gm.StartAttack(town);
                    }
                }
            }
            if (hd && !Tutorial.Active) Tip(new Rect(doom.x - 10, doom.y - 34, 120, 24), "Attack Doomsday's town");
        }

        void AddFriendCard(Rect add)
        {
            // grey card with a fedora-and-coat silhouette
            Fill(add, Hex("D9D6CC"), 2);
            Color sil = Hex("8E8B82");
            Fill(new Rect(add.x + 14, add.y + 30, 36, 22), sil, new Vector4(12, 12, 0, 0));    // shoulders
            Fill(new Rect(add.x + 24, add.y + 14, 16, 18), sil, 7);                          // head
            Fill(new Rect(add.x + 15, add.y + 15, 34, 4), sil, 2);                           // hat brim
            Fill(new Rect(add.x + 22, add.y + 6, 20, 11), sil, new Vector4(4, 4, 0, 0));     // hat crown
            Fill(new Rect(add.x + 22, add.y + 13, 20, 2), Hex("6F6C65"));                    // hat band
            Text(new Rect(add.x - 6, add.yMax + 1, add.width + 12, 16), "ADD FRIEND", 10, Ink, TextAnchor.MiddleCenter, true);
            int req = Online.I != null ? Online.I.incoming.Count : 0;
            if (req > 0 && !Tutorial.Active)
            {
                var b = new Rect(add.xMax - 14, add.y - 9, 22, 22);
                Box(b, Hex("E5452F"), Color.white, 2, 11);
                Text(b, req.ToString(), 12, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (Click(add, "friend:add"))
            {
                if (Tutorial.Active) gm.Toast("Finish the tutorial first!");
                else { onlineOpen = true; if (Online.I != null) { Online.I.message = null; Online.I.UploadNow(); } }
            }
        }

        /// <summary>A friend from your online friends list: a coloured card with their initial and name.
        /// Clicking it downloads their latest town and attacks it.</summary>
        void OnlineFriendCard(Rect r, FriendInfo f, int k)
        {
            string[] cols = { "3E8FD8", "D9452F", "3FA34D", "8E5BC9", "E28A1F", "2BA79A" };
            int h = 0; foreach (char ch in f.id ?? "") h = h * 31 + ch;
            Color c = Hex(cols[Mathf.Abs(h) % cols.Length]);
            bool hov = Hover(r);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.3f), 2);
            Fill(r, hov ? Color.Lerp(c, Color.white, 0.15f) : c, 2);
            string sh = f.Short;
            Text(new Rect(r.x, r.y + 4, r.width, 38), sh.Length > 0 ? sh.Substring(0, 1).ToUpper() : "?", 30, Color.white, TextAnchor.MiddleCenter, true, 1f);
            Text(new Rect(r.x - 4, r.y + 44, r.width + 8, 18), sh.Length > 9 ? sh.Substring(0, 9).ToUpper() : sh.ToUpper(), 10, Color.white, TextAnchor.MiddleCenter, true, 0.8f);
            if (Click(r, "friend:online:" + k)) { if (Online.I != null) { friendsOpen = false; Online.I.AttackFriend(f); } }
            if (hov) Tip(new Rect(r.x - 10, r.y - 34, 150, 24), "Attack " + sh + "'s town");
        }

        // ================================================================== online (accounts + friend requests)
        bool onlineOpen;
        string loginUser = "", loginPass = "", addName = "";
        GUIStyle fieldStyle;

        GUIStyle FieldStyle()
        {
            if (fieldStyle == null)
            {
                fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
                fieldStyle.padding = new RectOffset(8, 8, 4, 4);
                fieldStyle.normal.textColor = fieldStyle.focused.textColor = fieldStyle.hover.textColor = Color.white;
            }
            return fieldStyle;
        }

        string Field(Rect r, string name, string value, bool password, string placeholder)
        {
            GUI.SetNextControlName("mm_" + name);
            string v = password ? GUI.PasswordField(r, value, '*', 40, FieldStyle()) : GUI.TextField(r, value, 40, FieldStyle());
            if (string.IsNullOrEmpty(v) && GUI.GetNameOfFocusedControl() != "mm_" + name)
                Text(new Rect(r.x + 9, r.y, r.width - 10, r.height), placeholder, 13, new Color(1, 1, 1, 0.4f));
            return v;
        }

        bool EnterPressed(string control)
        {
            var e = Event.current;
            return e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == "mm_" + control;
        }

        // ================================================================== login screen
        RenderTexture blurRT;

        /// <summary>The world camera draws into a tiny texture that's stretched over the screen: a cheap, soft blur.</summary>
        void BeginBlur()
        {
            var c = Camera.main;
            if (c == null) return;
            int w = Mathf.Max(32, Screen.width / 7), h = Mathf.Max(32, Screen.height / 7);
            if (blurRT == null || blurRT.width != w || blurRT.height != h)
            {
                if (blurRT != null) { c.targetTexture = null; blurRT.Release(); Destroy(blurRT); }
                blurRT = new RenderTexture(w, h, 16) { filterMode = FilterMode.Bilinear, name = "LoginBlur" };
            }
            c.targetTexture = blurRT;
        }

        void EndBlur()
        {
            if (blurRT == null) return;
            var c = Camera.main;
            if (c != null && c.targetTexture == blurRT) c.targetTexture = null;
            blurRT.Release(); Destroy(blurRT); blurRT = null;
        }

        void DrawLoginScreen()
        {
            BeginBlur();
            var full = new Rect(0, 0, W, H);
            GUI.DrawTexture(full, Texture2D.blackTexture);
            if (blurRT != null)
            {
                // two slightly offset passes smooth out the blocky upscale
                GUI.DrawTexture(full, blurRT, ScaleMode.StretchToFill);
                var old = GUI.color; GUI.color = new Color(1, 1, 1, 0.5f);
                GUI.DrawTexture(new Rect(-3, -2, W + 6, H + 4), blurRT, ScaleMode.StretchToFill);
                GUI.color = old;
            }
            Fill(full, new Color(0.02f, 0.04f, 0.02f, 0.62f));
            GUI.DrawTexture(full, vignette, ScaleMode.StretchToFill);
            if (Event.current.type == EventType.MouseDown || Event.current.type == EventType.ScrollWheel)
            { /* the panel below handles its own clicks; everything else is swallowed at the end */ }

            Text(new Rect(0, H * 0.13f, W, 70), "MONSTERMIND", 58, Hex("F2C230"), TextAnchor.MiddleCenter, true, 3f);
            Text(new Rect(0, H * 0.13f + 62, W, 24), "LOG IN TO PLAY - YOUR TOWN IS SAVED ONLINE", 14, Color.white, TextAnchor.MiddleCenter, true, 1.2f);

            var on = Online.I;
            var r = new Rect(W / 2 - 190, H / 2 - 120, 380, 290);
            Fill(new Rect(r.x + 5, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.45f), 4);
            Box(r, Hex("F1E9D2"), Hex("6B5D44"), 3, 4);
            Color ink = Hex("3A3326");
            float y = r.y + 22;
            switch (on.status)
            {
                case Online.Status.Starting:
                case Online.Status.Busy:
                    Text(new Rect(r.x, r.y + 110, r.width, 30), "CONNECTING...", 20, ink, TextAnchor.MiddleCenter, true);
                    break;

                case Online.Status.Unavailable:
                    Text(new Rect(r.x + 20, r.y + 50, r.width - 40, 70), "CAN'T REACH THE SERVER RIGHT NOW. CHECK YOUR CONNECTION AND RESTART, OR PLAY OFFLINE (THIS DEVICE'S SAVE ONLY).", 13, ink, TextAnchor.MiddleCenter, true, 0f, true);
                    if (SmallButton(new Rect(r.x + 110, r.y + 160, 160, 38), "PLAY OFFLINE", Hex("8A846F"), "login:offline")) on.PlayOffline();
                    break;

                default:
                {
                    Text(new Rect(r.x + 30, y, 200, 18), "USERNAME", 11, ink, TextAnchor.MiddleLeft, true);
                    loginUser = Field(new Rect(r.x + 30, y + 20, r.width - 60, 34), "user", loginUser, false, "3-20 letters or numbers");
                    y += 66;
                    Text(new Rect(r.x + 30, y, 200, 18), "PASSWORD", 11, ink, TextAnchor.MiddleLeft, true);
                    loginPass = Field(new Rect(r.x + 30, y + 20, r.width - 60, 34), "pass", loginPass, true, "8+ chars: Aa, 1 and a symbol");
                    y += 72;
                    bool go = EnterPressed("pass") || EnterPressed("user");
                    if (SmallButton(new Rect(r.x + 30, y, 150, 38), "LOG IN", Hex("3E8FD8"), "login:login") || go) { GUI.FocusControl(null); on.LogIn(loginUser, loginPass, false); }
                    if (SmallButton(new Rect(r.xMax - 180, y, 150, 38), "CREATE ACCOUNT", Hex("3FA34D"), "login:signup")) { GUI.FocusControl(null); on.LogIn(loginUser, loginPass, true); }
                    break;
                }
            }
            if (!string.IsNullOrEmpty(on.message))
                Text(new Rect(r.x + 16, r.yMax - 48, r.width - 32, 40), on.message.ToUpper(), 11,
                    on.messageIsError ? Hex("C0392B") : Hex("2E7D32"), TextAnchor.MiddleCenter, true, 0f, true);

            on.typing = GUI.GetNameOfFocusedControl().StartsWith("mm_");
            // nothing behind the login screen can be clicked
            var e = Event.current;
            if (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel) e.Use();
        }

        /// <summary>The friends window: log in / create an account, your own friend name to share, add a friend by
        /// name, and incoming / sent requests.</summary>
        void DrawOnlinePanel()
        {
            var on = Online.I;
            if (on == null) { onlineOpen = false; return; }
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));
            Block(new Rect(0, 0, W, H));
            var r = new Rect(W / 2 - 190, H / 2 - 200, 380, 400);
            Fill(new Rect(r.x + 5, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.45f), 4);
            Box(r, Hex("F1E9D2"), Hex("6B5D44"), 3, 4);
            Fill(new Rect(r.x + 3, r.y + 3, r.width - 6, 38), Hex("E4D9BC"), 2);
            Text(new Rect(r.x, r.y + 4, r.width, 36), "FRIENDS", 20, Hex("3A3326"), TextAnchor.MiddleCenter, true);
            var x = new Rect(r.xMax - 22, r.y - 6, 24, 24);
            Box(x, Hover(x) ? Hex("E0524A") : Hex("C93A33"), Color.white, 2, 12);
            DrawIcon("xmark", new Rect(x.x + 6, x.y + 6, 12, 12), Color.white);
            if (Click(x, "online:close") || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape))
            { onlineOpen = false; GUI.FocusControl(null); on.typing = false; return; }

            Color ink = Hex("3A3326");
            float y = r.y + 54;
            switch (on.status)
            {
                case Online.Status.Starting:
                case Online.Status.Busy:
                    Text(new Rect(r.x, y + 90, r.width, 30), "CONNECTING...", 18, ink, TextAnchor.MiddleCenter, true);
                    break;

                case Online.Status.Unavailable:
                    Text(new Rect(r.x + 20, y + 60, r.width - 40, 80), "ONLINE ISN'T AVAILABLE RIGHT NOW.\nCHECK YOUR CONNECTION AND RESTART THE GAME.", 13, ink, TextAnchor.MiddleCenter, true, 0f, true);
                    break;

                case Online.Status.LoggedOut:
                {
                    Text(new Rect(r.x + 20, y, r.width - 40, 40), "LOG IN TO ADD FRIENDS AND ATTACK THEIR TOWNS. YOUR TOWN IS SHARED WITH YOUR FRIENDS.", 12, ink, TextAnchor.UpperCenter, true, 0f, true);
                    y += 50;
                    Text(new Rect(r.x + 30, y, 200, 18), "USERNAME", 11, ink, TextAnchor.MiddleLeft, true);
                    loginUser = Field(new Rect(r.x + 30, y + 20, r.width - 60, 32), "user", loginUser, false, "3-20 letters or numbers");
                    y += 62;
                    Text(new Rect(r.x + 30, y, 200, 18), "PASSWORD", 11, ink, TextAnchor.MiddleLeft, true);
                    loginPass = Field(new Rect(r.x + 30, y + 20, r.width - 60, 32), "pass", loginPass, true, "8+ chars: Aa, 1 and a symbol");
                    y += 66;
                    bool go = EnterPressed("pass") || EnterPressed("user");
                    if (SmallButton(new Rect(r.x + 30, y, 150, 36), "LOG IN", Hex("3E8FD8"), "online:login") || go) { GUI.FocusControl(null); on.LogIn(loginUser, loginPass, false); }
                    if (SmallButton(new Rect(r.xMax - 180, y, 150, 36), "CREATE ACCOUNT", Hex("3FA34D"), "online:signup")) { GUI.FocusControl(null); on.LogIn(loginUser, loginPass, true); }
                    break;
                }

                case Online.Status.SignedIn:
                {
                    Text(new Rect(r.x + 20, y, r.width - 40, 18), "YOUR FRIEND NAME (SHARE THIS):", 11, ink, TextAnchor.MiddleLeft, true);
                    var nameBox = new Rect(r.x + 20, y + 20, r.width - 120, 30);
                    Box(nameBox, Color.white, Hex("C9C2AE"), 1, 3);
                    Text(new Rect(nameBox.x + 8, nameBox.y, nameBox.width - 10, nameBox.height), on.friendName ?? "...", 15, ink, TextAnchor.MiddleLeft, true);
                    if (SmallButton(new Rect(nameBox.xMax + 8, nameBox.y, 72, 30), "COPY", Hex("8A846F"), "online:copy"))
                    { GUIUtility.systemCopyBuffer = on.friendName ?? ""; on.message = "Copied!"; on.messageIsError = false; }
                    y += 62;

                    Text(new Rect(r.x + 20, y, r.width - 40, 18), "ADD A FRIEND:", 11, ink, TextAnchor.MiddleLeft, true);
                    addName = Field(new Rect(r.x + 20, y + 20, r.width - 120, 30), "add", addName, false, "Name#1234");
                    if (SmallButton(new Rect(r.xMax - 92, y + 20, 72, 30), "SEND", Hex("3FA34D"), "online:send") || EnterPressed("add"))
                    { on.SendRequest(addName); addName = ""; }
                    y += 62;

                    // requests: incoming first (accept / decline), then the ones you've sent
                    Text(new Rect(r.x + 20, y, r.width - 40, 18), "FRIEND REQUESTS", 11, ink, TextAnchor.MiddleLeft, true);
                    y += 20;
                    int rows = 0;
                    foreach (var f in on.incoming.ToArray())
                    {
                        if (rows >= 3) break;
                        Text(new Rect(r.x + 24, y, 170, 26), f.name, 13, ink, TextAnchor.MiddleLeft, true);
                        if (SmallButton(new Rect(r.xMax - 174, y, 76, 26), "ACCEPT", Hex("3FA34D"), "online:acc:" + f.id)) on.Accept(f);
                        if (SmallButton(new Rect(r.xMax - 92, y, 72, 26), "NO", Hex("D9452F"), "online:dec:" + f.id)) on.Decline(f);
                        y += 30; rows++;
                    }
                    foreach (var f in on.outgoing.ToArray())
                    {
                        if (rows >= 3) break;
                        Text(new Rect(r.x + 24, y, 200, 26), f.name + "  (SENT)", 12, new Color(ink.r, ink.g, ink.b, 0.6f), TextAnchor.MiddleLeft, true);
                        if (SmallButton(new Rect(r.xMax - 92, y, 72, 26), "CANCEL", Hex("8A846F"), "online:can:" + f.id)) on.Cancel(f);
                        y += 30; rows++;
                    }
                    if (rows == 0) Text(new Rect(r.x + 24, y, r.width - 40, 26), "NONE RIGHT NOW", 12, new Color(ink.r, ink.g, ink.b, 0.5f), TextAnchor.MiddleLeft, true);

                    if (SmallButton(new Rect(r.x + 20, r.yMax - 44, 90, 28), "LOG OUT", Hex("8A846F"), "online:logout")) on.LogOut();
                    Text(new Rect(r.x + 20, r.yMax - 98, r.width - 40, 18), on.uploadStatus, 10, on.uploadStatus.StartsWith("TOWN UPLOAD FAILED") ? Hex("C0392B") : new Color(ink.r, ink.g, ink.b, 0.6f), TextAnchor.MiddleCenter, true);
                    Text(new Rect(r.x + 120, r.yMax - 46, r.width - 140, 32), on.friends.Count + (on.friends.Count == 1 ? " FRIEND" : " FRIENDS") + " - CLICK ONE IN THE NOTEBOOK TO ATTACK", 10, new Color(ink.r, ink.g, ink.b, 0.7f), TextAnchor.MiddleRight, true, 0f, true);
                    break;
                }
            }

            if (!string.IsNullOrEmpty(on.message))
                Text(new Rect(r.x + 16, r.yMax - (on.status == Online.Status.SignedIn ? 76 : 50), r.width - 32, 30), on.message.ToUpper(), 11,
                    on.messageIsError ? Hex("C0392B") : Hex("2E7D32"), TextAnchor.MiddleCenter, true, 0f, true);

            on.typing = GUI.GetNameOfFocusedControl().StartsWith("mm_");
        }

        /// <summary>Doomsday's angry white eyes: two slanted white shapes with black pupils.</summary>
        void DoomEyes(Rect r)
        {
            var old = GUI.matrix;
            for (int side = -1; side <= 1; side += 2)
            {
                var eye = new Rect(r.center.x + (side < 0 ? -r.width * 0.46f : r.width * 0.04f), r.y + 6, r.width * 0.42f, r.height * 0.55f);
                GUIUtility.RotateAroundPivot(side * 18f, eye.center * scale);
                Fill(eye, Color.white, new Vector4(side < 0 ? 2 : 10, side < 0 ? 10 : 2, 9, 9));
                Fill(new Rect(eye.center.x - 3 - side * 3, eye.center.y - 2, 7, 7), Ink, 3);
                GUI.matrix = old;
            }
        }

        void DrawMissionIcon()
        {
            var r = new Rect(20, 112, 44, 52);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.35f), 4);
            Box(r, Hex("3E8FD8"), Hex("1F5E99"), 2, 4);
            DrawIcon("clipboard-list", new Rect(r.x + 8, r.y + 8, 28, 36), Color.white);
            Block(r);
            if (Click(r, "btn:mission")) Tutorial.Notify("mission");
        }

        void DrawTaunt()
        {
            var a = gm.attack;
            if (a.def == null || string.IsNullOrEmpty(a.def.taunt) || a.started) return;
            var r = new Rect(W - 260, 64, 220, 30);
            Fill(new Rect(r.x + 2, r.y + 2, r.width, r.height), new Color(0, 0, 0, 0.3f), 3);
            Box(r, Color.white, Hex("4A4A4A"), 2, 3);
            Text(r, a.def.taunt, 11, Ink, TextAnchor.MiddleCenter, true);
            Text(new Rect(r.x, r.yMax + 2, r.width, 16), "- " + a.def.owner.ToUpper(), 10, Color.white, TextAnchor.MiddleRight, true, 1f);
        }

        // ================================================================== toasts
        void DrawToasts()
        {
            float y = 50;
            for (int i = 0; i < gm.toasts.Count; i++)
            {
                string msg = gm.toasts[i].Key;
                var r = new Rect(W / 2 - 280, y + i * 32, 560, 28);
                Fill(r, new Color(0, 0, 0, 0.7f), 14);
                Text(r, msg.ToUpper(), 13, Color.white, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
