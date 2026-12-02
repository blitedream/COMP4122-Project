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
            public Transform inspectionArt;
            public int inspectionSkin = -1;
            public Vector3 inspectionCenter;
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

            public void Equip(int weapon, bool lag)
            {
                if (weapon == 0 || models[weapon] != null) return;
                var model = PvpWeaponCatalog.CreateModel(weapon, pivot.transform);
                if (model == null) return;
                var rotation = weapon == 1 ? spatulaRotation : bladeRotation;
                // The kitchen knives spin at 0.10s and 0.12s per turn. Keep that small lead on these blades.
                if (lag && weapon >= 2) rotation = Quaternion.AngleAxis(28f, Vector3.right) * rotation;
                model.transform.localRotation = rotation;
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
            weaponMounts[slot] = CreateWeaponMounts(motors[slot].transform);
            int seat = System.Array.IndexOf(session.State.roles, slot);
            int initial = seat >= 0 ? session.WeaponOf(session.State.clients[seat]) : 0;
            if (slot == local) selectedWeapon = initial;
            SetWeapon(slot, initial);
        }

        static WeaponMount[] CreateWeaponMounts(Transform actor)
        {
            var pivots = actor.GetComponentsInChildren<SideKnife>(true);
            var mounts = new WeaponMount[pivots.Length];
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

            return mounts;
        }

        void DrawWeapon(int slot, bool visible)
        {
            double start = net.IsServer ? inspectStarted[slot] : world.actors[slot].inspectStarted;
            float age = (float)(WeaponPresentationTime - start);
            bool swapping = start > 0 && !intro && !RoundOver;
            bool swapped = net.IsServer ? handsSwapped[slot] : world.actors[slot].handsSwapped;
            int skin = equippedWeapons[slot];
            var mounts = weaponMounts[slot];
            PresentMounts(mounts, skin, motors[slot].transform, visible, swapping, swapped, age);
        }

        static void PresentMounts(WeaponMount[] mounts, int skin, Transform actor, bool visible, bool swapping, bool swapped, float age)
        {
            for (int i = 0; i < mounts.Length; i++)
            {
                var mount = mounts[i];
                // Keep each displayed blade's identity when it changes hands, including during later swings.
                bool drawCopy = swapping || swapped || mount.inspectionArt != null && mount.inspectionSkin == skin;
                if (drawCopy && visible && !Application.isBatchMode)
                {
                    int opposite = mounts.Length == 2 ? 1-i : i;
                    var source = mounts[swapped ? opposite : i].pivot.transform;
                    var target = mounts[swapped ? i : opposite].pivot.transform;
                    PoseInspectedWeapon(mount, skin, actor, source, target, swapping ? age : 0);
                }
                else if (mount.inspectionArt != null && mount.inspectionArt.gameObject.activeSelf) mount.inspectionArt.gameObject.SetActive(false);
                mount.Show(skin, visible && (mount.inspectionArt == null || !mount.inspectionArt.gameObject.activeSelf));
            }
        }

        void SetWeapon(int slot, int weapon)
        {
            if (!PvpWeaponCatalog.IsValid(weapon) || equippedWeapons[slot] == weapon || weaponMounts[slot] == null) return;
            equippedWeapons[slot] = weapon;
            for (int hand = 0; hand < weaponMounts[slot].Length; hand++)
            {
                var mount = weaponMounts[slot][hand];
                mount.Equip(weapon, hand > 0);
                mount.Show(weapon, true);
            }
            if (net.IsServer) feedback[slot] = PvpWeaponCatalog.Name(weapon) + " equipped";
        }
    }
}
