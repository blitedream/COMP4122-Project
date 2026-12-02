using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const int MaxFirePatches = 4;
        const int DouseTaps = 10;
        const float FlameLifetime = 3f;
        const float FireCellSize = 1f; // Each 2m KayKit floor module is a 2 by 2 checkerboard.

        public const float FirePatchWidth = 2f * FireCellSize;
        // One snapshot entry controls a single fireball and its entire 2x2 ground footprint.
        [Serializable] public struct FireCell
        {
            public int serial;
            public Vector3 source, center;
            public double launch, lands, expires;
        }

        [Serializable] public sealed class FireFrame
        {
            public int[] taps = { -1, -1, -1, -1 };
            public FireCell[] cells = Array.Empty<FireCell>();
        }

        readonly FireFrame panFireFrame = new FireFrame();
        readonly HashSet<Vector2Int> legalFireCells = new HashSet<Vector2Int>();
        readonly List<Vector2Int> fireDeck = new List<Vector2Int>();
        readonly double[] safeFromFireUntil = new double[4], botDouseAt = new double[4];
        static readonly Vector2Int[] FireNeighbours = {Vector2Int.left, Vector2Int.up, Vector2Int.right, Vector2Int.down};
        int flameSerial;
        double nextFireLaunch;
        Vector3 fireGridOrigin;
        PanFireDisplay fireDisplay;

        void TickPanFire(bool active)
        {
            double now = WeaponPresentationTime;
            if (net.IsServer)
            {
                if (active && panFireFrame.cells.Length == 0) BeginPanFire(now);
                if (active) AdvanceFireCells(now);
                else if (panFireFrame.cells.Length != 0) panFireFrame.cells = Array.Empty<FireCell>();
                UpdatePlayerBurns(now);
            }
            var state = net.IsServer ? panFireFrame : world?.fire;
            if (state == null || state.taps == null) return;
            bool show = active;
            for (int i = 0; i < motors.Length; i++)
            {
                bool burning = state.taps[i] >= 0;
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
            if (legalFireCells.Count == 0)
            {
                fireGridOrigin = new Vector3(kitchenFloor.min.x + FireCellSize * .5f, kitchenFloor.max.y + .025f, kitchenFloor.min.z + FireCellSize * .5f);
                int columns = Mathf.RoundToInt(kitchenFloor.size.x / FireCellSize);
                int rows = Mathf.RoundToInt(kitchenFloor.size.z / FireCellSize);
                for (int z = 0; z < rows; z++)
                for (int x = 0; x < columns; x++)
                {
                    var tile = new Vector2Int(x,z);
                    var center = FirePosition(tile);
                    // Reserve open flooring; cabinets, islands, walls and ramps are not ignition sites.
                    var colliders = Physics.OverlapBox(center + Vector3.up*.68f, new Vector3(.45f,.58f,.45f),
                        Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    if (Array.Exists(colliders, StaticObstacle)) continue;
                    legalFireCells.Add(tile);

                }
                foreach (var corner in legalFireCells)
                    if (legalFireCells.Contains(corner + Vector2Int.right)
                        && legalFireCells.Contains(corner + Vector2Int.up)
                        && legalFireCells.Contains(corner + Vector2Int.one))
                        fireDeck.Add(corner);
            }
            nextFireLaunch = now;
            panFireFrame.cells = new FireCell[MaxFirePatches];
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

        Vector3 FirePosition(Vector2Int tile) => fireGridOrigin + new Vector3(tile.x * FireCellSize, 0, tile.y * FireCellSize);
        Vector3 PatchCenter(Vector2Int corner) => FirePosition(corner) + new Vector3(.5f,0,.5f) * FireCellSize;
        Vector2Int PatchCorner(Vector3 center) => new Vector2Int(Mathf.RoundToInt((center.x-fireGridOrigin.x)/FireCellSize-.5f),
            Mathf.RoundToInt((center.z-fireGridOrigin.z)/FireCellSize-.5f));

        bool PatchAvailable(Vector2Int corner, bool landing)
        {
            if (!legalFireCells.Contains(corner) || !legalFireCells.Contains(corner+Vector2Int.right)
                || !legalFireCells.Contains(corner+Vector2Int.up) || !legalFireCells.Contains(corner+Vector2Int.one)) return false;
            foreach (var patch in panFireFrame.cells)
            {
                if (patch.serial == 0) continue;
                var separation = PatchCorner(patch.center) - corner;
                if (Mathf.Abs(separation.x) < 2 && Mathf.Abs(separation.y) < 2) return false;
                // Give freshly scattered patches room to develop independent fronts.
                if (landing && separation.sqrMagnitude < 20) return false;
            }
            return true;
        }

        bool FindLanding(out Vector2Int selected)
        {
            selected = default;
            if (fireDeck.Count == 0) return false;
            int first = UnityEngine.Random.Range(0,fireDeck.Count);
            for (int i=0; i<fireDeck.Count; i++)
            {
                var corner = fireDeck[(first+i)%fireDeck.Count];
                if (!PatchAvailable(corner,true)) continue;
                selected = corner;
                return true;
            }
            return false;
        }

        bool FindSpread(Vector2Int origin, out Vector2Int selected)
        {
            selected = default;
            int count = 0;
            foreach (var normal in FireNeighbours)
            {
                var tangent = new Vector2Int(-normal.y,normal.x);
                for (int offset=-1; offset<=1; offset++)
                {
                    // The new patch shares one or two edges with the old footprint.
                    var corner = origin + normal*2 + tangent*offset;
                    if (!PatchAvailable(corner,false)) continue;
                    if (UnityEngine.Random.Range(0,++count) == 0) selected = corner;
                }
            }
            return count > 0;
        }

        void AdvanceFireCells(double now)
        {
            var patches = panFireFrame.cells;
            for (int i=0; i<patches.Length; i++)
            {
                var previous = patches[i];
                if (previous.serial == 0 || now < previous.expires) continue;
                patches[i] = FindSpread(PatchCorner(previous.center), out var next)
                    ? new FireCell {serial=++flameSerial, source=previous.center, center=PatchCenter(next),
                        launch=now, lands=now, expires=now+FlameLifetime}
                    : default;
            }
            if (now < nextFireLaunch) return;
            var pan = fryingPan != null ? fryingPan.position : stationSpots[1];
            int salvo = UnityEngine.Random.Range(1,3);
            for (int i=0; i<patches.Length && salvo>0; i++)
            {
                if (patches[i].serial != 0) continue;
                if (!FindLanding(out var corner)) break;
                var center = PatchCenter(corner);
                double launch = now + UnityEngine.Random.Range(.03f,.22f);
                double lands = launch + Mathf.Lerp(.85f,1.4f,Vector3.Distance(pan,center)/17f);
                patches[i] = new FireCell {serial=++flameSerial, source=pan+Vector3.up*.19f, center=center,
                    launch=launch, lands=lands, expires=lands+FlameLifetime};
                salvo--;
            }
            nextFireLaunch = now + UnityEngine.Random.Range(.9f,1.3f);
        }

        void UpdatePlayerBurns(double now)
        {
            for (int i=0; i<motors.Length; i++)
            {
                if (!session.State.IsParticipant(i) || Binned(i) || motors[i] == null) {panFireFrame.taps[i]=-1;continue;}
                if (panFireFrame.taps[i] >= 0)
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
                Bounds body = box.bounds;
                if (body.min.y > fireGridOrigin.y + motors[i].hoverHeight + .31f || body.max.y < fireGridOrigin.y) continue;
                foreach (var c in panFireFrame.cells)
                {
                    if (c.serial == 0 || now < c.lands || now >= c.expires) continue;
                    if (Mathf.Abs(body.center.x-c.center.x) >= FirePatchWidth*.5f+body.extents.x ||
                        Mathf.Abs(body.center.z-c.center.z) >= FirePatchWidth*.5f+body.extents.z) continue;
                    panFireFrame.taps[i] = 0;
                    botDouseAt[i] = now + .65;
                    break;
                }
            }
        }

        void ExtinguishTap(int slot)
        {
            if (panFireFrame.taps[slot] < 0) return;
            if (++panFireFrame.taps[slot] < DouseTaps) return;
            panFireFrame.taps[slot] = -1;
            safeFromFireUntil[slot] = Time.timeAsDouble + 1.5;
        }

        void ClearPanFire()
        {
            panFireFrame.cells = Array.Empty<FireCell>();
            for (int i=0; i<motors.Length; i++)
            {
                panFireFrame.taps[i] = -1;
                if (motors[i] != null) motors[i].OnFire = false;
            }
            if (fireDisplay != null) {Destroy(fireDisplay.gameObject);fireDisplay=null;}
        }
    }
}
