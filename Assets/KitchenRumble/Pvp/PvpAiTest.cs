using System;
using System.Linq;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed partial class PvpGame {
 int aiPickups,aiCooking,aiPlates,aiCookedTakes;float aiTestStarted,aiReportAt;bool aiTestDone;
 void AiTestTick(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpAiTest")<0||!net.IsServer||aiTestDone)return;
  if(!bound){if(Time.realtimeSinceStartup>20){Debug.LogError("[PVP] AI TEST FAIL no start");Application.Quit(8);}return;}
  if(aiTestStarted==0)aiTestStarted=Time.realtimeSinceStartup;
  if(Time.realtimeSinceStartup>aiReportAt){aiReportAt=Time.realtimeSinceStartup+5;Debug.Log("[PVP] AI progress humans="+session.State.clients.Length+" pickups="+aiPickups+" cooking="+aiCooking+" cookedTakes="+aiCookedTakes+" plates="+aiPlates+" positions="+string.Join(";",motors.Select((m,i)=>m.transform.position+" goal="+botGoals[i]+" path="+botPaths[i].Count+" held="+session.Rules.Players[i].held+" hits="+session.Rules.Players[i].hits+" jumps="+m.JumpSerial)));}
  int served=0;for(int i=0;i<4;i++)served+=session.Rules.Players[i].burgers;if(aiPickups>0&&aiCookedTakes>0&&served>0){Debug.Log("[PVP] AI TEST PASS humans="+session.State.clients.Length);aiTestDone=true;Application.Quit(0);}
  else if(Time.realtimeSinceStartup-aiTestStarted>90){Debug.LogError("[PVP] AI TEST FAIL insufficient gameplay");aiTestDone=true;Application.Quit(9);}
 }
}
}
