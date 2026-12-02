using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        // Offline lesson uses the match's meshes, contact volumes, timing and throw trajectory.
        internal sealed class TutorialWeapons
        {
            readonly PvpGame match;
            readonly Transform actor;
            readonly WeaponMount[] mounts;
            WeaponThrowFrame flight;
            GameObject projectile;
            float flightAge = -1f, inspectAge = -1f, cooldown;
            bool swapped, hitInFlight;
            public int Skin { get; private set; }
            public bool Away => flightAge >= 0;
            public bool Inspecting => inspectAge >= 0;
            public int Inspections { get; private set; }
            public int Throws { get; private set; }
            public SideKnife Blade => mounts[0].pivot;

            public TutorialWeapons(PvpGame match, Transform actor)
            {
                this.match = match;
                this.actor = actor;
                mounts = CreateWeaponMounts(actor);
            }

            public void Reset()
            {
                CancelInspect();
                swapped = false;
                flightAge = -1;
                cooldown = 0;
                if (projectile != null) projectile.SetActive(false);
                Equip(0);
                PresentMounts(mounts, Skin, actor, true, false, false, 0);
            }

            public bool Touches(Bounds body)
            {
                foreach (var mount in mounts) if (mount.Touches(body)) return true;
                return false;
            }

            public void Equip(int skin)
            {
                if (!PvpWeaponCatalog.IsValid(skin) || Away) return;
                CancelInspect();
                Skin = skin;
                for (int hand = 0; hand < mounts.Length; hand++) mounts[hand].Equip(skin, hand > 0);
            }

            void CancelInspect()
            {
                if (inspectAge >= InspectCatch) swapped = !swapped;
                inspectAge = -1;
            }

            public void Inspect()
            {
                if (Away || Inspecting || Blade.IsSpinning) return;
                inspectAge = 0f;
            }

            public void Throw(float yaw)
            {
                if (cooldown > 0f) return;
                CancelInspect();
                var start = actor.GetComponent<BoxCollider>().bounds.center;
                var direction = Quaternion.Euler(0,yaw,0)*Vector3.forward;
                flight = new WeaponThrowFrame { start=start, end=match.ThrowEndpoint(start,direction), weapon=Skin };
                projectile = match.GetFlyingWeapon(0,Skin);
                flightAge = 0;
                hitInFlight = false;
                cooldown = ThrowInterval;
            }

            public bool Advance(float dt, Bounds target, bool visible)
            {
                bool contacted = false;
                if (Blade.IsSpinning) CancelInspect();
                if (Inspecting)
                {
                    inspectAge += dt;
                    if (inspectAge >= InspectSeconds) { CancelInspect(); Inspections++; }
                }
                cooldown = Mathf.Max(0,cooldown-dt);
                if (Away)
                {
                    float before = flightAge / ThrowFlightTime;
                    flightAge += dt;
                    float t = Mathf.Min(1f,flightAge / ThrowFlightTime);
                    if (projectile != null) PoseFlyingWeapon(projectile, flight,t,Blade.transform,actor);
                    if (!hitInFlight && before < ThrowOutFraction)
                    {
                        var a = SampleThrowArc(flight.start,flight.end,before/ThrowOutFraction);
                        var b = SampleThrowArc(flight.start,flight.end,t/ThrowOutFraction);
                        target.Expand(ThrowRadius*2f);
                        var delta=b-a;
                        contacted=target.Contains(a) || delta.sqrMagnitude>.000001f && target.IntersectRay(new Ray(a,delta.normalized),out float enter) && enter<=delta.magnitude;
                        hitInFlight=contacted;
                    }
                    if (t >= 1f)
                    {
                        flightAge=-1f;
                        Throws++;
                        if (projectile != null) projectile.SetActive(false);
                    }
                }
                PresentMounts(mounts,Skin,actor,visible&&!Away,Inspecting,swapped,inspectAge);
                return contacted;
            }
        }
    }
}
