using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
namespace KitchenRumble.Pvp {
[DefaultExecutionOrder(-100)]
public sealed partial class PvpGame : MonoBehaviour {
 [Serializable] public class InputFrame {public Vector2 move;public float yaw;public bool jump,shift,attack,interact;public uint sequence;}
 [Serializable] public class ActorFrame {public Vector3 position,scale;public Quaternion rotation;public float knife;public int respawns;}
 [Serializable] public class FoodFrame {public FoodState state;public Vector3 position;}
 [Serializable] public class WorldFrame {public PlayerState[] players;public ActorFrame[] actors;public FoodFrame[] foods;public int winner=-1;public double time;public string[] feedback;public int testStage;}
 PvpSession session; NetworkManager net; PvpAssets assets;
 ThirdPersonController[] motors=new ThirdPersonController[4]; SideKnife[] knives=new SideKnife[4];
 readonly InputFrame[] inputs={new InputFrame(),new InputFrame(),new InputFrame(),new InputFrame()};
 readonly HashSet<int>[] contacts={new HashSet<int>(),new HashSet<int>(),new HashSet<int>(),new HashSet<int>()};
 readonly long[] turns=new long[4];readonly float[] lastInput=new float[4]; readonly int[] respawns=new int[4];
 readonly HashSet<int> cookedVisuals=new HashSet<int>();
 readonly Dictionary<int,GameObject> foodObjects=new Dictionary<int,GameObject>();
 readonly Dictionary<int,Vector3> foodPositions=new Dictionary<int,Vector3>();
 readonly Dictionary<int,Rigidbody> groundBodies=new Dictionary<int,Rigidbody>();
 Vector3[] spawn=new Vector3[4],stations=new Vector3[2],stationSpots=new Vector3[2],plates=new Vector3[4];
 GameObject[,] platedModels=new GameObject[4,4]; readonly List<TextMesh> billboards=new List<TextMesh>(); Renderer[,] layers=new Renderer[4,4]; Transform scoreboard; TextMesh[] stationLabels=new TextMesh[2];
 WorldFrame world; int local=-1; bool bound,registered;float sendAt;uint sequence;bool queuedJump,queuedInteract;
 string[] feedback={"","","",""};
 const string InputMessage="pvp/input",WorldMessage="pvp/world";
 static readonly Color[] Colors={new Color(1,.72f,.3f),new Color(.7f,.32f,.22f),new Color(1,.9f,.15f),new Color(1,.22f,.24f)};
 void Awake(){session=GetComponent<PvpSession>();net=session.Manager; assets=Resources.Load<PvpAssets>("PvpAssets");session.SessionChanged+=SessionChanged;}
 void SessionChanged(PvpSession.LobbyState state){if(state.running&&!bound)Bind();if(state.aborted)Freeze();}
 void Register(){if(registered||net.CustomMessagingManager==null)return;net.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage,ReceiveInput);net.CustomMessagingManager.RegisterNamedMessageHandler(WorldMessage,ReceiveWorld);registered=true;}
 void Bind(){
  Register();local=Array.IndexOf(session.State.clients,net.LocalClientId);
  var template=FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None).FirstOrDefault(x=>x.name=="Tomato") ?? FindFirstObjectByType<ThirdPersonController>();
  if(template==null||assets==null){Debug.LogError("[PVP] Missing handoff motor or PvpAssets");return;}
  string motorJson=JsonUtility.ToJson(template);var knifeTemplate=template.GetComponentInChildren<SideKnife>(true);
  Vector3 origin=template.transform.position;
  for(int i=0;i<4;i++)spawn[i]=origin+new Vector3((i%2)*1.25f-1.25f,.3f,-1.5f-(i/2)*1.25f);
  for(int i=0;i<4;i++){
   var root=new GameObject("P"+(i+1)+" "+(Ingredient)i);root.SetActive(false);root.transform.position=spawn[i];root.transform.rotation=Quaternion.Euler(0,180,0);
   var box=root.AddComponent<BoxCollider>();box.size=new Vector3(.65f,.65f,.65f);box.center=new Vector3(0,.325f,0);
   var visual=Model(assets.characters[i],root.transform,.8f);visual.name="Ingredient body";
   if(knifeTemplate!=null){var blade=Instantiate(knifeTemplate.gameObject,root.transform);blade.transform.localPosition=new Vector3(.38f,.42f,.05f);blade.transform.localScale=knifeTemplate.transform.lossyScale;knives[i]=blade.GetComponent<SideKnife>();}
   else{var pivot=new GameObject("Knife pivot");pivot.transform.SetParent(root.transform,false);pivot.transform.localPosition=new Vector3(.4f,.4f,0);knives[i]=pivot.AddComponent<SideKnife>();var blade=Shape(PrimitiveType.Cube,pivot.transform,new Vector3(.07f,.08f,.7f),Color.white);blade.transform.localPosition=new Vector3(0,0,.35f);}
   motors[i]=root.AddComponent<ThirdPersonController>();JsonUtility.FromJsonOverwrite(motorJson,motors[i]);motors[i].NetworkDriven=true;motors[i].LocalView=i==local;motors[i].cameraTransform=i==local?Camera.main.transform:null;motors[i].enabled=net.IsServer||i==local;
   foreach(var weaponCollider in knives[i].GetComponentsInChildren<Collider>())weaponCollider.enabled=false;
   knives[i].NetworkDriven=true;knives[i].enabled=net.IsServer;
   int slot=i;knives[i].TurnCompleted+=()=>KnifeTurn(slot);
   root.SetActive(true);
   var nameTag=Label(root.transform,"P"+(i+1)+" / "+(Ingredient)i+(session.State.bots[i]?" [AI]":i>=session.State.clients.Length?" [Dummy]":""),new Vector3(0,1.05f,0),.07f,Colors[i]);if(i==local)nameTag.gameObject.SetActive(false);
  }
  foreach(var old in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))if(!motors.Contains(old))old.gameObject.SetActive(false);
  foreach(var old in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))old.enabled=false;
  var all=FindObjectsByType<Transform>(FindObjectsSortMode.None);
  stations[0]=all.FirstOrDefault(t=>t.name=="oven")?.position ?? origin+new Vector3(-3,0,-8);
  stations[1]=all.FirstOrDefault(t=>t.name=="pan_B")?.position ?? origin+new Vector3(3,0,-8);
  stationSpots[0]=stations[0];stationSpots[1]=stations[1];
  stations[0]=all.FirstOrDefault(t=>t.name=="oven_door")?.position??stations[0]+Vector3.forward;
  stations[1]+=Vector3.forward*1.2f;
  for(int i=0;i<2;i++){var marker=new GameObject(i==0?"Oven interaction":"Pan interaction");marker.transform.position=stationSpots[i];stationLabels[i]=Label(marker.transform,i==0?"OVEN / BUN":"PAN / PATTY",new Vector3(0,1.1f,0),.1f,Color.white);if(net.IsServer)session.Rules.AddStation(i,(Ingredient)i);}
  Vector3 center=all.FirstOrDefault(t=>t.name=="plate")?.position ?? origin+new Vector3(0,0,-4);
  for(int i=0;i<4;i++){plates[i]=center+Quaternion.Euler(0,i*90,0)*new Vector3(0,0,1.4f);var p=Shape(PrimitiveType.Cylinder,null,new Vector3(.85f,.045f,.85f),Colors[i]);p.name="P"+(i+1)+" plate";p.transform.position=plates[i];Label(null,"P"+(i+1)+" PLATE",plates[i]+Vector3.up*.35f,.08f,Colors[i]);}
  var oldScore=all.FirstOrDefault(t=>t.name=="jifenban");if(oldScore!=null){foreach(var r in oldScore.GetComponentsInChildren<Renderer>())r.enabled=false;foreach(var b in oldScore.GetComponents<MonoBehaviour>())b.enabled=false;}
  scoreboard=new GameObject("Four-sided live scoreboard").transform;scoreboard.position=center+Vector3.up*2.4f;
  for(int i=0;i<4;i++){var face=new GameObject("P"+(i+1)+" scoreboard").transform;face.SetParent(scoreboard,false);face.localRotation=Quaternion.Euler(0,i*90,0);face.localPosition=face.forward*.65f;Label(face,"P"+(i+1),new Vector3(0,.8f,0),.13f,Colors[i],false).transform.localRotation=Quaternion.Euler(0,180,0);for(int j=0;j<4;j++){var layer=Shape(PrimitiveType.Cube,face,new Vector3(.9f,.12f,.08f),Color.gray);layer.transform.localPosition=new Vector3(0,j*.17f,0);layers[i,j]=layer.GetComponent<Renderer>();}}
  bound=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}Debug.Log("[PVP] GAME BOUND local="+local);
 }
 static GameObject Model(GameObject prefab,Transform parent,float width){var obj=Instantiate(prefab,parent);obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one;foreach(var c in obj.GetComponentsInChildren<Collider>())Destroy(c);var rs=obj.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);float scale=width/Mathf.Max(.01f,Mathf.Max(b.size.x,b.size.z));obj.transform.localScale=Vector3.one*scale;obj.transform.localPosition-=new Vector3(b.center.x-obj.transform.position.x,b.min.y-obj.transform.position.y,b.center.z-obj.transform.position.z)*scale;}return obj;}
 static GameObject Shape(PrimitiveType type,Transform parent,Vector3 scale,Color color){var o=GameObject.CreatePrimitive(type);o.transform.SetParent(parent,false);o.transform.localScale=scale;Destroy(o.GetComponent<Collider>());var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=color;o.GetComponent<Renderer>().material=m;return o;}
 TextMesh Label(Transform parent,string text,Vector3 position,float size,Color color,bool billboard=true){var o=new GameObject(text);o.transform.SetParent(parent,false);o.transform.localPosition=position;var label=o.AddComponent<TextMesh>();label.text=text;label.fontSize=48;label.characterSize=size*.2f;label.anchor=TextAnchor.MiddleCenter;label.color=color;if(billboard)billboards.Add(label);return label;}
 void Update(){
  SmokeTick();
  AiTestTick();
  if(net.IsListening)Register();if(!bound||!session.State.running||local<0)return;
  bool ended=world!=null&&world.winner>=0;if(ended){Freeze();return;}
  var k=Application.isBatchMode?null:Keyboard.current;var m=Application.isBatchMode?null:Mouse.current;
  var input=new InputFrame{sequence=++sequence,yaw=motors[local].ViewYaw};
  if(k!=null&&Cursor.lockState==CursorLockMode.Locked){input.move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));input.shift=k.leftShiftKey.isPressed||k.rightShiftKey.isPressed;queuedJump|=k.spaceKey.wasPressedThisFrame;queuedInteract|=k.eKey.wasPressedThisFrame;input.attack=m!=null&&m.leftButton.isPressed;}
  input.jump=queuedJump;input.interact=queuedInteract;
  SmokeInput(input);
  motors[local].NetworkMove=input.move;motors[local].NetworkShift=input.shift;motors[local].NetworkJump|=input.jump;
  if(Time.unscaledTime>=sendAt){sendAt=Time.unscaledTime+.033f;if(net.IsServer)Accept(local,input);else Send(InputMessage,0,input);queuedJump=queuedInteract=false;}
  if(net.IsServer)TickBots();
  if(net.IsServer)for(int i=0;i<4;i++){if(Time.unscaledTime-lastInput[i]>.3f){inputs[i].move=Vector2.zero;inputs[i].shift=inputs[i].attack=false;}motors[i].NetworkMove=inputs[i].move;motors[i].NetworkShift=inputs[i].shift;motors[i].NetworkYaw=inputs[i].yaw;motors[i].CanUseDash=session.Rules.CanAttack(i);knives[i].NetworkAttack=inputs[i].attack;knives[i].CanAttack=session.Rules.CanAttack(i);}
  else if(world!=null)motors[local].CanUseDash=world.players[local].held<0;
 }
 float snapshotAt;
 void LateUpdate(){if(!bound||!session.State.running)return;if(net.IsServer&&session.Rules.Winner<0){
  Physics.SyncTransforms();
  for(int i=0;i<4;i++){
   if(!session.Rules.CanAttack(i))contacts[i].Clear();
   for(int j=0;j<4;j++){if(i==j)continue;var delta=motors[j].transform.position-motors[i].transform.position;
    // Accumulate actual blade bounds contacts for the current full rotation.
    if(knives[i].IsSpinning&&session.Rules.CanAttack(i)&&delta.magnitude<2f&&BladeTouches(i,j)&&ClearBetween(i,j))contacts[i].Add(j);
    if(motors[i].DashedThisFrame&&delta.magnitude<1.15f){int dropped=session.Rules.DashContact(i,j,motors[i].DashSerial);if(dropped>=0)Drop(dropped,motors[j].transform.position);}
   }
   var pos=motors[i].transform.position;if(pos.y<0||Mathf.Abs(pos.x)>30||Mathf.Abs(pos.z+11)>30){session.Rules.FallOut(i);motors[i].Respawn(spawn[i]);respawns[i]++;}
  }
  foreach(var entry in groundBodies.ToArray())if(session.Rules.Foods.TryGetValue(entry.Key,out var f)&&f.location==Location.Ground){foodPositions[entry.Key]=entry.Value.position;if(entry.Value.position.y<0||Mathf.Abs(entry.Value.position.x)>30||Mathf.Abs(entry.Value.position.z+11)>30)session.Rules.LoseFood(entry.Key);}
 }
 if(net.IsServer&&Time.unscaledTime>=snapshotAt){snapshotAt=Time.unscaledTime+.05f;Publish();}
 DrawWorld();}
 bool BladeTouches(int a,int b){var body=motors[b].GetComponent<BoxCollider>().bounds;foreach(var r in knives[a].GetComponentsInChildren<Renderer>()){var blade=r.bounds;blade.Expand(.12f);if(blade.Intersects(body))return true;}return false;}
 bool ClearBetween(int a,int b){Vector3 from=motors[a].transform.position+Vector3.up*.35f,to=motors[b].transform.position+Vector3.up*.35f;foreach(var hit in Physics.RaycastAll(from,to-from,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore))if(!hit.transform.IsChildOf(motors[a].transform)&&!hit.transform.IsChildOf(motors[b].transform))return false;return true;}
 void KnifeTurn(int attacker){if(!bound||!net.IsServer||!session.State.running)return;foreach(int id in session.Rules.CompleteKnifeTurn(attacker,++turns[attacker],contacts[attacker]))Drop(id,motors[session.Rules.Foods[id].source].transform.position);contacts[attacker].Clear();}
 void Drop(int id,Vector3 p){foodPositions[id]=p+Vector3.up*.15f;if(groundBodies.TryGetValue(id,out var body)){body.isKinematic=false;body.position=foodPositions[id];body.linearVelocity=Vector3.up;}}
 void ReceiveInput(ulong sender,FastBufferReader reader){if(!net.IsServer||!bound||!session.State.running)return;int slot=Array.IndexOf(session.State.clients,sender);if(slot<0)return;reader.ReadValueSafe(out string json);var f=JsonUtility.FromJson<InputFrame>(json);Accept(slot,f);}
 void Accept(int slot,InputFrame f){if(f==null||session.Rules.Winner>=0||!float.IsFinite(f.yaw)||!float.IsFinite(f.move.x)||!float.IsFinite(f.move.y)||f.sequence<=inputs[slot].sequence)return;f.move=Vector2.ClampMagnitude(f.move,1);inputs[slot]=f;lastInput[slot]=Time.unscaledTime;motors[slot].NetworkJump|=f.jump;if(f.interact)Interact(slot);}
 float Reach(int slot,Vector3 target){var p=motors[slot].transform.position;return Mathf.Abs(p.y-target.y)>3.5f?999:Vector2.Distance(new Vector2(p.x,p.z),new Vector2(target.x,target.z));}
 void Interact(int slot){var rules=session.Rules;float best=2.15f;int kind=-1,id=-1;foreach(var f in rules.Foods.Values)if(f.location==Location.Ground&&foodPositions.TryGetValue(f.id,out var p)&&Reach(slot,p)<best){best=Reach(slot,p);kind=0;id=f.id;}for(int i=0;i<2;i++)if(Reach(slot,stations[i])<best){best=Reach(slot,stations[i]);kind=1;id=i;}for(int i=0;i<4;i++)if(Reach(slot,plates[i])<best){best=Reach(slot,plates[i]);kind=2;id=i;}InteractTarget(slot,kind,id);}
 void InteractTarget(int slot,int kind,int id){var rules=session.Rules;
  Vector3 target;
  if(kind==0){if(!rules.Foods.TryGetValue(id,out var item)||item.location!=Location.Ground||!foodPositions.TryGetValue(id,out target))return;}
  else if(kind==1&&id>=0&&id<2)target=stations[id];
  else if(kind==2&&id>=0&&id<4)target=plates[id];
  else{feedback[slot]="Move closer to food / station / your plate";return;}
  if(Reach(slot,target)>2.15f)return;
  bool ok=false;switch(kind){case 0:ok=rules.Pickup(slot,id);break;case 1:ok=rules.Players[slot].held>=0?rules.PutOnStation(slot,id,Time.timeAsDouble):rules.TakeFromStation(slot,id,Time.timeAsDouble);break;case 2:ok=rules.PutOnPlate(slot,id);break;}feedback[slot]=ok?"Done":kind<0?"Move closer to food / station / your plate":"Cannot use: check hands, recipe, cooking time or plate owner";if(ok&&session.State.bots[slot]){if(kind==0)aiPickups++;if(kind==1){aiCooking++;if(rules.Players[slot].held>=0)aiCookedTakes++;}if(kind==2)aiPlates++;}
 if(ok)Debug.Log("[PVP] INTERACT slot="+slot+" kind="+kind+" id="+id);}
 void Publish(){world=new WorldFrame{players=session.Rules.Players,winner=session.Rules.Winner,time=Time.timeAsDouble,feedback=feedback,testStage=testStage,actors=new ActorFrame[4],foods=session.Rules.Foods.Values.Select(f=>new FoodFrame{state=f,position=foodPositions.TryGetValue(f.id,out var p)?p:Vector3.zero}).ToArray()};for(int i=0;i<4;i++)world.actors[i]=new ActorFrame{position=motors[i].transform.position,rotation=motors[i].transform.rotation,scale=motors[i].transform.localScale,knife=knives[i].TotalDegrees,respawns=respawns[i]};foreach(var id in session.State.clients)if(id!=net.LocalClientId)Send(WorldMessage,id,world);}
 void ReceiveWorld(ulong sender,FastBufferReader reader){if(net.IsServer||sender!=NetworkManager.ServerClientId||!bound)return;reader.ReadValueSafe(out string json);world=JsonUtility.FromJson<WorldFrame>(json);for(int i=0;i<4;i++){var a=world.actors[i];if(i!=local){motors[i].transform.SetPositionAndRotation(a.position,a.rotation);motors[i].transform.localScale=a.scale;}else if(respawns[i]!=a.respawns){respawns[i]=a.respawns;motors[i].Respawn(a.position);}else if(Vector3.Distance(a.position,motors[i].transform.position)>1.2f)motors[i].transform.position=a.position;knives[i].SetVisual(a.knife);}}
 void Send<T>(string name,ulong id,T value){if(net.ShutdownInProgress||net.CustomMessagingManager==null)return;using(var w=new FastBufferWriter(16384,Allocator.Temp)){w.WriteValueSafe(JsonUtility.ToJson(value));net.CustomMessagingManager.SendNamedMessage(name,id,w,NetworkDelivery.ReliableFragmentedSequenced);}}
 void DrawWorld(){if(world==null)return;foreach(var text in billboards)if(text!=null&&Camera.main!=null)text.transform.rotation=Quaternion.LookRotation(text.transform.position-Camera.main.transform.position);var alive=new HashSet<int>();foreach(var ff in world.foods){var f=ff.state;alive.Add(f.id);if(!foodObjects.TryGetValue(f.id,out var obj)){obj=new GameObject("Food "+f.id+" "+f.ingredient);Model(assets.food[(int)f.ingredient],obj.transform,.4f).name="Food visual";foodObjects.Add(f.id,obj);var label=Label(obj.transform,f.ingredient.ToString(),Vector3.up*.4f,.055f,Colors[(int)f.ingredient]);if(net.IsServer){var col=obj.AddComponent<SphereCollider>();col.radius=.16f;var rb=obj.AddComponent<Rigidbody>();rb.mass=.25f;groundBodies[f.id]=rb;obj.transform.position=ff.position;}}
   bool ready=f.cooked||f.station>=0&&world.time>=f.readyAt;
   if(ready&&f.ingredient==Ingredient.Patty&&cookedVisuals.Add(f.id)){Destroy(obj.transform.Find("Food visual").gameObject);Model(assets.cookedPatty,obj.transform,.4f).name="Cooked visual";}
   obj.GetComponentInChildren<TextMesh>().text=f.ingredient+(ready?" / READY":(int)f.ingredient<2?" / RAW":"");
   bool ground=f.location==Location.Ground;if(net.IsServer){var rb=groundBodies[f.id];rb.isKinematic=!ground;rb.detectCollisions=ground;}if(!ground||!net.IsServer)obj.transform.position=ground?ff.position:f.location==Location.Hand?motors[f.holder].transform.position+motors[f.holder].transform.forward*.7f+Vector3.up*.35f:stationSpots[f.station]+Vector3.up*.3f;
  }
  foreach(var id in foodObjects.Keys.ToArray())if(!alive.Contains(id)){Destroy(foodObjects[id]);foodObjects.Remove(id);cookedVisuals.Remove(id);groundBodies.Remove(id);foodPositions.Remove(id);}
  for(int i=0;i<4;i++)for(int j=0;j<4;j++){
   bool filled=world.players[i].plate[j];layers[i,j].material.color=filled?Colors[j]:new Color(.12f,.14f,.17f);
   if(filled&&platedModels[i,j]==null){platedModels[i,j]=Model(j==1?assets.cookedPatty:assets.food[j],null,.55f);platedModels[i,j].transform.position=plates[i]+Vector3.up*(.06f+j*.1f);}
  }
  scoreboard.rotation=Quaternion.Euler(0,Mathf.Floor((float)world.time/4)*90,0);
  for(int i=0;i<2;i++){var f=world.foods.FirstOrDefault(x=>x.state.station==i);stationLabels[i].text=(i==0?"OVEN / BUN":"PAN / PATTY")+"\n"+(f==null?"E : cook":world.time>=f.state.readyAt?"E : TAKE / STEAL":Mathf.CeilToInt((float)(f.state.readyAt-world.time))+"s");}
 }
 void Freeze(){foreach(var m in motors)if(m!=null)m.enabled=false;foreach(var k in knives)if(k!=null)k.enabled=false;foreach(var b in groundBodies.Values)if(b!=null)b.isKinematic=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
 void OnGUI(){if(!bound||world==null)return;GUI.Box(new Rect(16,16,540,100),"");GUILayout.BeginArea(new Rect(28,24,520,90));GUILayout.Label("P"+(local+1)+" / "+(Ingredient)local+"     Hits: "+world.players[local].hits+" / "+session.settings.hitsToDrop+"     "+(world.players[local].held<0?"Hands empty":"Carrying food"));GUILayout.Label("WASD move   Mouse look   Space jump   Hold / release Shift dash");GUILayout.Label("Hold LMB: knife   E: pick up / cook / plate   Esc: unlock cursor");GUILayout.Label(world.feedback[local]);GUILayout.EndArea();if(world.winner>=0){GUI.Box(new Rect(Screen.width/2-220,Screen.height/2-70,440,140),"PLAYER "+(world.winner+1)+" WINS!\nComplete burger served.\nRestart to play another round.");}}
 void OnDestroy(){if(session!=null)session.SessionChanged-=SessionChanged;}
}}
