using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float InspectSeconds = 1.12f, InspectRelease = .13f, InspectCatch = .95f;
        readonly double[] inspectStarted = new double[4];

        readonly bool[] handsSwapped = new bool[4];

        void SettleInspection(int slot, bool cancel)
        {
            if (inspectStarted[slot] <= 0) return;
            double age = Time.timeAsDouble - inspectStarted[slot];
            if (!cancel && age < InspectSeconds) return;
            if (age >= InspectCatch) handsSwapped[slot] = !handsSwapped[slot];
            inspectStarted[slot] = 0;
        }

        void UpdateInspectionInput(int slot, InputFrame input)
        {
            if (input.attackPressed || input.attack || input.throwWeapon || input.interact || input.weapon != equippedWeapons[slot])
            {
                SettleInspection(slot, true);
                return;
            }
            if (!input.inspect) return;
            SettleInspection(slot, false);
            var rules = session.Rules;
            double now = Time.timeAsDouble;
            if (intro || !session.State.IsParticipant(slot) || !rules.CanAttack(slot)
                || rules.IsStunned(slot, now) || rules.Players[slot].carriedBy >= 0
                || WeaponAway(slot) || knives[slot].IsSpinning
                || inspectStarted[slot] > 0) return;
            inspectStarted[slot] = now;
        }

        // Mirror only the renderer geometry. The held blade still provides its ordinary combat bounds.
        static void PrepareInspectionArt(WeaponMount mount, int skin, Transform actor)
        {
            if (mount.inspectionArt != null)
            {
                if (mount.inspectionSkin == skin) return;
                mount.inspectionArt.gameObject.SetActive(false);
                Destroy(mount.inspectionArt.gameObject);
            }
            Transform hand = mount.pivot.transform;
            var parts = skin == 0 ? mount.originalBlade : mount.models[skin].GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds();
            bool found = false;
            foreach (var part in parts)
            {
                if (!part.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null) continue;
                if (!found) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                found = true;
            }
            if (!found) return;
            var art = new GameObject("Inspection " + PvpWeaponCatalog.Name(skin)).transform;
            art.SetParent(actor, false);
            art.SetPositionAndRotation(bounds.center, hand.rotation);
            var block = new MaterialPropertyBlock();
            foreach (var part in parts)
            {
                if (!part.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null) continue;
                var copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
                copy.layer = part.gameObject.layer;
                copy.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var renderer = copy.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = part.sharedMaterials;
                part.GetPropertyBlock(block);
                renderer.SetPropertyBlock(block);
                renderer.shadowCastingMode = part.shadowCastingMode;
                renderer.receiveShadows = part.receiveShadows;
                copy.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
                copy.transform.localScale = part.transform.lossyScale;
                copy.transform.SetParent(art, true);
            }
            mount.inspectionArt = art;
            mount.inspectionSkin = skin;
            mount.inspectionCenter = Quaternion.Inverse(hand.rotation) * (bounds.center - hand.position);
        }

        static void PoseInspectedWeapon(WeaponMount mount, int skin, Transform actor, Transform from, Transform to, float age)
        {
            if (skin != 0 && mount.models[skin] == null) return;
            PrepareInspectionArt(mount, skin, actor);
            var art = mount.inspectionArt;
            if (art == null) return;
            age = Mathf.Clamp(age, 0, InspectSeconds);
            float flight = Mathf.InverseLerp(InspectRelease, InspectCatch, age);
            float arc = 4f * flight * (1f - flight);
            float dip = age < InspectRelease ? Mathf.Sin(Mathf.PI * age / InspectRelease)
                : age > InspectCatch ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(InspectCatch, InspectSeconds, age)) : 0;
            float side = Vector3.Dot(from.position - actor.position, actor.right) < 0f ? -1f : 1f;
            // Separate the crossed arcs in both height and depth at their intersection.
            Quaternion grip = Quaternion.Slerp(from.rotation, to.rotation, flight);
            Vector3 rest = Vector3.Lerp(from.position, to.position, flight) + grip * mount.inspectionCenter;
            Vector3 position = rest + Vector3.up * ((.63f + side * .12f) * arc - .075f * dip)
                + actor.forward * (side * .22f * arc);
            Quaternion spin = Quaternion.AngleAxis(side * 360f * flight, actor.forward);
            art.SetPositionAndRotation(position, spin * grip);
            if (!art.gameObject.activeSelf) art.gameObject.SetActive(true);
        }
    }
}
