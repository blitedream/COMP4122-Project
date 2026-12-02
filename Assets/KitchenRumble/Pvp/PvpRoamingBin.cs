using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        [Serializable] public struct BinEventFrame
        {
            public bool active;
            public int caught, meals; // zero or seat + 1
            public Vector3 feet, grabFrom;
            public float yaw, stride;
            public double grabbedAt, swallowedAt;
        }

        const float BinStep = .75f, BinSpeed = 2.9f, BinTossSeconds = .95f;
        BinEventFrame roamingBin;
        Transform binModel, binMarker;
        Vector3 binHomeBase, binHomeModel, binHomeMarker;
        Bounds binHomeMouth;
        WalkingBinArt binArt;
        int shownMeals;
        double waitAfterMeal;
        readonly Queue<Vector3> binRoute = new Queue<Vector3>();
        bool[] binCells;
        int binColumns, binRows;
        Vector3 binGridStart;
        readonly Collider[] binWalls = new Collider[64];

        bool IsBinGrabbed(int slot) => roamingBin.active && roamingBin.caught == slot + 1;

        void TickRoamingBin(bool active)
        {
            if (binModel == null) return;
            if (!active) { ReleaseRoamingBin(); return; }
            if (net.IsServer)
            {
                if (!roamingBin.active)
                {
                    roamingBin = new BinEventFrame {active=true, feet=binHomeBase, yaw=-90f};
                    BuildBinGrid();
                }
                WalkAndEat();
            }
            else
            {
                if (world == null || !world.binEvent.active) { ReleaseRoamingBin(); return; }
                roamingBin = world.binEvent;
            }

            double now = WeaponPresentationTime;
            float bite = roamingBin.meals > 0 ? Mathf.Clamp01((float)(now-roamingBin.swallowedAt)/.58f) : 1;
            Vector3 lift = Vector3.up * (.60f + .045f * Mathf.Abs(Mathf.Sin(roamingBin.stride)) - .11f * Mathf.Sin(bite*Mathf.PI));
            Vector3 delta = roamingBin.feet - binHomeBase + lift;
            binModel.position = binHomeModel + delta;
            binBase = binHomeBase + delta;
            binMouth.center = binHomeMouth.center + delta;
            binMarker.position = binHomeMarker + delta;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (binArt == null)
            {
                binArt = new GameObject("Walking rubbish bin").AddComponent<WalkingBinArt>();
                binArt.Build(binHomeMouth.size);
            }
            float grab = roamingBin.caught == 0 ? -1f : Mathf.Clamp01((float)(now-roamingBin.grabbedAt)/BinTossSeconds);
            binArt.Pose(binBase,roamingBin.yaw,roamingBin.stride,grab,bite);
            if (roamingBin.meals != shownMeals)
            {
                shownMeals = roamingBin.meals;
                if (bite < 1) binArt.Swallow(binMouth.center+Vector3.up*binMouth.extents.y);
            }
        }

        void WalkAndEat()
        {
            double now = Time.timeAsDouble;
            if (roamingBin.caught != 0)
            {
                if (now >= roamingBin.grabbedAt + BinTossSeconds)
                {
                    SendToBin(roamingBin.caught-1);
                    roamingBin.caught=0;
                    waitAfterMeal=now+.6;
                }
                return;
            }
            if (now < waitAfterMeal) return;
            if (binRoute.Count==0) ChooseBinRoute();
            if (binRoute.Count!=0)
            {
                Vector3 to=binRoute.Peek();
                var next=Vector3.MoveTowards(roamingBin.feet,to,BinSpeed*Time.deltaTime);
                Vector3 step=next-roamingBin.feet;
                if(step.sqrMagnitude>.00001f)
                {
                    roamingBin.stride+=step.magnitude*6;
                    roamingBin.yaw=Mathf.MoveTowardsAngle(roamingBin.yaw,Mathf.Atan2(step.x,step.z)*Mathf.Rad2Deg,Time.deltaTime*350f);
                }
                roamingBin.feet=next;
                if ((to-next).sqrMagnitude<.0001f) binRoute.Dequeue();
            }
            // Leave time to land in the basket before the normal stationary prop returns.
            if (activeKitchenEvent.endsAt-now < BinTossSeconds) return;
            for (int slot=0;slot<motors.Length;slot++)
            {
                var player=session.Rules.Players[slot];
                if (!session.State.IsParticipant(slot) || player.respawnAt>0 || player.carriedBy>=0) continue;
                Bounds body=motors[slot].GetComponent<BoxCollider>().bounds;
                var reach=new Bounds(roamingBin.feet+Vector3.up*(binHomeMouth.size.y*.68f),new Vector3(
                    binHomeMouth.size.x/.62f+.32f, binHomeMouth.size.y*1.53f,binHomeMouth.size.z/.62f+.32f));
                if (!reach.Intersects(body)) continue;
                Vector3 from=roamingBin.feet+Vector3.up*Mathf.Max(.4f,body.center.y-roamingBin.feet.y);
                Vector3 toward=body.center-from;
                bool blocked=false;
                foreach(var hit in Physics.RaycastAll(from,toward.normalized,toward.magnitude,~0,QueryTriggerInteraction.Ignore))
                    if(IsBinWall(hit.collider)){blocked=true;break;}
                if(blocked)continue;
                if (player.carry>=0) ReleaseCarry(slot);
                roamingBin.caught=slot+1;
                roamingBin.grabbedAt=now;
                roamingBin.grabFrom=motors[slot].transform.position;
                if(toward.sqrMagnitude>.001f) roamingBin.yaw=Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg;
                motors[slot].Halt();
                contacts[slot].Clear();
                break;
            }
        }

        void PlaceBinVictim(int slot)
        {
            float t=Mathf.Clamp01((float)((WeaponPresentationTime-roamingBin.grabbedAt)/BinTossSeconds));
            var bottom=binMouth.center;
            var front=Quaternion.Euler(0,roamingBin.yaw,0)*Vector3.forward;
            var lip=bottom+Vector3.up*(binMouth.extents.y+.22f);
            var hoisted=lip+front*(binMouth.extents.x+.42f);
            if(t<.48f) motors[slot].transform.position=Vector3.Lerp(roamingBin.grabFrom,hoisted,Mathf.SmoothStep(0,1,t/.48f));
            else
            {
                float u=(t-.48f)/.52f;
                motors[slot].transform.position=Vector3.Lerp(hoisted,bottom,u)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*1.1f);
            }
        }

        void ReleaseRoamingBin()
        {
            if (!roamingBin.active) return;
            if (roamingBin.caught!=0)
            {
                int slot=roamingBin.caught-1;
                var motor=motors[slot];
                if (motor!=null)
                {
                    // The original bin may be returning to the spot where it caught this player.
                    var homeShell=new Bounds(binHomeMouth.center,
                        new Vector3(binHomeMouth.size.x/.62f+1.3f,binHomeMouth.size.y/.72f+1.4f,binHomeMouth.size.z/.62f+1.3f));
                    var safe=homeShell.Contains(roamingBin.grabFrom)?spawn[slot]:roamingBin.grabFrom;
                    motor.Respawn(safe);
                    motor.Locked=false;
                }
            }
            if(binModel!=null)binModel.position=binHomeModel;
            if(binMarker!=null)binMarker.position=binHomeMarker;
            binBase=binHomeBase;
            binMouth=binHomeMouth;
            binRoute.Clear();
            binCells=null;
            if(binArt!=null){binArt.gameObject.SetActive(false);Destroy(binArt.gameObject);binArt=null;}
            roamingBin=default;
            shownMeals=0;
            waitAfterMeal=0;
        }

        bool IsBinWall(Collider c) => StaticObstacle(c) && !c.transform.IsChildOf(binModel);

        bool BinFits(Vector3 feet)
        {
            // Follow the footprint of the original model. Its body translates without rotating.
            var half=new Vector3(binHomeMouth.extents.x/.62f,binHomeMouth.extents.y/.72f+.30f,binHomeMouth.extents.z/.62f);
            int n=Physics.OverlapBoxNonAlloc(feet+Vector3.up*(half.y+.11f),half,binWalls,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(IsBinWall(binWalls[i]))return false;
            return n<binWalls.Length;
        }

        Vector3 BinNode(int i) => binGridStart+new Vector3(i%binColumns*BinStep,0,i/binColumns*BinStep);
        void BuildBinGrid()
        {
            binGridStart=new Vector3(kitchenFloor.min.x+BinStep/2,binHomeBase.y,kitchenFloor.min.z+BinStep/2);
            binColumns=Mathf.Max(1,Mathf.FloorToInt(kitchenFloor.size.x/BinStep));
            binRows=Mathf.Max(1,Mathf.FloorToInt(kitchenFloor.size.z/BinStep));
            binCells=new bool[binColumns*binRows];
            for(int i=0;i<binCells.Length;i++)
                binCells[i]=BinFits(BinNode(i));
        }

        void ChooseBinRoute()
        {
            int nearest=-1;
            float best=float.PositiveInfinity;
            for(int i=0;i<binCells.Length;i++)
            {
                if(!binCells[i])continue;
                float d=(BinNode(i)-roamingBin.feet).sqrMagnitude;
                if(d>=best)continue;
                best=d;nearest=i;
            }
            if(nearest<0)return;
            var parent=new int[binCells.Length];
            Array.Fill(parent,-1);
            var queue=new Queue<int>();queue.Enqueue(nearest);parent[nearest]=nearest;
            int target=nearest,choices=0;
            void Visit(int next,int from)
            {
                if(!binCells[next]||parent[next]>=0||!BinFits((BinNode(next)+BinNode(from))*.5f))return;
                parent[next]=from;queue.Enqueue(next);
            }
            while(queue.Count>0)
            {
                int i=queue.Dequeue(),x=i%binColumns,z=i/binColumns;
                float distance=(BinNode(i)-roamingBin.feet).sqrMagnitude;
                if(distance>12 && UnityEngine.Random.Range(0,++choices)==0) target=i;
                if(x>0)Visit(i-1,i);
                if(x+1<binColumns)Visit(i+1,i);
                if(z>0)Visit(i-binColumns,i);
                if(z+1<binRows)Visit(i+binColumns,i);
            }
            var path=new Stack<Vector3>();
            for(int i=target;i!=nearest;i=parent[i])path.Push(BinNode(i));
            binRoute.Enqueue(BinNode(nearest));
            while(path.Count>0)binRoute.Enqueue(path.Pop());
        }
    }
}
