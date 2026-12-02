using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MonsterMindClone.EditorTools
{
    /// <summary>
    /// Menu: MonsterMind > Make Editable Prefabs > ...
    /// Saves the code-built models as normal prefabs in Assets/Resources/MonsterMindArt/&lt;id&gt;.prefab.
    /// The game automatically uses a prefab with that name instead of the code-built model,
    /// so you can open it, move/scale/recolour parts, add your own pieces, or replace it with an imported model.
    /// Existing prefabs are never overwritten unless you pick the "(overwrite)" option.
    /// Delete a prefab to go back to the code-built version.
    /// </summary>
    public static class MonsterMindArtTools
    {
        const string Root = "Assets/Resources/MonsterMindArt";

        [MenuItem("MonsterMind/Make Editable Prefabs/Houses")]
        static void Houses() { MakeBuildings(d => d.category == BuildingCategory.Residential, false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Shops")]
        static void Shops() { MakeBuildings(d => d.category == BuildingCategory.Commercial, false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Defenses and Bombs")]
        static void Defenses() { MakeBuildings(d => d.category == BuildingCategory.Defense, false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Town Hall and Trees")]
        static void Misc() { MakeBuildings(d => d.category == BuildingCategory.Special || d.category == BuildingCategory.Decoration, false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Monsters")]
        static void Monsters() { MakeMonsters(false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Everything")]
        static void All() { MakeBuildings(d => true, false); MakeMonsters(false); }

        [MenuItem("MonsterMind/Make Editable Prefabs/Everything (overwrite my edits!)")]
        static void AllOverwrite()
        {
            if (!EditorUtility.DisplayDialog("Overwrite prefabs?", "This replaces every prefab in " + Root + " with the code-built version. Your edits will be lost.", "Overwrite", "Cancel")) return;
            MakeBuildings(d => true, true);
            MakeMonsters(true);
        }

        /// <summary>Re-creates the selected prefab(s) from the code-built model (overwrites just those).</summary>
        [MenuItem("MonsterMind/Rebuild Selected Prefab From Code")]
        static void RebuildSelected()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first.", "OK"); return; }
            int n = 0;
            foreach (var o in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(o);
                if (!path.StartsWith(Root) || !path.EndsWith(".prefab")) continue;
                string id = Path.GetFileNameWithoutExtension(path);
                if (!EditorUtility.DisplayDialog("Rebuild " + id + "?", "This replaces " + id + ".prefab with the code-built model. Any edits you made to it will be lost.", "Rebuild", "Skip")) continue;
                var holder = new GameObject("tmp");
                GameObject model = null;
                var b = Catalog.Building(id);
                if (b != null) model = Placeholder.BuildingModel(b, holder.transform, 0, false);
                else
                {
                    var m = Catalog.Monster(id);
                    if (m != null) model = Placeholder.MonsterModel(m, holder.transform, false);
                }
                if (model != null) { Save(model, id, path); n++; }
                Object.DestroyImmediate(holder);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (n == 0) EditorUtility.DisplayDialog("MonsterMind", "Select one or more prefabs in Resources/MonsterMindArt first.", "OK");
        }

        /// <summary>Point the Scene view at the model from the exact angle the game camera uses (Shift+Alt+G).</summary>
        [MenuItem("MonsterMind/View From Game Angle #&g")]
        public static void GameAngle()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) return;
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            GameObject root = stage != null ? stage.prefabContentsRoot : Selection.activeGameObject;
            Vector3 pivot = Vector3.zero;
            float size = 2f;
            if (root != null)
            {
                var rends = root.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    var b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    pivot = b.center;
                    size = Mathf.Max(1f, b.extents.magnitude * 1.1f);
                }
                else pivot = root.transform.position;
            }
            // Same as IsoCamera: pitch 35, yaw 45, orthographic.
            sv.LookAt(pivot, Quaternion.Euler(35f, 45f, 0f), size, true, false);
            sv.Repaint();
        }

        [MenuItem("MonsterMind/Open Art Folder")]
        static void OpenFolder()
        {
            Ensure(Root);
            var folder = AssetDatabase.LoadAssetAtPath<Object>(Root);
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        static void MakeBuildings(System.Func<BuildingDef, bool> filter, bool overwrite)
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first (press the Play button again), then try this.", "OK"); return; }
            int made = 0, skipped = 0;
            string first = null;
            foreach (var d in Catalog.Buildings)
            {
                if (d.category == BuildingCategory.Road || !filter(d)) continue;
                string path = Root + "/" + d.id + ".prefab";
                if (!overwrite && File.Exists(path)) { skipped++; continue; }
                var holder = new GameObject("tmp");
                var model = Placeholder.BuildingModel(d, holder.transform, 0, false);
                Save(model, d.id, path);
                Object.DestroyImmediate(holder);
                made++;
                if (first == null) first = path;
            }
            Finish(made, skipped, first);
        }

        static void MakeMonsters(bool overwrite)
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first (press the Play button again), then try this.", "OK"); return; }
            int made = 0, skipped = 0;
            string first = null;
            foreach (var m in Catalog.Monsters)
            {
                string path = Root + "/" + m.id + ".prefab";
                if (!overwrite && File.Exists(path)) { skipped++; continue; }
                var holder = new GameObject("tmp");
                var model = Placeholder.MonsterModel(m, holder.transform, false);
                Save(model, m.id, path);
                Object.DestroyImmediate(holder);
                made++;
                if (first == null) first = path;
            }
            Finish(made, skipped, first);
        }

        static void Save(GameObject model, string id, string path)
        {
            Ensure(Root);
            Ensure(Root + "/Materials");
            Ensure(Root + "/Meshes");
            model.transform.SetParent(null, false);
            model.transform.position = Vector3.zero;
            model.name = id;

            // Runtime-made materials and meshes have to become assets, or the prefab would lose them.
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m))) continue; // already an asset (or built-in)
                    string matPath = Root + "/Materials/MM_" + ColorUtility.ToHtmlStringRGB(m.color) + ".mat";
                    var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (existing == null)
                    {
                        m.name = Path.GetFileNameWithoutExtension(matPath);
                        AssetDatabase.CreateAsset(m, matPath);
                        existing = m;
                    }
                    mats[i] = existing;
                }
                r.sharedMaterials = mats;
            }
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh))) continue;
                string meshPath = Root + "/Meshes/" + mesh.name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing == null) { AssetDatabase.CreateAsset(mesh, meshPath); existing = mesh; }
                mf.sharedMesh = existing;
            }

            PrefabUtility.SaveAsPrefabAsset(model, path);
            Object.DestroyImmediate(model);
        }

        static void Finish(int made, int skipped, string first)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (first != null)
            {
                var obj = AssetDatabase.LoadAssetAtPath<Object>(first);
                Selection.activeObject = obj;
                EditorGUIUtility.PingObject(obj);
            }
            EditorUtility.DisplayDialog("MonsterMind",
                "Created " + made + " prefab(s)" + (skipped > 0 ? ", skipped " + skipped + " that already exist (your edits are safe)" : "") +
                ".\n\nThey're in " + Root + ". Double-click one to edit it. Delete a prefab to go back to the code-built version.", "OK");
        }

        static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    /// <summary>Opening one of the MonsterMind prefabs jumps straight to the game camera angle.</summary>
    [InitializeOnLoad]
    static class MonsterMindAutoAngle
    {
        static MonsterMindAutoAngle()
        {
            PrefabStage.prefabStageOpened += stage =>
            {
                if (stage.assetPath.StartsWith("Assets/Resources/MonsterMindArt"))
                    EditorApplication.delayCall += MonsterMindArtTools.GameAngle;
            };
        }
    }
}
