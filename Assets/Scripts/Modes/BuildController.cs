using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Home-town interaction: placing new buildings (with a green/red ghost), dragging roads,
    /// moving buildings, selecting/collecting, and aiming the B1 Missile.
    /// </summary>
    public class BuildController : MonoBehaviour
    {
        public enum State { Idle, Placing, Moving, Targeting }
        public State state = State.Idle;
        public BuildingDef placing;
        public Building moving;
        public Building missile;
        public bool payBucks;

        GameObject ghost;
        GameObject plate;
        Vector2Int lastCell = new Vector2Int(-999, -999);
        Vector2Int hoverCell;
        bool hoverValid;

        GameManager gm { get { return GameManager.I; } }

        public void BeginPlace(BuildingDef d, bool bucks = false)
        {
            Cancel();
            payBucks = bucks;
            if (!gm.IsUnlocked(d) && gm.state.GetItem(d.id) <= 0) { gm.Toast("Unlocks at level " + d.unlockLevel); return; }
            placing = d;
            state = State.Placing;
            MakeGhost(d);
        }

        public void BeginMove(Building b)
        {
            Cancel();
            moving = b;
            state = State.Moving;
            MakeGhost(b.def);
        }

        public void BeginTarget(Building silo)
        {
            Cancel();
            missile = silo;
            state = State.Targeting;
            plate = Placeholder.Prim(PrimitiveType.Cylinder, null, Vector3.zero,
                new Vector3(silo.def.splashRadius * 2, 0.02f, silo.def.splashRadius * 2), new Color(1f, 0.3f, 0.2f), "Target");
            gm.Toast("Click where you want the missile to land.");
        }

        public void Cancel()
        {
            state = State.Idle;
            placing = null; moving = null; missile = null;
            if (ghost != null) Destroy(ghost);
            if (plate != null) Destroy(plate);
            lastCell = new Vector2Int(-999, -999);
        }

        void MakeGhost(BuildingDef d)
        {
            ghost = new GameObject("Ghost");
            Placeholder.BuildingModel(d, ghost.transform);
            plate = Placeholder.Prim(PrimitiveType.Cube, null, Vector3.zero, new Vector3(d.sizeX, 0.03f, d.sizeZ), Color.green, "Footprint");
        }

        void Update()
        {
            if (gm.mode != GameMode.Home) { if (state != State.Idle) Cancel(); return; }

            if (InputShim.CancelDown || InputShim.RightDown) { Cancel(); }

            Vector3 world;
            if (!gm.cam.ScreenToGround(InputShim.MousePosition, out world)) return;
            var home = gm.home;
            bool overUI = InputShim.PointerOverUI;

            switch (state)
            {
                case State.Placing:
                case State.Moving:
                {
                    var d = state == State.Placing ? placing : moving.def;
                    var c = home.WorldToCell(world);
                    int x = c.x - (d.sizeX - 1) / 2, z = c.y - (d.sizeZ - 1) / 2;
                    hoverCell = new Vector2Int(x, z);
                    hoverValid = home.CanPlace(d, x, z, moving);
                    if (state == State.Placing)
                        hoverValid &= gm.CanAffordDef(d, payBucks) || gm.state.GetItem(d.id) > 0;
                    Vector3 p = home.CellToWorld(x, z, d);
                    ghost.transform.position = p + Vector3.up * 0.05f;
                    plate.transform.position = p + Vector3.up * 0.02f;
                    plate.GetComponent<Renderer>().sharedMaterial = Placeholder.Mat(hoverValid ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.9f, 0.25f, 0.2f));

                    if (overUI) break;
                    bool dragPaint = state == State.Placing && (d.category == BuildingCategory.Road || d.category == BuildingCategory.Decoration);
                    bool click = InputShim.LeftDown || (dragPaint && InputShim.LeftHeld && hoverCell != lastCell);
                    if (!click) break;
                    lastCell = hoverCell;

                    if (!Tutorial.AllowPlace(d, x, z)) { Tutorial.WrongSpot(); break; }
                    if (state == State.Placing)
                    {
                        if (gm.TryPlace(d, x, z, payBucks))
                        {
                            bool usedLastFreeOne = d.costCoins <= 0 && d.costBucks <= 0 && gm.state.GetItem(d.id) <= 0;
                            if (!dragPaint || usedLastFreeOne) Cancel();
                        }
                    }
                    else if (hoverValid)
                    {
                        home.Move(moving, x, z);
                        Cancel();
                    }
                    break;
                }

                case State.Targeting:
                    plate.transform.position = new Vector3(world.x, 0.03f, world.z);
                    if (!overUI && InputShim.LeftDown)
                    {
                        if (missile != null && missile.LaunchMissile(world)) gm.Toast("Missile away!");
                        Cancel();
                    }
                    break;

                default:
                    if (!overUI && InputShim.LeftDown)
                    {
                        if (gm.signEditing) { gm.EndSignEdit(); break; }
                        if (!Tutorial.Active && home.PointOnSign(world)) { gm.BeginSignEdit(); break; }
                        var c = home.WorldToCell(world);
                        // clicking the darker land outside town: offer to buy more
                        int ring = home.BuyRing;   // only the next two rings (the land you could buy) respond
                        if (!Tutorial.Active && ring > 0 && !home.InArea(c.x, c.y) && c.x >= home.areaMin - ring && c.y >= home.areaMin - ring && c.x <= home.areaMax + ring && c.y <= home.areaMax + ring)
                        {
                            gm.selected = null;
                            if (gm.CanExpandLand) gm.ui.AskExpand(world);   // fully grown: clicking the grass does nothing
                            break;
                        }
                        var b = home.TankAt(c.x, c.y) ?? home.At(c.x, c.y);   // a tank parked on a road gets picked first
                        if (Tutorial.Restricting && (b == null || !Tutorial.AllowSelect(b))) { Tutorial.Whoa(); break; }
                        if (b != null && b.IncomeReady) { gm.Collect(b); gm.selected = null; }
                        else gm.selected = (gm.selected == b) ? null : b;   // roads, walls and buildings all get the move / repair / demolish menu; click again to close
                    }
                    break;
            }
        }
    }
}
