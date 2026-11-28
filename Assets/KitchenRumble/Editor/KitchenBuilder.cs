using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KitchenRumble.Editor
{
    public static class KitchenBuilder
    {
        const string ScenePath="Assets/KitchenRumble/KitchenRumble.unity";
        [MenuItem("Kitchen Rumble/Open Demo")]
        public static void Open()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!System.IO.File.Exists(ScenePath))Create();else EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }
        public static void Create()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/KitchenRumble/Food.mat");
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,"Assets/KitchenRumble/Food.mat");}
            material.shader=Shader.Find("KitchenRumble/Cel");EditorUtility.SetDirty(material);
            var ink=AssetDatabase.LoadAssetAtPath<Material>("Assets/KitchenRumble/Ink.mat");
            if(ink==null){ink=new Material(Shader.Find("KitchenRumble/Ink"));AssetDatabase.CreateAsset(ink,"Assets/KitchenRumble/Ink.mat");}
            var game=new GameObject("Kitchen Rumble").AddComponent<KitchenGame>();game.modelMaterial=material;game.outlineMaterial=ink;
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
        }
        [MenuItem("Kitchen Rumble/Build Windows Demo")]
        public static void Build()
        {
            Create();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{ScenePath},locationPathName="Builds/KitchenRumbleV3/KitchenRumble.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Kitchen build failed");
            Debug.Log("[Kitchen] BUILD SUCCEEDED");
        }
    }
}
