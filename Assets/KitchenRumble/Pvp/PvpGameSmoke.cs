using System;
using System.Linq;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed partial class PvpGame {
 bool matchSmoke=Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpMatchSmoke")>=0||PvpGame.EditorMatchRequested;
 int testStage;float stageAt,smokeStarted;int smokeKind, sampleFood;float nextTestAction;bool smokeDone;
 float nextDiagnostic;
 const int SingleTapStage = 12;
 bool smokeTapIssued, observedTapStage, observedPartialDecay;
 Vector3[] initialSmoke=new Vector3[4];
 void SmokeInput(InputFrame input){
  if(!matchSmoke)return;
  int stage=net.IsServer?testStage:world?.testStage??0;
  input.move=stage==1?new Vector2(.35f,0):Vector2.zero;
  input.yaw=0;input.jump=false;input.shift=stage==8;input.attack=stage==2;
  if(stage==SingleTapStage && local==1){
   if(!smokeTapIssued){queuedAttackPress=true;smokeTapIssued=true;}
   input.attackPressed=queuedAttackPress;
  }
  bool use=stage==3||stage==4||stage==6||stage==10;
  if(stage==11&&local==1&&torch!=null&&world!=null){
   // Approach what the player sees, without consulting the interaction target.
   Vector3 nozzle=torch.CheesePoint;
   Vector3 aisle=Vector3.ProjectOnPlane(tableCenter-nozzle,Vector3.up).normalized;
   Vector3 position=world.actors[local].position;
   Vector3 offset=Vector3.ProjectOnPlane(nozzle+aisle*.55f-position,Vector3.up);
   input.yaw=motors[local].ViewYaw;
   Vector3 toward=Quaternion.Euler(0,-input.yaw,0)*offset;
   input.move=Vector2.ClampMagnitude(new Vector2(toward.x,toward.z),1f);
   // Tap E while approaching: the host checks range against the stationary work point.
   use=Vector3.ProjectOnPlane(nozzle-position,Vector3.up).magnitude<=StationLimit(2)
       && Mathf.Abs(nozzle.y-position.y)<=InteractionHeight;
   if(offset.magnitude<.27f)input.move=Vector2.zero;
  }
  queuedInteract|=use&&local==1&&Time.unscaledTime>nextTestAction;
  input.interact=queuedInteract;if(input.interact)nextTestAction=Time.unscaledTime+.35f;
 }
 void SmokeTick(){if(!matchSmoke||smokeDone)return;if(Time.realtimeSinceStartup>160){Debug.LogError("[PVP] MATCH SMOKE FAIL timeout stage="+testStage+" local="+local);smokeDone=true;Application.Quit(3);return;}if(!bound)return;
 if(world!=null&&world.over){
  if(world.winner!=1 || world.players[1].burgers!=1 || world.players[1].plate.Any(filled=>filled)){
   Debug.LogError("[PVP] MATCH SMOKE FAIL incorrect recipient, credit, or plate reset");
   smokeDone=true;Application.Quit(5);return;
  }
  if(smokeStarted==0)smokeStarted=Time.realtimeSinceStartup;float quitAfter=PvpGame.EditorPlaytest?5f:2f;if(Time.realtimeSinceStartup-smokeStarted>quitAfter){Debug.Log("[PVP] MATCH SMOKE PASS winner="+world.winner+" local="+local);smokeDone=true;Application.Quit(0);}return;}
 if(world!=null && world.testStage==SingleTapStage){
  observedTapStage=true;
  if(world.players.Any(player=>player.hits>0 && player.hits<1))observedPartialDecay=true;
 }
 if(observedTapStage && world!=null && world.testStage==2){
  if(!observedPartialDecay){
   Debug.LogError("[PVP] MATCH SMOKE FAIL no partial decay received after a single hit");Application.Quit(5);return;
  }
  Debug.Log("[PVP] DECAY VERIFIED fractional progress in replicated world");
  observedTapStage=false;
 }
 if(!net.IsServer)return;
 float age=Time.unscaledTime-stageAt;
 if(Time.unscaledTime>nextDiagnostic){nextDiagnostic=Time.unscaledTime+4;Debug.Log("[PVP] DIAG stage="+testStage+" pos="+motors[1].transform.position+" held="+session.Rules.Players[1].held+" plate="+plates[1]+" reach="+Reach(1,plates[1])+" feedback="+feedback[1]+" hits="+string.Join(",",session.Rules.Players.Select(p=>p.hits))+" sources="+string.Join(",",session.Rules.Foods.Values.Select(f=>f.source).Distinct()));}
 if(testStage==0){if(torch==null||sink==null){Debug.LogError("[PVP] MATCH SMOKE FAIL scene torch or sink unbound");Application.Quit(5);return;}for(int i=0;i<4;i++)initialSmoke[i]=motors[i].transform.position;Stage(1);}
 else if(testStage==1&&age>2){for(int i=0;i<4;i++){Vector3 travel=initialSmoke[i]-motors[i].transform.position;float moved=new Vector2(travel.x,travel.z).magnitude;if(moved<.25f){Debug.LogError("[PVP] No movement slot="+i);Application.Quit(4);return;}Debug.Log("[PVP] MOVEMENT VERIFIED slot="+i+" distance="+moved);}
  Stage(8);
 }
 else if(testStage==8&&age>1.1f){Stage(9);}
 else if(testStage==9&&age>.6f){
  for(int i=0;i<4;i++){if(motors[i].DashSerial<1){Debug.LogError("[PVP] DASH INPUT FAIL slot="+i);Application.Quit(6);return;}Debug.Log("[PVP] CHARGED DASH VERIFIED slot="+i);}
  // Fixtures place actors together; attacks still use the production blade-contact and network-input paths.
  PlaceSmokeCombatants();Stage(SingleTapStage);
 }
 else if(testStage==SingleTapStage && age>6.8f){
  var players=session.Rules.Players;
  if(turns[1]!=1 || !players.Any(player=>player.weaponHits==1) || players.Any(player=>player.weaponHits>1 || player.hits!=0)){
   Debug.LogError("[PVP] MATCH SMOKE FAIL single tap: swings="+turns[1]+" hits="+string.Join(",",players.Select(player=>player.weaponHits)));
   Application.Quit(5);return;
  }
  Debug.Log("[PVP] SINGLE TAP VERIFIED one client click, one swing, at most one hit per target");
  PlaceSmokeCombatants();Stage(2);
 }
 else if(testStage==2&&session.Rules.Foods.Values.Select(f=>f.source).Distinct().Count()==4){Debug.Log("[PVP] FOUR SOURCES DROPPED via blade contacts");for(int i=0;i<4;i++)Teleport(i,spawn[i]+Vector3.right*3);smokeKind=0;PreparePickup();}
 else if(testStage==3&&session.Rules.Players[1].held>=0){
  var food=session.Rules.Foods[session.Rules.Players[1].held];
  if(food.id!=sampleFood || (int)food.ingredient!=smokeKind || food.cooked){
   Debug.LogError("[PVP] MATCH SMOKE FAIL incorrect raw pickup");Application.Quit(5);return;
  }
  Vector3 stand;
  switch(food.ingredient){
   case Ingredient.Bun: stand=ovenMouth+ovenFront*.8f+Vector3.up*.35f; break;
   case Ingredient.Patty: stand=stations[1]+Vector3.forward*.8f+Vector3.up*.35f; break;
   case Ingredient.Cheese: Stage(11);return;
   default: stand=sink.BowlPoint+sink.Front*.45f; break;
  }
  Teleport(1,stand);Stage(4);
 }
 else if(testStage==11){
  if(session.Rules.Stations[2].food==sampleFood&&session.Rules.Players[1].held<0){
   Vector3 nozzle=torch.CheesePoint;
   Vector3 gap=motors[1].transform.position-nozzle;
   float flat=new Vector2(gap.x,gap.z).magnitude;
   if(StationDistance(1,2)>StationLimit(2)||Vector3.Distance(nozzle,stations[2])>.5f){
    Debug.LogError("[PVP] MATCH SMOKE FAIL torch visual and reachable interaction diverge: "+gap);
    Application.Quit(5);return;
   }
   Debug.Log("[PVP] CHEESE placed from aisle by client: flat="+flat+" height="+Mathf.Abs(gap.y));
   Stage(5);
  }else if(age>15f){
   Debug.LogError("[PVP] MATCH SMOKE FAIL cannot walk to visible torch and cook cut cheese");
   Application.Quit(5);return;
  }
 }
 else if(testStage==4&&session.Rules.Stations[smokeKind].food==sampleFood&&session.Rules.Players[1].held<0){Debug.Log("[PVP] COOKING started kind="+smokeKind);Stage(5);}
 else if(testStage==5 && session.Rules.Foods.TryGetValue(sampleFood,out var cooked) && cooked.cooked && cooked.location==Location.Ground){
  if(smokeKind==0){
   if(cooked.poppedAt<=0 || cooked.poppedAt-cooked.readyAt>.35){Debug.LogError("[PVP] MATCH SMOKE FAIL bun did not eject on completion");Application.Quit(5);return;}
   if(Time.timeAsDouble-cooked.poppedAt<.95)return;
   Vector3 landing=foodPositions[sampleFood];
   if(Vector3.Dot(landing-ovenMouth,ovenFront)<.2f){Debug.LogError("[PVP] MATCH SMOKE FAIL bun remained inside oven");Application.Quit(5);return;}
   // Collect this bun at its real landing point using the client's ordinary E input.
   Teleport(1,landing+ovenFront*.45f+Vector3.up*.15f);
   Debug.Log("[PVP] BUN EJECTED into aisle at "+landing);
  }else if(cooked.ingredient==Ingredient.Cheese){
   if(Time.timeAsDouble < cooked.readyAt + 1.1)return;
   if(!foodPositions.TryGetValue(sampleFood,out var landing) || Reach(1,landing)>=1f){
    Debug.LogError("[PVP] MATCH SMOKE FAIL cooked cheese did not land within reach of the torch counter");
    Application.Quit(5);return;
   }
   Debug.Log("[PVP] CHEESE EJECTED in reach of the counter at "+landing);
  }else PlaceTestPickup(sampleFood);
  Stage(10);
 }
 else if(testStage==10&&session.Rules.Players[1].held==sampleFood){Debug.Log("[PVP] COOKING retrieved kind="+smokeKind);Teleport(1,plates[1]+new Vector3(.4f,.5f,0));Stage(6);}
 else if(testStage==6&&(session.Rules.Players[1].plate[smokeKind]||smokeKind==3&&session.Rules.Players[1].burgers>=1)){Debug.Log("[PVP] PLATE verified kind="+smokeKind);smokeKind++;if(smokeKind<4)PreparePickup();else Stage(7);}
 else if(testStage==7&&session.Rules.Players[1].burgers>=1)session.Rules.Tick(Time.timeAsDouble+MatchRules.RoundSeconds);
 }
 void Teleport(int slot,Vector3 p){motors[slot].Respawn(p);respawns[slot]++;}
 void PlaceSmokeCombatants(){
  Vector3 origin=spawn[0]+new Vector3(1,0,-1);
  for(int i=0;i<4;i++){
   Teleport(i,origin+new Vector3((1-i%2)*.42f,0,(i/2)*1.15f));
   motors[i].transform.rotation=Quaternion.Euler(0,i%2==0?0:180,0);
  }
 }
 void Stage(int stage){testStage=stage;stageAt=Time.unscaledTime;Debug.Log("[PVP] TEST STAGE "+stage);}
 void PreparePickup(){
  sampleFood=session.Rules.Foods.Values.First(x=>(int)x.ingredient==smokeKind&&x.location==Location.Ground).id;
  PlaceTestPickup(sampleFood);Stage(3);
 }
 void PlaceTestPickup(int foodId){
  Vector3 spot=tableCenter+Vector3.up*.3f;
  foreach(var food in session.Rules.Foods.Values){
   if(food.location!=Location.Ground)continue;
   Vector3 position=food.id==foodId?spot:tableCenter+new Vector3(-1.5f,.2f,-1.5f);
   foodPositions[food.id]=position;foodPops.Remove(food.id);flights.Remove(food.id);
   if(groundBodies.TryGetValue(food.id,out var body)){
    body.position=position;
    if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
   }
  }
  Teleport(1,spot+Vector3.right*.5f);
 }
}
}
