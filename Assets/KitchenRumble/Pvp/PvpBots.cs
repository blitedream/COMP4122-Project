using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed partial class PvpGame {
 readonly List<Vector3>[] botPaths={new List<Vector3>(),new List<Vector3>(),new List<Vector3>(),new List<Vector3>()};
 readonly float[] botPlanAt=new float[4],botUseAt=new float[4],botStuckAt=new float[4];
 readonly Vector3[] botPrevious=new Vector3[4],botGoals=new Vector3[4];
 readonly float[] botProbeAt = new float[4], botJumpAt = new float[4], botSteerUntil = new float[4];
 readonly Vector2[] botJumpSteering = new Vector2[4];
 readonly int[] botLastHits = new int[4];
 readonly RaycastHit[] botProbeHits = new RaycastHit[24];
 readonly Collider[] botClearance = new Collider[24];
 readonly Vector3[] botApproach = new Vector3[4];
 const float GridStep=.55f;
 int GridWidth=32,GridHeight=32;
 Vector2 gridOrigin=new Vector2(-8.5f,-20f);
 bool[] botWalkable;float[] navHeights;
 Vector3 GridPoint(int id)=>new Vector3(gridOrigin.x+(id%GridWidth)*GridStep,navHeights[id],gridOrigin.y+(id/GridWidth)*GridStep);
 bool StaticObstacle(Collider c)=>!c.isTrigger&&c.GetComponentInParent<ThirdPersonController>()==null&&c.attachedRigidbody==null;
 void BuildBotGrid(){
  var kitchen=GameObject.Find("kitchen");
  if(kitchen!=null){
   var tiles=kitchen.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("floor_kitchen",System.StringComparison.Ordinal));
   Bounds floorBounds=default;
   foreach(var tile in tiles){if(floorBounds.size==Vector3.zero)floorBounds=tile.bounds;else floorBounds.Encapsulate(tile.bounds);}
   if(floorBounds.size.x>GridStep && floorBounds.size.z>GridStep){
    gridOrigin=new Vector2(floorBounds.min.x+GridStep*.5f,floorBounds.min.z+GridStep*.5f);
    GridWidth=Mathf.CeilToInt(floorBounds.size.x/GridStep);
    GridHeight=Mathf.CeilToInt(floorBounds.size.z/GridStep);
   }
  }
  botWalkable=new bool[GridWidth*GridHeight];
  navHeights=new float[botWalkable.Length];
  float probeTop=tableCenter.y+1.4f;
  for(int n=0;n<botWalkable.Length;n++){
   Vector3 probe=GridPoint(n);probe.y=probeTop;
   float floor=float.NegativeInfinity;
   Vector3 normal=Vector3.up;
   foreach(var hit in Physics.RaycastAll(probe,Vector3.down,9f,~0,QueryTriggerInteraction.Ignore)){
    if(StaticObstacle(hit.collider)&&hit.normal.y>.8f&&hit.point.y>floor){floor=hit.point.y;normal=hit.normal;}
   }
   if(float.IsNegativeInfinity(floor))continue;
   navHeights[n]=floor;
   // Keep the uphill corner of the clearance box above the supporting ramp.
   float footprintRise=.30f*(Mathf.Abs(normal.x)+Mathf.Abs(normal.z))/normal.y;
   Vector3 body=GridPoint(n)+Vector3.up*(.49f+footprintRise);
   botWalkable[n]=!Physics.OverlapBox(body,new Vector3(.3f,.42f,.3f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore).Any(StaticObstacle);
  }
  if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pvpAiTest")>=0){var grid=new System.Text.StringBuilder();for(int z=0;z<GridHeight;z++){for(int x=0;x<GridWidth;x++)grid.Append(botWalkable[z*GridWidth+x]?'.':'#');grid.AppendLine();}Debug.Log("[PVP] NAVGRID y="+probeTop+"\n"+grid);}
 }
 int NearestNode(Vector3 target){int best=-1;float distance=float.MaxValue;for(int i=0;i<botWalkable.Length;i++)if(botWalkable[i]){Vector3 d=GridPoint(i)-target;d.y*=.45f;if(d.sqrMagnitude<distance){distance=d.sqrMagnitude;best=i;}}return best;}
 List<Vector3> FindBotPath(Vector3 start,Vector3 goal,float reach,int slot,int opponent){
  int from=NearestNode(start),to=NearestNode(goal);var result=new List<Vector3>();if(from<0||to<0)return result;
  var open=new List<int>{from};var closed=new HashSet<int>();var previous=new Dictionary<int,int>();var costs=new Dictionary<int,float>{{from,0}};
  int[] dx={1,-1,0,0},dz={0,0,1,-1};
  while(open.Count>0){
   int bestIndex=0;float lowest=float.MaxValue;
   for(int n=0;n<open.Count;n++){
    int node=open[n];float score=costs[node]+FlatDistance(GridPoint(node),GridPoint(to));
    if(score<lowest){lowest=score;bestIndex=n;}
   }
   int current=open[bestIndex];open.RemoveAt(bestIndex);
   if(current==to||FlatDistance(GridPoint(current),goal)<reach){
    for(int node=current;node!=from;node=previous[node])result.Add(GridPoint(node));
    result.Reverse();return result;
   }
   closed.Add(current);
   int x=current%GridWidth,z=current/GridWidth;
   for(int d=0;d<4;d++){
    int nx=x+dx[d],nz=z+dz[d];
    if(nx<0||nx>=GridWidth||nz<0||nz>=GridHeight)continue;
    int next=nz*GridWidth+nx;
    if(!botWalkable[next]||closed.Contains(next))continue;
    float rise=navHeights[next]-navHeights[current];
    if(rise>motors[slot].jumpHeight+.3f)continue;
    // A soft cost keeps the aisle usable if someone briefly stands in it.
    float cost=costs[current]+GridStep+Mathf.Max(0,rise);
    for(int j=0;j<4;j++)
     if(j!=slot&&j!=opponent&&session.Rules.Players[j].respawnAt<=0&&FlatDistance(GridPoint(next),motors[j].transform.position)<.8f)cost+=1.4f;
    if(costs.TryGetValue(next,out var known)&&known<=cost)continue;
    costs[next]=cost;previous[next]=current;if(!open.Contains(next))open.Add(next);
   }
  }return result;
 }
 void TickBots(){
  if(session.Rules.MatchOver)return;if(!session.State.bots.Any(x=>x))return;if(botWalkable==null)BuildBotGrid();
  for(int slot=0;slot<4;slot++)if(session.State.bots[slot]){
   var rules=session.Rules;var player=rules.Players[slot];var position=motors[slot].transform.position;Vector3 goal=position;bool use=false;int opponent=-1,actionKind=-1,actionId=-1;
   if(player.respawnAt>0||player.carriedBy>=0||rules.IsStunned(slot,Time.timeAsDouble))continue;
   if(player.held>=0){var held=rules.Foods[player.held];bool raw=!held.cooked;goal=raw?stations[(int)held.ingredient]:plates[slot];actionKind=raw?1:2;actionId=raw?(int)held.ingredient:slot;use=true;}
   else{
    float best=float.MaxValue;foreach(var f in rules.Foods.Values){if(f.charred||player.plate[(int)f.ingredient])continue;Vector3 point;
     if(f.location==Location.Ground&&foodPositions.TryGetValue(f.id,out point)){}
     else if(f.station>=0&&Time.timeAsDouble>=f.readyAt)point=stations[f.station];else continue;
     bool needsCooking=!f.cooked&&f.location==Location.Ground;
     if(needsCooking&&(!rules.Stations.TryGetValue((int)f.ingredient,out var appliance)||appliance.food>=0))continue;
     // A ready ingredient saves a trip to the appliance and advances the plate now.
     float distance=Vector3.Distance(position,point)+(needsCooking?2f:0f);if(distance<best){best=distance;goal=point;use=true;actionKind=f.location==Location.Ground?0:1;actionId=f.location==Location.Ground?f.id:f.station;}
    }
    if(!use){for(int j=0;j<4;j++)if(j!=slot&&rules.Players[j].respawnAt<=0&&!player.plate[(int)rules.Players[j].ingredient]){float d=Vector3.Distance(position,motors[j].transform.position);if(d<best){best=d;opponent=j;}}
     // If only our own ingredient is missing, join a fight so opponents can cut it off us.
     if(opponent<0) {
      for(int j=0;j<4;j++) {
       if(j==slot||rules.Players[j].respawnAt>0)continue;
       float distance=Vector3.Distance(position,motors[j].transform.position)+(session.State.bots[j]?0f:8f);
       if(distance<best){best=distance;opponent=j;}
      }
     }
     if(opponent>=0)goal=motors[opponent].transform.position;
    }
   }
   float useRange = actionKind == 1 ? StationLimit(actionId) : 1f;
   if(Time.unscaledTime>=botPlanAt[slot]||Vector3.Distance(goal,botGoals[slot])>1){
    botGoals[slot]=goal;
    botPlanAt[slot]=Time.unscaledTime+.7f;
    botApproach[slot]=use && goal.y-position.y > InteractionHeight-.4f ? FindPickupApproach(slot,goal,useRange) : goal;
    float arrivalRadius = use ? useRange : .7f;
    if (botApproach[slot] != goal) arrivalRadius = .25f;
    botPaths[slot]=FindBotPath(position,botApproach[slot],arrivalRadius,slot,opponent);
   }
   var path=botPaths[slot];while(path.Count>0&&FlatDistance(position,path[0])<.3f)path.RemoveAt(0);
   Vector3 waypoint=path.Count>0?path[0]:botApproach[slot];Vector3 direction=waypoint-position;direction.y=0;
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
   if(Time.unscaledTime>botStuckAt[slot]){if(frame.move.sqrMagnitude>.1f&&FlatDistance(position,botPrevious[slot])<.15f)botPlanAt[slot]=0;botPrevious[slot]=position;botStuckAt[slot]=Time.unscaledTime+1.2f;}
   float stepRise = path.Count > 0 && FlatDistance(position,waypoint) < 1.2f ? waypoint.y + motors[slot].hoverHeight - position.y : 0f;
   PlanBotJump(slot, frame, goal, opponent, use, close, stepRise, useRange);
   Accept(slot,frame);
  }
 }

 Vector3 FindPickupApproach(int slot, Vector3 goal, float range)
 {
  var motor = motors[slot];
  var position = motor.transform.position;
  var bounds = motor.GetComponent<BoxCollider>().bounds;
  float best = float.PositiveInfinity;
  Vector3 approach = goal;
  // Test the standing volume up through the lowest height where E works.
  // The center of a high wall cabinet often has no headroom, while its edge does.
  for (int n = 0; n < botWalkable.Length; n++)
  {
   if (!botWalkable[n]) continue;
   var point = GridPoint(n) + Vector3.up * motor.hoverHeight;
   if (FlatDistance(point,goal) >= range - .12f) continue;
   float rise = Mathf.Max(0f, goal.y - InteractionHeight + .2f - point.y);
   if (rise > motor.jumpHeight * .9f) continue;
   float cost = FlatDistance(position,point) + rise;
   if (cost >= best) continue;
   var half = bounds.extents * .95f;
   half.y += rise * .5f;
   Vector3 center = point + (bounds.center - position) + Vector3.up * (rise * .5f);
   int count = Physics.OverlapBoxNonAlloc(center,half,botClearance,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
   bool clear = true;
   for(int i=0;i<count;i++) if(StaticObstacle(botClearance[i])) {clear=false;break;}
   if (clear) {best=cost;approach=point;}
  }
  return approach;
 }

 void PlanBotJump(int slot, InputFrame input, Vector3 goal, int opponent, bool targetingFood, bool close, float stepRise, float useRange)
 {
  var motor = motors[slot];
  var player = session.Rules.Players[slot];
  float now = Time.time;
  if (motor.Locked)
  {
   botSteerUntil[slot] = 0f;
   return;
  }
  // Hold heading through takeoff so a fresh path cannot steer the bot off the ledge.
  if (now < botSteerUntil[slot] && !(targetingFood && close))
   input.move = botJumpSteering[slot];
  if (now < botProbeAt[slot]) return;
  botProbeAt[slot] = now + .12f;
  bool hit = player.weaponHits > botLastHits[slot];
  botLastHits[slot] = player.weaponHits;
  if (now < botJumpAt[slot] || motor.IsAirborne || (targetingFood && close) || motor.jumpHeight <= 0f) return;

  var bounds = motor.GetComponent<BoxCollider>().bounds;
  Vector3 center = bounds.center;
  Vector3 delta = goal - motor.transform.position;
  Vector3 towardGoal = Vector3.ProjectOnPlane(delta, Vector3.up);
  float climb = motor.jumpHeight * .9f;
  float takeoffDistance = motor.moveSpeed * Mathf.Sqrt(2f * climb / Mathf.Max(1f, motor.gravity));
  bool elevated = delta.y > .65f && delta.y <= climb && towardGoal.magnitude < takeoffDistance;
  // A pickup above a counter can be reached before the apex, even when the top is too high to land on.
  float pickupRise = delta.y - InteractionHeight + .2f;
  bool atApproach = botApproach[slot] == goal || FlatDistance(motor.transform.position,botApproach[slot]) < .35f;
  bool jumpToInteract = targetingFood && atApproach && delta.y > InteractionHeight && pickupRise <= climb && towardGoal.magnitude < useRange;
  if (jumpToInteract) input.move = Vector2.zero;
  bool dodge = hit && opponent >= 0 && towardGoal.sqrMagnitude < 2.25f;
  Vector3 heading = elevated ? towardGoal.normalized : new Vector3(input.move.x, 0f, input.move.y);
  float reach = Mathf.Max(bounds.extents.x, bounds.extents.z) + Mathf.Min(takeoffDistance * .5f, 1.2f);
  Vector3 front = new Vector3(center.x, bounds.min.y + .12f, center.z);
  bool step = heading.sqrMagnitude > .01f &&
   ((stepRise > .25f && stepRise <= climb) || BotObstacle(front, heading, reach) || BotObstacle(center, heading, reach));
  if (!jumpToInteract && !elevated && !step && !dodge) return;
  Vector3 head = new Vector3(center.x, bounds.max.y + .03f, center.z);
  if (BotObstacle(head, Vector3.up, jumpToInteract ? pickupRise : climb)) return;
  if (heading.sqrMagnitude > .01f && BotObstacle(front + Vector3.up * climb, heading, reach)) return;

  input.jump = true;
  botJumpAt[slot] = now + (dodge ? 3.2f + slot * .2f : 1.1f);
  if (jumpToInteract || elevated || step)
  {
   botJumpSteering[slot] = jumpToInteract ? Vector2.zero : new Vector2(heading.x, heading.z);
   input.move = botJumpSteering[slot];
   botSteerUntil[slot] = now + .12f + Mathf.Sqrt(2f * climb / Mathf.Max(1f, motor.gravity));
  }
 }

 bool BotObstacle(Vector3 origin, Vector3 direction, float distance)
 {
  int count = Physics.RaycastNonAlloc(origin, direction, botProbeHits, distance, ~0, QueryTriggerInteraction.Ignore);
  for (int i = 0; i < count; i++)
   if (StaticObstacle(botProbeHits[i].collider)) return true;
  return false;
 }

 static float FlatDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
}
}
