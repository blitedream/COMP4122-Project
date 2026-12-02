using System;
using System.Collections.Generic;
using UnityEngine;
using FireCell = KitchenRumble.Pvp.PvpGame.FireCell;
using FireFrame = KitchenRumble.Pvp.PvpGame.FireFrame;

namespace KitchenRumble.Pvp
{
    // Both the LAN host and the practice kitchen advance the same four-tile eruptions.
    internal sealed class PanFireField
    {
        const float FireCellSize = PvpGame.FirePatchWidth * .5f;
        const float FlameLifetime = 3f;
        const int MaxFirePatches = 4;
        readonly FireFrame panFireFrame;
        readonly HashSet<Vector2Int> legalFireCells = new HashSet<Vector2Int>();
        readonly List<Vector2Int> fireDeck = new List<Vector2Int>();
        static readonly Vector2Int[] FireNeighbours = {Vector2Int.left, Vector2Int.up, Vector2Int.right, Vector2Int.down};
        int flameSerial;
        double nextFireLaunch;
        Vector3 fireGridOrigin;

        public PanFireField(FireFrame state) { panFireFrame = state; }

        public void Map(Bounds kitchenFloor, Predicate<Collider> blocks)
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
                if (Array.Exists(colliders, blocks)) continue;
                legalFireCells.Add(tile);

            }
            foreach (var corner in legalFireCells)
                if (legalFireCells.Contains(corner + Vector2Int.right)
                    && legalFireCells.Contains(corner + Vector2Int.up)
                    && legalFireCells.Contains(corner + Vector2Int.one))
                    fireDeck.Add(corner);
        }

        public Vector3 ClosestOpenPatch(Vector3 point)
        {
            Vector3 best = point;
            float distance = float.PositiveInfinity;
            foreach (var corner in fireDeck)
            {
                var center = PatchCenter(corner);
                float score = (center-point).sqrMagnitude;
                if (score >= distance) continue;
                distance = score;
                best = center;
            }
            return best;
        }

        public void Start(double now)
        {
            nextFireLaunch = now;
            panFireFrame.incoming = new FireCell[MaxFirePatches];
            panFireFrame.cells = new FireCell[MaxFirePatches];
        }

        Vector3 FirePosition(Vector2Int tile) => fireGridOrigin + new Vector3(tile.x * FireCellSize, 0, tile.y * FireCellSize);
        Vector3 PatchCenter(Vector2Int corner) => FirePosition(corner) + new Vector3(.5f,0,.5f) * FireCellSize;
        Vector2Int PatchCorner(Vector3 center) => new Vector2Int(Mathf.RoundToInt((center.x-fireGridOrigin.x)/FireCellSize-.5f),
            Mathf.RoundToInt((center.z-fireGridOrigin.z)/FireCellSize-.5f));

        bool PatchAvailable(Vector2Int corner, bool landing)
        {
            if (!legalFireCells.Contains(corner) || !legalFireCells.Contains(corner+Vector2Int.right)
                || !legalFireCells.Contains(corner+Vector2Int.up) || !legalFireCells.Contains(corner+Vector2Int.one)) return false;
            return ClearOfPatches(corner, landing, panFireFrame.cells) && ClearOfPatches(corner, landing, panFireFrame.incoming);
        }

        bool ClearOfPatches(Vector2Int corner, bool landing, FireCell[] patches)
        {
            foreach (var patch in patches)
            {
                if (patch.serial == 0) continue;
                var separation = PatchCorner(patch.center) - corner;
                if (Mathf.Abs(separation.x) < 2 && Mathf.Abs(separation.y) < 2) return false;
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

        public void Tick(double now, Vector3 pan)
        {
            var patches = panFireFrame.cells;
            for (int i=0; i<patches.Length; i++)
            {
                var incoming = panFireFrame.incoming[i];
                if (incoming.serial != 0)
                {
                    if (now >= incoming.lands)
                    {
                        patches[i] = incoming;
                        panFireFrame.incoming[i] = default;
                    }
                    else if (now >= patches[i].expires) patches[i] = default;
                    continue;
                }
                var previous = patches[i];
                if (previous.serial == 0 || now < previous.expires) continue;
                patches[i] = FindSpread(PatchCorner(previous.center), out var next)
                    ? new FireCell {serial=++flameSerial, source=previous.center, center=PatchCenter(next),
                        launch=now, lands=now, expires=now+FlameLifetime}
                    : default;
            }
            if (now < nextFireLaunch) return;
            double launch = nextFireLaunch;
            nextFireLaunch = launch + (UnityEngine.Random.Range(0,2) == 0 ? 3 : 5);
            int salvo = UnityEngine.Random.Range(1,3);
            for (int n=0; n<salvo; n++)
            {
                int slot = NextFireSlot();
                if (slot < 0 || !FindLanding(out var corner)) break;
                var center = PatchCenter(corner);
                double flight = Mathf.Lerp(.85f,1.4f,Vector3.Distance(pan,center)/17f);
                // Reserve a landing while the previous four tiles finish their full burn.
                double lands = Math.Max(launch+flight, patches[slot].expires);
                panFireFrame.incoming[slot] = new FireCell {serial=++flameSerial, source=pan+Vector3.up*.19f,
                    center=center, launch=launch, lands=lands, expires=lands+FlameLifetime};
            }
        }

        int NextFireSlot()
        {
            int oldest = -1;
            for (int i=0; i<panFireFrame.cells.Length; i++)
            {
                if (panFireFrame.incoming[i].serial != 0) continue;
                if (panFireFrame.cells[i].serial == 0) return i;
                if (oldest < 0 || panFireFrame.cells[i].expires < panFireFrame.cells[oldest].expires) oldest = i;
            }
            return oldest;
        }

    }
}
