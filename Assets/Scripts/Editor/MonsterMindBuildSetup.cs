#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace MonsterMindClone.EditorTools
{
    /// <summary>
    /// Everything in the game makes its materials in code. In the editor that just works, but a build (WebGL, Windows...)
    /// only contains shaders that some asset uses, so the game came out bright pink. This keeps a real material asset in
    /// Resources/MonsterMindUI/MonsterMindBase.mat (made from the active pipeline's lit shader), which forces the shader
    /// into every build. It's created automatically when the editor loads and again right before each build.
    /// </summary>
    [InitializeOnLoad]
    public class MonsterMindBuildSetup : IPreprocessBuildWithReport
    {
        const string Folder = "Assets/Resources/MonsterMindUI";
        const string Path = Folder + "/MonsterMindBase.mat";

        static MonsterMindBuildSetup()
        {
            EditorApplication.delayCall += () => Ensure(false);
        }

        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report) { Ensure(false); }

        [MenuItem("MonsterMind/Build Setup (fix pink builds)")]
        static void Menu() { Ensure(true); }

        static Shader LitShader()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null && rp.defaultMaterial.shader != null) return rp.defaultMaterial.shader;
            var s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        static void Ensure(bool verbose)
        {
            var shader = LitShader();
            if (shader == null) { Debug.LogError("MonsterMind: couldn't find a lit shader for the base material."); return; }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(Path);
            if (mat == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "MonsterMindUI");
                mat = new Material(shader) { name = "MonsterMindBase", color = Color.white };
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(mat, Path);
                AssetDatabase.SaveAssets();
                Debug.Log("MonsterMind: created " + Path + " (" + shader.name + ") so builds aren't pink.");
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                Debug.Log("MonsterMind: updated " + Path + " to " + shader.name + ".");
            }
            else if (verbose) Debug.Log("MonsterMind: build setup is fine (" + Path + " uses " + shader.name + ").");
        }
    }
}
#endif
