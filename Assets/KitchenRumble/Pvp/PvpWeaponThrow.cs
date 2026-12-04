using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        // All skins use the same flight and swept volume, independent of their artwork.
        const float ThrowRange = 4.8f, ThrowRadius = .16f;
        const float ThrowFlightTime = .82f, ThrowOutFraction = .55f, ThrowInterval = 1.25f;
        const int ArcSteps = 8;

        [Serializable]
        public struct WeaponThrowFrame
        {
            public int serial, weapon;
            public Vector3 start, end;
            public double startTime;
        }

        readonly WeaponThrowFrame[] weaponThrows = new WeaponThrowFrame[4];
        readonly float[] throwProgress = new float[4];
        double WeaponPresentationTime => net.IsServer || world == null ? Time.timeAsDouble
            : world.time + (Time.timeAsDouble - snapshotReceivedAt);

        bool WeaponAway(int slot)
        {
            var frames = net.IsServer ? weaponThrows : world?.weaponThrows;
            return frames != null && frames[slot].serial != 0 && WeaponPresentationTime < frames[slot].startTime + ThrowFlightTime;
        }

        void StartWeaponThrow(int slot, float yaw)
        {
            var rules = session.Rules;
            double now = Time.timeAsDouble;
            var previous = weaponThrows[slot];
            if (intro || !session.State.IsParticipant(slot) || !rules.CanAttack(slot) || rules.IsStunned(slot, now)
                || rules.Players[slot].carriedBy >= 0 || (previous.serial != 0 && now < previous.startTime + ThrowInterval)) return;

            var start = motors[slot].GetComponent<BoxCollider>().bounds.center;
            var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 end = ThrowEndpoint(start, direction);
            weaponThrows[slot] = new WeaponThrowFrame
            {
                serial = previous.serial + 1, weapon = equippedWeapons[slot], start = start, end = end, startTime = now
            };
            throwProgress[slot] = 0f;
            contacts[slot].Clear();
        }

        Vector3 ThrowEndpoint(Vector3 start, Vector3 direction)
        {
            foreach (var collider in Physics.OverlapSphere(start, ThrowRadius, ~0, QueryTriggerInteraction.Ignore))
                if (StaticObstacle(collider)) return start;
            // Shortening the endpoint changes the arc. Recheck it against low shelves and counters.
            float range = ThrowRange;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var end = start + direction * range;
                var from = start;
                bool blocked = false;
                for (int i = 1; i <= ArcSteps; i++)
                {
                    var to = SampleThrowArc(start, end, i / (float)ArcSteps);
                    if (ObstructionDistance(from, to, out float distance))
                    {
                        var stop = from + (to - from).normalized * distance;
                        range = Mathf.Max(0f, Vector3.Dot(stop - start, direction) - .12f);
                        blocked = true;
                        break;
                    }
                    from = to;
                }
                if (!blocked) return end;
            }
            return start;
        }

        bool ObstructionDistance(Vector3 from, Vector3 to, out float distance)
        {
            Vector3 delta = to - from;
            distance = delta.magnitude;
            if (distance < .0001f) return false;
            bool blocked = false;
            foreach (var hit in Physics.SphereCastAll(from, ThrowRadius, delta / distance, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!StaticObstacle(hit.collider) || hit.distance > distance) continue;
                blocked = true;
                distance = hit.distance;
            }
            return blocked;
        }

        void AdvanceWeaponThrow(int slot)
        {
            var flight = weaponThrows[slot];
            if (flight.serial == 0 || throwProgress[slot] >= 1f) return;
            if (Binned(slot)) { throwProgress[slot] = 1f; return; }
            float until = Mathf.Clamp01((float)((Time.timeAsDouble - flight.startTime) / (ThrowFlightTime * ThrowOutFraction)));
            // Sweep every crossed segment, even when a frame takes longer than the whole outbound flight.
            while (throwProgress[slot] < until)
            {
                float t = throwProgress[slot];
                float next = Mathf.Min(until, (Mathf.FloorToInt(t * ArcSteps) + 1) / (float)ArcSteps);
                Vector3 from = SampleThrowArc(flight.start, flight.end, t);
                Vector3 to = SampleThrowArc(flight.start, flight.end, next);
                throwProgress[slot] = next;
                Vector3 delta = to - from;
                if (delta.sqrMagnitude < .0000001f) continue;
                bool wall = ObstructionDistance(from, to, out float nearest);
                int victim = -1;
                var ray = new Ray(from, delta.normalized);
                for (int other = 0; other < motors.Length; other++)
                {
                    if (other == slot || Binned(other)) continue;
                    var body = motors[other].GetComponent<BoxCollider>();
                    if (!body.enabled) continue;
                    var box = body.bounds;
                    box.Expand(ThrowRadius * 2f);
                    float enter = 0f;
                    if (!box.Contains(from) && !box.IntersectRay(ray, out enter)) continue;
                    if (enter >= nearest) continue;
                    victim = other;
                    nearest = enter;
                }
                if (victim >= 0)
                {
                    int food = session.Rules.RegisterWeaponHit(slot, victim, Time.timeAsDouble);
                    if (food >= 0) Drop(food, motors[victim].transform.position, flight.end - flight.start);
                    AudioConsumeHits(slot);
                }
                if (victim >= 0 || wall) throwProgress[slot] = 1f;
            }
        }
    }
}
