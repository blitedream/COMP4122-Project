using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed partial class PvpGame {
 readonly List<Vector3>[] botPaths={new List<Vector3>(),new List<Vector3>(),new List<Vector3>(),new List<Vector3>()};
 readonly float[] botPlanAt=new float[4],botUseAt=new float[4],botStuckAt=new float[4];
 readonly Vector3[] botPrevious=new Vector3[4],botGoals=new Vector3[4];
 const float GridStep=.55f;const int GridWidth=32,GridHeight=32;
 bool[] botWalkable;float navY;
 Vector3 GridPoint(int id)=>new Vector3(-8.5f+(id%GridWidth)*GridStep,navY,-20+(id/GridWidth)*GridStep);
 bool StaticObstacle(Collider c)=>!c.isTrigger&&c.GetComponentInParent<ThirdPersonController>()==null&&c.attachedRigidbody==null;
 void BuildBotGrid(){
  navY=spawn[0].y-.3f;botWalkable=new bool[GridWidth*GridHeight];
  for(int n=0;n<botWalkable.Length;n++){
   Vector3 p=GridPoint(n);bool blocked=Physics.OverlapBox(p+Vector3.up*.32f,new Vector3(.31f,.27f,.31f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore).Any(StaticObstacle);
   bool floor=Physics.RaycastAll(p+Vector3.up*.1f,Vector3.down,1.2f,~0,QueryTriggerInteraction.Ignore).Any(h=>StaticObstacle(h.collider));
   botWalkable[n]=!blocked&&floor;
  }
  if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pvpAiTest")>=0){var grid=new System.Text.StringBuilder();for(int z=0;z<GridHeight;z++){for(int x=0;x<GridWidth;x++)grid.Append(botWalkable[z*GridWidth+x]?'.':'#');grid.AppendLine();}Debug.Log("[PVP] NAVGRID y="+navY+"\n"+grid);}
 }
 int NearestNode(Vector3 target){int best=-1;float distance=float.MaxValue;for(int i=0;i<botWalkable.Length;i++)if(botWalkable[i]){Vector3 d=GridPoint(i)-target;d.y=0;if(d.sqrMagnitude<distance){distance=d.sqrMagnitude;best=i;}}return best;}
 List<Vector3> FindBotPath(Vector3 start,Vector3 goal,float reach,int slot,int opponent){
  int from=NearestNode(start),to=NearestNode(goal);var result=new List<Vector3>();if(from<0||to<0)return result;
  var open=new List<int>{from};var closed=new HashSet<int>();var previous=new Dictionary<int,int>();var costs=new Dictionary<int,float>{{from,0}};
  while(open.Count>0){int current=open.OrderBy(n=>costs[n]+Vector3.Distance(GridPoint(n),GridPoint(to))).First();open.Remove(current);if(current==to||FlatDistance(GridPoint(current),goal)<reach){for(int node=current;node!=from;node=previous[node])result.Add(GridPoint(node));result.Reverse();return result;}closed.Add(current);
   int x=current%GridWidth,z=current/GridWidth;int[] dx={1,-1,0,0},dz={0,0,1,-1};for(int d=0;d<4;d++){int nx=x+dx[d],nz=z+dz[d];if(nx<0||nx>=GridWidth||nz<0||nz>=GridHeight)continue;int next=nz*GridWidth+nx;if(!botWalkable[next]||closed.Contains(next))continue;if(Enumerable.Range(0,4).Any(j=>j!=slot&&j!=opponent&&FlatDistance(GridPoint(next),motors[j].transform.position)<.8f))continue;float cost=costs[current]+GridStep;if(!costs.ContainsKey(next)||cost<costs[next]){costs[next]=cost;previous[next]=current;if(!open.Contains(next))open.Add(next);}}
  }return result;
 }
 void TickBots(){
  if(session.Rules.MatchOver)return;if(!session.State.bots.Any(x=>x))return;if(botWalkable==null)BuildBotGrid();
  for(int slot=0;slot<4;slot++)if(session.State.bots[slot]){
   var rules=session.Rules;var player=rules.Players[slot];var position=motors[slot].transform.position;Vector3 goal=position;bool use=false;int opponent=-1,actionKind=-1,actionId=-1;
   if(player.held>=0){var held=rules.Foods[player.held];bool raw=!held.cooked&&((int)held.ingredient<2||(held.ingredient==Ingredient.Cheese&&rules.Stations.ContainsKey(2))||(held.ingredient==Ingredient.Tomato&&rules.Stations.ContainsKey(3)));goal=raw?stations[(int)held.ingredient]:plates[slot];actionKind=raw?1:2;actionId=raw?(int)held.ingredient:slot;use=true;}
   else{
    float best=float.MaxValue;foreach(var f in rules.Foods.Values){if(player.plate[(int)f.ingredient])continue;Vector3 point;
     if(f.location==Location.Ground&&foodPositions.TryGetValue(f.id,out point)){}
     else if(f.station>=0&&Time.timeAsDouble>=f.readyAt)point=stations[f.station];else continue;
     float distance=Vector3.Distance(position,point);if(distance<best){best=distance;goal=point;use=true;actionKind=f.location==Location.Ground?0:1;actionId=f.location==Location.Ground?f.id:f.station;}
    }
    if(!use){for(int j=0;j<4;j++)if(j!=slot&&!player.plate[j]){float d=Vector3.Distance(position,motors[j].transform.position);if(d<best){best=d;opponent=j;}}
     // If only our own ingredient is missing, join a fight so opponents can cut it off us.
     if(opponent<0)opponent=Enumerable.Range(0,4).Where(j=>j!=slot).OrderBy(j=>(session.State.bots[j]?0:100)+Vector3.Distance(position,motors[j].transform.position)).First();
     goal=motors[opponent].transform.position;
    }
   }
   if(Time.unscaledTime>=botPlanAt[slot]||Vector3.Distance(goal,botGoals[slot])>1){botGoals[slot]=goal;botPlanAt[slot]=Time.unscaledTime+.7f;botPaths[slot]=FindBotPath(position,goal,use?1f:.7f,slot,opponent);}
   var path=botPaths[slot];while(path.Count>0&&FlatDistance(position,path[0])<.3f)path.RemoveAt(0);
   Vector3 waypoint=path.Count>0?path[0]:goal;Vector3 direction=waypoint-position;direction.y=0;
   var frame=new InputFrame{sequence=inputs[slot].sequence+1,yaw=0};
   bool close=use?(actionKind==1?StationDistance(slot,actionId)<StationLimit(actionId):Reach(slot,goal)<1f):FlatDistance(position,goal)<.72f&&Mathf.Abs(position.y-goal.y)<1;
   if(!close&&direction.sqrMagnitude>.01f)frame.move=new Vector2(direction.normalized.x,direction.normalized.z);
   motors[slot].OverrideFacing=opponent>=0&&FlatDistance(position,goal)<1.5f;
   if(opponent>=0&&FlatDistance(position,goal)<1.3f&&Mathf.Abs(position.y-goal.y)<1){frame.attack=true;
    // The blade is on the right. Face tangentially rather than pointing the body at the victim.
    Vector3 target=goal-position;float yaw=Mathf.Atan2(target.x,target.z)*Mathf.Rad2Deg-90;
    motors[slot].FacingYaw=yaw;
    if(FlatDistance(position,goal)<.72f)frame.move=Vector2.zero;
   }
   if(use&&close&&Time.unscaledTime>=botUseAt[slot]){botUseAt[slot]=Time.unscaledTime+.4f;InteractTarget(slot,actionKind,actionId);}
   if(Time.unscaledTime>botStuckAt[slot]){if((frame.move.sqrMagnitude>.1f&&FlatDistance(position,botPrevious[slot])<.15f)||(opponent>=0&&goal.y-position.y>.8f&&FlatDistance(position,goal)<1.5f)){frame.jump=true;botPlanAt[slot]=0;}botPrevious[slot]=position;botStuckAt[slot]=Time.unscaledTime+1.2f;}
   Accept(slot,frame);
  }
 }
 static float FlatDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
}
}
