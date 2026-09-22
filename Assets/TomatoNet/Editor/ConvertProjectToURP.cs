using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TomatoNet.Editor
{
    public static class ConvertProjectToURP
    {
        private const string SettingsFolder = "Assets/Settings";
        private const string RendererPath = SettingsFolder + "/TomatoUniversalRenderer.asset";
        private const string PipelinePath = SettingsFolder + "/TomatoUniversalRenderPipeline.asset";
        private const string VolumeProfilePath = SettingsFolder + "/TomatoPostProcessing.asset";
        private const string MainScenePath = "Assets/Scenes/TomatoMultiplayer.unity";

        public static void Run()
        {
            Debug.Log("Starting project-specific Built-in Render Pipeline to URP conversion.");

            EnsureSettingsFolder();
            var pipelineAsset = CreateOrUpdatePipelineAssets();
            AssignPipelineToProject(pipelineAsset);
            UpgradeMaterials();
            ConfigureMainScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Project-specific Built-in Render Pipeline to URP conversion finished.");
        }

        public static void Validate()
        {
            var failures = new System.Collections.Generic.List<string>();

            if (GraphicsSettings.defaultRenderPipeline is not UniversalRenderPipelineAsset)
            {
                failures.Add("Graphics Settings does not reference a URP asset.");
            }

            var materialCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material == null)
                {
                    continue;
                }

                materialCount++;
                if (material.shader == null || material.shader.name != "Universal Render Pipeline/Lit")
                {
                    failures.Add($"Material '{material.name}' is not using URP/Lit.");
                }
            }

            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var mainCamera = Camera.main;
            if (mainCamera == null || !mainCamera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData))
            {
                failures.Add("Main Camera does not have UniversalAdditionalCameraData.");
            }
            else if (!cameraData.renderPostProcessing)
            {
                failures.Add("Post-processing is disabled on Main Camera.");
            }

            var volume = Object.FindFirstObjectByType<Volume>();
            if (volume == null || !volume.isGlobal || volume.sharedProfile == null)
            {
                failures.Add("The scene does not contain a configured Global Volume.");
            }
            else if (volume.sharedProfile.components.Count != 4 || volume.sharedProfile.components.Exists(item => item == null))
            {
                failures.Add("The Global Volume profile does not contain four valid effects.");
            }

            if (failures.Count > 0)
            {
                throw new System.InvalidOperationException(string.Join("\n", failures));
            }

            Debug.Log($"URP validation passed: {materialCount} materials, scene '{scene.path}', post-processing enabled.");
        }

        public static void BuildMacForValidation()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = "/tmp/COMP4122-URP-Validation.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.InvalidOperationException(
                    $"Mac validation build failed with {report.summary.totalErrors} errors.");
            }

            Debug.Log($"Mac validation build passed: {report.summary.totalSize} bytes.");
        }

        private static void EnsureSettingsFolder()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }
        }

        private static UniversalRenderPipelineAsset CreateOrUpdatePipelineAssets()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "Tomato Universal Renderer";
                rendererData.renderingMode = RenderingMode.Forward;
                rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
                ResourceReloader.ReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            var pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipelineAsset == null)
            {
                pipelineAsset = UniversalRenderPipelineAsset.Create(rendererData);
                pipelineAsset.name = "Tomato Universal Render Pipeline";
                AssetDatabase.CreateAsset(pipelineAsset, PipelinePath);
            }

            pipelineAsset.supportsHDR = true;
            pipelineAsset.supportsCameraDepthTexture = true;
            pipelineAsset.msaaSampleCount = 4;
            pipelineAsset.renderScale = 1f;
            pipelineAsset.maxAdditionalLightsCount = 4;
            pipelineAsset.shadowDistance = 40f;
            pipelineAsset.shadowCascadeCount = 2;
            pipelineAsset.useSRPBatcher = true;
            pipelineAsset.supportsDynamicBatching = true;

            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(pipelineAsset);
            return pipelineAsset;
        }

        private static void AssignPipelineToProject(UniversalRenderPipelineAsset pipelineAsset)
        {
            GraphicsSettings.defaultRenderPipeline = pipelineAsset;

            var activeQualityLevel = QualitySettings.GetQualityLevel();
            for (var index = 0; index < QualitySettings.names.Length; index++)
            {
                QualitySettings.SetQualityLevel(index, false);
                QualitySettings.renderPipeline = null;
            }
            QualitySettings.SetQualityLevel(activeQualityLevel, false);
        }

        private static void UpgradeMaterials()
        {
            var upgraders = MaterialUpgrader.FetchAllUpgradersForPipeline(typeof(UniversalRenderPipelineAsset));
            MaterialUpgrader.UpgradeProjectFolder(
                upgraders,
                "Upgrading project materials to URP",
                MaterialUpgrader.UpgradeFlags.LogMessageWhenNoUpgraderFound);

            UpgradeLegacyFoodMaterials();
        }

        private static void UpgradeLegacyFoodMaterials()
        {
            const string foodMaterialFolder = "Assets/Layer Lab/3D Props-AdorableFoods/Materials";
            var urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLitShader == null)
            {
                throw new System.InvalidOperationException("URP/Lit shader is unavailable.");
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { foodMaterialFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == urpLitShader)
                {
                    continue;
                }

                var texture = ReadSavedTexture(material, "_MainTex");
                var color = ReadSavedColor(material, "_Color", Color.white);

                material.shader = urpLitShader;
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Metallic", 0f);
                material.SetFloat("_Smoothness", 0.25f);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
        }

        private static Texture ReadSavedTexture(Material material, string propertyName)
        {
            var entries = new SerializedObject(material).FindProperty("m_SavedProperties.m_TexEnvs");
            for (var index = 0; entries != null && index < entries.arraySize; index++)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("first").stringValue == propertyName)
                {
                    return entry.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                }
            }
            return null;
        }

        private static Color ReadSavedColor(Material material, string propertyName, Color fallback)
        {
            var entries = new SerializedObject(material).FindProperty("m_SavedProperties.m_Colors");
            for (var index = 0; entries != null && index < entries.arraySize; index++)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("first").stringValue == propertyName)
                {
                    return entry.FindPropertyRelative("second").colorValue;
                }
            }
            return fallback;
        }

        private static void ConfigureMainScene()
        {
            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var profile = CreateOrUpdateVolumeProfile();

            var volumeObject = GameObject.Find("Global Post-processing Volume");
            if (volumeObject == null)
            {
                volumeObject = new GameObject("Global Post-processing Volume");
            }

            var volume = volumeObject.GetComponent<Volume>() ?? volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;

            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Tomato Post Processing";
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            profile.components.RemoveAll(component => component == null);

            var tonemapping = GetOrAdd<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var colorAdjustments = GetOrAdd<ColorAdjustments>(profile);
            colorAdjustments.contrast.Override(10f);
            colorAdjustments.saturation.Override(5f);

            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.15f);
            bloom.scatter.Override(0.7f);
            bloom.highQualityFiltering.Override(false);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.1f);
            vignette.smoothness.Override(0.4f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existingComponent))
            {
                return existingComponent;
            }

            var component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
