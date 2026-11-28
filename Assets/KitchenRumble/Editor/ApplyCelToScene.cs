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
            if (SessionState.GetBool("KitchenCelSceneApplied2", false))
                return;

            Shader shader = Shader.Find("KitchenRumble/Cel");
            Material fallback = AssetDatabase.LoadAssetAtPath<Material>("Assets/1.mat");
            if (shader == null || fallback == null)
                return;

            SessionState.SetBool("KitchenCelSceneApplied2", true);
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                        continue;
                    if (material.shader != null && material.shader.name == "KitchenRumble/Ink")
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
                }

                if (!changed)
                    continue;

                renderer.sharedMaterials = materials;
                EditorUtility.SetDirty(renderer);
            }
        }
    }
}
