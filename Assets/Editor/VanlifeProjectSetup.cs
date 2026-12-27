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

            AssetDatabase.SaveAssets();
            Debug.Log("VANLIFE_SETUP_OK scene=" + ScenePath);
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
            if (path.Contains("/Resources/AssetStore/") && !path.Contains("/TerrainSample/"))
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
