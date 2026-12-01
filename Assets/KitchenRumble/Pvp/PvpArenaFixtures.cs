using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        Vector3 binBase;
        const float BinHeight = 1.12f;
        const float BinReach = 1.3f;

        void BuildArenaFixtures()
        {
            Physics.SyncTransforms();
            BuildCeiling();
            binBase = FindBinSite();
            var bin = new GameObject("Green wheelie bin").transform;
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
            if(net.IsServer && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pvpArenaTest")>=0)
                StartCoroutine(CheckBinFixture());
            Label(bin,"BIN  [E / Q]",new Vector3(0,2.3f,0),.17f,Color.white);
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

        void BuildCeiling()
        {
            Bounds bounds=default;bool found=false;
            foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if(!t.name.StartsWith("wall",System.StringComparison.OrdinalIgnoreCase))continue;
                foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    if(!found){bounds=r.bounds;found=true;}else bounds.Encapsulate(r.bounds);
                }
            }
            if(!found)bounds=new Bounds(tableCenter+Vector3.up*2,new Vector3(18,5,18));
            float width=bounds.size.x+.1f, depth=bounds.size.z+.1f;
            // A downward-facing surface preserves the overhead opening shot while covering the room from inside.
            var roof=GameObject.CreatePrimitive(PrimitiveType.Quad);
            roof.name="White kitchen ceiling";
            roof.transform.SetPositionAndRotation(new Vector3(bounds.center.x,bounds.max.y,bounds.center.z),Quaternion.Euler(-90,0,0));
            roof.transform.localScale=new Vector3(width,depth,1f);
            var rRoof=roof.GetComponent<Renderer>();
            rRoof.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader!=null)rRoof.material=new Material(shader){color=new Color(.95f,.95f,.93f)};
        }

        bool InBin(Vector3 position)
        {
            Vector3 d=position-binBase;
            return Mathf.Abs(d.x)<.41f && Mathf.Abs(d.z)<.41f && d.y>=-.06f && d.y<=BinHeight+.2f;
        }

        bool TryBinDeposit(int slot)
        {
            var rules=session.Rules;
            var p=rules.Players[slot];
            if(p.respawnAt>0 || rules.IsStunned(slot,Time.timeAsDouble) || (p.held<0 && p.carry<0))return false;
            Vector3 d=motors[slot].transform.position-binBase;
            if(d.y<-.25f || d.y>BinHeight+.4f || d.x*d.x+d.z*d.z>BinReach*BinReach)return false;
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
            motors[target].Respawn(binBase+Vector3.up*BinHeight);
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
            return player.carriedBy<0 && InBin(motors[slot].transform.position) && SendToBin(slot);
        }
    }
}
