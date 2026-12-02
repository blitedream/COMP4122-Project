using System;
using System.Linq;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed partial class PvpGame {
 bool matchSmoke=Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpMatchSmoke")>=0||PvpGame.EditorMatchRequested;
 int testStage;float stageAt,smokeStarted;int smokeKind;float nextTestAction;bool smokeDone;
 float nextDiagnostic;
 Vector3[] initialSmoke=new Vector3[4];
 void SmokeInput(InputFrame input){if(!matchSmoke)return;int stage=net.IsServer?testStage:world?.testStage??0;input.move=stage==1?new Vector2(.35f,0):Vector2.zero;input.yaw=0;input.jump=false;input.shift=stage==8;input.attack=stage==2;queuedInteract|=stage>=3&&stage<=6&&local==1&&Time.unscaledTime>nextTestAction;input.interact=queuedInteract;if(input.interact)nextTestAction=Time.unscaledTime+.35f;}
 void SmokeTick(){if(!matchSmoke||smokeDone)return;if(Time.realtimeSinceStartup>140){Debug.LogError("[PVP] MATCH SMOKE FAIL timeout stage="+testStage+" local="+local);smokeDone=true;Application.Quit(3);return;}if(!bound)return;
 if(world!=null&&world.winner>=0){if(smokeStarted==0)smokeStarted=Time.realtimeSinceStartup;float quitAfter=PvpGame.EditorPlaytest?5f:2f;if(Time.realtimeSinceStartup-smokeStarted>quitAfter){Debug.Log("[PVP] MATCH SMOKE PASS winner="+world.winner+" local="+local);smokeDone=true;Application.Quit(0);}return;}
 if(!net.IsServer)return;
 float age=Time.unscaledTime-stageAt;
 if(Time.unscaledTime>nextDiagnostic){nextDiagnostic=Time.unscaledTime+4;Debug.Log("[PVP] DIAG stage="+testStage+" pos="+motors[1].transform.position+" held="+session.Rules.Players[1].held+" plate="+plates[1]+" reach="+Reach(1,plates[1])+" feedback="+feedback[1]);}
 if(testStage==0){for(int i=0;i<4;i++)initialSmoke[i]=motors[i].transform.position;Stage(1);}
 else if(testStage==1&&age>2){for(int i=0;i<4;i++){Vector3 travel=initialSmoke[i]-motors[i].transform.position;float moved=new Vector2(travel.x,travel.z).magnitude;if(moved<.25f){Debug.LogError("[PVP] No movement slot="+i);Application.Quit(4);return;}Debug.Log("[PVP] MOVEMENT VERIFIED slot="+i+" distance="+moved);}
  Stage(8);
 }
 else if(testStage==8&&age>1.1f){Stage(9);}
 else if(testStage==9&&age>.6f){
  for(int i=0;i<4;i++){if(motors[i].DashSerial<1){Debug.LogError("[PVP] DASH INPUT FAIL slot="+i);Application.Quit(6);return;}Debug.Log("[PVP] CHARGED DASH VERIFIED slot="+i);}
  // Fixtures place actors together; attacks still use the production blade-contact and network-input paths.
  Vector3 origin=spawn[0]+new Vector3(1,0,-1);for(int i=0;i<4;i++){Teleport(i,origin+new Vector3((i%2)*.78f,0,(i/2)*.78f));motors[i].transform.rotation=Quaternion.Euler(0,i%2==0?0:180,0);}Stage(2);
 }
 else if(testStage==2&&session.Rules.Foods.Count==4){Debug.Log("[PVP] FOUR SOURCES DROPPED via blade contacts");for(int i=0;i<4;i++)Teleport(i,spawn[i]+Vector3.right*3);smokeKind=0;PreparePickup();}
 else if(testStage==3&&session.Rules.Players[1].held>=0){var f=session.Rules.Foods[session.Rules.Players[1].held];if((int)f.ingredient!=smokeKind){Debug.LogError("Wrong smoke pickup");Application.Quit(5);return;}if(smokeKind<4){Vector3 stand=stations[smokeKind]+new Vector3(0,.5f,smokeKind>=2?.55f:1.2f);if(smokeKind==2){Vector3 hover=CheeseHover();stand=hover+Vector3.forward*.4f;stand.y=hover.y;}if(smokeKind==3){Vector3 bowl=sink!=null?sink.BowlPoint:stations[3];Vector3 away=sink!=null?sink.Front:Vector3.forward;stand=bowl+away*.45f;stand.y=bowl.y;}Teleport(1,stand);Stage(4);}else{Teleport(1,plates[1]+new Vector3(.4f,.5f,0));Stage(6);}}
 else if(testStage==4&&session.Rules.Players[1].held<0){Debug.Log("[PVP] COOKING started kind="+smokeKind);Stage(5);}
 else if(testStage==5&&session.Rules.Players[1].held>=0){Debug.Log("[PVP] COOKING retrieved kind="+smokeKind);Teleport(1,plates[1]+new Vector3(.4f,.5f,0));Stage(6);}
 else if(testStage==6&&(session.Rules.Players[1].plate[smokeKind]||smokeKind==3&&session.Rules.Players[1].burgers>=1)){Debug.Log("[PVP] PLATE verified kind="+smokeKind);smokeKind++;if(smokeKind<4)PreparePickup();else Stage(7);}
 else if(testStage==7&&session.Rules.Players[1].burgers>=1)session.Rules.Tick(Time.timeAsDouble+MatchRules.RoundSeconds);
 }
 void Teleport(int slot,Vector3 p){motors[slot].Respawn(p);respawns[slot]++;}
 void Stage(int stage){testStage=stage;stageAt=Time.unscaledTime;Debug.Log("[PVP] TEST STAGE "+stage);}
 void PreparePickup(){var f=session.Rules.Foods.Values.First(x=>(int)x.ingredient==smokeKind);Vector3 spot=spawn[0]+new Vector3(1,0,-1);Drop(f.id,spot,Vector3.forward);foodPops.Remove(f.id);if(groundBodies.TryGetValue(f.id,out var b)){b.position=spot;b.linearVelocity=Vector3.zero;}foreach(var other in session.Rules.Foods.Values)if(other.id!=f.id&&other.location==Location.Ground){Drop(other.id,spawn[0]+Vector3.left*3,Vector3.left);foodPops.Remove(other.id);}Teleport(1,spot+new Vector3(.5f,.4f,0));Stage(3);}
}
}
