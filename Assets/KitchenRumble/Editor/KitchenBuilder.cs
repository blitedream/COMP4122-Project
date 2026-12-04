using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace KitchenRumble.Editor
{
    public static class KitchenBuilder
    {
        public const string ScenePath = "Assets/KitchenRumble/1.unity";
        [MenuItem("Meat Your Maker/Open Demo")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }
        [MenuItem("Meat Your Maker/Build Windows Demo")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSavedScene();
        }
        public static void PrepareAssets() {
            System.IO.Directory.CreateDirectory("Assets/KitchenRumble/Pvp/Resources");
            const string path="Assets/KitchenRumble/Pvp/Resources/PvpAssets.asset";
            var a=AssetDatabase.LoadAssetAtPath<KitchenRumble.Pvp.PvpAssets>(path);
            if(a==null){a=ScriptableObject.CreateInstance<KitchenRumble.Pvp.PvpAssets>();AssetDatabase.CreateAsset(a,path);}
            string root="Assets/KayKit/RestaurantBits/FBX/";
            string[] names={"food_ingredient_bun","food_ingredient_burger_uncooked","food_ingredient_cheese_slice","food_ingredient_tomato_slice"};
            a.food=new GameObject[4];for(int i=0;i<4;i++)a.food[i]=AssetDatabase.LoadAssetAtPath<GameObject>(root+names[i]+".fbx");
            string[] characterNames={"food_ingredient_bun","food_ingredient_burger_cooked","food_ingredient_cheese","food_ingredient_tomato"};
            a.characters=new GameObject[4];for(int i=0;i<4;i++)a.characters[i]=AssetDatabase.LoadAssetAtPath<GameObject>(root+characterNames[i]+".fbx");
            a.cookedPatty=AssetDatabase.LoadAssetAtPath<GameObject>(root+"food_ingredient_burger_cooked.fbx");
            a.bunBottom=AssetDatabase.LoadAssetAtPath<GameObject>(root+"food_ingredient_bun_bottom.fbx");
            a.bunTop=AssetDatabase.LoadAssetAtPath<GameObject>(root+"food_ingredient_bun_top.fbx");
            a.oven=AssetDatabase.LoadAssetAtPath<GameObject>(root+"oven.fbx");a.pan=AssetDatabase.LoadAssetAtPath<GameObject>(root+"pan_B.fbx");
            EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
        }
        public static void BuildSavedScene()
        {
            PrepareAssets();
            if (!System.IO.File.Exists(ScenePath)) throw new System.IO.FileNotFoundException("PVP handoff scene missing", ScenePath);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = "Builds/MeatYourMaker/MeatYourMaker.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("PVP build failed: " + report.summary.result);
            Debug.Log("[PVP] Saved handoff scene build succeeded.");
        }
    }
}
