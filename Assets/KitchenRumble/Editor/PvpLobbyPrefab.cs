using UnityEditor;
using UnityEngine;
using KitchenRumble.Pvp;

[InitializeOnLoad]
static class PvpLobbyPrefab
{
    const string Path = "Assets/KitchenRumble/Pvp/Resources/PvpLobby.prefab";
    static PvpLobbyPrefab() { EditorApplication.delayCall += EnsurePrefab; }

    [MenuItem("Meat Your Maker/Create Lobby Prefab")]
    static void EnsurePrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if (existing != null)
        {
            var contents = PrefabUtility.LoadPrefabContents(Path);
            var view = contents.GetComponent<PvpLobbyView>();
            view.logo.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KitchenRumble/Pvp/Resources/KitchenRumbleLogo.png");
            view.address.targetGraphic = view.address.GetComponent<UnityEngine.UI.Image>();
            if (contents.transform.Find("Lobby Background") == null)
            {
                var bg = new GameObject("Lobby Background", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                bg.transform.SetParent(contents.transform, false);
                bg.transform.SetAsFirstSibling();
                var rect = bg.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                bg.GetComponent<UnityEngine.UI.Image>().color = new Color(.08f,.13f,.12f,1);
            }
            PrefabUtility.SaveAsPrefabAsset(contents, Path);
            PrefabUtility.UnloadPrefabContents(contents);
            return;
        }
        var created = PvpLobbyView.Create();
        PrefabUtility.SaveAsPrefabAsset(created.gameObject, Path);
        Object.DestroyImmediate(created.gameObject);
    }
}

