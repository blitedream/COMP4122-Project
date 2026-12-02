using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        Transform kitchenRoof;
        const float BinHeight = 1.12f;
        const float BinReach = 1.3f;

        void BuildArenaFixtures()
        {
            Physics.SyncTransforms();
            SetRoofVisible(true);
            var placed = FindNamed("TrashCan");
            var original=bins[0];
            if (placed != null && MeshBounds(placed.gameObject, out _))
                BindPlacedBin(original, placed);
            else BuildFallbackBin(original);

            LocateHazards();
            var stove=bins[1];
            var second=FindNamed("TrashCan1");
            if (second != null && MeshBounds(second.gameObject, out _))
                BindPlacedBin(stove, second);
            else
            {
                Debug.LogError("[PVP] 场景里没有叫 TrashCan1 的垃圾桶，改在灶台旁生成一个");
                stove.home=FindStoveBinSite(original);
                original.modelOrigin=original.model.position;
                stove.model=Instantiate(original.model,original.model.parent);
                stove.model.name="Stove TrashCan";
                SetStoveBinHome(stove.home);
            }
            foreach(var fixture in bins)
            {
                fixture.mouth=fixture.homeMouth;
                fixture.modelOrigin=fixture.model.position;
                fixture.marker=new GameObject("Bin interaction").transform;
                fixture.markerOrigin=new Vector3(fixture.home.x,fixture.mouth.max.y+.65f,fixture.home.z);
                fixture.marker.position=fixture.markerOrigin;
                Label(fixture.marker,"BIN  [E / Q]",Vector3.zero,.17f,Color.white);
            }
            Physics.SyncTransforms();
            if(net.IsServer && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pvpArenaTest")>=0)
                StartCoroutine(CheckBinFixture());
        }

        void BindPlacedBin(ArenaBin fixture, Transform placed)
        {
            MeshBounds(placed.gameObject, out var box);
            fixture.model=placed;
            fixture.home=new Vector3(box.center.x,box.min.y,box.center.z);
            fixture.homeMouth=new Bounds(box.center+Vector3.up*(box.size.y*.08f),
                Vector3.Scale(box.size,new Vector3(.62f,.72f,.62f)));
            if(placed.GetComponentInChildren<Collider>()==null) AddTrashShell(placed,box);
        }

        void BuildFallbackBin(ArenaBin fixture)
        {
            fixture.home = FindBinSite();
            fixture.homeMouth = new Bounds(fixture.home + Vector3.up * (BinHeight * .5f),
                new Vector3(.82f, BinHeight + .12f, .82f));
            var bin = new GameObject("Green wheelie bin").transform;
            fixture.model = bin;
            bin.position = fixture.home;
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

        // The FBX's pedal faces local -Y. The upright fallback's lid hinges at +Z.
        float StoveBinTurn(Vector3 home)
        {
            var template=bins[0].model;
            Vector3 front=template.TransformDirection(template.name=="TrashCan" ? Vector3.down : Vector3.back);
            return Vector3.SignedAngle(Vector3.ProjectOnPlane(front,Vector3.up),
                Vector3.ProjectOnPlane(tableCenter-home,Vector3.up),Vector3.up);
        }

        static Vector3 TurnedFootprint(Vector3 size,float angle)
        {
            float yaw=angle*Mathf.Deg2Rad, c=Mathf.Abs(Mathf.Cos(yaw)), s=Mathf.Abs(Mathf.Sin(yaw));
            return new Vector3(c*size.x+s*size.z,size.y,s*size.x+c*size.z);
        }

        void SetStoveBinHome(Vector3 home)
        {
            var original=bins[0]; var stove=bins[1];
            float angle=StoveBinTurn(home);
            var turn=Quaternion.AngleAxis(angle,Vector3.up);
            stove.home=home;
            stove.homeMouth=new Bounds(home+turn*(original.homeMouth.center-original.home),
                TurnedFootprint(original.homeMouth.size,angle));
            stove.modelOrigin=home+turn*(original.modelOrigin-original.home);
            stove.model.SetPositionAndRotation(stove.modelOrigin,turn*original.model.rotation);
            stove.markerOrigin=new Vector3(home.x,stove.homeMouth.max.y+.65f,home.z);
        }

        Vector3 FindStoveBinSite(ArenaBin original)
        {
            var pan=stationSpots[1];
            var toward=Vector3.ProjectOnPlane(tableCenter-pan,Vector3.up).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,toward);
            var best=original.home;
            float bestScore=float.PositiveInfinity;
            // Look for a clear floor footprint beside the cooktop, leaving its direct approach free.
            for(float x=kitchenFloor.min.x+.65f;x<kitchenFloor.max.x-.65f;x+=BinStep)
            for(float z=kitchenFloor.min.z+.65f;z<kitchenFloor.max.z-.65f;z+=BinStep)
            {
                Vector3 feet=new Vector3(x,original.home.y,z);
                Vector3 fromPan=Vector3.ProjectOnPlane(feet-pan,Vector3.up);
                float lateral=Mathf.Abs(Vector3.Dot(fromPan,side));
                float depth=Vector3.Dot(fromPan,toward);
                // Reserve the approach to the pan. Prefer either side, slightly toward the aisle.
                float score=Mathf.Pow(lateral-3.25f,2)+2.2f*Mathf.Pow(depth-.75f,2);
                if(score>=bestScore || (feet-original.home).sqrMagnitude<9f || !BinFits(feet,TurnedFootprint(original.homeMouth.extents,StoveBinTurn(feet))))continue;
                bool supported=false;
                foreach(var hit in Physics.RaycastAll(feet+Vector3.up*.4f,Vector3.down,.85f,~0,QueryTriggerInteraction.Ignore))
                    if(hit.normal.y>.8f && IsBinWall(hit.collider)){supported=true;break;}
                if(!supported)continue;
                bestScore=score;best=feet;
            }
            return float.IsPositiveInfinity(bestScore)?FindBinSite():best;
        }

        void SetRoofVisible(bool visible)
        {
            if (kitchenRoof == null) kitchenRoof = FindNamed("Kitchen roof");
            if (kitchenRoof != null) kitchenRoof.gameObject.SetActive(visible);
        }

        bool InBin(Vector3 position)
        {
            foreach(var bin in bins)
                if(bin.model!=null && bin.mouth.Contains(position))return true;
            return false;
        }

        ArenaBin NearestBin(Vector3 position, bool forPlayer)
        {
            ArenaBin nearest=null;
            float best=float.PositiveInfinity;
            foreach(var bin in bins)
            {
                if(bin.model==null || forPlayer && bin.frame.returning)continue;
                float distance=(position-bin.mouth.ClosestPoint(position)).sqrMagnitude;
                if(distance<best){best=distance;nearest=bin;}
            }
            return nearest;
        }

        bool TryBinDeposit(int slot)
        {
            var rules=session.Rules;
            var player=rules.Players[slot];
            if(player.respawnAt>0 || rules.IsStunned(slot,Time.timeAsDouble) || (player.held<0 && player.carry<0))return false;
            Vector3 pos=motors[slot].transform.position;
            var bin=NearestBin(pos,player.carry>=0);
            if(bin==null)return false;
            Vector3 d=pos-bin.mouth.ClosestPoint(pos);
            if(pos.y<bin.mouth.min.y-.6f || pos.y>bin.mouth.max.y+.55f || d.x*d.x+d.z*d.z>BinReach*BinReach)return false;
            if(player.held>=0)
            {
                if(!rules.LoseFood(player.held))return false;
                feedback[slot]="Food discarded";
            }
            else
            {
                if(!SendToBin(player.carry,bin))return false;
                feedback[slot]="Opponent binned";
            }
            return true;
        }

        bool SendToBin(int target,ArenaBin bin)
        {
            if(bin.frame.returning || !session.Rules.BinPlayer(target,Time.timeAsDouble))return false;
            if(bin.frame.active)
            {
                bin.frame.meals++;
                bin.frame.swallowedAt=Time.timeAsDouble;
            }
            motors[target].Respawn(bin.mouth.center);
            motors[target].Halt();
            motors[target].Locked=true;
            contacts[target].Clear();
            carriedArcs.Remove(target);
            feedback[target]="";
            return true;
        }

        static bool TouchingBin(Bounds mouth,ThirdPersonController motor,bool includeBody)
        {
            if(mouth.Contains(motor.transform.position))return true;
            if(!includeBody)return false;
            var body=motor.GetComponent<BoxCollider>();
            return body.enabled && mouth.Intersects(body.bounds);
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
                return true;
            }
            if(player.carriedBy>=0)return false;
            if(IsBinGrabbed(slot))return true;
            var motor=motors[slot];
            foreach(var bin in bins)
            {
                if(bin.model==null || bin.Walking)continue;
                if(bin.mustExit[slot])
                {
                    if(!TouchingBin(bin.mouth,motor,true))bin.mustExit[slot]=false;
                    continue;
                }
                if(TouchingBin(bin.mouth,motor,motor.Thrown))return SendToBin(slot,bin);
            }
            if(motor.Thrown && !motor.Airborne)motor.ClearThrown();
            return false;
        }
    }
}
