using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const int FireStreams = 14;
        const int DouseTaps = 10;
        const float FlameLifetime = 3f;
        const float FireCellSize = 1f; // Each 2m KayKit floor module is a 2 by 2 checkerboard.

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
        int flameSerial, fireCount;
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
                    fireDeck.Add(tile);
                }
            }
            fireCount = 0;
            nextFireLaunch = now;
            panFireFrame.cells = new FireCell[FireStreams];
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
        Vector2Int FireTile(Vector3 p) => new Vector2Int(Mathf.RoundToInt((p.x-fireGridOrigin.x)/FireCellSize), Mathf.RoundToInt((p.z-fireGridOrigin.z)/FireCellSize));

        bool ReservedForFire(Vector2Int tile)
        {
            for (int i = 0; i < fireCount; i++)
            {
                var c = panFireFrame.cells[i];
                if (c.serial != 0 && FireTile(c.center) == tile) return true;
            }
            return false;
        }

        void AdvanceFireCells(double now)
        {
            var cells = panFireFrame.cells;
            if (fireCount < FireStreams && now >= nextFireLaunch && fireDeck.Count > 0)
            {
                var pan = fryingPan != null ? fryingPan.position : stationSpots[1];
                int batch = Mathf.Min(UnityEngine.Random.Range(2,4), FireStreams - fireCount);
                for (int n = 0; n < batch; n++)
                {
                    // Spread landing sites across the accessible aisles.
                    for (int k = 0; k < 24; k++)
                    {
                        var candidate = fireDeck[UnityEngine.Random.Range(0,fireDeck.Count)];
                        if (ReservedForFire(candidate)) continue;
                        var point = FirePosition(candidate);
                        bool tooClose = false;
                        for (int j = 0; j < fireCount; j++)
                            if (cells[j].serial != 0 && (cells[j].center - point).sqrMagnitude < 3.8f) tooClose = true;
                        if (tooClose) continue;
                        double launch = now + .10*n;
                        double lands = launch + Mathf.Lerp(.85f,1.4f,Vector3.Distance(pan,point)/17f);
                        cells[fireCount++] = new FireCell { serial = ++flameSerial, source = pan + Vector3.up*.19f, center = point,
                            launch = launch, lands = lands, expires = lands + FlameLifetime };
                        break;
                    }
                }
                nextFireLaunch = now + UnityEngine.Random.Range(1.0f,1.55f);
            }
            for (int i = 0; i < fireCount; i++)
            {
                var c = cells[i];
                if (c.serial == 0 || now < c.expires) continue;
                Vector2Int origin = FireTile(c.center);
                int options = 0;
                Vector2Int selected = default;
                foreach (var d in FireNeighbours)
                {
                    var tile = origin + d;
                    if (legalFireCells.Contains(tile) && !ReservedForFire(tile) && UnityEngine.Random.Range(0, ++options) == 0) selected = tile;
                }
                cells[i] = options == 0 ? default : new FireCell {serial=++flameSerial, center=FirePosition(selected),
                    source=c.center, launch=now, lands=now, expires=now+FlameLifetime};
            }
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
                    if (Mathf.Abs(body.center.x-c.center.x) >= FireCellSize*.5f+body.extents.x ||
                        Mathf.Abs(body.center.z-c.center.z) >= FireCellSize*.5f+body.extents.z) continue;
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
