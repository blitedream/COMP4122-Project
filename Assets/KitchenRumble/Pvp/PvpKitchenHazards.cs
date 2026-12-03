using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float FloodSpreadSeconds = 5f;
        const float FloodRiseSeconds = 10f;
        float floodExtent;
        float floodWaistDepth;
        const float BinRadius = 3.8f;
        KitchenEventKind activeHazard;
        Bounds kitchenFloor;
        Vector3 spillEdge, spillCenter, spillDirection;
        Transform eventFridge;
        FridgeDoors fridgeDoors;
        KitchenHazardArt hazardArt;

        internal static Bounds FindKitchenFloor(Vector3 tableCenter)
        {
            Bounds kitchenFloor = default;
            bool found = false;
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                for (var parent = renderer.transform; parent != null; parent = parent.parent)
                {
                    if (!parent.name.StartsWith("floor_kitchen", System.StringComparison.OrdinalIgnoreCase)) continue;
                    if (!found) kitchenFloor = renderer.bounds;
                    else kitchenFloor.Encapsulate(renderer.bounds);
                    found = true;
                    break;
                }
            }
            return found ? kitchenFloor : new Bounds(tableCenter - Vector3.up * 1.6f, new Vector3(15f, .03f, 15f));
        }

        void LocateHazards()
        {
            if (kitchenFloor.size.x > 0f) return;
            kitchenFloor = FindKitchenFloor(tableCenter);
            eventFridge = FindNamed("fridge_A");
            foreach (var doorController in FindObjectsByType<FridgeDoors>(FindObjectsSortMode.None))
            {
                if (!doorController.isActiveAndEnabled) continue;
                fridgeDoors = doorController;
                break;
            }
            Vector3 basin = sink != null ? sink.BowlPoint : stationSpots[3];
            spillDirection = Vector3.ProjectOnPlane(tableCenter - basin, Vector3.up).normalized;
            if (spillDirection.sqrMagnitude < .01f) spillDirection = Vector3.forward;
            spillEdge = basin + spillDirection * .55f;
            if (sink != null) spillEdge.y = Mathf.Min(sink.Box.max.y, sink.BasinPoint.y + .25f);
            spillCenter = spillEdge + spillDirection * 1.45f;
            spillCenter.y = kitchenFloor.max.y + .025f;
            var farthest = new Vector2(Mathf.Abs(spillCenter.x-kitchenFloor.center.x)+kitchenFloor.extents.x,
                Mathf.Abs(spillCenter.z-kitchenFloor.center.z)+kitchenFloor.extents.z);
            floodExtent = farthest.magnitude + .25f;
            // The ingredient bodies hover. Their collider centres are at different heights above their pivots.
            float totalWaistHeight = 0f;
            int bodyCount = 0;
            foreach (var motor in motors)
            {
                if (motor == null || !motor.TryGetComponent<BoxCollider>(out var body)) continue;
                totalWaistHeight += motor.hoverHeight + body.center.y;
                bodyCount++;
            }
            floodWaistDepth = bodyCount > 0 ? totalWaistHeight / bodyCount : .8f;
        }

        void ApplyKitchenHazards(KitchenEventKind kind)
        {
            if (kind != activeHazard)
            {
                ClearKitchenHazards();
                if (kind != KitchenEventKind.None)
                {
                    LocateHazards();
                    activeHazard = kind;
                    if (kind == KitchenEventKind.Ice && fridgeDoors != null) fridgeDoors.SetFrozen(true);
                    if (kind != KitchenEventKind.HauntedBin && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        var root = new GameObject(kind + " kitchen effects");
                        // KitchenAudio positions the session's transform at sound sources. Static
                        // effects belong to the scene; only explicit followers move with a prop.
                        hazardArt = root.AddComponent<KitchenHazardArt>();
                        hazardArt.Build(kind, kitchenFloor, spillEdge, spillCenter, .35f,
                            fryingPan, stationSpots[1], eventFridge, motors);
                    }
                }
            }
            if (activeHazard == KitchenEventKind.None) return;
            float floodRadius = 0f;
            if (kind == KitchenEventKind.Flood)
            {
                float age = (float)KitchenEventAge;
                floodRadius = Mathf.Lerp(.35f, floodExtent, age / FloodSpreadSeconds);
                float depth = Mathf.SmoothStep(.018f, floodWaistDepth, (age - FloodSpreadSeconds) / FloodRiseSeconds);
                if (hazardArt != null) hazardArt.SetFloodSurface(spillCenter, floodRadius, kitchenFloor.max.y + depth);
            }
            if (sink != null) sink.SetFrozen(kind == KitchenEventKind.Ice);

            for (int i = 0; i < motors.Length; i++)
            {
                var motor = motors[i];
                if (motor == null || !session.State.IsParticipant(i)) continue;
                var players = net.IsServer ? session.Rules.Players : world?.players;
                if (players == null || players[i].respawnAt > 0 || players[i].carriedBy >= 0)
                {
                    ResetKitchenMotion(motor);
                    continue;
                }

                Vector3 p = motor.transform.position;
                bool atFloor = p.y >= kitchenFloor.max.y - .3f && p.y < kitchenFloor.max.y + motor.hoverHeight + .55f;
                motor.LowGravity = kind == KitchenEventKind.LowGravity;
                motor.OnIce = kind == KitchenEventKind.Ice && atFloor;
                Vector3 current = Vector3.zero;
                if (kind == KitchenEventKind.Flood && atFloor)
                {
                    float distance = Vector3.ProjectOnPlane(p - spillCenter, Vector3.up).magnitude;
                    float currentSpeed = Mathf.Lerp(2.1f, .65f, Mathf.Clamp01(distance / 7f));
                    Vector3 outward = Vector3.ProjectOnPlane(p - spillCenter, Vector3.up).normalized;
                    current = Vector3.Slerp(spillDirection, outward, Mathf.Clamp01(distance/3f))*currentSpeed*Mathf.Clamp01((floodRadius-distance)/.5f);
                }
                motor.KitchenCurrent = current;
            }
        }

        void FixedUpdate()
        {
            if ((activeHazard != KitchenEventKind.LowGravity && activeHazard != KitchenEventKind.HauntedBin) ||
                net == null || !net.IsServer || session.Rules == null || session.Rules.MatchOver) return;
            foreach (var pair in groundBodies)
            {
                var body = pair.Value;
                if (body == null || body.isKinematic || !session.Rules.Foods.TryGetValue(pair.Key, out var food) || food.location != Location.Ground) continue;
                if (activeHazard == KitchenEventKind.LowGravity)
                {
                    if (body.useGravity)
                    {
                        float scale = ThirdPersonController.LowGravityScale(body.linearVelocity.y);
                        body.AddForce(Physics.gravity * (scale - 1f), ForceMode.Acceleration);
                    }
                    continue;
                }
                var bin = NearestBin(body.position,false);
                if (bin == null || !bin.frame.active) continue;
                var binMouth = bin.mouth;
                Vector3 mouth = new Vector3(binMouth.center.x, binMouth.max.y + .2f, binMouth.center.z);
                Vector3 pull = mouth - body.position;
                float radius = Vector3.ProjectOnPlane(pull, Vector3.up).magnitude;
                if (radius >= BinRadius || Mathf.Abs(pull.y) > 3.2f) continue;
                if ((binMouth.ClosestPoint(body.position) - body.position).sqrMagnitude < .09f)
                {
                    session.Rules.LoseFood(pair.Key);
                    continue;
                }
                Vector3 desiredVelocity = pull.normalized * Mathf.Lerp(5.6f, 1f, radius / BinRadius);
                body.AddForce(Vector3.ClampMagnitude((desiredVelocity - body.linearVelocity) * 5f - Physics.gravity, 24f), ForceMode.Acceleration);
            }
        }

        static void ResetKitchenMotion(ThirdPersonController motor)
        {
            motor.LowGravity = false;
            motor.OnIce = false;
            motor.KitchenCurrent = Vector3.zero;
        }

        void ClearKitchenHazards()
        {
            activeHazard = KitchenEventKind.None;
            if (sink != null) sink.SetFrozen(false);
            if (fridgeDoors != null) fridgeDoors.SetFrozen(false);
            if (hazardArt != null)
            {
                hazardArt.gameObject.SetActive(false);
                Destroy(hazardArt.gameObject);
                hazardArt = null;
            }
            foreach (var motor in motors) if (motor != null) ResetKitchenMotion(motor);
        }
    }
}
