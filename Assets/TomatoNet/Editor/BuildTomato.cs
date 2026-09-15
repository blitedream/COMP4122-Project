using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace TomatoNet.Editor
{
    public static class BuildTomato
    {
        public const string ScenePath="Assets/Scenes/TomatoMultiplayer.unity";
        public static void Inspect()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var session=Object.FindObjectOfType<KitchenSession>();
            Debug.Log("[Inspect] camera="+Camera.main.transform.position+" rotation="+Camera.main.transform.eulerAngles+" spawn="+session.spawnOrigin);
            foreach(var c in Object.FindObjectsOfType<Collider>())
                if(Vector3.Distance(c.bounds.ClosestPoint(session.spawnOrigin),session.spawnOrigin)<15)
                    Debug.Log("[Inspect] collider="+c.name+" bounds="+c.bounds+" scale="+c.transform.lossyScale);
        }
        [MenuItem("Tomato Multiplayer/Open Scene")]
        public static void Open() { if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }
        [MenuItem("Tomato Multiplayer/Build Windows")]
        public static void Build()
        {
            if(!System.IO.File.Exists(ScenePath)) Setup();
            var scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find("Demo Fridge Fill")==null)
            {
                var fill=new GameObject("Demo Fridge Fill").AddComponent<Light>();
                fill.type=LightType.Point;fill.range=45;fill.intensity=2;
                fill.transform.position=new Vector3(33,25,-39);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.55f,.57f,.6f);
                Camera.main.transform.position=new Vector3(34,26,-18);
                Camera.main.transform.LookAt(new Vector3(34,18,-38));
                EditorSceneManager.SaveScene(scene);
            }
            PlayerSettings.productName="Tomato Kitchen LAN";
            PlayerSettings.runInBackground=true;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.resizableWindow=true;
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=new[]{ScenePath}, target=BuildTarget.StandaloneWindows64, locationPathName="Builds/TomatoMultiplayer/TomatoMultiplayer.exe", options=BuildOptions.Development });
            if(result.summary.result!=BuildResult.Succeeded) throw new System.Exception("Build failed: "+result.summary.result);
            Debug.Log("[TomatoBuild] SUCCESS");
        }
        static void Setup()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            var player=Object.FindObjectOfType<RollingPlayerController>();
            if(player==null) throw new System.Exception("Original scene has no rolling tomato");
            var original=player.gameObject;
            var spawn=original.transform.position;
            Debug.Log("[TomatoBuild] original="+original.name+" spawn="+spawn+" scale="+original.transform.lossyScale);
            original.transform.SetParent(null,true);
            var config=new SerializedObject(player);config.FindProperty("cameraTransform").objectReferenceValue=null;config.ApplyModifiedPropertiesWithoutUndo();
            original.AddComponent<NetworkObject>();
            original.AddComponent<NetworkTransform>();
            original.AddComponent<NetworkRigidbody>();
            original.AddComponent<TomatoPlayer>();
            var prefab=PrefabUtility.SaveAsPrefabAsset(original,"Assets/TomatoNet/NetworkTomato.prefab");
            Object.DestroyImmediate(original);
            var go=new GameObject("NetworkManager");
            var transport=go.AddComponent<UnityTransport>();
            var manager=go.AddComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport=transport;
            manager.NetworkConfig.PlayerPrefab=prefab;
            manager.NetworkConfig.ConnectionApproval=true;
            var session=go.AddComponent<KitchenSession>();session.spawnOrigin=spawn;
            session.spawnSpacing=5;
            var world=new GameObject("KitchenWorldState");world.AddComponent<NetworkObject>();world.AddComponent<KitchenWorldSync>();
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            AssetDatabase.SaveAssets();
        }
    }
}
