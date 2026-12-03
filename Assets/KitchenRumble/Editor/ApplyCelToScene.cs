using UnityEditor;
using UnityEngine;

namespace KitchenRumble.Editor
{
    [InitializeOnLoad]
    public static class ApplyCelToScene
    {
        static ApplyCelToScene()
        {
            EditorApplication.delayCall += ApplyOpenScene;
        }

        static void ApplyOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool("KitchenCelSceneApplied3", false))
                return;

            Shader shader = Shader.Find("KitchenRumble/Cel");
            Material fallback = AssetDatabase.LoadAssetAtPath<Material>("Assets/1.mat");
            if (shader == null || fallback == null)
                return;

            SessionState.SetBool("KitchenCelSceneApplied3", true);
            int swapped = 0;
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                        continue;
                    if (material.shader != null && (material.shader.name == "KitchenRumble/Ink" ||
                        material.shader.name == "KitchenRumble/Basin Water"))
                        continue;

                    string path = AssetDatabase.GetAssetPath(material);
                    if (string.IsNullOrEmpty(path) || path.StartsWith("Packages/"))
                    {
                        materials[i] = fallback;
                        changed = true;
                        continue;
                    }

                    if (material.shader == shader)
                        continue;

                    material.shader = shader;
                    EditorUtility.SetDirty(material);
                    swapped++;
                }

                if (!changed)
                    continue;

                renderer.sharedMaterials = materials;
                EditorUtility.SetDirty(renderer);
            }

            var tomato = GameObject.Find("Tomato");
            string tomatoShader = "missing";
            if (tomato != null)
            {
                var renderer = tomato.GetComponentInChildren<Renderer>();
                if (renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null)
                    tomatoShader = renderer.sharedMaterial.shader.name;
            }
            Debug.Log("[CEL] swapped " + swapped + " tomato=" + tomatoShader);
        }
    }
}
