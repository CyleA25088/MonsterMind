using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MonsterMindClone
{
    [Serializable]
    public class SavedBuilding
    {
        public string defId;
        public int x, z;
        public int hp;
        public float buildRemaining;
        public float incomeTimer;
        public bool destroyed;
        public float yaw;          // tanks: which way the turret/hull is facing
    }

    /// <summary>An enemy town the way you left it: what's wrecked, how hurt everything is, where the tanks are.</summary>
    [Serializable]
    public class SavedTown
    {
        public string id;
        public int size;
        public List<SavedBuilding> buildings = new List<SavedBuilding>();
    }

    [Serializable]
    public class MonsterCount
    {
        public string id;
        public int count;
    }

    /// <summary>Everything that persists between sessions. Saved as JSON in Application.persistentDataPath.</summary>
    [Serializable]
    public class PlayerState
    {
        public int coins = 7000;
        public int bucks = 5;
        public int xp = 0;
        public int level = 1;
        public float raidTimer = 240f;
        public long lastSaveTicks;
        public int gridSize;        // home grid width this save was made on (0 = the old 30-wide grid)
        public string ownerId;      // the online account this save belongs to (so two accounts on one browser don't mix)
        public List<SavedBuilding> buildings = new List<SavedBuilding>();
        public List<MonsterCount> monsters = new List<MonsterCount>();
        public List<string> beatenTowns = new List<string>();
        public List<SavedTown> enemyTowns = new List<SavedTown>();   // enemy towns as you last left them

        public SavedTown GetEnemyTown(string id) { return enemyTowns.Find(t => t.id == id); }
        public void SetEnemyTown(SavedTown t) { enemyTowns.RemoveAll(e => e.id == t.id); enemyTowns.Add(t); }
        public void ClearEnemyTown(string id) { enemyTowns.RemoveAll(e => e.id == id); }
        /// <summary>Buildings you own but haven't placed yet (rewards). Placing them is free.</summary>
        public List<MonsterCount> items = new List<MonsterCount>();
        /// <summary>Collectable items picked up from smashed buildings (traded in at the collection book).</summary>
        public List<MonsterCount> collectables = new List<MonsterCount>();
        /// <summary>What the big letters on the hill say. Click them in-game to type a new name.</summary>
        public string townName = "Blowout";
        /// <summary>0 = older save (no tutorial), 1 = tutorial in progress, 2 = tutorial done.</summary>
        public int tutorial;
        /// <summary>How many times the town's land has been expanded (each adds 2 cells on every side).</summary>
        public int landExpansions;

        public int GetMonster(string id)
        {
            foreach (var m in monsters) if (m.id == id) return m.count;
            return 0;
        }

        public void AddMonster(string id, int n)
        {
            foreach (var m in monsters)
                if (m.id == id) { m.count = Mathf.Max(0, m.count + n); return; }
            monsters.Add(new MonsterCount { id = id, count = Mathf.Max(0, n) });
        }

        public int GetItem(string id)
        {
            foreach (var m in items) if (m.id == id) return m.count;
            return 0;
        }

        public void AddItem(string id, int n)
        {
            foreach (var m in items)
                if (m.id == id) { m.count = Mathf.Max(0, m.count + n); return; }
            items.Add(new MonsterCount { id = id, count = Mathf.Max(0, n) });
        }

        public int GetCollectable(string id)
        {
            foreach (var m in collectables) if (m.id == id) return m.count;
            return 0;
        }

        public void AddCollectable(string id, int n)
        {
            foreach (var m in collectables)
                if (m.id == id) { m.count = Mathf.Max(0, m.count + n); return; }
            collectables.Add(new MonsterCount { id = id, count = Mathf.Max(0, n) });
        }

        static string PathOnDisk { get { return Path.Combine(Application.persistentDataPath, "monstermind_save.json"); } }
        const string PrefsKey = "monstermind_save";

        // In a web build (GitHub Pages etc.) the save goes into PlayerPrefs, which Unity keeps in the browser's
        // own storage (IndexedDB) for that site, so progress survives closing the tab. Clearing the site's
        // data in the browser wipes it. Desktop/editor builds keep using the JSON file as before.
        static bool UsePrefs { get { return Application.platform == RuntimePlatform.WebGLPlayer; } }

        public void Save()
        {
            lastSaveTicks = DateTime.UtcNow.Ticks;
            if (UsePrefs)
            {
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(this, false));
                PlayerPrefs.Save();   // flush to browser storage now
            }
            else File.WriteAllText(PathOnDisk, JsonUtility.ToJson(this, true));
        }

        public static PlayerState Load()
        {
            try
            {
                if (UsePrefs)
                {
                    if (PlayerPrefs.HasKey(PrefsKey)) return JsonUtility.FromJson<PlayerState>(PlayerPrefs.GetString(PrefsKey));
                }
                else if (File.Exists(PathOnDisk))
                    return JsonUtility.FromJson<PlayerState>(File.ReadAllText(PathOnDisk));
            }
            catch (Exception e) { Debug.LogWarning("Save load failed, starting fresh: " + e.Message); }
            return null;
        }

        public static void Delete()
        {
            if (UsePrefs) { PlayerPrefs.DeleteKey(PrefsKey); PlayerPrefs.Save(); }
            else if (File.Exists(PathOnDisk)) File.Delete(PathOnDisk);
        }

        /// <summary>Real time since the last save (for income and building while the game was closed), up to 30 days.
        /// Uses the computer's clock in UTC, so time zones and daylight saving don't matter; a clock set backwards gives 0.</summary>
        public float OfflineSeconds()
        {
            if (lastSaveTicks <= 0) return 0f;
            double s = (DateTime.UtcNow - new DateTime(lastSaveTicks, DateTimeKind.Utc)).TotalSeconds;
            return (float)Math.Max(0, Math.Min(s, 30 * 86400));
        }
    }
}
