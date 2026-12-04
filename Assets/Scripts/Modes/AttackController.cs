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

            // Lane preview: a glowing see-through bar straight across town, with soft chevrons drifting along it.
            // Built pointing along local +Z; the whole thing is turned to face the lane direction.
            lane = new GameObject("LanePreview");
            lane.transform.SetParent(t.root.transform, false);
            laneDots.Clear();
            laneLen = t.size + 2f;
            LanePiece(new Vector3(0, 0.07f, laneLen / 2f), new Vector3(0.96f, 0.01f, laneLen), LaneTeal, 0.32f);
            LanePiece(new Vector3(-0.47f, 0.075f, laneLen / 2f), new Vector3(0.07f, 0.01f, laneLen), LaneTeal, 0.6f);
            LanePiece(new Vector3(0.47f, 0.075f, laneLen / 2f), new Vector3(0.07f, 0.01f, laneLen), LaneTeal, 0.6f);
            int chevrons = Mathf.CeilToInt(laneLen / ChevronGap) + 1;
            for (int i = 0; i < chevrons; i++)
            {
                var ch = new GameObject("Chevron");
                ch.transform.SetParent(lane.transform, false);
                for (int side = -1; side <= 1; side += 2)
                {
                    var arm = LanePiece(Vector3.zero, new Vector3(0.09f, 0.01f, 0.42f), Color.white, 0.5f);
                    arm.transform.SetParent(ch.transform, false);
                    arm.transform.localPosition = new Vector3(side * 0.13f, 0.08f, -0.13f);
                    arm.transform.localRotation = Quaternion.Euler(0, -side * 45f, 0);
                }
                laneDots.Add(ch);
            }
            lane.SetActive(false);
        }

        static readonly Color LaneTeal = new Color(0.25f, 0.95f, 0.78f);
        const float ChevronGap = 1.6f, ChevronSpeed = 2.2f;
        float laneLen;
        static Material laneMat;
        static MaterialPropertyBlock laneMpb;

        GameObject LanePiece(Vector3 pos, Vector3 size, Color c, float alpha)
        {
            if (laneMat == null)
            {
                var sh = Resources.Load<Shader>("MonsterMindUI/MonsterMindGhost");
                if (sh == null) sh = Shader.Find("MonsterMind/Ghost");
                if (sh != null) laneMat = new Material(sh);
                laneMpb = new MaterialPropertyBlock();
            }
            var go = Placeholder.Prim(PrimitiveType.Cube, lane.transform, pos, size, c, "LaneGlow");
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (laneMat != null)
            {
                r.sharedMaterial = laneMat;
                laneMpb.SetColor("_Color", new Color(c.r, c.g, c.b, alpha));
                r.SetPropertyBlock(laneMpb);
            }
            return go;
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
        /// Works out which lane (row or column) a ground point refers to: just outside the town, or on the town's
        /// outermost ring of cells. Returns false for points deeper inside, in the outside corners, or too far away.
        /// </summary>
        public static bool LaneFromPoint(Town t, Vector3 world, out Vector3 spawn, out Vector3 dir)
        {
            spawn = Vector3.zero; dir = Vector3.zero;
            Vector3 l = world - t.root.transform.position;
            float s = t.size;
            bool inX = l.x >= 0 && l.x < s, inZ = l.z >= 0 && l.z < s;
            float laneX = Mathf.Floor(l.x) + 0.5f, laneZ = Mathf.Floor(l.z) + 0.5f;

            // The first ring of cells INSIDE the town counts too: a click there means "come in from this edge".
            // On a corner cell, the diagonal splits it in half: whichever edge the click is nearer to wins.
            if (inX && inZ)
            {
                int cx = Mathf.FloorToInt(l.x), cz = Mathf.FloorToInt(l.z), last = t.size - 1;
                float fx = l.x - cx, fz = l.z - cz;
                // distance (within the cell) to the outside edge on each axis, or "far" if this cell isn't on that edge
                float dX = cx == 0 ? fx : cx == last ? 1f - fx : 99f;
                float dZ = cz == 0 ? fz : cz == last ? 1f - fz : 99f;
                if (dX >= 99f && dZ >= 99f) return false;          // deeper inside: not a deploy spot
                if (dX <= dZ)
                {
                    if (cx == 0) { dir = Vector3.right; spawn = new Vector3(-1f, 0, laneZ); }
                    else { dir = Vector3.left; spawn = new Vector3(s + 1f, 0, laneZ); }
                }
                else
                {
                    if (cz == 0) { dir = Vector3.forward; spawn = new Vector3(laneX, 0, -1f); }
                    else { dir = Vector3.back; spawn = new Vector3(laneX, 0, s + 1f); }
                }
                spawn += t.root.transform.position;
                return true;
            }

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
            // only show the lane bar while you're holding a monster you actually have
            bool armed = selectedMonster != null && gm.state.GetMonster(selectedMonster) > 0;
            if (armed && !InputShim.PointerOverUI && gm.cam.ScreenToGround(InputShim.MousePosition, out w))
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
                // start the bar at the town's edge so it runs exactly across
                lane.transform.localPosition = new Vector3(local.x, 0, local.z) + dir * 0.5f;
                lane.transform.localRotation = Quaternion.LookRotation(dir);
                // chevrons drift along the lane, fading in and out at the ends
                float off = (Time.time * ChevronSpeed) % ChevronGap;
                for (int i = 0; i < laneDots.Count; i++)
                {
                    float z = off + (i - 1) * ChevronGap;
                    bool on = z > 0.1f && z < laneLen - 0.1f;
                    laneDots[i].SetActive(on);
                    if (!on) continue;
                    float edge = Mathf.Clamp01(Mathf.Min(z, laneLen - z) / 1.2f);
                    laneDots[i].transform.localPosition = new Vector3(0, 0, z);
                    laneDots[i].transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, edge);
                }
            }

            if (!InputShim.LeftDown || InputShim.PointerOverUI) return;
            if (showOnly) haveLane = false;
            // Tutorial: clicking anywhere along the highlighted column counts (inside the town, either end, just
            // outside it) - the monster is always released from the start of that lane.
            int tutLane;
            Vector3 hit;
            if (Tutorial.TryLaneTarget(out tutLane) && gm.cam.ScreenToGround(InputShim.MousePosition, out hit))
            {
                Vector3 lp = hit - town.root.transform.position;
                if (Mathf.FloorToInt(lp.x) == tutLane && lp.z > -DeployDepth && lp.z < town.size + DeployDepth)
                {
                    haveLane = true;
                    showOnly = false;
                    dir = Vector3.forward;
                    spawn = town.root.transform.position + new Vector3(tutLane + 0.5f, 0, -1f);
                }
            }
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
            if (!started) { startedAt = Time.time; if (def != null && def.snapshot != null && Online.I != null) Online.I.OnAttackStarted(); }
            started = true;
            if (gm.state.GetMonster(selectedMonster) <= 0)
            {
                // used the last one: switch to another monster you have, or put it down if you're out
                selectedMonster = null;
                foreach (var m in gm.state.monsters) if (m.count > 0) { selectedMonster = m.id; break; }
            }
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
