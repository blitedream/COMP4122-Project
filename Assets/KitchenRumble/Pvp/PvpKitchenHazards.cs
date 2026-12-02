using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float FloodRadius = 3.9f;
        const float FireRadius = 3.0f;
        const float BinRadius = 3.8f;
        KitchenEventKind activeHazard;
        Bounds kitchenFloor;
        Vector3 spillEdge, spillCenter, spillDirection;
        Transform eventFridge;
        KitchenHazardArt hazardArt;
        readonly float[] nextPanDrop = new float[4];

        void LocateHazards()
        {
            if (kitchenFloor.size.x > 0f) return;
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
            if (!found) kitchenFloor = new Bounds(tableCenter - Vector3.up * 1.6f, new Vector3(15f, .03f, 15f));
            eventFridge = FindNamed("fridge_A");
            Vector3 basin = sink != null ? sink.BowlPoint : stationSpots[3];
            spillDirection = Vector3.ProjectOnPlane(tableCenter - basin, Vector3.up).normalized;
            if (spillDirection.sqrMagnitude < .01f) spillDirection = Vector3.forward;
            spillEdge = basin + spillDirection * .55f;
            if (sink != null) spillEdge.y = Mathf.Min(sink.Box.max.y, sink.BasinPoint.y + .25f);
            spillCenter = spillEdge + spillDirection * 1.45f;
            spillCenter.y = kitchenFloor.max.y + .025f;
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
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        var root = new GameObject(kind + " kitchen effects");
                        // KitchenAudio positions the session's transform at sound sources. Static
                        // effects belong to the scene; only explicit followers move with a prop.
                        hazardArt = root.AddComponent<KitchenHazardArt>();
                        hazardArt.Build(kind, kitchenFloor, spillEdge, spillCenter, FloodRadius,
                            fryingPan, stationSpots[1], binMouth, eventFridge, motors);
                    }
                }
            }
            if (activeHazard == KitchenEventKind.None) return;

            Vector3 pan = fryingPan != null ? fryingPan.position : stationSpots[1];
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
                    current = spillDirection * (2.1f * Mathf.Clamp01((FloodRadius - distance) / .85f));
                }
                else if (kind == KitchenEventKind.HauntedBin && Mathf.Abs(p.y-binMouth.center.y) < 2.2f)
                {
                    Vector3 pull = Vector3.ProjectOnPlane(binMouth.center - p, Vector3.up);
                    current = pull.normalized * (2.5f * Mathf.Clamp01(1f - pull.magnitude / BinRadius));
                }
                else if (kind == KitchenEventKind.PanFire && Mathf.Abs(p.y-pan.y) < 3.9f)
                {
                    Vector3 away = Vector3.ProjectOnPlane(p - pan, Vector3.up);
                    float distance = away.magnitude;
                    if (distance < .01f) away = Vector3.ProjectOnPlane(tableCenter - pan, Vector3.up);
                    current = away.normalized * (6f * Mathf.Clamp01(1f-distance/FireRadius));
                    if (net.IsServer && distance < 1.8f && Time.time >= nextPanDrop[i] && players[i].held >= 0)
                    {
                        int food = session.Rules.DropHeld(i);
                        if (food >= 0)
                        {
                            Drop(food, p, away);
                            nextPanDrop[i] = Time.time + 1.5f;
                        }
                    }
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
                    if (body.useGravity) body.AddForce(-Physics.gravity * .57f, ForceMode.Acceleration);
                    continue;
                }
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
