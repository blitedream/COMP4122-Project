using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed class PattyBrowning : MonoBehaviour
    {
        static readonly int Progress = Shader.PropertyToID("_CookProgress");
        MeshRenderer browned;
        Material finalMaterial;
        GameObject raw;
        MaterialPropertyBlock properties;
        bool finished;

        public void Show(GameObject cookedPrefab, float progress)
        {
            if (finished) return;
            if (browned == null)
            {
                var original = transform.Find("Food visual");
                raw = original.gameObject;
                // The team's two patty meshes share a silhouette but use different palette UVs.
                var cooked = PvpAssets.InstantiateVisual(cookedPrefab, transform);
                cooked.name = "Cooked visual";
                cooked.transform.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
                cooked.transform.localScale = original.localScale;
                browned = cooked.GetComponentInChildren<MeshRenderer>();
                finalMaterial = browned.sharedMaterial;
                if (progress < 1f) browned.sharedMaterial = Resources.Load<Material>("PattySear");
                properties = new MaterialPropertyBlock();
            }
            if (progress >= 1f)
            {
                raw.SetActive(false);
                Destroy(raw);
                browned.sharedMaterial = finalMaterial;
                browned.SetPropertyBlock(null);
                finished = true;
                return;
            }
            properties.SetFloat(Progress, progress);
            browned.SetPropertyBlock(properties);
        }
    }
}
