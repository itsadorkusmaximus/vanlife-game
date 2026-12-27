using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vanlife.EditorTools
{
    /// <summary>Creates the game scene, configures the player and builds the Windows standalone.</summary>
    public static class VanlifeProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/VanlifeWorld.unity";
        public const string BuildPath = "Build/Vanlife.exe";

        [MenuItem("Vanlife/Setup Project")]
        public static void Setup()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Build");

            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var boot = new GameObject("GameBootstrap");
            boot.AddComponent<Vanlife.GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // Runtime materials use Shader.Find. Keep a template asset in Resources so the sky shader is not stripped.
            Directory.CreateDirectory("Assets/Resources");
            const string skyPath = "Assets/Resources/SkyTemplate.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(skyPath) == null)
            {
                Shader skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    var skyMat = new Material(skyShader) { name = "SkyTemplate" };
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                    Debug.Log("VANLIFE_SKY_TEMPLATE_OK");
                }
                else Debug.LogWarning("VANLIFE_SKY_TEMPLATE_NO_SHADER");
            }
            else Debug.Log("VANLIFE_SKY_TEMPLATE_EXISTS");

            PlayerSettings.companyName = "Freebuff";
            PlayerSettings.productName = "Vanlife";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // The game uses the legacy Input Manager (Input.GetAxis / Input.GetKey).
            try
            {
                var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (ps != null && ps.Length > 0)
                {
                    var so = new SerializedObject(ps[0]);
                    var handler = so.FindProperty("activeInputHandler");
                    if (handler != null && handler.intValue == 0)
                    {
                        handler.intValue = 1;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Vanlife: could not check activeInputHandler: " + e.Message);
            }

            ConvertSurvivalistMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("VANLIFE_SETUP_OK scene=" + ScenePath);
        }

        /// <summary>
        /// The free Survivalist human models ship with built-in Standard materials. Convert them in place
        /// (same GUIDs, so the prefabs keep their references) to URP Lit so the villagers render correctly.
        /// </summary>
        static void ConvertSurvivalistMaterials()
        {
            const string dir = "Assets/Resources/Survivalist/Materials";
            if (!AssetDatabase.IsValidFolder(dir)) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogWarning("VANLIFE_SURVIVALIST_NO_URP_SHADER"); return; }
            int converted = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                if (mat.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                var nm = new Material(lit) { name = mat.name };
                Texture main = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                Texture metal = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                Texture occ = mat.HasProperty("_OcclusionMap") ? mat.GetTexture("_OcclusionMap") : null;
                Texture emission = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
                Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.4f;
                float metalVal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                nm.SetColor("_BaseColor", col);
                if (main != null) nm.SetTexture("_BaseMap", main);
                if (bump != null) { nm.SetTexture("_BumpMap", bump); nm.SetFloat("_BumpScale", 1f); nm.EnableKeyword("_NORMALMAP"); }
                if (metal != null)
                {
                    // The pack is authored for the metal/smoothness workflow: the alpha of the metallic map is gloss.
                    nm.SetTexture("_MetallicGlossMap", metal);
                    nm.SetFloat("_Metallic", 1f); nm.SetFloat("_Smoothness", 1f);
                    nm.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                else { nm.SetFloat("_Metallic", metalVal); nm.SetFloat("_Smoothness", Mathf.Clamp01(gloss * 0.85f)); }
                if (occ != null) { nm.SetTexture("_OcclusionMap", occ); nm.EnableKeyword("_OCCLUSIONMAP"); }
                if (emission != null) { nm.SetTexture("_EmissionMap", emission); nm.EnableKeyword("_EMISSION"); }
                // Copy the properties into the existing asset so its GUID and the prefab links stay the same.
                EditorUtility.CopySerialized(nm, mat);
                EditorUtility.SetDirty(mat);
                converted++;
            }
            if (converted > 0) AssetDatabase.SaveAssets();
            Debug.Log("VANLIFE_SURVIVALIST_MATERIALS converted=" + converted);
        }

        [MenuItem("Vanlife/Build Windows")]
        public static void BuildWindows()
        {
            try
            {
                Setup();
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = BuildPath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                Debug.Log("VANLIFE_BUILD_RESULT " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
                if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) Debug.Log("VANLIFE_BUILD_OK");
                else Debug.LogError("VANLIFE_BUILD_FAILED " + report.summary.result);
            }
            catch (Exception e)
            {
                Debug.LogError("VANLIFE_BUILD_EXCEPTION " + e);
            }
        }
    }

    /// <summary>Import settings for the Poly Haven FBX models and textures.</summary>
    public class VanlifeAssetPostprocessor : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/PolyHaven/Models/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (path.Contains("/Resources/Survivalist/Texture/"))
            {
                // Survivalist human characters: cap the large 2K-4K source maps so the build stays small.
                var humanImporter = (TextureImporter)assetImporter;
                bool humanNormal = path.Contains("_nmap");
                humanImporter.maxTextureSize = 1024;
                humanImporter.textureType = humanNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                humanImporter.sRGBTexture = !humanNormal;
                humanImporter.anisoLevel = 4;
                humanImporter.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            if (path.Contains("/Resources/AssetStore/"))
            {
                // Asset Store models: albedo PNGs stay colour textures, "normal" PNGs are normal maps.
                var storeImporter = (TextureImporter)assetImporter;
                storeImporter.maxTextureSize = 2048;
                bool normalMap = path.Contains("/normal.");
                storeImporter.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                storeImporter.sRGBTexture = !normalMap;
                return;
            }
            if (!path.Contains("/PolyHaven/Tex/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;
            if (path.Contains("_nor"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }
    }
}
