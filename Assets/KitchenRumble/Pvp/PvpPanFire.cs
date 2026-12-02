using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float DouseStep = .1f;
        const float DouseGrace = .45f;
        const float DouseDecay = .18f; // Fraction of the full ring per idle second.
        const float FireCellSize = 1f; // Each 2m KayKit floor module is a 2 by 2 checkerboard.

        public const float FirePatchWidth = 2f * FireCellSize;
        // One snapshot entry controls a single fireball and its entire 2x2 ground footprint.
        [Serializable] public struct FireCell
        {
            public int serial;
            public Vector3 source, center;
            public double launch, lands, expires;
            public bool Touches(Bounds body, float hoverHeight, double now)
            {
                return serial != 0 && now >= lands && now < expires &&
                    body.min.y <= center.y + hoverHeight + .31f && body.max.y >= center.y &&
                    Mathf.Abs(body.center.x-center.x) < FirePatchWidth*.5f + body.extents.x &&
                    Mathf.Abs(body.center.z-center.z) < FirePatchWidth*.5f + body.extents.z;
            }
        }

        [Serializable] public sealed class FireFrame
        {
            // Value at the last press, or -1 when the player is not burning.
            public float[] douse = { -1f, -1f, -1f, -1f };
            public double[] pressedAt = new double[4];
            public FireCell[] incoming = Array.Empty<FireCell>();
            public float DouseProgress(int seat, double now)
            {
                float value = douse[seat];
                if (value < 0f) return -1f;
                double idle = Math.Max(0, now - pressedAt[seat] - DouseGrace);
                return Mathf.Max(0f, value - (float)idle * DouseDecay);
            }
            public bool PressDouse(int seat, double now)
            {
                if (douse[seat] < 0) return false;
                douse[seat] = DouseProgress(seat,now) + DouseStep;
                pressedAt[seat] = now;
                if (douse[seat] < 1f - .00001f) return false;
                douse[seat] = -1;
                return true;
            }
            public FireCell[] cells = Array.Empty<FireCell>();
        }

        readonly FireFrame panFireFrame = new FireFrame();
        PanFireField fireField;
        readonly double[] safeFromFireUntil = new double[4], botDouseAt = new double[4];
        PanFireDisplay fireDisplay;

        void TickPanFire(bool active)
        {
            double now = WeaponPresentationTime;
            if (net.IsServer)
            {
                if (active && panFireFrame.cells.Length == 0) BeginPanFire(now);
                if (active) fireField.Tick(now, fryingPan != null ? fryingPan.position : stationSpots[1]);
                else if (panFireFrame.cells.Length != 0)
                    panFireFrame.cells = panFireFrame.incoming = Array.Empty<FireCell>();
                UpdatePlayerBurns(now);
            }
            var state = net.IsServer ? panFireFrame : world?.fire;
            if (state == null || state.douse == null) return;
            bool show = active;
            for (int i = 0; i < motors.Length; i++)
            {
                bool burning = state.douse[i] >= 0;
                if (motors[i] != null) motors[i].OnFire = burning;
                show |= burning;
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (show && fireDisplay == null) fireDisplay = new GameObject("Kitchen fire").AddComponent<PanFireDisplay>();
            if (fireDisplay != null) fireDisplay.Present(state, motors, now);
        }

        void BeginPanFire(double now)
        {
            LocateHazards();
            if (fireField == null)
            {
                fireField = new PanFireField(panFireFrame);
                fireField.Map(kitchenFloor, StaticObstacle);
            }
            fireField.Start(now);
            int patty = session.Rules.ScorchPanContents();
            if (patty >= 0)
            {
                var pan = fryingPan != null ? fryingPan.position : stationSpots[1];
                var outward = Vector3.ProjectOnPlane(tableCenter - pan, Vector3.up).normalized;
                foodPositions[patty] = pan + outward * 1.05f + Vector3.up * .35f;
                foodPops[patty] = outward * 4.8f + Vector3.up * 5.2f;
                if (groundBodies.TryGetValue(patty, out var rb)) ApplyPop(patty, rb);
            }
        }

        void UpdatePlayerBurns(double now)
        {
            for (int i=0; i<motors.Length; i++)
            {
                if (!session.State.IsParticipant(i) || Binned(i) || motors[i] == null) {panFireFrame.douse[i]=-1;continue;}
                if (panFireFrame.douse[i] >= 0)
                {
                    if (session.State.bots[i] && now >= botDouseAt[i])
                    {
                        ExtinguishTap(i);
                        botDouseAt[i] = now + .32;
                    }
                    continue;
                }
                if (now < safeFromFireUntil[i] || panFireFrame.cells.Length == 0) continue;
                var box = motors[i].GetComponent<BoxCollider>();
                if (!box.enabled || session.Rules.Players[i].carriedBy >= 0) continue;
                foreach (var c in panFireFrame.cells)
                {
                    if (!c.Touches(box.bounds, motors[i].hoverHeight, now)) continue;
                    panFireFrame.douse[i] = 0;
                    botDouseAt[i] = now + .65;
                    break;
                }
            }
        }

        void ExtinguishTap(int slot)
        {
            double now = Time.timeAsDouble;
            if (!panFireFrame.PressDouse(slot,now)) return;
            safeFromFireUntil[slot] = now + 1.5;
        }

        void ClearPanFire()
        {
            panFireFrame.cells = panFireFrame.incoming = Array.Empty<FireCell>();
            for (int i=0; i<motors.Length; i++)
            {
                panFireFrame.douse[i] = -1;
                if (motors[i] != null) motors[i].OnFire = false;
            }
            if (fireDisplay != null) {Destroy(fireDisplay.gameObject);fireDisplay=null;}
        }
    }
}
