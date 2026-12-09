# MonsterMind (Unity Clone)

A fan-made Unity recreation of **MonsterMind**, the BioWare/EA Facebook game that was shut down in 2014. You build and run your own isometric town, buy monsters, and smash enemy towns on a world map. Monsters also raid your town, so you have to defend it and repair the damage afterwards.

The game rules were reconstructed from a gameplay recording, the original creator's notes, and building stats transcribed from screenshots.

**What's built so far**

* Grid-based town building around a Town Hall
* Road connectivity (anything not connected to the Town Hall goes offline)
* Population system: houses raise it, shops and defenses lower it, and buildings go offline when it drops below zero
* Cash-or-Monsterbucks pricing, timed construction, and shop income you collect by clicking
* Raids, bombs, and the B1 Missile defense
* World map and lane-based monster attacks with objectives
* The full intro tutorial
* Save/load
* MonsterMind-style UI and shape-built 1950s placeholder art with editable prefabs
* Multiplayer
* mobile compatability
* 
## Instructions for Build and Use

Steps to build and/or run the software:

1. Install [Unity Hub](https://unity.com/download) and the **Unity 6.6** editor.
2. Clone this repository:
   `git clone https://github.com/CyleA25088/MonsterMind.git`
3. In Unity Hub, choose **Add > Add project from disk** and select the cloned folder.
4. Open the project and let Unity finish importing assets.
5. Open the main scene from the Project window.
6. Press **Play** to run in the editor, or use **File > Build Settings** to build a Windows standalone player.

Instructions for using the software:

1. Start the game and follow the tutorial. Click only where the arrows point.
2. Build roads so every building connects to the Town Hall. Disconnected buildings are drawn dark and are offline.
3. Build houses to raise population before adding shops or defenses. If population goes negative, the newest shops and defenses go offline.
4. Click shops to collect their coins, and spend coins or Monsterbucks in the build tray (featured, residential, commercial, defense, roads & decorations, bombs, monsters).
5. Open the World Map, pick an enemy town, and read its objective.
6. Release monsters from outside the town along any row or column. They walk in a straight line and smash everything in their lane. The timer starts when the first monster is launched.
7. After raids on your own town, repair the damage. Repairing restores population and brings offline buildings back online.

Editing art: placeholder art lives in `Resources/MonsterMindArt/<id>` as editable prefabs, and there is a **MonsterMind** menu in the Unity editor for working with them.

## Development Environment

To recreate the development environment, you need the following software and/or libraries with the specified versions:

* Unity 6.6
* Windows (the project was developed and tested on Windows)
* C# (scripts are in `Assets/Scripts`)
* A code editor such as Visual Studio or VS Code (optional)

Note: some building stats were cropped in the source screenshots. Those values are estimates marked `// EST` in `Catalog.cs`.

## Useful Websites to Learn More

I found these websites useful in developing this software:

* [Unity Manual](https://docs.unity3d.com/Manual/index.html)
* [Unity Scripting API](https://docs.unity3d.com/ScriptReference/index.html)
* [Unity Hub download](https://unity.com/download)

## Future Work

The following items I plan to fix, improve, and/or add to this project in the future:

* [ ] Missions beyond the tutorial mission
* [ ] Replace some buildings with accurate 3D shapes
* [ ] Replace the `// EST` values in `Catalog.cs` with confirmed stats
