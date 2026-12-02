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

        /// <summary>
        /// Roads and sandbag walls: one prefab per shape (single, end, straight, corner, tee, cross), each drawn in the
        /// standard direction, plus a version for every damage stage. The game turns each piece to fit its neighbours.
        /// </summary>
        [MenuItem("MonsterMind/Make Editable Prefabs/Roads and Walls (every shape and stage)")]
        static void Joinables()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first (press the Play button again), then try this.", "OK"); return; }
            int made = 0, skipped = 0;
            string first = null;
            foreach (var d in Catalog.Buildings)
            {
                if (!Placeholder.Joins(d)) continue;
                for (int s = 0; s < Placeholder.JoinShapes.Length; s++)
                {
                    int mask = Placeholder.JoinShapeMasks[s];
                    string baseId = d.id + "_" + Placeholder.JoinShapes[s];
                    // intact
                    if (MakeOne(baseId, h => Placeholder.BuildingModel(d, h, mask, false), ref made, ref skipped, ref first)) { }
                    // damage stages (roads go straight from fine to destroyed)
                    if (d.category != BuildingCategory.Road)
                        for (int stage = 1; stage <= 2; stage++)
                        {
                            int st = stage;
                            MakeOne(baseId + "_damaged" + st, h => Placeholder.Damaged(d, h, mask, st), ref made, ref skipped, ref first);
                        }
                    MakeOne(baseId + "_destroyed", h => Placeholder.Ruin(d, h, mask), ref made, ref skipped, ref first);
                }
            }
            Finish(made, skipped, first);
        }

        /// <summary>
        /// Every other building: &lt;id&gt;_damaged1, &lt;id&gt;_damaged2 and &lt;id&gt;_destroyed, made from its current look
        /// (your edited prefab if you have one), so you can hand-tune how it breaks.
        /// </summary>
        [MenuItem("MonsterMind/Make Editable Prefabs/Damage Stages (all buildings)")]
        static void DamageStages()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first (press the Play button again), then try this.", "OK"); return; }
            int made = 0, skipped = 0;
            string first = null;
            foreach (var d in Catalog.Buildings)
            {
                if (Placeholder.Joins(d) || d.trap) continue;
                for (int stage = 1; stage <= 2; stage++)
                {
                    int st = stage;
                    MakeOne(d.id + "_damaged" + st, h => Placeholder.Damaged(d, h, 0, st), ref made, ref skipped, ref first);
                }
                MakeOne(d.id + "_destroyed", h => Placeholder.Ruin(d, h, 0), ref made, ref skipped, ref first);
            }
            Finish(made, skipped, first);
        }

        /// <summary>Builds one model and saves it as Resources/MonsterMindArt/&lt;name&gt;.prefab (never overwrites).</summary>
        static bool MakeOne(string name, System.Func<Transform, GameObject> build, ref int made, ref int skipped, ref string first)
        {
            string path = Root + "/" + name + ".prefab";
            if (File.Exists(path)) { skipped++; return false; }
            var holder = new GameObject("tmp");
            var model = build(holder.transform);
            if (model == null) { Object.DestroyImmediate(holder); return false; }
            Save(model, name, path);
            Object.DestroyImmediate(holder);
            made++;
            if (first == null) first = path;
            return true;
        }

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

        /// <summary>
        /// Removes every prefab in Resources/MonsterMindArt (buildings, monsters, stages, road/wall pieces), so the
        /// game goes back to the code-built models. They go to the Recycle Bin, so they can be restored.
        /// Other files in the folder (your images, the shared Materials/Meshes) are left alone.
        /// </summary>
        [MenuItem("MonsterMind/Delete All Editable Prefabs...")]
        static void DeleteAllPrefabs()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("MonsterMind", "Stop Play mode first.", "OK"); return; }
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { Root });
            var paths = new System.Collections.Generic.List<string>();
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".prefab")) paths.Add(p);
            }
            if (paths.Count == 0) { EditorUtility.DisplayDialog("MonsterMind", "There are no prefabs in " + Root + ".", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Delete " + paths.Count + " prefabs?",
                "This moves all " + paths.Count + " prefabs in " + Root + " to the Recycle Bin. The game will go back to the code-built models.\n\nYour other files there (images, Materials, Meshes) are kept.",
                "Delete them", "Cancel")) return;
            var failed = new System.Collections.Generic.List<string>();
            AssetDatabase.MoveAssetsToTrash(paths.ToArray(), failed);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("MonsterMind", (paths.Count - failed.Count) + " prefabs moved to the Recycle Bin." + (failed.Count > 0 ? "\n" + failed.Count + " couldn't be removed." : ""), "OK");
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
                if (Placeholder.Joins(d) || !filter(d)) continue;   // roads/walls: see "Roads and Walls"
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
                Mesh existing;
                if (mesh == MeshKit.Cone || mesh == MeshKit.Prism)
                {
                    // shared helper shapes: one asset for everyone
                    string meshPath = Root + "/Meshes/" + mesh.name + ".asset";
                    existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (existing == null) { AssetDatabase.CreateAsset(mesh, meshPath); existing = mesh; }
                }
                else
                {
                    // one-off generated meshes (road surfaces, curbs...): each prefab gets its own copy
                    string meshPath = AssetDatabase.GenerateUniqueAssetPath(Root + "/Meshes/" + id + "_" + mesh.name + ".asset");
                    existing = Object.Instantiate(mesh);
                    existing.name = mesh.name;
                    AssetDatabase.CreateAsset(existing, meshPath);
                }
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
