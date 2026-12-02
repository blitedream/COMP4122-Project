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
            public float knifePeriod;
            public readonly Renderer[][] renderers = new Renderer[PvpWeaponCatalog.Count][];
            public readonly GameObject[] models = new GameObject[PvpWeaponCatalog.Count];

            public Renderer[] ActiveRenderers(int weapon) => renderers[weapon] ?? System.Array.Empty<Renderer>();

            public void Equip(int weapon)
            {
                if (weapon == 0 || models[weapon] != null) return;
                var model = PvpWeaponCatalog.CreateModel(weapon, pivot.transform);
                if (model == null) return;
                model.transform.localRotation = weapon == 1 ? spatulaRotation : bladeRotation;
                model.transform.localScale = gripScale;
                models[weapon] = model;
                renderers[weapon] = model.GetComponentsInChildren<Renderer>(true);
            }

            public void Show(int weapon, bool visible)
            {
                bool knifeVisible = weapon == 0 && visible;
                foreach (var renderer in renderers[0])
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
                    knifePeriod = pivot.secondsPerTurn,
                    spatulaRotation = localFromWorld * Quaternion.LookRotation(actor.up, actor.right),
                    bladeRotation = localFromWorld * Quaternion.LookRotation(-actor.right, actor.up),
                    gripScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)
                };
                mount.renderers[0] = pivot.GetComponentsInChildren<Renderer>(true);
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
            contacts[slot].Clear();
            foreach (var mount in weaponMounts[slot])
            {
                mount.Equip(weapon);
                mount.Show(weapon, true);
                mount.pivot.secondsPerTurn = weapon == 1 ? Mathf.Max(.32f, mount.knifePeriod * 1.6f) : mount.knifePeriod;
            }
            if (net.IsServer) feedback[slot] = PvpWeaponCatalog.Name(weapon) + " equipped";
        }
    }
}
