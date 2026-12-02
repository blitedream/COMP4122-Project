using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        sealed class WeaponMount
        {
            public SideKnife pivot;
            public Quaternion spatulaRotation, bladeRotation;
            public Vector3 gripScale;
            public Renderer[] originalBlade;
            public readonly GameObject[] models = new GameObject[PvpWeaponCatalog.Count];

            // All four skins trace the original blade throughout the same swing, including mid-turn swaps.
            public bool Touches(Bounds body)
            {
                foreach (var part in originalBlade)
                {
                    var box = part.localBounds;
                    var matrix = part.transform.localToWorldMatrix;
                    Vector3 e = box.extents;
                    var extent = new Vector3(
                        Mathf.Abs(matrix.m00)*e.x + Mathf.Abs(matrix.m01)*e.y + Mathf.Abs(matrix.m02)*e.z,
                        Mathf.Abs(matrix.m10)*e.x + Mathf.Abs(matrix.m11)*e.y + Mathf.Abs(matrix.m12)*e.z,
                        Mathf.Abs(matrix.m20)*e.x + Mathf.Abs(matrix.m21)*e.y + Mathf.Abs(matrix.m22)*e.z);
                    var hit = new Bounds(matrix.MultiplyPoint3x4(box.center), 2f * extent);
                    hit.Expand(.12f);
                    if (hit.Intersects(body)) return true;
                }
                return false;
            }

            public void Equip(int weapon)
            {
                if (weapon == 0 || models[weapon] != null) return;
                var model = PvpWeaponCatalog.CreateModel(weapon, pivot.transform);
                if (model == null) return;
                model.transform.localRotation = weapon == 1 ? spatulaRotation : bladeRotation;
                model.transform.localScale = gripScale;
                models[weapon] = model;
            }

            public void Show(int weapon, bool visible)
            {
                bool knifeVisible = weapon == 0 && visible;
                foreach (var renderer in originalBlade)
                    if (renderer.enabled != knifeVisible) renderer.enabled = knifeVisible;
                for (int id = 1; id < models.Length; id++)
                {
                    bool show = visible && weapon == id;
                    if (models[id] != null && models[id].activeSelf != show) models[id].SetActive(show);
                }
            }
        }

        int selectedWeapon;
        readonly int[] equippedWeapons = new int[4];
        readonly WeaponMount[][] weaponMounts = new WeaponMount[4][];

        void PrepareWeapons(int slot)
        {
            var actor = motors[slot].transform;
            var pivots = actor.GetComponentsInChildren<SideKnife>(true);
            var mounts = new WeaponMount[pivots.Length];
            weaponMounts[slot] = mounts;
            for (int i = 0; i < pivots.Length; i++)
            {
                var pivot = pivots[i];
                var localFromWorld = Quaternion.Inverse(pivot.transform.rotation);
                var scale = pivot.transform.lossyScale;
                var mount = new WeaponMount
                {
                    pivot = pivot,
                    originalBlade = pivot.GetComponentsInChildren<Renderer>(true),
                    spatulaRotation = localFromWorld * Quaternion.LookRotation(actor.up, actor.right),
                    bladeRotation = localFromWorld * Quaternion.LookRotation(-actor.right, actor.up),
                    gripScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)
                };
                mounts[i] = mount;
            }

            int seat = System.Array.IndexOf(session.State.roles, slot);
            int initial = seat >= 0 ? session.WeaponOf(session.State.clients[seat]) : 0;
            if (slot == local) selectedWeapon = initial;
            SetWeapon(slot, initial);
        }

        void DrawWeapon(int slot, bool visible)
        {
            foreach (var mount in weaponMounts[slot]) mount.Show(equippedWeapons[slot], visible);
        }

        void SetWeapon(int slot, int weapon)
        {
            if (!PvpWeaponCatalog.IsValid(weapon) || equippedWeapons[slot] == weapon || weaponMounts[slot] == null) return;
            equippedWeapons[slot] = weapon;
            foreach (var mount in weaponMounts[slot])
            {
                mount.Equip(weapon);
                mount.Show(weapon, true);
            }
            if (net.IsServer) feedback[slot] = PvpWeaponCatalog.Name(weapon) + " equipped";
        }
    }
}
