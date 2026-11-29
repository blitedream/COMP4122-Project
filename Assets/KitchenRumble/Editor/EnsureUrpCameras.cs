using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KitchenRumble.Editor
{
    [InitializeOnLoad]
    static class EnsureUrpCameras
    {
        static EnsureUrpCameras()
        {
            EditorApplication.delayCall += Apply;
        }

        static void Apply()
        {
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera.GetComponent<UniversalAdditionalCameraData>() != null)
                    continue;

                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                EditorUtility.SetDirty(camera.gameObject);
            }
        }
    }
}
