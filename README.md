# MonsterMind Unity Clone

## Team Members

* Cole Popejoy
* Cyle Andrews
* Jacob Barney 
* Rylan Hoogland 

## Software Description

A fan-made Unity recreation of **MonsterMind**, the Facebook game that was shut down in 2014. Players build and run an isometric town around a Town Hall, buy monsters, and smash enemy towns on a world map before a timer runs out. Monsters also raid the player's town, so defenses and repairs matter.

The rules were reconstructed from a gameplay recording, the original creator's notes, and building stats transcribed from screenshots. Some stats were cropped in those screenshots, so the code estimates them and marks them `// EST` in `Catalog.cs`.

## Instructions for Build and Use

Build and run:

1. Install [Unity Hub](https://unity.com/download) and the **Unity 6.6** editor.
2. Clone the repository: `git clone https://github.com/CyleA25088/MonsterMind.git`
3. In Unity Hub choose **Add > Add project from disk** and select the cloned folder.
4. Open the project and let Unity finish importing.
5. Open the main scene (TODO: scene name/path) and press **Play**, or use **File > Build Settings** to build a Windows player.

Play:

1. Follow the tutorial and click only where the arrows point.
2. Connect every building to the Town Hall by road. Disconnected buildings go offline.
3. Build houses first. Shops and defenses use population, and when it goes negative the newest ones go offline.
4. Collect coins from shops and buy items with coins or Monsterbucks.
5. Pick an enemy town on the World Map and release monsters from outside the town along any row or column. They walk in a straight line and smash everything in their lane.
6. Repair raid damage afterwards.

## Architecture

Unity 6.6 project (C#, Windows). All game code is in `Assets/Scripts`. The main systems are:

* **Town grid and building:** isometric grid, placement rules, and the build tray.
* **Road connectivity:** determines which buildings are connected to the Town Hall and which are offline. If the Town Hall is destroyed, everything in that town goes offline.
* **Population:** updates live as buildings are built, smashed, or repaired, and takes shops and defenses offline when it is negative.
* **Catalog:** `Catalog.cs` holds item data (costs, build times, income, HP, damage), with estimated values marked `// EST`.
* **Economy:** cash-or-Monsterbucks pricing, construction timers, and timed shop income.
* **Combat:** raids on the player's town, bombs, the B1 Missile, and lane-based monster attacks with objectives and a results screen.
* **World map:** enemy towns and missions.
* **Tutorial:** the scripted intro sequence.
* **Save/load.**
* **UI and art:** MonsterMind-style UI, with shape-built placeholder art as editable prefabs in `Resources/MonsterMindArt/<id>` (editor menu: **MonsterMind**).

TODO: add a diagram or list of the key classes if your instructor expects one.

## Software Features

- [x] Grid-based town building
- [x] Road connectivity and offline buildings
- [x] Population with live offline staffing
- [x] Cash-or-Monsterbucks pricing
- [x] Construction timers and shop income
- [x] Raids on the player's town, bombs, and the B1 Missile
- [x] World map
- [x] Lane-based monster attacks with objectives
- [x] Full intro tutorial
- [x] Save/load
- [x] MonsterMind-style UI with editable prefabs
- [x] XP, Monsterbucks, and collectable drops
- [x] Friends
- [ ] Real time defnece against other players
- [ ] Missions beyond the tutorial mission
- [ ] leaderboards
- [ ] proper 3D art
- [ ] Confirmed values to replace the `// EST` stats

## Team Communication

Text messages and in person communcation

## Team Responsibilities

| Team Member | Responsibilities |
|---|---|
| Cole Popejoy | Made first draft, updated UI, reworked the building moment system, full screen mode and combat system |
| Jacob Barney | Population control, population build activation logic, road logic, road-inactive building logic |
| Ryan Hoogland |  Art Work, early multiplayer implimetation, Maintained presientations |
| Cyle Andrews | Project lead, maintained github project and schedualing, disitributed jobs, directed focus, reengeneered the game into differnt engine, overhalled the code base, added tutorial and world |
## Reflections

*Draft findings. Replace with the results of your retrospective meeting.*

**What the team learned**

* Sometimes after building a project, one finds out that the code stack is not the best for the use case.
* How to structure a large Unity project with many interacting systems.
* Rebuilding game rules from video and screenshots takes careful verification.
* Placeholder art made it possible to test gameplay before real assets existed.
* Save/load and live-updating systems need to be designed early, not added later.

**What can be improved**

* Break work into smaller tasks and review code more regularly.

**Future plans for this project**

* Add XP, Monsterbucks, and collectable drops.
* Add more missions beyond the tutorial.
* Add friends and leaderboards.
* performace
* multiplayer
* Replace placeholder art with real 3D art and replace the `// EST` values.

## Useful Websites to Learn More

* [Unity Manual](https://docs.unity3d.com/Manual/index.html)
* [Unity Scripting API](https://docs.unity3d.com/ScriptReference/index.html)