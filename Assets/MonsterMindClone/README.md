# MonsterMind Clone (Unity starter project)

A playable recreation of the core loop of **MonsterMind** (BioWare/EA's 2013–2014 Facebook game), built from the gameplay video.
It uses placeholder art made from Unity's built-in shapes, so the project needs no imported models or textures.

## What's in it

**Your town (Blowout)**
- Isometric grid city with a Town Hall. Pan with WASD or right-drag, and zoom with the scroll wheel.
- Build tray with Homes, Shops, Defense, Roads, Decor and Monsters tabs. A green ghost means the spot is valid; red means it isn't.
- **Roads rule:** a building only works if a road connects it to the Town Hall. Disconnected buildings show "! no road".
- **Population:** houses add people. Shops and defenses use people as workers, so you can't build them without enough population.
- Shops make coins on a timer. Click the **$** to collect.
- Construction timers show scaffolding while a building is going up.
- XP and levels unlock new buildings and monsters, and each level-up gives Monsterbucks.
- **Raids:** monsters attack your town every few minutes. Defenses fire on their own. The **B1 Missile** is manual: click it, choose LAUNCH, then click a target.
- Destroyed buildings turn into rubble. Repair them one at a time or use "Repair all".
- **Speed x1/x10/x60** button for testing timers.
- The game saves automatically, including shop income earned while you're away.

**Attacking (World Map)**
- Towns: Mudtown, Dangertown, Dr. Malevelo's Malevelen and Fort Fear. Each has its own objective, time limit, rewards and monster requirements.
- Pick a monster from the tray and click inside the **green zone** to release it. The timer starts with the first launch.
- Monsters walk to the nearest building and smash it while enemy defenses shoot back.
- Score comes from damage and destruction. Meeting the objective gives the full reward, and surviving monsters come home.

## How to run it (first time using Unity)

1. Install **Unity Hub** and a Unity Editor (any 2021.3 LTS or newer, Unity 6 is fine). See "Installing Unity" below.
2. In Unity Hub, click **New project** → choose the **3D (Built-In Render Pipeline)** or **Universal 3D** template → name it `MonsterMind` → **Create project**.
3. When the editor opens, find the **Project** window (bottom of the screen) and its **Assets** folder.
4. Drag the `Assets/MonsterMindClone` folder from this zip into that **Assets** folder.
5. Wait for Unity to finish compiling (spinner in the bottom-right corner). The **Console** window should show no red errors.
6. Press **Play** (▶ at the top). The game starts itself in whatever scene is open; you don't need to set anything up.

To start over, delete `monstermind_save.json` from `Application.persistentDataPath`
(macOS: `~/Library/Application Support/DefaultCompany/MonsterMind/`).

### Installing Unity
- macOS/Linux: `curl -fsSL https://unity.com/install.sh | bash`
- Windows (PowerShell): `irm https://unity.com/install.ps1 | iex`

Follow what the installer prints next (usually signing in and activating a free Personal license), or install Unity Hub from unity.com/download.

## Where things live

| File | What it does |
|---|---|
| `Scripts/Data/Catalog.cs` | **All game numbers**: buildings, monsters, enemy towns. Start here to tune the game. |
| `Scripts/Core/GameManager.cs` | Boot, economy, raids, switching between Home, Map and Attack, saving |
| `Scripts/Core/PlayerState.cs` | Save data (JSON) |
| `Scripts/Core/IsoCamera.cs` | Isometric camera |
| `Scripts/Core/InputShim.cs` | Works with both the old and the new Input System |
| `Scripts/World/Town.cs` | Grid, road connectivity (flood fill from Town Hall), starter and enemy town generators |
| `Scripts/World/Building.cs` | Building logic: construction, income, turrets, damage, repair |
| `Scripts/World/Placeholder.cs` | Builds the shape-based models. Replace with real art later. |
| `Scripts/Combat/Monster.cs`, `Projectile.cs` | Monster AI, bullets, missiles |
| `Scripts/Modes/BuildController.cs` | Placing, moving, selecting, missile targeting |
| `Scripts/Modes/AttackController.cs` | Deploy zone, timer, objectives, rewards |
| `Scripts/UI/GameUI.cs` | All UI (Unity IMGUI, so no Canvas setup is needed) |

## Next steps
1. **Real art:** make prefabs for each building and monster. Then in `Placeholder.BuildingModel` / `MonsterModel`, return `Object.Instantiate(prefab, parent)` instead of the primitive shapes.
2. **Collectables and drops** (XP, Monsterbucks and collectables from smashed buildings), plus combining collectables to unlock monsters.
3. **Friends' towns and leaderboards** (the original used Facebook). A simple replacement is generating AI rival towns or adding online play later.
4. **Better UI:** rebuild `GameUI` with UI Toolkit once the gameplay feels right.
5. **Pathfinding:** monsters currently walk in straight lines. A NavMesh or grid A* would make them route around walls.

*Fan project for learning. MonsterMind and its characters belong to EA/BioWare. Use your own names and art before you publish anything.*
