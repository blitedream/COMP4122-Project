using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        [Serializable] public struct BinEventFrame
        {
            public bool active, returning;
            public int caught, meals; // zero or seat + 1
            public Vector3 feet, grabFrom;
            public float yaw, stride, lift;
            public double grabbedAt, swallowedAt;
        }

        sealed class ArenaBin
        {
            public Transform model, marker;
            public Vector3 home, modelOrigin, markerOrigin;
            public Bounds homeMouth, mouth;
            public BinEventFrame frame;
            public WalkingBinArt art;
            public readonly Queue<Vector3> route = new Queue<Vector3>();
            public readonly bool[] mustExit = new bool[4];
            public int shownMeals, patrolStop;
            public double waitUntil;
            public bool Walking => frame.active || frame.returning;
        }

        const float BinStep = .65f, BinSpeed = 2.9f, BinTossSeconds = .95f;
        readonly ArenaBin[] bins = {new ArenaBin(), new ArenaBin()};
        int binColumns, binRows;
        Vector3 binGridStart;
        bool[] binCells;
        byte[] binLinks;
        readonly Collider[] binWalls = new Collider[64];

        bool IsBinGrabbed(int slot) => CatchingBin(slot) != null;
        ArenaBin CatchingBin(int slot)
        {
            foreach (var bin in bins)
                if (bin.frame.active && bin.frame.caught == slot+1) return bin;
            return null;
        }

        void TickRoamingBin(bool active)
        {
            if (bins[1].model == null) return;
            if(!net.IsServer && world!=null && world.stoveBinHome!=bins[1].home)
            {
                // Only the host has every collision shell during initial scene binding.
                var stove=bins[1];
                SetStoveBinHome(world.stoveBinHome);
                PoseBin(stove);
            }
            if (net.IsServer && active && binCells == null) BuildBinGrid();
            for (int index=0; index<bins.Length; index++)
            {
                var bin = bins[index];
                bool wasWalking = bin.Walking;
                if (net.IsServer)
                {
                    if (active && !bin.frame.active)
                    {
                        bin.frame = new BinEventFrame {active=true, feet=bin.home, yaw=index==0?-90:Mathf.Atan2(tableCenter.x-bin.home.x,tableCenter.z-bin.home.z)*Mathf.Rad2Deg};
                        bin.patrolStop=index*2;
                        bin.route.Clear();
                        bin.waitUntil=0;
                        Array.Clear(bin.mustExit,0,bin.mustExit.Length);
                    }
                    else if (!active && bin.frame.active)
                    {
                        FreeBinVictim(bin);
                        bin.frame.active=false;
                        bin.frame.returning=true;
                        bin.route.Clear();
                        bin.waitUntil=0;
                    }
                    if (bin.Walking) WalkBin(bin,bins[1-index]);
                }
                else if (world != null) bin.frame = index==0 ? world.binEvent : world.stoveBinEvent;
                if (bin.Walking || wasWalking) PoseBin(bin);
            }
        }

        void PoseBin(ArenaBin bin)
        {
            var frame=bin.frame;
            float bite=frame.meals>0?Mathf.Clamp01((float)(WeaponPresentationTime-frame.swallowedAt)/.58f):1f;
            Vector3 delta=bin.Walking ? frame.feet-bin.home + Vector3.up*frame.lift : Vector3.zero;
            bin.model.position=bin.modelOrigin+delta;
            bin.marker.position=bin.markerOrigin+delta;
            bin.mouth=bin.homeMouth;
            bin.mouth.center+=delta;
            if (!bin.Walking)
            {
                if(bin.art!=null) bin.art.gameObject.SetActive(false);
                bin.shownMeals=0;
                return;
            }
            if (SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (bin.art==null)
            {
                bin.art=new GameObject("Walking "+bin.model.name).AddComponent<WalkingBinArt>();
                bin.art.Build(bin.homeMouth.size);
            }
            if (!bin.art.gameObject.activeSelf) bin.art.gameObject.SetActive(true);
            float grab=frame.caught==0?-1:Mathf.Clamp01((float)(WeaponPresentationTime-frame.grabbedAt)/BinTossSeconds);
            bin.art.Pose(bin.home+delta,frame.yaw,frame.stride,grab,bite);
            if (frame.meals!=bin.shownMeals)
            {
                bin.shownMeals=frame.meals;
                if(bite<1) bin.art.Swallow(bin.mouth.center+Vector3.up*bin.mouth.extents.y);
            }
        }

        void WalkBin(ArenaBin bin, ArenaBin other)
        {
            double now=Time.timeAsDouble;
            ref var frame=ref bin.frame;
            bool docking=frame.returning && (frame.feet-bin.home).sqrMagnitude<.0001f;
            float lift=docking ? 0f : .60f+.045f*Mathf.Abs(Mathf.Sin(frame.stride));
            frame.lift=Mathf.MoveTowards(frame.lift,lift,Time.deltaTime*2.8f);
            if (docking)
            {
                if(frame.lift<=0)
                {
                    // A returning shell can finish around a bystander. Require a fresh entry.
                    for(int i=0;i<motors.Length;i++)
                        bin.mustExit[i]=motors[i]!=null && TouchingBin(bin.homeMouth,motors[i],true);
                    frame.returning=false;
                }
                return;
            }
            if (frame.caught>0)
            {
                if (!session.State.IsParticipant(frame.caught-1)) { FreeBinVictim(bin); return; }
                if (now>=frame.grabbedAt+BinTossSeconds)
                {
                    SendToBin(frame.caught-1,bin);
                    frame.caught=0;
                    bin.waitUntil=now+.6;
                }
                return;
            }
            if (now<bin.waitUntil) return;
            if (bin.route.Count==0) ChooseBinRoute(bin,other);
            if (bin.route.Count!=0)
            {
                var to=bin.route.Peek();
                var next=Vector3.MoveTowards(frame.feet,to,(frame.returning?3.5f:BinSpeed)*Time.deltaTime);
                if (CrowdsOtherBin(bin,other,next))
                {
                    bin.route.Clear();
                    bin.waitUntil=now+.12;
                }
                else
                {
                    var delta=next-frame.feet;
                    if(delta.sqrMagnitude>.000001f)
                    {
                        frame.stride+=delta.magnitude*6;
                        frame.yaw=Mathf.MoveTowardsAngle(frame.yaw,Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,Time.deltaTime*350f);
                    }
                    frame.feet=next;
                    if ((to-next).sqrMagnitude<.0001f)bin.route.Dequeue();
                }
            }
            if (frame.active) TryGrabForBin(bin);
        }

        void TryGrabForBin(ArenaBin bin)
        {
            var reach=new Bounds(bin.frame.feet+Vector3.up*(bin.homeMouth.size.y*.68f),new Vector3(
                bin.homeMouth.size.x/.62f+.32f,bin.homeMouth.size.y*1.53f,bin.homeMouth.size.z/.62f+.32f));
            for(int slot=0;slot<motors.Length;slot++)
            {
                var player=session.Rules.Players[slot];
                if(!session.State.IsParticipant(slot)||player.respawnAt>0||player.carriedBy>=0||IsBinGrabbed(slot))continue;
                var box=motors[slot].GetComponent<BoxCollider>();
                if(!box.enabled||!reach.Intersects(box.bounds))continue;
                var center=box.bounds.center;
                Vector3 from=bin.frame.feet+Vector3.up*Mathf.Max(.4f,center.y-bin.frame.feet.y);
                Vector3 toward=center-from;
                bool blocked=false;
                foreach(var hit in Physics.RaycastAll(from,toward.normalized,toward.magnitude,~0,QueryTriggerInteraction.Ignore))
                    if(IsBinWall(hit.collider)){blocked=true;break;}
                if(blocked)continue;
                if(player.carry>=0)ReleaseCarry(slot);
                bin.frame.caught=slot+1;
                bin.frame.grabbedAt=Time.timeAsDouble;
                bin.frame.grabFrom=motors[slot].transform.position;
                if(toward.sqrMagnitude>.001f)bin.frame.yaw=Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg;
                motors[slot].Halt();
                contacts[slot].Clear();
                break;
            }
        }

        void PlaceBinVictim(int slot)
        {
            var bin=CatchingBin(slot);
            if(bin==null)return;
            float t=Mathf.Clamp01((float)((WeaponPresentationTime-bin.frame.grabbedAt)/BinTossSeconds));
            var bottom=bin.mouth.center;
            var front=Quaternion.Euler(0,bin.frame.yaw,0)*Vector3.forward;
            var lip=bottom+Vector3.up*(bin.mouth.extents.y+.22f);
            var hoisted=lip+front*(bin.mouth.extents.x+.42f);
            if(t<.48f)motors[slot].transform.position=Vector3.Lerp(bin.frame.grabFrom,hoisted,Mathf.SmoothStep(0,1,t/.48f));
            else
            {
                float u=(t-.48f)/.52f;
                motors[slot].transform.position=Vector3.Lerp(hoisted,bottom,u)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*1.1f);
            }
        }

        void FreeBinVictim(ArenaBin bin)
        {
            int slot=bin.frame.caught-1;
            if(slot<0)return;
            bin.frame.caught=0;
            if(motors[slot]==null)return;
            var safe=bin.frame.grabFrom;
            foreach(var fixture in bins)
            {
                var shell=fixture.mouth;
                shell.Expand(new Vector3(1.3f,1.4f,1.3f));
                if(shell.Contains(safe)) {safe=spawn[slot];break;}
            }
            motors[slot].Respawn(safe);
            motors[slot].Locked=false;
            respawns[slot]++;
        }

        void ReleaseRoamingBin()
        {
            foreach (var bin in bins)
            {
                if(bin.model==null)continue;
                if(net!=null && net.IsServer)FreeBinVictim(bin);
                bin.frame=default;
                bin.route.Clear();
                PoseBin(bin);
                if(bin.art!=null){Destroy(bin.art.gameObject);bin.art=null;}
            }
            binCells=null;
            binLinks=null;
        }

        bool IsBinWall(Collider collider)
        {
            if (!StaticObstacle(collider)) return false;
            foreach(var bin in bins)
                if(bin.model!=null && collider.transform.IsChildOf(bin.model))return false;
            return true;
        }

        bool BinFits(Vector3 feet) => BinFits(feet,bins[1].homeMouth.extents);

        bool BinFits(Vector3 feet,Vector3 stoveExtents)
        {
            var extents=Vector3.Max(bins[0].homeMouth.extents,stoveExtents);
            var half=new Vector3(extents.x/.62f,extents.y/.72f+.30f,extents.z/.62f);
            int count=Physics.OverlapBoxNonAlloc(feet+Vector3.up*(half.y+.11f),half,binWalls,
                Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(IsBinWall(binWalls[i]))return false;
            return count<binWalls.Length;
        }

        bool CrowdsOtherBin(ArenaBin bin,ArenaBin other,Vector3 position)
        {
            Vector3 otherPosition=other.Walking ? other.frame.feet : other.home;
            Vector3 offset=position-otherPosition;
            var separation=(bin.homeMouth.extents+other.homeMouth.extents)/.62f;
            return Mathf.Abs(offset.x)<separation.x+.04f && Mathf.Abs(offset.z)<separation.z+.04f;
        }

        Vector3 BinNode(int i)=>binGridStart+new Vector3(i%binColumns*BinStep,0,i/binColumns*BinStep);
        void BuildBinGrid()
        {
            binGridStart=new Vector3(kitchenFloor.min.x+BinStep/2,bins[0].home.y,kitchenFloor.min.z+BinStep/2);
            binColumns=Mathf.Max(1,Mathf.FloorToInt(kitchenFloor.size.x/BinStep));
            binRows=Mathf.Max(1,Mathf.FloorToInt(kitchenFloor.size.z/BinStep));
            binCells=new bool[binColumns*binRows];
            binLinks=new byte[binCells.Length];
            for(int i=0;i<binCells.Length;i++)binCells[i]=BinFits(BinNode(i));
            for(int i=0;i<binCells.Length;i++)
            {
                if(!binCells[i])continue;
                void Link(int next,byte forward,byte backward)
                {
                    if(!binCells[next]||!BinFits((BinNode(i)+BinNode(next))*.5f))return;
                    binLinks[i]|=forward;
                    binLinks[next]|=backward;
                }
                if(i%binColumns+1<binColumns)Link(i+1,1,2);
                if(i+binColumns<binCells.Length)Link(i+binColumns,4,8);
            }
        }

        void ChooseBinRoute(ArenaBin bin,ArenaBin other)
        {
            int nearest=-1;
            float best=float.PositiveInfinity;
            for(int i=0;i<binCells.Length;i++)
            {
                if(!binCells[i])continue;
                var p=BinNode(i);
                float d=(p-bin.frame.feet).sqrMagnitude;
                if(d>=best || CrowdsOtherBin(bin,other,p))continue;
                best=d; nearest=i;
            }
            if(nearest<0){bin.waitUntil=Time.timeAsDouble+.25;return;}

            // Alternate the serving island and cooking stations. Each bin starts on a different leg.
            Vector3 goal=bin.home;
            if(!bin.frame.returning)
            {
                switch(bin.patrolStop++%4)
                {
                    case 0:goal=Vector3.Lerp(tableCenter,stationSpots[3],.38f);break;
                    case 1:goal=Vector3.Lerp(stationSpots[0],tableCenter,.22f);break;
                    case 2:goal=Vector3.Lerp(tableCenter,stationSpots[1],.38f);break;
                    default:goal=Vector3.Lerp(stationSpots[1],tableCenter,.16f);break;
                }
                Vector2 jitter=UnityEngine.Random.insideUnitCircle*1.45f;
                goal+=new Vector3(jitter.x,0,jitter.y);
            }
            goal.y=bin.home.y;
            var parent=new int[binCells.Length];
            Array.Fill(parent,-1);
            var queue=new Queue<int>();queue.Enqueue(nearest);parent[nearest]=nearest;
            int target=nearest;
            best=float.PositiveInfinity;
            void Visit(int i,int next,byte flag)
            {
                if((binLinks[i]&flag)==0||parent[next]>=0||CrowdsOtherBin(bin,other,BinNode(next)))return;
                parent[next]=i;queue.Enqueue(next);
            }
            while(queue.Count>0)
            {
                int i=queue.Dequeue();
                float score=(BinNode(i)-goal).sqrMagnitude;
                if(score<best){best=score;target=i;}
                Visit(i,i+1,1);Visit(i,i-1,2);Visit(i,i+binColumns,4);Visit(i,i-binColumns,8);
            }
            var path=new Stack<Vector3>();
            for(int i=target;i!=nearest;i=parent[i])path.Push(BinNode(i));
            if((BinNode(nearest)-bin.frame.feet).sqrMagnitude>.0001f)bin.route.Enqueue(BinNode(nearest));
            while(path.Count>0)bin.route.Enqueue(path.Pop());
            if(bin.frame.returning && best<BinStep*BinStep*3 && !CrowdsOtherBin(bin,other,bin.home))bin.route.Enqueue(bin.home);
            if(bin.route.Count==0)bin.waitUntil=Time.timeAsDouble+.2;
        }
    }
}
