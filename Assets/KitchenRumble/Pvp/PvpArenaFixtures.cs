using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        Vector3 binBase;
        Bounds binMouth;
        Transform kitchenRoof;
        const float BinHeight = 1.12f;
        const float BinReach = 1.3f;

        void BuildArenaFixtures()
        {
            Physics.SyncTransforms();
            SetRoofVisible(true);
            var placed = FindNamed("TrashCan");
            if (placed != null && MeshBounds(placed.gameObject, out var box))
            {
                binModel = placed;
                binBase = new Vector3(box.center.x, box.min.y, box.center.z);
                binMouth = new Bounds(box.center + Vector3.up * (box.size.y * .08f),
                    Vector3.Scale(box.size, new Vector3(.62f, .72f, .62f)));
                if (placed.GetComponentInChildren<Collider>() == null) AddTrashShell(placed, box);
            }
            else BuildFallbackBin();
            var marker = new GameObject("Bin interaction").transform;
            marker.position = new Vector3(binBase.x, binMouth.max.y + .65f, binBase.z);
            Label(marker, "BIN  [E / Q]", Vector3.zero, .17f, Color.white);
            binMarker = marker;
            binHomeBase = binBase;
            binHomeMouth = binMouth;
            binHomeModel = binModel.position;
            binHomeMarker = marker.position;
            if(net.IsServer && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pvpArenaTest")>=0)
                StartCoroutine(CheckBinFixture());
        }

        void BuildFallbackBin()
        {
            binBase = FindBinSite();
            binMouth = new Bounds(binBase + Vector3.up * (BinHeight * .5f),
                new Vector3(.82f, BinHeight + .12f, .82f));
            var bin = new GameObject("Green wheelie bin").transform;
            binModel = bin;
            bin.position = binBase;
            var body=Resources.Load<Material>("WheelieBin/MouldedGreen");
            var lip=Resources.Load<Material>("WheelieBin/RaisedEdges");
            var interior=Resources.Load<Material>("WheelieBin/BinInterior");
            var rubber=Resources.Load<Material>("WheelieBin/WheelRubber");
            BuildBinShell(bin,body,lip,interior);
            var hinge=new GameObject("Hinge").transform;
            hinge.SetParent(bin,false);hinge.localPosition=new Vector3(0,BinHeight+.056f,.47f);
            hinge.localRotation=Quaternion.Euler(76f,0,0);
            BinPart(hinge,"Raised lid",PrimitiveType.Cube,new Vector3(0,0,-.47f),
                new Vector3(1.00f,.065f,.94f),body,true);
            BinPart(hinge,"Handle grip",PrimitiveType.Cube,new Vector3(0,.078f,-.80f),
                new Vector3(.43f,.045f,.085f),lip,false);
            foreach(float x in new[]{-.19f,.19f})
                BinPart(hinge,"Handle foot",PrimitiveType.Cube,new Vector3(x,.056f,-.80f),
                    new Vector3(.05f,.065f,.085f),lip,false);
            foreach(float x in new[]{-.30f,.30f})
                BinPart(hinge,"Lid stiffener",PrimitiveType.Cube,new Vector3(x,.042f,-.43f),
                    new Vector3(.045f,.025f,.49f),lip,false);
            foreach(float x in new[]{-.37f,.37f})
            {
                var wheelAt=new Vector3(x,.145f,.32f);
                BinPart(bin,"Wheel",PrimitiveType.Cylinder,wheelAt,new Vector3(.29f,.071f,.29f),rubber,false)
                    .localRotation=Quaternion.Euler(0,0,90);
                BinPart(bin,"Axle cap",PrimitiveType.Cylinder,wheelAt+Vector3.right*Mathf.Sign(x)*.071f,
                    new Vector3(.115f,.013f,.115f),interior,false).localRotation=Quaternion.Euler(0,0,90);
            }
        }

        static Transform BinPart(Transform parent,string title,PrimitiveType kind,Vector3 position,Vector3 scale,Material material,bool solid)
        {
            var part=GameObject.CreatePrimitive(kind);
            part.name=title;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=scale;
            part.GetComponent<Renderer>().sharedMaterial=material;
            if(!solid)part.GetComponent<Collider>().enabled=false;
            return part.transform;
        }

        static Vector3[] BinRing(float x,float z,float y,float bevel)
        {
            return new[]{
                new Vector3(-x+bevel,y,-z),new Vector3(x-bevel,y,-z),
                new Vector3(x,y,-z+bevel),new Vector3(x,y,z-bevel),
                new Vector3(x-bevel,y,z),new Vector3(-x+bevel,y,z),
                new Vector3(-x,y,z-bevel),new Vector3(-x,y,-z+bevel)};
        }

        static void BuildBinShell(Transform bin,Material green,Material rim,Material inside)
        {
            // Trace a closed cross-section up the outer skin, around the overhanging lip and down the inner wall.
            var rings=new[]{
                BinRing(.32f,.29f,.085f,.048f), BinRing(.345f,.315f,.145f,.057f),
                BinRing(.457f,.425f,1.01f,.07f),BinRing(.502f,.47f,1.037f,.077f),
                BinRing(.513f,.482f,1.123f,.080f),BinRing(.501f,.47f,1.151f,.077f),
                BinRing(.424f,.394f,1.151f,.060f),BinRing(.416f,.386f,1.108f,.058f),
                BinRing(.283f,.252f,.17f,.048f)};
            var vertices=new List<Vector3>();
            var surfaces=new[]{new List<int>(),new List<int>(),new List<int>()};
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int surface)
            {
                int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                surfaces[surface].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            for(int level=0;level<rings.Length-1;level++)
            {
                int surface=level<3?0:level<6?1:2;
                for(int j=0;j<8;j++)
                {
                    int next=(j+1)%8;
                    Face(rings[level][j],rings[level+1][j],rings[level+1][next],rings[level][next],surface);
                }
            }
            void Cap(Vector3[] ring,int surface,bool top)
            {
                int i=vertices.Count; vertices.AddRange(ring);
                for(int j=1;j<ring.Length-1;j++)surfaces[surface].AddRange(new[]{i,i+(top?j+1:j),i+(top?j:j+1)});
            }
            Cap(rings[0],0,false);Cap(rings[rings.Length-1],2,true);
            var mesh=new Mesh{name="Tapered bin and rolled rim",subMeshCount=3};
            mesh.SetVertices(vertices);
            for(int n=0;n<surfaces.Length;n++)mesh.SetTriangles(surfaces[n],n);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            var shell=new GameObject("Moulded hollow body",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
            shell.transform.SetParent(bin,false);
            shell.GetComponent<MeshFilter>().sharedMesh=mesh;
            shell.GetComponent<MeshRenderer>().sharedMaterials=new[]{green,rim,inside};
            // One static collider follows the mouth, inner walls and base.
            shell.GetComponent<MeshCollider>().sharedMesh=mesh;
        }

        Vector3 FindBinSite()
        {
            Vector3 fallback=tableCenter+new Vector3(2.8f,0,2.8f);
            // Search outward for open floor near the plates. Only static geometry affects placement on peers.
            for(int radius=3;radius<=7;radius++)
            for(int n=0;n<12;n++)
            {
                Vector3 offset=Quaternion.Euler(0,n*30+45,0)*Vector3.forward*radius;
                Vector3 start=tableCenter+offset+Vector3.up*.5f;
                RaycastHit nearest=default;float distance=float.PositiveInfinity;
                foreach(var hit in Physics.RaycastAll(start,Vector3.down,12f,~0,QueryTriggerInteraction.Ignore))
                    if(StaticObstacle(hit.collider)&&hit.distance<distance){distance=hit.distance;nearest=hit;}
                if(float.IsInfinity(distance)||nearest.normal.y<.85f)continue;
                Vector3 floor=nearest.point;
                if(floor.y>tableCenter.y-.3f)continue;
                fallback=floor;
                bool free=true;
                foreach(var c in Physics.OverlapBox(floor+Vector3.up*1.08f,new Vector3(.88f,1f,.88f),
                    Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                    if(StaticObstacle(c)){free=false;break;}
                if(free)return floor;
            }
            return fallback;
        }

        void SetRoofVisible(bool visible)
        {
            if (kitchenRoof == null) kitchenRoof = FindNamed("Kitchen roof");
            if (kitchenRoof != null) kitchenRoof.gameObject.SetActive(visible);
        }

        bool InBin(Vector3 position)
        {
            return binMouth.Contains(position);
        }

        bool TryBinDeposit(int slot)
        {
            var rules=session.Rules;
            var p=rules.Players[slot];
            if(p.respawnAt>0 || rules.IsStunned(slot,Time.timeAsDouble) || (p.held<0 && p.carry<0))return false;
            Vector3 pos = motors[slot].transform.position;
            Vector3 d = pos - binMouth.ClosestPoint(pos);
            if(pos.y<binBase.y-.35f || pos.y>binMouth.max.y+.55f || d.x*d.x+d.z*d.z>BinReach*BinReach)return false;
            if(p.held>=0)
            {
                if(!rules.LoseFood(p.held))return false;
                feedback[slot]="Food discarded";
            }
            else
            {
                if(!SendToBin(p.carry))return false;
                feedback[slot]="Opponent binned";
            }
            return true;
        }

        bool SendToBin(int target)
        {
            if(!session.Rules.BinPlayer(target,Time.timeAsDouble))return false;
            if (roamingBin.active)
            {
                roamingBin.meals++;
                roamingBin.swallowedAt = Time.timeAsDouble;
            }
            motors[target].Respawn(binMouth.center);
            motors[target].Halt();
            motors[target].Locked=true;contacts[target].Clear();
            carriedArcs.Remove(target);
            feedback[target]="Respawning in 5s";
            return true;
        }

        bool UpdateBinPlayer(int slot)
        {
            var rules=session.Rules;
            var player=rules.Players[slot];
            if(player.respawnAt>0)
            {
                if(rules.ReturnFromBin(slot,Time.timeAsDouble))
                {
                    motors[slot].Respawn(spawn[slot]);
                    motors[slot].Locked=false;respawns[slot]++;
                    feedback[slot]="Back in the kitchen";
                }
                else feedback[slot]="Respawning in "+Mathf.CeilToInt((float)(player.respawnAt-Time.timeAsDouble))+"s";
                return true;
            }
            if (player.carriedBy >= 0) return false;
            // The roaming bin moves the victim through a visible scoop and toss before disposal.
            if (roamingBin.active) return IsBinGrabbed(slot);
            var motor = motors[slot];
            var body = motor.GetComponent<BoxCollider>();
            if (InBin(motor.transform.position) || (motor.Thrown && body.enabled && binMouth.Intersects(body.bounds)))
                return SendToBin(slot);
            if (motor.Thrown && !motor.Airborne) motor.ClearThrown();
            return false;
        }
    }
}
