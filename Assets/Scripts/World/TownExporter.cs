using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Dev tool: turns a town into the C# code used by Town.CreateStarterHome, so a layout you've built in-game
    /// can be pasted straight back into the starting town. Grouped by type with a comment above each group.
    /// </summary>
    public static class TownExporter
    {
        static readonly (string title, System.Func<Building, bool> match)[] Groups =
        {
            ("Town Hall",              b => b.def.id == "town_hall"),
            ("Roads",                  b => b.def.category == BuildingCategory.Road),
            ("Homes",                  b => b.def.category == BuildingCategory.Residential),
            ("Shops",                  b => b.def.category == BuildingCategory.Commercial),
            ("Defenses",               b => b.def.category == BuildingCategory.Defense && !b.def.trap),
            ("Sandbag walls",          b => b.def.wall),
            ("Bombs",                  b => b.def.trap),
            ("Trees and decorations",  b => b.def.category == BuildingCategory.Decoration && !b.def.wall),
        };

        public static string ToCode(Town town)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// ==============================================================");
            sb.AppendLine("// MonsterMind town export: \"" + town.name + "\"  (" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
            sb.AppendLine("// Paste the body into Town.CreateStarterHome() in Assets/Scripts/World/Town.cs.");
            sb.AppendLine("// Coordinates are (x, z) of each building's corner cell.");
            sb.AppendLine("// ==============================================================");
            sb.AppendLine("var t = new Town(\"Home\", " + town.size + ", true);");
            sb.AppendLine("var road = Catalog.Building(\"road\");");

            var left = new List<Building>(town.buildings.Where(q => q != null && q.def != null));
            foreach (var g in Groups)
            {
                var list = left.Where(g.match).OrderBy(q => q.def.id).ThenBy(q => q.z).ThenBy(q => q.x).ToList();
                if (list.Count == 0) continue;
                foreach (var b in list) left.Remove(b);
                sb.AppendLine();
                sb.AppendLine("// ---------- " + g.title + " (" + list.Count + ") ----------");
                if (g.title == "Roads") WriteRoads(sb, list);
                else
                {
                    string lastId = null;
                    foreach (var b in list)
                    {
                        if (lastId != null && b.def.id != lastId) sb.AppendLine();   // small gap between kinds
                        lastId = b.def.id;
                        sb.AppendLine(Line(b));
                    }
                }
            }
            if (left.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("// ---------- Other (" + left.Count + ") ----------");
                foreach (var b in left.OrderBy(q => q.def.id).ThenBy(q => q.z).ThenBy(q => q.x)) sb.AppendLine(Line(b));
            }
            sb.AppendLine();
            sb.AppendLine("t.RecomputeRoads();");
            sb.AppendLine("return t;");
            return sb.ToString();
        }

        static string Line(Building b)
        {
            string s = "t.Place(Catalog.Building(\"" + b.def.id + "\"), " + b.x + ", " + b.z + ", true);";
            if (b.destroyed) s += "   // was destroyed";
            return s;
        }

        /// <summary>Roads: straight runs become one for-loop line; leftovers are single pieces.</summary>
        static void WriteRoads(StringBuilder sb, List<Building> roads)
        {
            var cells = new HashSet<Vector2Int>(roads.Select(r => new Vector2Int(r.x, r.z)));
            var used = new HashSet<Vector2Int>();
            var lines = new List<string>();
            // runs along X (rows), then along Z (columns), longest pieces first
            foreach (var c in cells.OrderBy(c => c.y).ThenBy(c => c.x))
            {
                if (used.Contains(c) || cells.Contains(c + Vector2Int.left)) continue;
                int end = c.x;
                while (cells.Contains(new Vector2Int(end + 1, c.y))) end++;
                if (end - c.x + 1 >= 3)
                {
                    for (int x = c.x; x <= end; x++) used.Add(new Vector2Int(x, c.y));
                    lines.Add("for (int x = " + c.x + "; x <= " + end + "; x++) t.Place(road, x, " + c.y + ", true);");
                }
            }
            foreach (var c in cells.OrderBy(c => c.x).ThenBy(c => c.y))
            {
                if (used.Contains(c)) continue;
                var below = c + Vector2Int.down;
                if (cells.Contains(below) && !used.Contains(below)) continue;
                int end = c.y;
                while (cells.Contains(new Vector2Int(c.x, end + 1)) && !used.Contains(new Vector2Int(c.x, end + 1))) end++;
                if (end - c.y + 1 >= 2)
                {
                    for (int z = c.y; z <= end; z++) used.Add(new Vector2Int(c.x, z));
                    lines.Add("for (int z = " + c.y + "; z <= " + end + "; z++) t.Place(road, " + c.x + ", z, true);");
                }
            }
            foreach (var c in cells.OrderBy(c => c.y).ThenBy(c => c.x))
                if (!used.Contains(c)) lines.Add("t.Place(road, " + c.x + ", " + c.y + ", true);");
            foreach (var l in lines) sb.AppendLine(l);
        }

        /// <summary>Writes the export to a text file (and the clipboard). Returns where it went.</summary>
        public static string Export(Town town)
        {
            string code = ToCode(town);
            GUIUtility.systemCopyBuffer = code;
#if UNITY_WEBGL && !UNITY_EDITOR
            return "copied to clipboard";
#else
            string dir = Application.isEditor ? Path.Combine(Application.dataPath, "..", "Exports") : Path.Combine(Application.persistentDataPath, "Exports");
            Directory.CreateDirectory(dir);
            string file = Path.GetFullPath(Path.Combine(dir, "town_export_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt"));
            File.WriteAllText(file, code);
            Debug.Log("MonsterMind: town exported to " + file);
            return file;
#endif
        }
    }
}
