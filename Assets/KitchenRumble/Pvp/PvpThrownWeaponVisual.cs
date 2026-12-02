using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        readonly GameObject[] flyingWeaponModels = new GameObject[4];
        readonly int[] flyingWeaponIds = new int[4];

        static Vector3 SampleThrowArc(Vector3 start, Vector3 end, float t)
        {
            t = Mathf.Clamp01(t);
            // Short ingredient bodies must remain hittable on the same floor at mid-range.
            float height = Mathf.Min(.16f, Vector3.Distance(start, end) * .25f);
            return Vector3.Lerp(start, end, t) + Vector3.up * (4f * t * (1f - t) * height);
        }

        void PresentWeaponThrows()
        {
            var frames = net.IsServer ? weaponThrows : world?.weaponThrows;
            double now = WeaponPresentationTime;
            for (int slot = 0; slot < flyingWeaponModels.Length; slot++)
            {
                var flight = frames != null && slot < frames.Length ? frames[slot] : default;
                float t = (float)((now - flight.startTime) / ThrowFlightTime);
                if (flight.serial == 0 || t < 0f || t >= 1f || knives[slot] == null || Binned(slot))
                {
                    var parked = flyingWeaponModels[slot];
                    if (parked != null && parked.activeSelf) parked.SetActive(false);
                    continue;
                }

                var model = GetFlyingWeapon(slot, flight.weapon);
                if (model == null) continue;
                var hand = knives[slot].transform;
                PoseFlyingWeapon(model, flight, t, hand, motors[slot].transform);
            }
        }

        static void PoseFlyingWeapon(GameObject model, WeaponThrowFrame flight, float t, Transform hand, Transform actor)
        {
            Vector3 position = t < ThrowOutFraction
                ? SampleThrowArc(flight.start, flight.end, t / ThrowOutFraction)
                : SampleThrowArc(flight.end, hand.position, (t - ThrowOutFraction) / (1f - ThrowOutFraction));
            Vector3 direction = flight.end - flight.start;
            if (direction.sqrMagnitude < .0001f) direction = actor.forward;
            var path = Quaternion.FromToRotation(Vector3.forward, direction.normalized);
            // Catalog weapons point along local X. Bank the broad face towards the chase camera.
            var blade = Quaternion.Euler(0f, -90f, 0f) * Quaternion.AngleAxis(32f, Vector3.right);
            Quaternion spin;
            switch (flight.weapon)
            {
                case 1: // A lazy turnover exposes the face of the spatula.
                    spin = Quaternion.Euler(360f * t, 0f, -320f * t);
                    break;
                case 2: // One sweeping rotation for the long blade.
                    spin = Quaternion.AngleAxis(-360f * t, Vector3.forward);
                    break;
                case 3: // The kunai leaves point first and rolls around its long axis.
                    spin = Quaternion.Euler(720f * t, 0f, 18f * Mathf.Sin(2f * Mathf.PI * t));
                    break;
                default:
                    spin = Quaternion.AngleAxis(-720f * t, Vector3.forward);
                    break;
            }
            model.transform.SetPositionAndRotation(position, path * blade * spin);
            if (!model.activeSelf) model.SetActive(true);
        }

        GameObject GetFlyingWeapon(int slot, int weapon)
        {
            var cached = flyingWeaponModels[slot];
            if (cached != null && flyingWeaponIds[slot] == weapon) return cached;
            if (cached != null)
            {
                cached.SetActive(false);
                Destroy(cached);
            }
            // This model lives in the scene. The session transform follows audio sources.
            var root = new GameObject("Thrown " + PvpWeaponCatalog.Name(weapon) + " P" + (slot + 1));
            var model = PvpWeaponCatalog.CreateModel(weapon, root.transform);
            if (model == null)
            {
                Destroy(root);
                flyingWeaponModels[slot] = null;
                return null;
            }
            if (PortraitBounds(model, out var bounds)) model.transform.position -= bounds.center;
            flyingWeaponIds[slot] = weapon;
            flyingWeaponModels[slot] = root;
            return root;
        }

        void ReleaseThrownWeaponVisuals()
        {
            for (int i = 0; i < flyingWeaponModels.Length; i++)
            {
                if (flyingWeaponModels[i] == null) continue;
                flyingWeaponModels[i].SetActive(false);
                Destroy(flyingWeaponModels[i]);
                flyingWeaponModels[i] = null;
            }
        }
    }
}
