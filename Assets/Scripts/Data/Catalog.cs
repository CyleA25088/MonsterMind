using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    public enum BuildingCategory { Special, Residential, Commercial, Defense, Road, Decoration }

    public enum ObjectiveType { DestroyTownHall, DestroyResidential, DestroyCommercial }

    /// <summary>Static definition of a building type. Numbers taken from the original game's tooltips where visible.</summary>
    public class BuildingDef
    {
        public string id;
        public string name;
        public string desc;
        public BuildingCategory category;
        public int sizeX = 1, sizeZ = 1;
        public int costCoins;
        public int costBucks;
        public int unlockLevel = 1;
        public int maxHp = 100;
        public int popDelta;            // + for houses (people), - for shops/defenses (workers needed)
        public float buildSeconds;
        public int income;              // coins produced per cycle (commercial)
        public float incomeSeconds;     // cycle length
        public float range;             // defenses
        public int damage;
        public float reload;
        public bool manual;             // e.g. B1 Missile: you pick the target
        public bool trap;               // e.g. Basic Bomb: explodes when a monster steps close
        public bool mobile;
        public bool airOnly;            // Air Mine: only flying monsters set it off (and only they get hurt)             // Tank: drives around town on its own (bought from the bombs tab)
        public bool wall;               // sandbag wall: blocks walking monsters (they must smash it), flyers pass over
        public bool rewardOnly;         // can't be bought: only earned (collections), shown in the tray when you own one
        public float splashRadius;
        public string shot = "bullet";  // defenses: bullet, shell, rocket, fire (hits everything in range), beam

        public int xpOnBuild = 5;
        public Color color = Color.white;
        public Color roofColor = new Color(0.6f, 0.1f, 0.1f);
        public float height = 1f;
    }

    public class MonsterDef
    {
        public string id;
        public string name;
        public string desc;
        public int costCoins;
        public int unlockLevel = 1;
        public int maxHp;
        public bool destroysRoads;
        public int groupSize = 1;       // zombies come in threes: one purchase = 3 separate monsters
        public bool flying;             // flies over walls (and draws higher off the ground)
        public bool beam;               // ranged attack drawn as a ray (Lizartor's death-ray eyes, UFO)
        public bool Buyable { get { return costCoins > 0; } } // "N/A" monsters only come from collections
        public int damage;
        public float attackRate = 1f;   // seconds between hits
        public float attackRange = 0.6f;
        public float speed = 1.5f;
        public float scale = 1f;
        public Color color;
    }

    public class ItemDef
    {
        public string id, name, icon;
        public Color color;
    }

    public class CollectionSet
    {
        public string[] items;          // 3 item ids
        public string reward;           // building id or monster id
        public bool rewardIsMonster;
        public int rewardCount = 1;
    }

    public class EnemyTownDef
    {
        public string id;
        public string name;
        public string owner;
        public int unlockLevel = 1;
        public int seed;
        public int houses, shops, defenses;
        public ObjectiveType objective;
        public int objectiveCount = 1;
        public float timeLimit = 60f;
        public int rewardCoins, rewardXp;
        public string rewardItem;          // building id you get to place for free
        public string tagline;             // shown on the map
        public string taunt;               // what the owner shouts when you arrive
        public bool hidden;                // not on the world map (tutorial towns)
        public SavedTown snapshot;         // a friend's town downloaded from the server (attacked as-is, never saved)
        public Dictionary<string, int> requiredMonsters = new Dictionary<string, int>();

        public string ObjectiveText
        {
            get
            {
                switch (objective)
                {
                    case ObjectiveType.DestroyTownHall: return "Destroy the Town Hall";
                    case ObjectiveType.DestroyResidential: return "Destroy " + objectiveCount + " residential building(s)";
                    default: return "Destroy " + objectiveCount + " money building(s)";
                }
            }
        }
    }

    public static class Catalog
    {
        public static readonly List<BuildingDef> Buildings = new List<BuildingDef>();
        public static readonly List<MonsterDef> Monsters = new List<MonsterDef>();
        public static readonly List<EnemyTownDef> Towns = new List<EnemyTownDef>();

        static readonly Dictionary<string, BuildingDef> byId = new Dictionary<string, BuildingDef>();
        static readonly Dictionary<string, MonsterDef> monsterById = new Dictionary<string, MonsterDef>();

        /// <summary>Old ids from earlier versions of this project, so existing saves still load.</summary>
        public static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "ranch_house", "humble_home" }, { "two_story", "suburban_home" }, { "mansion", "suburban_home" },
            { "drive_in", "cinema" }, { "sandbag_gunner", "machine_gun_nest" },
            { "aa_gun", "machine_gun_nest" }, { "flower_bed", "cherry_tree" },
            { "robot", "destructoid" }, { "zombies", "zombie" },
        };

        static string Resolve(string id) { string a; return id != null && Aliases.TryGetValue(id, out a) ? a : id; }

        public static BuildingDef Building(string id) { BuildingDef d; byId.TryGetValue(Resolve(id), out d); return d; }
        public static MonsterDef Monster(string id) { MonsterDef d; monsterById.TryGetValue(Resolve(id), out d); return d; }
        public static string ResolveId(string id) { return Resolve(id); }

        // ---------- Collections (6 pages x 3 sets, from the original's collection book) ----------
        public static readonly List<ItemDef> Items = new List<ItemDef>();
        public static readonly List<CollectionSet> Sets = new List<CollectionSet>();
        static readonly Dictionary<string, ItemDef> itemById = new Dictionary<string, ItemDef>();
        public static ItemDef Item(string id) { ItemDef d; itemById.TryGetValue(id, out d); return d; }

        static void Set(string reward, bool monster, int count, params string[] items)
        {
            // items: "id|Name|icon|#color"
            var ids = new List<string>();
            foreach (var it in items)
            {
                var p = it.Split('|');
                var d = new ItemDef { id = p[0], name = p[1], icon = p[2], color = C(p[3]) };
                Items.Add(d); itemById[d.id] = d; ids.Add(d.id);
            }
            Sets.Add(new CollectionSet { items = ids.ToArray(), reward = reward, rewardIsMonster = monster, rewardCount = count });
        }

        static void BuildCollections()
        {
            // page 1
            Set("billboard", false, 1, "perfume|Perfume|spray-can|#e9c46a", "martini|Martini|martini-glass|#f4d58d", "pow|POW Soap|box|#3a86c8");
            Set("barbers", false, 1, "razor|Razor|utensils|#5b5b5b", "scissors|Scissors|scissors|#8d99ae", "shaving_cream|Shaving Cream|pump-soap|#eef2f5");
            Set("bird", true, 1, "feather|Feather|feather|#3d5a80", "binoculars|Binoculars|binoculars|#4f772d", "birdhouse|Birdhouse|house-chimney|#b08968");
            // page 2
            Set("oak_tree", false, 1, "bay_leaf|Bay Leaf|leaf|#6a994e", "shears|Pruning Shears|scissors|#495057", "watering_can|Watering Can|faucet-drip|#8d99ae");
            Set("uptown_bungalow", false, 1, "bug_spray|Bug Spray|spray-can|#d8e2dc", "bear_rug|Bear Rug|rug|#7f5539", "fan|Fan|fan|#a8dadc");
            Set("ufo", true, 1, "dish|Dish|bowl-food|#adb5bd", "moon_rock|Moon Rock|moon|#e9e4d4", "alien_plant|Alien Plant|seedling|#57cc99");
            // page 3
            Set("road", false, 10, "tire|Tire|life-ring|#343a40", "cone|Traffic Cone|road-barrier|#f77f00", "paint_can|Paint Can|fill-drip|#4895ef");
            Set("picket_house", false, 1, "fridge|Fridge|temperature-low|#9bd1e5", "stove|Stove|fire-burner|#e9a03b", "washer|Washing Machine|jug-detergent|#dee2e6");
            Set("budget_bungalow", false, 1, "tv|TV|tv|#a47148", "couch|Couch|couch|#e9d8a6", "lamp|Lamp|lightbulb|#52b69a");
            // page 4
            Set("lizartor", true, 1, "dino_skull|Dino Skull|skull|#e9e4d4", "horn|Horn|pepper-hot|#7f5539", "egg|Egg|egg|#f8f9fa");
            Set("ape", true, 1, "banana|Banana|lemon|#f9c74f", "hand_cast|Hand Cast|hand|#dee2e6", "tooth|Tooth|tooth|#f8f9fa");
            Set("machine_gun_nest", false, 1, "boots|Boots|shoe-prints|#6f4518", "rifle|Rifle|gun|#7f5539", "helmet|Helmet|helmet-safety|#606c38");
            // page 5
            Set("cinema", false, 1, "bathtub|Bathtub|bath|#a8dadc", "painting|Painting|image|#c9a227", "chandelier|Chandelier|gem|#ffd166");
            Set("diner", false, 1, "burger|Burger|burger|#d68c45", "coffee|Coffee|mug-hot|#f8f9fa", "pancakes|Pancakes|cookie|#e9c46a");
            Set("arachnoid", true, 1, "gear_part|Gear|gear|#adb5bd", "soda_can|Super Power Soda|bottle-droplet|#e63946", "battery|Battery|battery-full|#495057");
            // page 6
            Set("shopping_mall", false, 1, "shopping_bag|Shopping Bag|bag-shopping|#e63946", "cash_register|Cash Register|cash-register|#b08968", "bmart_sign|B-Mart Sign|sign-hanging|#adb5bd");
            Set("florists", false, 1, "flour|Flour Sack|sack-dollar|#f1faee", "lemon|Lemon|lemon|#ffd60a", "pop_bottle|Pop Bottle|wine-bottle|#dee2e6");
            Set("hot_dog", false, 1, "mustard|Mustard|pump-medical|#ffbe0b", "spatula|Spatula|utensils|#343a40", "hot_dog_item|Hot Dog|hotdog|#e76f51");
        }

        public static int XpForLevel(int level) { return 100 * level * level; } // xp needed to reach level+1

        static Color C(string hex) { Color c; ColorUtility.TryParseHtmlString(hex, out c); return c; }

        static void Add(BuildingDef d) { Buildings.Add(d); byId[d.id] = d; }
        static void Add(MonsterDef d) { Monsters.Add(d); monsterById[d.id] = d; }

        static Catalog()
        {
            // =====================================================================
            // Stats from buildings_game_data.xlsx (transcribed from the original game).
            // Values marked  // EST  were blank in the sheet and are estimates.
            // costCoins and costBucks are ALTERNATIVE prices: pay with either.
            // Unlock levels, footprint sizes and colours are my choices.
            // =====================================================================

            // ---------- Special ----------
            Add(new BuildingDef { id = "town_hall", name = "Town Hall", desc = "The heart of your city. Everything must connect to it by road.",
                category = BuildingCategory.Special, sizeX = 2, sizeZ = 3, maxHp = 900, height = 1.6f, // EST hp
                income = 200, incomeSeconds = 300, // the original showed "200 READY" over the hall; period is a guess
                color = C("#d9c9a3"), roofColor = C("#2f5d6b") });

            // ---------- Infrastructure ----------
            Add(new BuildingDef { id = "road", name = "Road", desc = "All buildings must connect to town hall via a road.",
                category = BuildingCategory.Road, costCoins = 50 /* EST */, maxHp = 2, buildSeconds = 0, xpOnBuild = 1,
                color = C("#55585c"), height = 0.04f });

            // ---------- Residential (adds population) ----------
            Add(new BuildingDef { id = "humble_home", name = "Humble Home", desc = "Small, cheap and quick to build.",
                category = BuildingCategory.Residential, sizeX = 1, sizeZ = 2, costCoins = 600, costBucks = 3, maxHp = 120, popDelta = 10,
                buildSeconds = 3, unlockLevel = 1, roofColor = C("#8c1c1c"), height = 0.5f });
            Add(new BuildingDef { id = "budget_bungalow", name = "Budget Bungalow", desc = "Cheap, small population increase.",
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 1500, costBucks = 7, maxHp = 180, popDelta = 22,
                buildSeconds = 6, unlockLevel = 1, roofColor = C("#7a2a1a"), height = 0.5f });
            Add(new BuildingDef { id = "trailer", name = "Trailer", desc = "Small and cheap.",
                category = BuildingCategory.Residential, sizeX = 1, sizeZ = 1, costCoins = 2500, costBucks = 9, maxHp = 135, popDelta = 15,
                buildSeconds = 30, unlockLevel = 2 /* EST */, color = C("#c9d4dc"), height = 0.45f });
            Add(new BuildingDef { id = "uptown_bungalow", name = "Uptown Bungalow", desc = "Well priced and pretty.",
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 3000 /* EST */, costBucks = 12 /* EST */, maxHp = 200, popDelta = 30,
                buildSeconds = 30, unlockLevel = 2, roofColor = C("#2f5d6b"), height = 0.55f });
            Add(new BuildingDef { id = "picket_house", name = "Picket Fenced House", desc = "Tougher building with reasonable population increase.",
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 5800, costBucks = 18, maxHp = 300, popDelta = 40,
                buildSeconds = 9, unlockLevel = 2, roofColor = C("#a01f1f"), height = 0.6f });
            Add(new BuildingDef { id = "suburban_home", name = "Suburban Home", desc = "Basic house, holds a reasonable number of people.",
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costBucks = 24, maxHp = 360, popDelta = 50,
                buildSeconds = 30, unlockLevel = 1, roofColor = C("#6e1414"), height = 0.95f });

            // ---------- Business (makes money, needs workers) ----------
            Add(new BuildingDef { id = "hot_dog", name = "Hot Dog Stand", desc = "Tiny revenue, Very cheap. Weak.",
                category = BuildingCategory.Commercial, costCoins = 250, costBucks = 3, maxHp = 45, popDelta = -4, buildSeconds = 10,
                income = 10, incomeSeconds = 120, unlockLevel = 1, color = C("#e8a33d"), height = 0.6f });
            Add(new BuildingDef { id = "diner", name = "The Diner", desc = "Small revenue, cheap to build.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 1, costCoins = 450, costBucks = 11, maxHp = 110, popDelta = -14,
                buildSeconds = 15, income = 48, incomeSeconds = 300, unlockLevel = 1, color = C("#9fc6e0"), height = 0.8f });
            Add(new BuildingDef { id = "news_stand", name = "News Stand", desc = "Okay revenue, cheap to build.",
                category = BuildingCategory.Commercial, costCoins = 650, costBucks = 12, maxHp = 65, popDelta = -8, buildSeconds = 10,
                income = 70, incomeSeconds = 900, unlockLevel = 1, color = C("#4f7d5a"), height = 0.6f });
            Add(new BuildingDef { id = "gas_station", name = "Gas Station", desc = "Good revenue generator.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 1100, costBucks = 16, maxHp = 300, popDelta = -38,
                buildSeconds = 10, income = 95, incomeSeconds = 300, unlockLevel = 2, color = C("#e65b4f"), height = 0.8f });
            Add(new BuildingDef { id = "barbers", name = "Barbers", desc = "Good revenue, takes time though.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 1, costCoins = 2000 /* EST */, costBucks = 14 /* EST */, maxHp = 190, popDelta = -24,
                buildSeconds = 45, income = 20, incomeSeconds = 1200, unlockLevel = 2, color = C("#e9e4da"), height = 0.7f });
            Add(new BuildingDef { id = "florists", name = "Florists", desc = "Excellent revenue over time.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 1, costCoins = 4000, costBucks = 24, maxHp = 150, popDelta = -15,
                buildSeconds = 15, income = 350, incomeSeconds = 3600, unlockLevel = 3, color = C("#f2b8cf"), height = 0.7f });
            Add(new BuildingDef { id = "fish_market", name = "Fish Market Stand", desc = "Good revenue. Takes a long time.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 1, costCoins = 6000 /* EST */, costBucks = 20 /* EST */, maxHp = 200, popDelta = -10,
                buildSeconds = 30, income = 1000, incomeSeconds = 14400, unlockLevel = 3, color = C("#4a90c2"), height = 0.6f });
            Add(new BuildingDef { id = "shopping_mall", name = "Shopping Mall", desc = "Good revenue, large building.",
                category = BuildingCategory.Commercial, sizeX = 3, sizeZ = 3, costBucks = 29, maxHp = 340, popDelta = -43,
                buildSeconds = 20, income = 300, incomeSeconds = 600, unlockLevel = 4, color = C("#d8c8a8"), height = 0.9f });
            Add(new BuildingDef { id = "cinema", name = "Cinema", desc = "Excellent revenue for the price. Fragile.",
                category = BuildingCategory.Commercial, sizeX = 3, sizeZ = 2, costBucks = 22, maxHp = 750, popDelta = -35,
                buildSeconds = 90, income = 3000, incomeSeconds = 43200, unlockLevel = 4, color = C("#7b3f8c"), height = 1.1f });
            Add(new BuildingDef { id = "farm", name = "Farm", desc = "Huge revenue, low population needed. Awesome building.",
                category = BuildingCategory.Commercial, sizeX = 3, sizeZ = 3, costBucks = 29, maxHp = 1740, popDelta = -50,
                buildSeconds = 360, income = 4000, incomeSeconds = 3600, unlockLevel = 5, color = C("#b5332e"), height = 1.0f });

            // ---------- Defense ----------
            // Numbers from the original game's tooltips (screenshots supplied by the creator). Build times are the tooltip
            // times read literally (20:00 = 20 minutes). The shop's lock pill is the Credits price. EST = not visible, guessed.
            Add(new BuildingDef { id = "machine_gun_nest", name = "Machine Gun Nest", desc = "Okay range, light damage, high rate of fire.",
                category = BuildingCategory.Defense, costCoins = 2500, costBucks = 12, maxHp = 300, popDelta = -12, buildSeconds = 9,
                range = 4f /* EST */, damage = 3, reload = 0.25f /* sheet says 00:01; read as a fast rate */, unlockLevel = 1,
                color = C("#b59a6a"), height = 0.4f });
            Add(new BuildingDef { id = "basic_bomb", name = "Basic Bomb", desc = "Instant exploding damage to a monster.",
                category = BuildingCategory.Defense, costCoins = 500, costBucks = 2, maxHp = 1, buildSeconds = 0, trap = true,
                damage = 400, range = 0.6f, splashRadius = 1.6f /* EST */, unlockLevel = 1, color = C("#222222"), height = 0.3f });
            Add(new BuildingDef { id = "tank", name = "Tank", desc = "Will move and attack monsters. Cannot be repaired.",
                category = BuildingCategory.Defense, costCoins = 2000, costBucks = 8, maxHp = 600, buildSeconds = 0,
                mobile = true, damage = 2, reload = 1f, range = 3.5f /* EST */, shot = "shell", unlockLevel = 3 /* EST */,
                color = C("#5c6b3a"), height = 0.45f });
            Add(new BuildingDef { id = "missile_tank", name = "Missile Tank", desc = "Moves and attacks monsters. Cannot be repaired.",
                category = BuildingCategory.Defense, costCoins = 6000 /* EST */, costBucks = 25 /* EST */, maxHp = 1100, buildSeconds = 0,
                mobile = true, damage = 6, reload = 2f, range = 5f /* EST */, shot = "rocket", unlockLevel = 10 /* EST */,
                color = C("#4b5a45"), height = 0.5f });
            Add(new BuildingDef { id = "air_mine", name = "Air Mine", desc = "Explodes when flying monsters touch it.",
                category = BuildingCategory.Defense, costCoins = 1500 /* EST */, costBucks = 6 /* EST */, maxHp = 1, buildSeconds = 0, trap = true, airOnly = true,
                damage = 450, range = 0.6f, splashRadius = 1.6f /* EST */, unlockLevel = 12, color = C("#2a2a2e"), height = 0.9f });
            Add(new BuildingDef { id = "b1_missile", name = "B1 Missile", desc = "Manual Launch. You choose the target.",
                category = BuildingCategory.Defense, costCoins = 2500, costBucks = 19, maxHp = 600, popDelta = -14, buildSeconds = 1200,
                manual = true, damage = 120, reload = 45f, splashRadius = 1.5f /* EST */, range = 99f, unlockLevel = 2,
                color = C("#c9c9c9"), height = 1.2f });
            Add(new BuildingDef { id = "flame_thrower", name = "Flame Thrower", desc = "Short range. Attacks everything in a square, doing fire damage.",
                category = BuildingCategory.Defense, costCoins = 1200, costBucks = 9, maxHp = 440, popDelta = -21, buildSeconds = 600,
                damage = 13, reload = 2f, range = 1.8f /* EST */, shot = "fire", unlockLevel = 5 /* EST */,
                color = C("#6b6f5a"), height = 0.6f });
            Add(new BuildingDef { id = "rocket_turret", name = "Rocket Turret", desc = "Good damage, excellent range, slow rate of fire.",
                category = BuildingCategory.Defense, costBucks = 19, maxHp = 600, popDelta = -25, buildSeconds = 1200,
                damage = 40, reload = 7f, range = 7f /* EST */, shot = "rocket", unlockLevel = 8 /* EST */,
                color = C("#4b5a45"), height = 0.7f });
            Add(new BuildingDef { id = "cannon", name = "Cannon", desc = "Cheap, tough. Okay rate of fire, damage and range.",
                category = BuildingCategory.Defense, costCoins = 2900, costBucks = 29, maxHp = 500, popDelta = -28, buildSeconds = 3600,
                damage = 18, reload = 2f, range = 4.5f /* EST */, shot = "shell", unlockLevel = 6 /* EST */,
                color = C("#5b4a3a"), height = 0.7f });
            Add(new BuildingDef { id = "microwave_gun", name = "Microwave Gun", desc = "Good damage and rate of fire. Easy to destroy. Range is okay.",
                category = BuildingCategory.Defense, costCoins = 4500 /* EST */, costBucks = 38 /* EST */, maxHp = 450, popDelta = -33, buildSeconds = 4800,
                damage = 25, reload = 1f, range = 4f /* EST */, shot = "beam", unlockLevel = 14,
                color = C("#8a7fa6"), height = 1.1f });
            Add(new BuildingDef { id = "ionray", name = "The Ionray", desc = "Low rate of fire but good range, lots of damage.",
                category = BuildingCategory.Defense, costCoins = 6000 /* EST */, costBucks = 45 /* EST */, maxHp = 600, popDelta = -36, buildSeconds = 7200,
                damage = 50, reload = 4f, range = 6.5f /* EST */, shot = "beam", unlockLevel = 18,
                color = C("#3d4a5c"), height = 0.7f });
            Add(new BuildingDef { id = "platoon_barracks", name = "Platoon Barracks", desc = "Houses residents and shoots at monsters.",
                category = BuildingCategory.Defense, sizeX = 2, sizeZ = 1, costCoins = 9000 /* EST */, costBucks = 60 /* EST */, maxHp = 1420, popDelta = 100,
                buildSeconds = 14400, damage = 10, reload = 1f, range = 4f /* EST */, unlockLevel = 21,
                color = C("#4f5b3c"), height = 0.6f });
            Add(new BuildingDef { id = "missile_silo", name = "Missile Silo", desc = "Manual Launch. You choose the target. LOTS of damage.",
                category = BuildingCategory.Defense, sizeX = 2, sizeZ = 2, costCoins = 14000 /* EST */, costBucks = 90 /* EST */, maxHp = 1700, popDelta = -44,
                buildSeconds = 21600, manual = true, damage = 170, reload = 45f, splashRadius = 2.2f /* EST */, range = 99f, unlockLevel = 25,
                color = C("#7d8a8a"), height = 0.5f });

            // ----- added 2026-12-03 from the team's stats reference. EST = not in the original; tune in playtesting.
            // Homes
            Add(new BuildingDef { id = "hive_tower", name = "The Hive Tower", desc = "Sturdy. Huge population. Great against Lizartors.",
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 12000 /* EST */, costBucks = 45 /* EST */, maxHp = 1250,
                popDelta = 140, buildSeconds = 3600 /* EST */, unlockLevel = 15 /* EST */, color = C("#c9a24a"), height = 1.8f });
            Add(new BuildingDef { id = "luxury_apartments", name = "Luxury Apartment Block", desc = "Plenty of room for plenty of people." /* EST */,
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 8000 /* EST */, costBucks = 30 /* EST */, maxHp = 600 /* EST */,
                popDelta = 80 /* EST */, buildSeconds = 1800 /* EST */, unlockLevel = 10 /* EST */, color = C("#b88a6a"), height = 1.5f });
            Add(new BuildingDef { id = "spire_residence", name = "Spire Residence", desc = "A tall, pointy home for lots of residents." /* EST */,
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 10000 /* EST */, costBucks = 38 /* EST */, maxHp = 800 /* EST */,
                popDelta = 100 /* EST */, buildSeconds = 2400 /* EST */, unlockLevel = 12 /* EST */, color = C("#8a93a8"), height = 2.0f });
            Add(new BuildingDef { id = "modern_house", name = "Modern House", desc = "A sleek villa for the well-off." /* EST */,
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 9000 /* EST */, costBucks = 35 /* EST */, maxHp = 500 /* EST */,
                popDelta = 60 /* EST */, buildSeconds = 1800 /* EST */, unlockLevel = 11 /* EST */, color = C("#e6e3da"), height = 0.9f });
            Add(new BuildingDef { id = "modern_house_pool", name = "Modern House + Pool", desc = "A sleek villa with its own pool." /* EST */,
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 11000 /* EST */, costBucks = 40 /* EST */, maxHp = 550 /* EST */,
                popDelta = 70 /* EST */, buildSeconds = 2400 /* EST */, unlockLevel = 13 /* EST */, color = C("#dcd8cc"), height = 0.9f });
            Add(new BuildingDef { id = "zenith_tower", name = "Zenith Tower", desc = "The tallest home in town." /* EST */,
                category = BuildingCategory.Residential, sizeX = 2, sizeZ = 2, costCoins = 15000 /* EST */, costBucks = 50 /* EST */, maxHp = 1000 /* EST */,
                popDelta = 120 /* EST */, buildSeconds = 3600 /* EST */, unlockLevel = 16 /* EST */, color = C("#5f7f9a"), height = 2.3f });
            // Shops
            Add(new BuildingDef { id = "casino", name = "The Casino", desc = "Unrivalled revenue. Long collection period. Beautiful building.",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costBucks = 55, maxHp = 650, popDelta = -84, buildSeconds = 3600,
                income = 5000, incomeSeconds = 21600, unlockLevel = 10 /* EST */, color = C("#b0303a"), height = 1.2f });
            Add(new BuildingDef { id = "savings_bank", name = "The Savings Bank", desc = "Huge revenue. Built like Fort Knox. Cha-ching!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 12000 /* EST */, costBucks = 45 /* EST */, maxHp = 2000, popDelta = -60 /* EST */,
                buildSeconds = 3600 /* EST */, income = 4000, incomeSeconds = 28800, unlockLevel = 12 /* EST */, color = C("#d8d0bc"), height = 1.1f });
            Add(new BuildingDef { id = "department_store", name = "Department Store", desc = "Awesome revenue. Fortress-like health. Luxury of the highest order!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 14000 /* EST */, costBucks = 50 /* EST */, maxHp = 1100, popDelta = -70 /* EST */,
                buildSeconds = 3600 /* EST */, income = 5000, incomeSeconds = 18000, unlockLevel = 13 /* EST */, color = C("#c98a4a"), height = 1.3f });
            Add(new BuildingDef { id = "skyscraper", name = "The Skyscraper", desc = "Mega revenue. Incredible health. The pinnacle of success!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 40000 /* EST */, costBucks = 90 /* EST */, maxHp = 4000, popDelta = -120 /* EST */,
                buildSeconds = 7200 /* EST */, income = 20000, incomeSeconds = 79200, unlockLevel = 20 /* EST */, color = C("#7f8c99"), height = 2.6f });
            Add(new BuildingDef { id = "nuclear_plant", name = "Nuclear Power Plant", desc = "Massive revenue. Huge health. Radiates power!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 30000 /* EST */, costBucks = 80 /* EST */, maxHp = 2000, popDelta = -100 /* EST */,
                buildSeconds = 7200 /* EST */, income = 10000, incomeSeconds = 43200, unlockLevel = 18 /* EST */, color = C("#9aa39a"), height = 1.6f });
            Add(new BuildingDef { id = "bowling_alley", name = "Bowling Alley", desc = "Big revenue. Long collection time. Strike!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 9000 /* EST */, costBucks = 35 /* EST */, maxHp = 350, popDelta = -40 /* EST */,
                buildSeconds = 1800 /* EST */, income = 4000, incomeSeconds = 28800, unlockLevel = 9 /* EST */, color = C("#3a6ab0"), height = 0.9f });
            Add(new BuildingDef { id = "launch_pad", name = "The Launch Pad", desc = "Huge revenue. Huge health. Blast off!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 16000 /* EST */, costBucks = 55 /* EST */, maxHp = 1000, popDelta = -60 /* EST */,
                buildSeconds = 3600 /* EST */, income = 6000, incomeSeconds = 28800, unlockLevel = 15 /* EST */, color = C("#c9c9c9"), height = 1.8f });
            Add(new BuildingDef { id = "hotel", name = "The Hotel", desc = "Big revenue. Huge health. Good population generator. Enjoy your stay!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 10000 /* EST */, costBucks = 40 /* EST */, maxHp = 1080,
                popDelta = 40 /* EST: the card says it generates population */, buildSeconds = 2400 /* EST */, income = 4000, incomeSeconds = 3600,
                unlockLevel = 11 /* EST */, color = C("#a8584a"), height = 1.7f });
            Add(new BuildingDef { id = "butchers", name = "The Butchers", desc = "Low population. Quick build time. Big taste!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 5000 /* EST */, costBucks = 20 /* EST */, maxHp = 320, popDelta = -10 /* EST */,
                buildSeconds = 60 /* EST */, income = 2000, incomeSeconds = 14400, unlockLevel = 6 /* EST */, color = C("#c94a4a"), height = 0.9f });
            Add(new BuildingDef { id = "pet_store", name = "The Pet Store", desc = "Big income. Long collection period. A tough cookie to crumble!",
                category = BuildingCategory.Commercial, sizeX = 2, sizeZ = 2, costCoins = 7000 /* EST */, costBucks = 28 /* EST */, maxHp = 740, popDelta = -30 /* EST */,
                buildSeconds = 1200 /* EST */, income = 3000, incomeSeconds = 28800, unlockLevel = 8 /* EST */, color = C("#5aa36a"), height = 0.9f });
            Add(new BuildingDef { id = "cake_store", name = "The Cake Store", desc = "Narrow. Loads of money over time. Great for filling in those city gaps!",
                category = BuildingCategory.Commercial, sizeX = 1, sizeZ = 2, costCoins = 3500 /* EST */, costBucks = 15 /* EST */, maxHp = 450, popDelta = -15 /* EST */,
                buildSeconds = 600 /* EST */, income = 1100, incomeSeconds = 7200, unlockLevel = 5 /* EST */, color = C("#f2b8cf"), height = 0.9f });
            Add(new BuildingDef { id = "candy_kiosk", name = "The Candy Kiosk", desc = "Small. Fast money. Collect often for the best results!",
                category = BuildingCategory.Commercial, costCoins = 800 /* EST */, costBucks = 5 /* EST */, maxHp = 70, popDelta = -5 /* EST */,
                buildSeconds = 30 /* EST */, income = 180, incomeSeconds = 600, unlockLevel = 3 /* EST */, color = C("#f28cb0"), height = 0.6f });
            // Defenses
            Add(new BuildingDef { id = "obliterator", name = "The Obliterator", desc = "Lethal damage. Nearly impossible to take down. Be afraid!",
                category = BuildingCategory.Defense, costCoins = 8000 /* EST */, costBucks = 45 /* EST */, maxHp = 1100, popDelta = -40 /* EST */, buildSeconds = 3600 /* EST */,
                damage = 500, reload = 7f, range = 5f /* EST */, shot = "shell", unlockLevel = 20 /* EST */, color = C("#3a3a3e"), height = 0.8f });
            Add(new BuildingDef { id = "sniper_tower", name = "The Sniper Tower", desc = "Excellent range. UFO killer. Breathtaking views!",
                category = BuildingCategory.Defense, costCoins = 4000 /* EST */, costBucks = 25 /* EST */, maxHp = 200, popDelta = -15 /* EST */, buildSeconds = 1200 /* EST */,
                damage = 100, reload = 8f, range = 8f /* EST */, unlockLevel = 9 /* EST */, color = C("#5a4a3a"), height = 1.6f });
            Add(new BuildingDef { id = "tesla_coil", name = "Tesla Coil", desc = "Zaps monsters with crackling bolts of lightning." /* EST: no readable tooltip */,
                category = BuildingCategory.Defense, costCoins = 6000 /* EST */, costBucks = 35 /* EST */, maxHp = 500 /* EST */, popDelta = -30 /* EST */, buildSeconds = 2400 /* EST */,
                damage = 40 /* EST */, reload = 2f /* EST */, range = 4f /* EST */, shot = "beam", unlockLevel = 15 /* EST */, color = C("#6a7a8a"), height = 1.4f });

            // ---------- Decoration ----------
            Add(new BuildingDef { id = "sandbag_wall", name = "Sandbag Wall", desc = "Good for holding up monsters.",
                category = BuildingCategory.Decoration, costCoins = 450, costBucks = 2, maxHp = 500, wall = true,
                buildSeconds = 0, xpOnBuild = 1, color = C("#b59a6a"), height = 0.35f });
            Add(new BuildingDef { id = "billboard", name = "Billboard", desc = "A collection reward. Advertise your monstrous city!",
                category = BuildingCategory.Decoration, rewardOnly = true, maxHp = 80, buildSeconds = 0, xpOnBuild = 5,
                color = C("#f2c230"), height = 1.2f });
            Add(new BuildingDef { id = "flower_bed", name = "Flower Bed", desc = "A pretty ring of flowers.",
                category = BuildingCategory.Decoration, costCoins = 800, costBucks = 9, maxHp = 40 /* EST */, buildSeconds = 0, xpOnBuild = 2,
                unlockLevel = 3, color = C("#e26a8a"), height = 0.2f });
            Add(new BuildingDef { id = "irridium_ape", name = "The Irridium Ape", desc = "A gleaming statue of a giant ape. A gift.",
                category = BuildingCategory.Decoration, maxHp = 2000, buildSeconds = 0, rewardOnly = true, color = C("#b8c4cf"), height = 1.4f });
            Add(new BuildingDef { id = "pine_tree", name = "Pine Tree", desc = "A decorative tree.",
                category = BuildingCategory.Decoration, costCoins = 1300, costBucks = 5, maxHp = 75, buildSeconds = 0, xpOnBuild = 3,
                color = C("#2e6b3a"), height = 1.2f });
            Add(new BuildingDef { id = "oak_tree", name = "Oak Tree", desc = "A decorative tree.",
                category = BuildingCategory.Decoration, costCoins = 1500, costBucks = 6, maxHp = 110, buildSeconds = 0, xpOnBuild = 3,
                color = C("#8fa23c"), height = 1.0f });
            Add(new BuildingDef { id = "cherry_tree", name = "Cherry Blossom", desc = "Pretty in pink. (Seen in the video, not in the sheet.)",
                category = BuildingCategory.Decoration, costCoins = 1500 /* EST */, costBucks = 6 /* EST */, maxHp = 90, buildSeconds = 0, xpOnBuild = 3,
                color = C("#f4a6c8"), height = 1.0f });

            // ---------- Monsters (stats from the original game, supplied by the creator) ----------
            // costCoins = price in Monsterbucks; 0 = "N/A" (not for sale: earned from collections).
            Add(new MonsterDef { id = "zombie", name = "Zombie", desc = "Bargain Basement monster, weak and cheap.",
                costCoins = 200, unlockLevel = 3, maxHp = 46, damage = 30, attackRate = 1f, speed = 1.5f, scale = 0.8f, groupSize = 3, color = C("#7c8fb0") });
            Add(new MonsterDef { id = "ape", name = "Giant Ape", desc = "Big, dumb and slow. Hits quite hard.",
                costCoins = 500, unlockLevel = 1, maxHp = 105, damage = 45, attackRate = 2f, speed = 1.0f, scale = 1.0f, color = C("#2b2b2e") });
            Add(new MonsterDef { id = "destructoid", name = "Destructoid", desc = "Very slow. Hits hard and destroys roads. Really very slow.",
                costCoins = 2000, unlockLevel = 2, maxHp = 270, damage = 135, attackRate = 3f, speed = 0.55f, scale = 1.15f,
                destroysRoads = true, color = C("#5fb36a") });
            Add(new MonsterDef { id = "snail", name = "Mutant Snail", desc = "Slow and tough, hits quite hard and chews up roads.",
                costCoins = 2500, unlockLevel = 5, maxHp = 255, damage = 110, attackRate = 2f, speed = 0.5f, scale = 1.2f,
                destroysRoads = true, color = C("#b08a5a") });
            Add(new MonsterDef { id = "bird", name = "Monster Bird", desc = "Flying: ignores walls. Quick and deadly attack, but not too strong.",
                costCoins = 3000, unlockLevel = 8, maxHp = 195, damage = 140, attackRate = 3f, speed = 2.0f, scale = 1.1f,
                flying = true, color = C("#6b4a3a") });
            Add(new MonsterDef { id = "weeder", name = "Weeder", desc = "Fast but weak, nasty damage. A thorny problem.",
                costCoins = 0, maxHp = 167, damage = 45, attackRate = 1f, speed = 2.0f, scale = 1.0f, color = C("#4f8f35") });
            Add(new MonsterDef { id = "worm", name = "Worm", desc = "Slow and steady, quite tough, good damage.",
                costCoins = 0, maxHp = 270, damage = 160, attackRate = 3f, speed = 0.7f, scale = 1.1f, color = C("#c98a8a") });
            Add(new MonsterDef { id = "lizartor", name = "Lizartor", desc = "Expensive, slow but almost unstoppable. Death Ray eyes give range attack.",
                costCoins = 0, maxHp = 210, damage = 50, attackRate = 3f, attackRange = 2.5f, speed = 0.6f, scale = 1.2f,
                beam = true, color = C("#5c8a3a") });
            Add(new MonsterDef { id = "ufo", name = "UFO", desc = "Flying: Ignores walls. Deadly range attack. Can't take much punishment.",
                costCoins = 0, maxHp = 150, damage = 160, attackRate = 9f, attackRange = 2.5f, speed = 1.4f, scale = 1.0f,
                flying = true, beam = true, color = C("#a9b3bd") });
            Add(new MonsterDef { id = "woman", name = "49\u00BD Ft Woman", desc = "Very tough, very strong, very slow. Very P*ssed.",
                costCoins = 0, maxHp = 300, damage = 135, attackRate = 3f, speed = 0.55f, scale = 1.35f, color = C("#d9467a") });
            Add(new MonsterDef { id = "arachnoid", name = "Arachnoid", desc = "Fast with a tough attack.",
                costCoins = 0, maxHp = 255, damage = 110, attackRate = 2f, speed = 1.8f, scale = 1.1f, color = C("#4a4f58") });
            Add(new MonsterDef { id = "pincertron", name = "Pincertron", desc = "Extremely tough, very strong and slow. Expensive.",
                costCoins = 0, maxHp = 375, damage = 160, attackRate = 3f, speed = 0.6f, scale = 1.25f, color = C("#b5453a") });
            // ----- added 2026-12-03 from the team's stats reference (EST = not in the original, tune in playtesting)
            Add(new MonsterDef { id = "frostbite", name = "Frostbite", desc = "A walking snowman. Ranged frost breath slows down nearby defenses." /* tooltip only partly readable; slowing is our own rule */,
                costCoins = 2800, unlockLevel = 6 /* EST */, maxHp = 250, damage = 75, attackRate = 3f, attackRange = 2.2f /* EST */,
                speed = 0.7f /* EST */, scale = 1.0f, beam = true, color = C("#e8f1f6") });
            Add(new MonsterDef { id = "mutant", name = "Mutant", desc = "Fast, weak attack, easy to kill. But cheap and really, really fast.",
                costCoins = 3400, unlockLevel = 4 /* EST */, maxHp = 70, damage = 20, attackRate = 1f, speed = 1.4f /* EST */, scale = 0.9f, color = C("#c98aa8") });
            Add(new MonsterDef { id = "red_ant", name = "Red Ant", desc = "A quick little biter with big jaws." /* EST: no tooltip in the original */,
                costCoins = 800, unlockLevel = 3 /* EST */, maxHp = 40 /* EST */, damage = 15 /* EST */, attackRate = 1f /* EST */,
                speed = 1.5f /* EST */, scale = 0.85f, color = C("#9b3324") });
            // Pink winged creature: left OUT of the game on purpose - nobody knows what it is or what it does
            // (no tooltip, never seen in combat). Uncomment once its identity and stats are decided.
            // Add(new MonsterDef { id = "pink_wing", name = "Pink Wing" /* EST name: identity unknown */, desc = "A mysterious flying beast. Ignores walls." /* EST */,
            // costCoins = 7000, unlockLevel = 20 /* EST */, maxHp = 200 /* EST */, damage = 100 /* EST */, attackRate = 2f /* EST */,
            // speed = 1.1f /* EST */, scale = 1.05f, flying = true, color = C("#e27fb0") });

            BuildCollections();

            // ---------- Enemy towns (world map) ----------
            // Tutorial town (not on the map): Doomsday's heavily defended town where your first ape falls.
            Towns.Add(new EnemyTownDef { id = "littleville", name = "Littleville", owner = "Doomsday", unlockLevel = 1, seed = 5,
                houses = 10, shops = 4, defenses = 6, objective = ObjectiveType.DestroyTownHall, timeLimit = 60,
                rewardCoins = 0, rewardXp = 0, hidden = true });
            Towns.Add(new EnemyTownDef { id = "mudtown", name = "Mudtown", owner = "Freddy Mudslinger", unlockLevel = 1, seed = 11,
                tagline = "A COWARDLY WRETCH, DESERVING OF DESTRUCTION.", taunt = "YOU BETTER LEAVE! I'M WARNING YOU!",
                houses = 6, shops = 3, defenses = 0, objective = ObjectiveType.DestroyTownHall, timeLimit = 60,
                rewardCoins = 1000, rewardXp = 50, rewardItem = "humble_home" });
            Towns.Add(new EnemyTownDef { id = "dangertown", name = "Dangertown", owner = "Mayor Mayhem", unlockLevel = 1, seed = 23,
                houses = 10, shops = 4, defenses = 2, objective = ObjectiveType.DestroyResidential, objectiveCount = 1, timeLimit = 60,
                rewardCoins = 2500, rewardXp = 90 });
            var malevelen = new EnemyTownDef { id = "malevelen", name = "Malevelen", owner = "Dr. Malevelo", unlockLevel = 2, seed = 37,
                houses = 10, shops = 5, defenses = 4, objective = ObjectiveType.DestroyCommercial, objectiveCount = 1, timeLimit = 75,
                rewardCoins = 4000, rewardXp = 150 };
            malevelen.requiredMonsters["ape"] = 3; malevelen.requiredMonsters["destructoid"] = 1;
            Towns.Add(malevelen);
            Towns.Add(new EnemyTownDef { id = "fort_fear", name = "Fort Fear", owner = "Colonel Crush", unlockLevel = 4, seed = 51,
                houses = 12, shops = 6, defenses = 8, objective = ObjectiveType.DestroyTownHall, timeLimit = 90,
                rewardCoins = 9000, rewardXp = 300 });
        }
    }
}
