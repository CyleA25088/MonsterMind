# MonsterMind Clone (Unity)

A fan remake of **MonsterMind**, BioWare/EA's Facebook city-builder, which has since been shut down. You build a town, defend it from monsters and send your own monsters to smash other towns.

The goal is to recreate the original's look and rules as closely as possible. All 3D models are simple placeholder shapes built in code, and you can swap any of them for your own art (see *Custom art*).

- **Engine:** Unity 6.6 (6000.6), URP template
- **UI:** IMGUI (`OnGUI`), scaled from a 1280×720 layout
- **Scripts:** `Assets/Scripts/`
- **Resources:** `Assets/Resources/` (`MonsterMindUI`, `MonsterMindArt`, `MonsterMindAudio`)

---

## How to play

| Action | How |
|---|---|
| Pan | WASD / arrow keys, or right/middle-drag |
| Zoom | Mouse wheel |
| Buy a building | Click its price button in the shop tray, then click a spot to place it |
| Place one you own | Click the card picture (the number in the top-left corner is how many you own) |
| Building menu | Click a building, road or sandbag wall to move, repair or demolish it |
| Collect money | Click the coin bubbles, then hover the drops (they auto-collect after 5 s) |
| Attack | Click the globe, choose a town, then drop monsters in from any edge row/column |
| Dev menu | F1, or the **DEV** button in the bottom-left corner |

### Core rules
- Everything must connect to the **Town Hall** by road. Anything that isn't connected goes **offline**.
- If the Town Hall is destroyed, the whole town goes offline.
- Houses add population; shops and defenses use it. When population goes negative, the newest shops and defenses go offline. Buildings that aren't connected don't use any population.
- Monsters walk in straight lines from the edge they were dropped on.
- Rebuilding is cheap (1/10 of the price) and gives XP.
- Bombs only hurt monsters.
- Currencies: **Monsterbucks** (silver coins) and **Credits** (the premium currency).

---

## Custom art
Put a prefab at `Assets/Resources/MonsterMindArt/<id>` to replace a building's model. Optional extra states:
`<id>_destroyed`, `<id>_damaged1`, `<id>_damaged2`.
Building ids are in `Assets/Scripts/Data/Catalog.cs`. The **MonsterMind** menu in the editor has helper tools.

---

## Changelog

Newest first.

### 2026-12-01

**Defenses**
- Added the Flame Thrower, Rocket Turret, Cannon, Microwave Gun, The Ionray, Platoon Barracks and Missile Silo. Their stats come from the original tooltips; range and splash values are estimates, marked `EST` in `Catalog.cs`.
- Each defense type now attacks in its own way:
  - The Flame Thrower burns every monster in range.
  - The Microwave Gun and Ionray fire beams.
  - The Rocket Turret fires rockets.
  - The Cannon fires shells.
- The Platoon Barracks adds 100 population and also shoots.
- Updated the B1 Missile and Sandbag Wall stats to match the original. Build times are the tooltip times read literally.
- The Defense tab now follows the original order: Sandbag Wall, Machine Gun Nest, B1 Missile, Flame Thrower, Rocket Turret, Cannon, Microwave Gun, The Ionray, Platoon Barracks, Missile Silo. (The first attempt didn't reach the project, so Sandbag Wall stayed last; fixed.)
- Hovering or selecting a defense shows its range as a circle on the ground, in the same colour as its health outline. The circle is drawn bold enough to see on grass.
- The B1 Missile and Missile Silo show no range circle, because they can hit anywhere on the map.

**Missiles**
- Missiles fly straight up off the screen, then drop straight down onto the target, ending in a flash and a dark smoke cloud. The camera stays still.
- The launcher shows an empty pit while the missile is out or reloading.

**Shop and UI**
- Buying a building adds 1 to the count on its card; placing it uses one up. Free or reward buildings only add to the count, and the "FREE" button is gone.
- Only the price buttons buy. Clicking the picture with a count of 0 makes the card shake. Clicking the card you're already placing cancels placement.
- Tooltip values now have coloured bars: green for health, orange for population, red for build time.
- Demolishing now asks **"Sell for scrap?"** first (scrap value is 1/10 of the price).
- Roads can be selected, which opens the move / repair / demolish menu.
- Money drops come in three sizes: coin (under 100), stack of bills (100–399), money bag (400+).
- Buildings standing in front of the one you hover or select turn see-through.

**Roads and town**
- Sidewalk corners are rounded. Turns use a tight curve, dead ends are flat, and junction corners are rounded.
- No centre lines. Crosswalks appear only at T-junctions and 4-way crossings, and not on wide roads.
- Wide paved areas (2×2 or bigger) get a round concrete island.
- Destroyed roads no longer change the shape of the roads around them.
- Businessmen stay on the sidewalks and follow the curbs around corners.
- Offline roads (not connected to a standing Town Hall) have no cars or businessmen. Anyone already on a road when it goes offline fades away.
- Cars are bigger and drive down the middle of the road (they pass through each other).
- Sandbag walls never burn or smoke, whether damaged or destroyed, the same as roads.

### Earlier
- Town layout, tutorial and intro cutscene modelled on the original, including Biff, popups, arrows and the mission icon.
- Lane-based monsters with all 12 originals: flyers ignore walls, zombies come in groups of three, and some monsters destroy roads.
- Road-connection, population and staffing rules that update as buildings are destroyed.
- Smarter raids: the AI targets the Town Hall, defenses or homes.
- Money, XP and item drops that fly up to the HUD, plus a collections book with trade-ins.
- Typing on the town sign (with a blinking caret).
- Ambient red cars and businessmen.
- Damage stages, ruins and fire effects. Health is shown with outlines instead of health bars.
- Sandbag walls that join up like roads.
- Ambient and attack music with crossfading, plus volume settings.
- Dev menu: finish construction, fill income, free repairs, kill monsters, all monsters, level up and +100,000 Monsterbucks.
