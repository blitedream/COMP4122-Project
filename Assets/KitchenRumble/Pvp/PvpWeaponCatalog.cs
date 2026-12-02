using UnityEngine;

namespace KitchenRumble.Pvp
{
    public static class PvpWeaponCatalog
    {
        static readonly string[] Names = { "Knife", "Spatula", "Divine Slasher", "Wraith Kunai" };
        public static int Count => Names.Length;
        public static bool IsValid(int id) => id >= 0 && id < Count;
        public static string Name(int id) => Names[IsValid(id) ? id : 0];

        // All presentation models have the grip at the origin and the tip along local X.
        public static GameObject CreateModel(int id, Transform parent)
        {
            if (!IsValid(id)) return null;
            if (id == 1) return MakeSpatula(parent);
            GameObject source = id == 0 ? Resources.Load<SaladTutorialAssets>("SaladTutorialAssets")?.knife
                : Resources.Load<GameObject>(id == 2 ? "Weapons/DivineSlasher" : "Weapons/WraithKunai");
            if (source == null)
            {
                Debug.LogError("Missing weapon model: " + Name(id));
                return null;
            }
            var grip = new GameObject(Name(id));
            grip.transform.SetParent(parent, false);
            var model = PvpAssets.InstantiateVisual(source, grip.transform);
            if (id == 3) model.transform.localScale *= .8f;
            if (id == 0)
            {
                model.transform.localRotation = Quaternion.AngleAxis(-90f, Vector3.forward) * model.transform.localRotation;
            }
            return grip;
        }

        static GameObject MakeSpatula(Transform parent)
        {
            var grip = new GameObject("Slotted turner");
            grip.transform.SetParent(parent, false);
            var metal = new Color(.71f, .81f, .83f);
            var surface = Resources.Load<Material>("ServingPlate");
            var properties = new MaterialPropertyBlock();
            void Part(string name, float length, float width, float depth, float x, float y, Color tint)
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = name;
                var collider = piece.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                piece.transform.SetParent(grip.transform, false);
                piece.transform.localPosition = new Vector3(x, y, 0);
                piece.transform.localScale = new Vector3(length, width, depth);
                var renderer = piece.GetComponent<Renderer>();
                renderer.sharedMaterial = surface;
                properties.SetColor("_BaseColor", tint);
                renderer.SetPropertyBlock(properties);
            }
            Part("Grip", .34f, .12f, .075f, .11f, 0, new Color(.14f, .25f, .24f));
            Part("Stem", .43f, .06f, .045f, .46f, 0, metal);
            Part("Heel", .10f, .32f, .052f, .69f, 0, metal);
            for (int rib = -1; rib <= 1; rib++) Part("Blade rib", .24f, .07f, .047f, .83f, rib * .125f, metal);
            Part("Edge", .07f, .33f, .044f, .97f, 0, metal);
            return grip;
        }
    }
}
