using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        BoxCollider ovenSolid;
        Vector3 ovenFront, ovenMouth;
        float ovenOpeningHalfWidth;

        void ConfigureOvenCollision(Transform oven, Transform door)
        {
            ovenFront = oven != null ? Vector3.ProjectOnPlane(oven.forward, Vector3.up).normalized : Vector3.forward;
            ovenMouth = door != null ? door.position : stations[0] + ovenFront;
            var cabinet = oven != null ? oven.GetComponent<MeshFilter>() : null;
            if (cabinet != null && cabinet.sharedMesh != null)
            {
                // One fixed solid prevents the concave cavity and moving door from trapping a character.
                foreach (var imported in oven.GetComponentsInChildren<Collider>(true)) imported.enabled = false;
                var outer = cabinet.sharedMesh.bounds;
                ovenSolid = oven.gameObject.AddComponent<BoxCollider>();
                ovenSolid.center = outer.center;
                ovenSolid.size = outer.size;
                var panel = door != null ? door.GetComponent<Renderer>() : null;
                if (panel != null)
                {
                    ovenMouth = Vector3.Lerp(door.position, panel.bounds.center, .7f);
                    ovenOpeningHalfWidth = Vector3.Scale(oven.lossyScale, panel.localBounds.extents).x;
                }
                var localMouth = oven.InverseTransformPoint(ovenMouth);
                localMouth.z = outer.max.z;
                ovenMouth = oven.TransformPoint(localMouth);
            }
            stations[0] = ovenMouth;
            if (net.IsServer && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pvpOvenCollisionTest") >= 0)
                StartCoroutine(CheckOvenCollision());
        }

        float OvenDistance(int slot)
        {
            Vector3 delta = motors[slot].transform.position - ovenMouth;
            if (Mathf.Abs(delta.y) > InteractionHeight) return float.PositiveInfinity;
            Vector3 side = Vector3.Cross(Vector3.up, ovenFront);
            float across = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(delta, side)) - ovenOpeningHalfWidth);
            return new Vector2(across, Vector3.Dot(delta, ovenFront)).magnitude;
        }

        void RecoverOvenOccupants()
        {
            if (ovenSolid == null) return;
            for (int i=0; i<motors.Length; i++)
            {
                if ((!net.IsServer && i!=local) || motors[i]==null) continue;
                var body=motors[i].GetComponent<BoxCollider>();
                if (!body.enabled) continue; // Carry/respawn owns this transform until the body is released.
                var center=body.transform.TransformPoint(body.center);
                if (!ovenSolid.bounds.Contains(center)) continue;
                bool placed=false;
                for(int attempt=0; attempt<6 && !placed; attempt++)
                {
                    float lateral=attempt%3==0 ? 0f : attempt%3==1 ? .78f : -.78f;
                    var point=ovenMouth+ovenFront*(.75f+(attempt/3)*.9f)+Vector3.Cross(Vector3.up,ovenFront)*lateral;
                    var floorProbe=new Vector3(point.x,ovenSolid.bounds.min.y+.6f,point.z);
                    if (!Physics.Raycast(floorProbe,Vector3.down,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore) ||
                        hit.normal.y<.7f || hit.collider.GetComponentInParent<ThirdPersonController>()!=null) continue;
                    var safe=hit.point+Vector3.up*Mathf.Max(motors[i].hoverHeight,.25f);
                    var half=Vector3.Scale(body.size,body.transform.lossyScale)*.5f;
                    var shapeCenter=safe+body.transform.TransformVector(body.center);
                    if (Physics.CheckBox(shapeCenter,half,body.transform.rotation,~0,QueryTriggerInteraction.Ignore)) continue;
                    motors[i].Respawn(safe);
                    placed=true;
                }
                if (!placed) motors[i].Respawn(spawn[i]);
                if(net.IsServer)respawns[i]++;
            }
        }
    }
}
