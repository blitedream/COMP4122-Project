using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        sealed class WeaponMount
        {
            public SideKnife pivot;
            public float knifePeriod;
            public Renderer[] knifeVisuals, spatulaVisuals;
            public GameObject spatula;

            public Renderer[] ActiveRenderers(int weapon) => weapon == 1 ? spatulaVisuals : knifeVisuals;
        }

        int selectedWeapon;
        readonly int[] equippedWeapons = new int[4];
        readonly WeaponMount[][] weaponMounts = new WeaponMount[4][];

        void PrepareWeapons(int slot)
        {
            var pivots = motors[slot].GetComponentsInChildren<SideKnife>(true);
            var mounts = new WeaponMount[pivots.Length];
            weaponMounts[slot] = mounts;
            for (int i = 0; i < pivots.Length; i++)
            {
                var pivot = pivots[i];
                var mount = new WeaponMount
                {
                    pivot = pivot,
                    knifePeriod = pivot.secondsPerTurn,
                    knifeVisuals = pivot.GetComponentsInChildren<Renderer>()
                };
                mounts[i] = mount;
                var spatula = new GameObject("Slotted turner");
                spatula.transform.SetPositionAndRotation(pivot.transform.position, motors[slot].transform.rotation);
                spatula.transform.SetParent(pivot.transform, true);
                var grip = new Color(.14f, .25f, .24f);
                var steel = new Color(.71f, .81f, .83f);
                UtensilPart(spatula.transform, "Grip", .12f, .075f, .34f, 0, .11f, grip);
                UtensilPart(spatula.transform, "Stem", .06f, .045f, .43f, 0, .46f, steel);
                UtensilPart(spatula.transform, "Heel", .32f, .052f, .1f, 0, .69f, steel);
                for (int rib = -1; rib <= 1; rib++)
                    UtensilPart(spatula.transform, "Blade rib", .07f, .047f, .24f, rib * .125f, .83f, steel);
                UtensilPart(spatula.transform, "Edge", .33f, .044f, .07f, 0, .97f, steel);
                mount.spatula = spatula;
                mount.spatulaVisuals = spatula.GetComponentsInChildren<Renderer>();
                spatula.SetActive(false);
            }
        }

        static void UtensilPart(Transform parent, string name, float width, float thickness, float length,
                                float x, float z, Color color)
        {
            var piece = Shape(PrimitiveType.Cube, parent, new Vector3(width, thickness, length), color);
            piece.name = name;
            piece.transform.localPosition = new Vector3(x, 0, z);
        }

        void DrawWeapon(int slot, bool visible)
        {
            foreach (var mount in weaponMounts[slot])
            {
                bool showKnife = visible && equippedWeapons[slot] == 0;
                foreach (var renderer in mount.knifeVisuals)
                    if (renderer.enabled != showKnife) renderer.enabled = showKnife;
                bool showSpatula = visible && equippedWeapons[slot] == 1;
                if (mount.spatula.activeSelf != showSpatula) mount.spatula.SetActive(showSpatula);
            }
        }

        void SetWeapon(int slot, int weapon)
        {
            if (equippedWeapons[slot] == weapon || weaponMounts[slot] == null) return;
            equippedWeapons[slot] = weapon;
            contacts[slot].Clear();
            foreach (var mount in weaponMounts[slot])
            {
                mount.spatula.SetActive(weapon == 1);
                mount.pivot.secondsPerTurn = weapon == 1 ? Mathf.Max(.32f, mount.knifePeriod * 1.6f) : mount.knifePeriod;
            }
            if (net.IsServer) feedback[slot] = weapon == 1 ? "Spatula equipped" : "Knife equipped";
        }
    }
}
