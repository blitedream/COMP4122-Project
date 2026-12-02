using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld
    {
        Vector3 Spawn { get; set; }
        Vector3 CoachStart { get; set; }
        Vector3 SupplyPoint { get; set; }
        Vector3 BoardPoint { get; set; }
        Vector3 BowlPoint { get; set; }

        void BuildRoom()
        {
            var kitchen = GameObject.Find("kitchen");
            var island = kitchen == null ? null : kitchen.transform.Find("中央桌子");
            if (island == null)
                throw new InvalidOperationException("The salad lesson requires the kitchen's central island.");

            // Attach the lesson to the team's saved scene and take the worktop height from its artwork.
            var meshes = island.GetComponentsInChildren<MeshRenderer>();
            if (meshes.Length == 0)
                throw new InvalidOperationException("The kitchen island is missing its worktop model.");
            Bounds table = meshes[0].bounds;
            for (int i = 1; i < meshes.Length; i++) table.Encapsulate(meshes[i].bounds);

            // These two PvP ramps land on the lesson worktop and in the teaching aisle.
            foreach (string name in new[] { "crate_lid", "crate_lid (1)" })
            {
                var ramp = GameObject.Find(name);
                if (ramp != null) ramp.SetActive(false);
            }
            var roof = kitchen.transform.Find("Kitchen roof");
            if (roof != null) roof.gameObject.SetActive(true);

            var aisle = new Vector3(table.center.x, table.max.y + 1f, table.max.z + 1.8f);
            if (!Physics.Raycast(aisle, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("The teaching aisle has no walkable floor.");
            world.SetPositionAndRotation(new Vector3(table.center.x, floor.point.y, table.center.z),
                Quaternion.Euler(0, 180f, 0));

            float surface = table.max.y - floor.point.y + .008f;
            float workEdge = -table.extents.z + .58f;
            BoardPoint = new Vector3(0, surface, workEdge);
            SupplyPoint = BoardPoint + Vector3.left * (table.extents.x - .64f);
            BowlPoint = BoardPoint + Vector3.right * (table.extents.x - .64f);
            Spawn = new Vector3(0, .28f, -table.extents.z - 1.8f);
            CoachStart = new Vector3(-.2f, surface + .12f, .32f);
        }
    }
}
