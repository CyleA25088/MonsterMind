using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Attack mode (MonsterMind rules): pick a monster from the tray, then hover just OUTSIDE the town on any side.
    /// The row or column you're pointing at lights up green; click to send the monster stomping straight down it.
    /// Launching the first monster starts the timer. Meet the objective before time runs out.
    /// </summary>
    public class AttackController : MonoBehaviour
    {
        /// <summary>How far outside the town edge you can click to deploy.</summary>
        public const float DeployDepth = 3f;

        public EnemyTownDef def;
        public Town town;
        public float timeLeft;
        public bool started;
        public bool finished;
        public bool success;
        public int score;
        public int buildingsDestroyed;
        public int rewardCoins, rewardXp;
        public string selectedMonster;
        public bool noAutoFinish;        // tutorial town: the attack only ends when you click HOME
        public bool finishOnObjective;   // end as soon as the objective is met (used in the tutorial)
        public float startedAt;

        GameObject border;
        GameObject lane;
        readonly List<GameObject> laneDots = new List<GameObject>();

        GameManager gm { get { return GameManager.I; } }

        public void Begin(EnemyTownDef d, Town t)
        {
            def = d; town = t;
            noAutoFinish = false; finishOnObjective = false;
            timeLeft = d.timeLimit;
            started = finished = success = false;
            score = buildingsDestroyed = 0;
            selectedMonster = null;
            foreach (var m in gm.state.monsters) if (m.count > 0) { selectedMonster = m.id; break; }

            // Thin green band around the outside of the town = where monsters can be released.
            border = new GameObject("DeployBorder");
            border.transform.SetParent(t.root.transform, false);
            var c = new Color(0.45f, 0.95f, 0.6f);
            float s = t.size, w = 0.25f;
            Placeholder.Prim(PrimitiveType.Cube, border.transform, new Vector3(s / 2, 0.02f, -w / 2 - 0.1f), new Vector3(s, 0.03f, w), c);
            Placeholder.Prim(PrimitiveType.Cube, border.transform, new Vector3(s / 2, 0.02f, s + w / 2 + 0.1f), new Vector3(s, 0.03f, w), c);
            Placeholder.Prim(PrimitiveType.Cube, border.transform, new Vector3(-w / 2 - 0.1f, 0.02f, s / 2), new Vector3(w, 0.03f, s), c);
            Placeholder.Prim(PrimitiveType.Cube, border.transform, new Vector3(s + w / 2 + 0.1f, 0.02f, s / 2), new Vector3(w, 0.03f, s), c);

            lane = new GameObject("LanePreview");
            lane.transform.SetParent(t.root.transform, false);
            laneDots.Clear();
            for (int i = 0; i < t.size + 4; i++)
            {
                var dot = Placeholder.Prim(PrimitiveType.Cube, lane.transform, Vector3.zero, new Vector3(0.35f, 0.04f, 0.35f), c, "LaneDot");
                dot.transform.localRotation = Quaternion.Euler(0, 45, 0);
                laneDots.Add(dot);
            }
            lane.SetActive(false);
        }

        public void Cleanup()
        {
            if (border != null) Destroy(border);
            if (lane != null) Destroy(lane);
            laneDots.Clear();
            def = null; town = null;
        }

        public bool ObjectiveMet()
        {
            if (town == null) return false;
            switch (def.objective)
            {
                case ObjectiveType.DestroyTownHall: return town.townHall != null && town.townHall.destroyed;
                case ObjectiveType.DestroyResidential: return town.CountDestroyed(BuildingCategory.Residential) >= def.objectiveCount;
                default: return town.CountDestroyed(BuildingCategory.Commercial) >= def.objectiveCount;
            }
        }

        public void OnBuildingDestroyed(Building b)
        {
            buildingsDestroyed++;
            score += b.def.category == BuildingCategory.Road ? 10 : 100;
        }

        int AliveMine()
        {
            int n = 0;
            foreach (var m in gm.monsters) if (m != null && !m.Dead && m.playerOwned) n++;
            return n;
        }

        int Reserve()
        {
            int n = 0;
            foreach (var m in gm.state.monsters) n += m.count;
            return n;
        }

        bool AnythingLeft()
        {
            foreach (var b in town.buildings) if (b.IsTargetable) return true;
            return false;
        }

        /// <summary>
        /// Works out which lane (row or column) a ground point outside the town refers to.
        /// Returns false for points inside the town, in the corners, or too far away.
        /// </summary>
        public static bool LaneFromPoint(Town t, Vector3 world, out Vector3 spawn, out Vector3 dir)
        {
            spawn = Vector3.zero; dir = Vector3.zero;
            Vector3 l = world - t.root.transform.position;
            float s = t.size;
            bool inX = l.x >= 0 && l.x < s, inZ = l.z >= 0 && l.z < s;
            float laneX = Mathf.Floor(l.x) + 0.5f, laneZ = Mathf.Floor(l.z) + 0.5f;

            if (inZ && l.x < 0 && l.x > -DeployDepth) { dir = Vector3.right; spawn = new Vector3(-1f, 0, laneZ); }
            else if (inZ && l.x >= s && l.x < s + DeployDepth) { dir = Vector3.left; spawn = new Vector3(s + 1f, 0, laneZ); }
            else if (inX && l.z < 0 && l.z > -DeployDepth) { dir = Vector3.forward; spawn = new Vector3(laneX, 0, -1f); }
            else if (inX && l.z >= s && l.z < s + DeployDepth) { dir = Vector3.back; spawn = new Vector3(laneX, 0, s + 1f); }
            else return false;

            spawn += t.root.transform.position;
            return true;
        }

        void Update()
        {
            if (gm.mode != GameMode.Attack || town == null || finished) { if (lane != null) lane.SetActive(false); return; }

            if (started && !noAutoFinish)
            {
                timeLeft -= Time.deltaTime;
                if (timeLeft <= 0f) { timeLeft = 0f; Finish(); return; }
                if (finishOnObjective && ObjectiveMet() && Time.time - startedAt > 1f) { Finish(); return; }
                if (AliveMine() == 0 && Reserve() == 0) { Finish(); return; }
                if (!AnythingLeft()) { Finish(); return; }
            }

            Vector3 w = Vector3.zero, spawn = Vector3.zero, dir = Vector3.zero;
            bool haveLane = false, showOnly = false;
            if (!InputShim.PointerOverUI && gm.cam.ScreenToGround(InputShim.MousePosition, out w))
                haveLane = LaneFromPoint(town, w, out spawn, out dir);

            // Tutorial: always show the lane we want the player to use.
            int tutCol;
            if (!haveLane && Tutorial.TryLaneTarget(out tutCol))
            {
                spawn = town.root.transform.position + new Vector3(tutCol + 0.5f, 0, -1f);
                dir = Vector3.forward;
                haveLane = true;
                showOnly = true;
            }

            // Lane preview: a dotted green line straight across town.
            lane.SetActive(haveLane);
            if (haveLane)
            {
                Vector3 local = spawn - town.root.transform.position;
                for (int i = 0; i < laneDots.Count; i++)
                    laneDots[i].transform.localPosition = local + dir * i + Vector3.up * 0.06f;
            }

            if (!InputShim.LeftDown || InputShim.PointerOverUI) return;
            if (showOnly) haveLane = false;
            if (haveLane && !Tutorial.AllowDeploy(town, spawn, dir)) { Tutorial.Whoa(); return; }
            if (!haveLane && Tutorial.Restricting) { Tutorial.Whoa(); return; }
            if (!haveLane)
            {
                gm.Toast("Release monsters from just outside the town, on any side.");
                return;
            }
            if (selectedMonster == null || gm.state.GetMonster(selectedMonster) <= 0)
            {
                gm.Toast("Pick a monster from the tray first.");
                return;
            }
            gm.state.AddMonster(selectedMonster, -1);
            Monster.SpawnGroup(Catalog.Monster(selectedMonster), spawn, dir, true);
            if (!started) startedAt = Time.time;
            started = true;
            if (gm.state.GetMonster(selectedMonster) <= 0)
                foreach (var m in gm.state.monsters) if (m.count > 0) { selectedMonster = m.id; break; }
        }

        public void Finish()
        {
            if (finished) return;
            finished = true;
            success = ObjectiveMet();
            if (success)
            {
                rewardCoins = def.rewardCoins + score / 4;
                rewardXp = def.rewardXp;
                if (!gm.state.beatenTowns.Contains(def.id))
                {
                    gm.state.beatenTowns.Add(def.id);
                    if (!string.IsNullOrEmpty(def.rewardItem)) gm.state.AddItem(def.rewardItem, 1);
                }
            }
            else
            {
                rewardCoins = score / 10;
                rewardXp = 5;
            }
            gm.state.coins += rewardCoins;
            gm.AddXp(rewardXp);

            // Surviving monsters come home.
            for (int i = gm.monsters.Count - 1; i >= 0; i--)
            {
                var m = gm.monsters[i];
                if (m != null && !m.Dead && m.playerOwned) gm.RefundMonster(m);
            }
        }
    }
}
