using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vanlife.EditorTools
{
    public static class VanlifeSetup
    {
        const string MatDir = "Assets/Resources";
        const string ScenePath = "Assets/Scenes/VanlifeWorld.unity";

        [MenuItem("Vanlife/Setup Project")]
        public static void Setup()
        {
            try
            {
                Directory.CreateDirectory(MatDir);
                Directory.CreateDirectory("Assets/Scenes");

                Material lit = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/LitTemplate.mat");
                if (lit == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Lit");
                    if (s == null) { Debug.LogError("VANLIFE_SETUP_FAIL no URP Lit shader"); return; }
                    lit = new Material(s);
                    lit.SetColor("_BaseColor", Color.white);
                    AssetDatabase.CreateAsset(lit, MatDir + "/LitTemplate.mat");
                }

                Material water = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/WaterMat.mat");
                if (water == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Lit");
                    if (s == null) { Debug.LogError("VANLIFE_SETUP_FAIL no URP Lit shader for water"); return; }
                    water = new Material(s);
                    water.SetColor("_BaseColor", new Color(0.15f, 0.45f, 0.6f, 0.78f));
                    water.SetFloat("_Smoothness", 0.92f);
                    water.SetFloat("_Metallic", 0.0f);
                    MakeTransparent(water);
                    AssetDatabase.CreateAsset(water, MatDir + "/WaterMat.mat");
                }

                Material pm = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/ParticleMat.mat");
                if (pm == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (s == null) { Debug.LogError("VANLIFE_SETUP_FAIL no URP Particles/Unlit shader"); return; }
                    pm = new Material(s);
                    pm.SetColor("_BaseColor", Color.white);
                    MakeTransparent(pm);
                    AssetDatabase.CreateAsset(pm, MatDir + "/ParticleMat.mat");
                }
                AssetDatabase.SaveAssets();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("GameBootstrap");
                go.AddComponent<Vanlife.GameBootstrap>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

                PlayerSettings.companyName = "Vanlife";
                PlayerSettings.productName = "Vanlife";
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.runInBackground = true;
                PlayerSettings.resizableWindow = true;
                AssetDatabase.SaveAssets();
                Debug.Log("VANLIFE_SETUP_OK");
            }
            catch (System.Exception e)
            {
                Debug.LogError("VANLIFE_SETUP_FAIL " + e);
            }
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }

        public static void BuildWindows()
        {
            try
            {
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = "Build/Vanlife.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                Debug.Log("VANLIFE_BUILD_RESULT " + report.summary.result + " errors=" + report.summary.totalErrors);
            }
            catch (System.Exception e)
            {
                Debug.LogError("VANLIFE_BUILD_FAIL " + e);
            }
        }
    }
}
