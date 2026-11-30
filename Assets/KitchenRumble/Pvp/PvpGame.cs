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
 [Serializable] public class InputFrame {public Vector2 move;public float yaw;public bool jump,shift,attack,interact,drop;public uint sequence;}
 [Serializable] public class ActorFrame {public Vector3 position,scale;public Quaternion rotation;public float knife;public int respawns;public long dash,jump,land;public float landImpact;}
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
 readonly Dictionary<int,Vector3> foodPops=new Dictionary<int,Vector3>();
 readonly Dictionary<int,CarryArc> flights=new Dictionary<int,CarryArc>();
 readonly Dictionary<int,CarryArc> carriedArcs=new Dictionary<int,CarryArc>();
 readonly HashSet<int> ovenEject=new HashSet<int>();
 Transform fryingPan; Vector3 fryingPanPrevious,panDelta,panVelocity; bool fryingPanSeen; OvenDoor ovenDoor; Renderer[] ovenPanels; Bounds ovenBox; bool ovenBoxReady;
 sealed class CarryArc { public Vector3 from; public float start,duration; public int holder; }
 Vector3[] spawn=new Vector3[4],stations=new Vector3[2],stationSpots=new Vector3[2],plates=new Vector3[4];
 GameObject[,] platedModels=new GameObject[4,4]; readonly List<TextMesh> billboards=new List<TextMesh>(); Renderer[,] layers=new Renderer[4,4]; Transform scoreboard; TextMesh[] stationLabels=new TextMesh[2]; readonly Transform[] posePivot=new Transform[4];
 WorldFrame world; int local=-1; bool bound,registered;float sendAt;uint sequence;bool queuedJump,queuedInteract,queuedDrop;
 string[] feedback={"","","",""};
 const string InputMessage="pvp/input",WorldMessage="pvp/world";
 static readonly Color[] Colors={new Color(1,.72f,.3f),new Color(.7f,.32f,.22f),new Color(1,.9f,.15f),new Color(1,.22f,.24f)};
 void Awake(){session=GetComponent<PvpSession>();net=session.Manager; assets=Resources.Load<PvpAssets>("PvpAssets");session.SessionChanged+=SessionChanged;AudioSmokeInit();VfxBind();}
 void SessionChanged(PvpSession.LobbyState state){if(state.running&&!bound)Bind();if(state.aborted)Freeze();}
 void Register(){if(registered||net.CustomMessagingManager==null)return;net.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage,ReceiveInput);net.CustomMessagingManager.RegisterNamedMessageHandler(WorldMessage,ReceiveWorld);registered=true;}
 void Bind(){LobbyCast.Hide();
  Register();local=Array.IndexOf(session.State.clients,net.LocalClientId);
  var template=FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None).FirstOrDefault(x=>x.name=="Tomato") ?? FindFirstObjectByType<ThirdPersonController>();
  if(template==null||assets==null){Debug.LogError("[PVP] Missing handoff motor or PvpAssets");return;}
  string motorJson=JsonUtility.ToJson(template);
  Vector3 origin=template.transform.position;
  Quaternion facing=template.transform.rotation;
  string[] names={"Bun","Steak","Cheese","Tomato"};
  var placed=new Transform[4];
  for(int i=0;i<4;i++)placed[i]=FindNamed(names[i]);
  if(placed[3]==null)placed[3]=template.transform;
  var tomatoKnives=template.GetComponentsInChildren<SideKnife>(true);
  var plateAnchor=FindNamed("plate");Vector3 plateCenter=plateAnchor!=null?plateAnchor.position:origin+new Vector3(0,0,-4);
  for(int i=0;i<4;i++){plates[i]=plateCenter+Quaternion.Euler(0,i*90,0)*new Vector3(0,0,1.4f);spawn[i]=plates[i]+Vector3.up*.06f;}
  for(int i=0;i<4;i++){
   var reference=placed[i];
   var root=new GameObject("P"+(i+1)+" "+(Ingredient)i);root.SetActive(false);root.transform.position=spawn[i];root.transform.rotation=facing;
   var box=root.AddComponent<BoxCollider>();box.size=new Vector3(.65f,.65f,.65f);box.center=new Vector3(0,.325f,0);
   GameObject visual;
   if(reference!=null){visual=Instantiate(reference.gameObject,root.transform);visual.name="Ingredient body";foreach(var oldKnife in visual.GetComponentsInChildren<SideKnife>(true))DestroyImmediate(oldKnife.gameObject);foreach(var c in visual.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);foreach(var b in visual.GetComponentsInChildren<MonoBehaviour>(true))DestroyImmediate(b);visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.Inverse(facing)*reference.rotation;visual.transform.localScale=reference.lossyScale;if(reference.GetComponent<ThirdPersonController>()==null)reference.gameObject.SetActive(false);}
   else{visual=Model(assets.characters[i],root.transform,.8f);visual.name="Ingredient body";}
   Vector3 tomatoScale=template.transform.lossyScale;
   if(tomatoKnives.Length>0){foreach(var source in tomatoKnives){var blade=Instantiate(source.gameObject,root.transform);blade.transform.localPosition=Vector3.Scale(source.transform.localPosition,tomatoScale);blade.transform.localRotation=source.transform.localRotation;blade.transform.localScale=Vector3.Scale(source.transform.localScale,tomatoScale);var knife=blade.GetComponent<SideKnife>();if(knives[i]==null)knives[i]=knife;else knife.enabled=false;}}
   else{var pivot=new GameObject("Knife pivot");pivot.transform.SetParent(root.transform,false);pivot.transform.localPosition=new Vector3(.4f,.4f,0);knives[i]=pivot.AddComponent<SideKnife>();var blade=Shape(PrimitiveType.Cube,pivot.transform,new Vector3(.07f,.08f,.7f),Color.white);blade.transform.localPosition=new Vector3(0,0,.35f);}
   motors[i]=root.AddComponent<ThirdPersonController>();JsonUtility.FromJsonOverwrite(motorJson,motors[i]);motors[i].NetworkDriven=true;motors[i].LocalView=i==local;motors[i].cameraTransform=i==local?Camera.main.transform:null;motors[i].enabled=net.IsServer||i==local;
   foreach(var knife in root.GetComponentsInChildren<SideKnife>(true))foreach(var weaponCollider in knife.GetComponentsInChildren<Collider>())weaponCollider.enabled=false;
   knives[i].NetworkDriven=true;knives[i].enabled=net.IsServer;
   int slot=i;knives[i].TurnCompleted+=()=>KnifeTurn(slot);
   root.SetActive(true);
   motors[i].SetYaw(facing.eulerAngles.y);
   if(reference!=null)FitBody(root.transform,box,visual);
   root.GetComponent<FoodFace>()?.Refresh();
   posePivot[i]=MakePose(root.transform,box);
   var nameTag=Label(root.transform,"P"+(i+1)+" / "+(Ingredient)i+(session.State.bots[i]?" [AI]":i>=session.State.clients.Length?" [Dummy]":""),new Vector3(0,1.05f,0),.07f,Colors[i]);if(i==local)nameTag.gameObject.SetActive(false);
  }
  foreach(var old in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))if(!motors.Contains(old))old.gameObject.SetActive(false);
  foreach(var old in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))old.enabled=false;
  var all=FindObjectsByType<Transform>(FindObjectsSortMode.None);
  stations[0]=all.FirstOrDefault(t=>t.name=="oven")?.position ?? origin+new Vector3(-3,0,-8);
  var pan=all.FirstOrDefault(t=>t.name=="pan_B");
  var toss=pan!=null?pan.GetComponent<FryingPanMover>():null;
  stations[1]=toss!=null?toss.RestPosition:pan!=null?pan.position:origin+new Vector3(3,0,-8);
  stationSpots[0]=stations[0];stationSpots[1]=stations[1];
  var ovenDoorTransform=all.FirstOrDefault(t=>t.name=="oven_door");
  stations[0]=ovenDoorTransform!=null?ovenDoorTransform.position:stations[0]+Vector3.forward;
  if(ovenDoorTransform!=null){ovenDoor=ovenDoorTransform.gameObject.AddComponent<OvenDoor>();ovenDoor.Bind(ovenDoorTransform);ovenPanels=ovenDoor.GetComponentsInChildren<Renderer>(true);RefreshOvenPoint();}
  stations[1]+=Vector3.forward*1.2f;
  for(int i=0;i<2;i++){var marker=new GameObject(i==0?"Oven interaction":"Pan interaction");marker.transform.position=stationSpots[i];stationLabels[i]=Label(marker.transform,i==0?"OVEN / BUN":"PAN / PATTY",new Vector3(0,1.1f,0),.1f,Color.white);if(net.IsServer)session.Rules.AddStation(i,(Ingredient)i);}
  for(int i=0;i<4;i++){var p=Shape(PrimitiveType.Cylinder,null,new Vector3(.85f,.045f,.85f),Colors[i]);p.name="P"+(i+1)+" plate";p.transform.position=plates[i];Label(null,"P"+(i+1)+" PLATE",plates[i]+Vector3.up*.35f,.08f,Colors[i]);}
  var oldScore=all.FirstOrDefault(t=>t.name=="jifenban");if(oldScore!=null){foreach(var r in oldScore.GetComponentsInChildren<Renderer>())r.enabled=false;foreach(var b in oldScore.GetComponents<MonoBehaviour>())b.enabled=false;}
  scoreboard=new GameObject("Four-sided live scoreboard").transform;scoreboard.position=plateCenter+Vector3.up*2.4f;
  for(int i=0;i<4;i++){var face=new GameObject("P"+(i+1)+" scoreboard").transform;face.SetParent(scoreboard,false);face.localRotation=Quaternion.Euler(0,i*90,0);face.localPosition=face.forward*.65f;Label(face,"P"+(i+1),new Vector3(0,.8f,0),.13f,Colors[i],false).transform.localRotation=Quaternion.Euler(0,180,0);for(int j=0;j<4;j++){var layer=Shape(PrimitiveType.Cube,face,new Vector3(.9f,.12f,.08f),Color.gray);layer.transform.localPosition=new Vector3(0,j*.17f,0);layers[i,j]=layer.GetComponent<Renderer>();}}
  AudioBind();bound=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}Debug.Log("[PVP] GAME BOUND local="+local);
 }
 static Transform FindNamed(string name){foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(t.name==name)return t;return null;}
 static Transform MakePose(Transform root,BoxCollider box){var pose=new GameObject("Pose").transform;pose.SetParent(root,false);float bottom=box.center.y-box.size.y*.5f;pose.localPosition=new Vector3(0f,bottom,0f);var children=new List<Transform>();foreach(Transform child in root)if(child!=pose)children.Add(child);foreach(var child in children)child.SetParent(pose,true);return pose;}
 void PresentStun(){double now=net.IsServer?Time.timeAsDouble:world.time;var players=net.IsServer?session.Rules.Players:world.players;for(int i=0;i<4;i++){if(posePivot[i]==null||players==null||players[i]==null)continue;bool down=now<players[i].stunUntil;float age=down?(float)(now-(players[i].stunUntil-5)):0f;var target=down&&age>.45f?Quaternion.Euler(-80f,0f,0f):Quaternion.identity;posePivot[i].localRotation=Quaternion.Slerp(posePivot[i].localRotation,target,1f-Mathf.Exp(-8f*Time.deltaTime));if(!net.IsServer&&motors[i]!=null){motors[i].ShowStun=down;if(i!=local)motors[i].Locked=down;}}}
 static void FitBody(Transform root,BoxCollider box,GameObject visual){var rs=visual.GetComponentsInChildren<Renderer>();if(rs.Length==0)return;var b=rs[0].bounds;for(int n=1;n<rs.Length;n++)b.Encapsulate(rs[n].bounds);box.center=root.InverseTransformPoint(b.center);var size=root.InverseTransformVector(b.size);box.size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));}
 static GameObject Model(GameObject prefab,Transform parent,float width){var obj=Instantiate(prefab,parent);obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one;foreach(var c in obj.GetComponentsInChildren<Collider>())Destroy(c);var rs=obj.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);float scale=width/Mathf.Max(.01f,Mathf.Max(b.size.x,b.size.z));obj.transform.localScale=Vector3.one*scale;obj.transform.localPosition-=new Vector3(b.center.x-obj.transform.position.x,b.min.y-obj.transform.position.y,b.center.z-obj.transform.position.z)*scale;}return obj;}
 static GameObject Shape(PrimitiveType type,Transform parent,Vector3 scale,Color color){var o=GameObject.CreatePrimitive(type);o.transform.SetParent(parent,false);o.transform.localScale=scale;Destroy(o.GetComponent<Collider>());var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=color;o.GetComponent<Renderer>().material=m;return o;}
 TextMesh Label(Transform parent,string text,Vector3 position,float size,Color color,bool billboard=true){var o=new GameObject(text);o.transform.SetParent(parent,false);o.transform.localPosition=position;var label=o.AddComponent<TextMesh>();label.text=text;label.fontSize=48;label.characterSize=size*.2f;label.anchor=TextAnchor.MiddleCenter;label.color=color;if(billboard)billboards.Add(label);return label;}
 void Update(){
  SmokeTick();
  AiTestTick();
  AudioSmokeTick();
  if(net.IsListening)Register();if(!bound||!session.State.running||local<0)return;RefreshOvenPoint();
  if(net.IsServer){ReleaseFinishedPan();ReleaseFinishedOven();}
  bool ended=world!=null&&world.winner>=0;if(ended){Freeze();return;}
  var k=Application.isBatchMode?null:Keyboard.current;var m=Application.isBatchMode?null:Mouse.current;
  var input=new InputFrame{sequence=++sequence,yaw=motors[local].ViewYaw};
  if(k!=null&&Cursor.lockState==CursorLockMode.Locked){input.move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));input.shift=k.leftShiftKey.isPressed||k.rightShiftKey.isPressed;queuedJump|=k.spaceKey.wasPressedThisFrame;queuedInteract|=k.eKey.wasPressedThisFrame;queuedDrop|=k.qKey.wasPressedThisFrame;input.attack=m!=null&&m.leftButton.isPressed;}
  input.jump=queuedJump;input.interact=queuedInteract;input.drop=queuedDrop;
  SmokeInput(input);
  motors[local].NetworkMove=input.move;motors[local].NetworkShift=input.shift;motors[local].NetworkJump|=input.jump;
  if(Time.unscaledTime>=sendAt){sendAt=Time.unscaledTime+.033f;if(net.IsServer)Accept(local,input);else Send(InputMessage,0,input);queuedJump=queuedInteract=queuedDrop=false;}
  if(net.IsServer)TickBots();
  if(net.IsServer)for(int i=0;i<4;i++){bool down=session.Rules.IsStunned(i,Time.timeAsDouble);bool act=session.Rules.CanAttack(i)&&!down;if(Time.unscaledTime-lastInput[i]>.3f||down){inputs[i].move=Vector2.zero;inputs[i].shift=inputs[i].attack=false;}motors[i].NetworkMove=inputs[i].move;motors[i].NetworkShift=inputs[i].shift;motors[i].NetworkYaw=inputs[i].yaw;motors[i].NetworkJump&=!down;motors[i].CanUseDash=act;knives[i].NetworkAttack=inputs[i].attack&&act;knives[i].CanAttack=act;motors[i].Locked=down;motors[i].ShowStun=down;}
  else if(world!=null){bool down=world.players[local].stunUntil>world.time;motors[local].CanUseDash=world.players[local].held<0&&world.players[local].carry<0&&!down;motors[local].Locked=down;motors[local].ShowStun=down;}
 }
 float snapshotAt;
 void LateUpdate(){UpdateHud();if(!bound||!session.State.running){PickupOutlines.Clear();return;}for(int i=0;i<4;i++)if(knives[i]!=null)foreach(var extra in motors[i].GetComponentsInChildren<SideKnife>(true))if(extra!=knives[i])extra.transform.localRotation=knives[i].transform.localRotation;  if(net.IsServer&&session.Rules.Winner<0){
  Physics.SyncTransforms();
  for(int i=0;i<4;i++){
   bool open=session.Rules.CanAttack(i)&&!session.Rules.IsStunned(i,Time.timeAsDouble);
   if(!open)contacts[i].Clear();
   for(int j=0;j<4;j++){if(i==j)continue;var delta=motors[j].transform.position-motors[i].transform.position;
    // Accumulate actual blade bounds contacts for the current full rotation.
    if(knives[i].IsSpinning&&open&&delta.magnitude<2f&&BladeTouches(i,j)&&ClearBetween(i,j))contacts[i].Add(j);
    var flat=delta;flat.y=0;if(open&&motors[i].DashedThisFrame&&flat.magnitude<DashReach(i,j)){Vector3 away=flat.sqrMagnitude>.0001f?flat.normalized:motors[i].transform.forward;double now=Time.timeAsDouble;bool down=session.Rules.IsStunned(j,now);int dropped=session.Rules.DashContact(i,j,motors[i].DashSerial,now,Mathf.Atan2(away.x,away.z)*Mathf.Rad2Deg);if(dropped>=0)Drop(dropped,motors[j].transform.position,motors[j].transform.position-motors[i].transform.position);if(!down&&session.Rules.IsStunned(j,now)){motors[j].Knock(away);ReleaseCarry(j);}}
   }
   var pos=motors[i].transform.position;if(pos.y<0||Mathf.Abs(pos.x)>30||Mathf.Abs(pos.z+11)>30){session.Rules.FallOut(i);motors[i].Respawn(spawn[i]);respawns[i]++;}
  }
  foreach(var entry in groundBodies.ToArray())if(session.Rules.Foods.TryGetValue(entry.Key,out var f)&&(f.location==Location.Ground||f.location==Location.Pan)){foodPositions[entry.Key]=entry.Value.position;if(f.location==Location.Ground&&(entry.Value.position.y<0||Mathf.Abs(entry.Value.position.x)>30||Mathf.Abs(entry.Value.position.z+11)>30))session.Rules.LoseFood(entry.Key);}
 }
 PlaceCarried();if(net.IsServer)for(int i=0;i<4;i++)if(session.Rules.Players[i].carriedBy>=0&&!session.Rules.IsStunned(i,Time.timeAsDouble))ReleaseCarry(session.Rules.Players[i].carriedBy);if(net.IsServer&&Time.unscaledTime>=snapshotAt){snapshotAt=Time.unscaledTime+.05f;Publish();}
 DrawWorld();RefreshPickupOutlines();AudioTick();}
 bool BladeTouches(int a,int b){var body=motors[b].GetComponent<BoxCollider>().bounds;foreach(var knife in motors[a].GetComponentsInChildren<SideKnife>(true))foreach(var r in knife.GetComponentsInChildren<Renderer>()){var blade=r.bounds;blade.Expand(.12f);if(blade.Intersects(body))return true;}return false;}
 bool ClearBetween(int a,int b){Vector3 from=motors[a].transform.position+Vector3.up*.35f,to=motors[b].transform.position+Vector3.up*.35f;foreach(var hit in Physics.RaycastAll(from,to-from,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore))if(!hit.transform.IsChildOf(motors[a].transform)&&!hit.transform.IsChildOf(motors[b].transform))return false;return true;}
 void KnifeTurn(int attacker){if(!bound||!net.IsServer||!session.State.running)return;foreach(int id in session.Rules.CompleteKnifeTurn(attacker,++turns[attacker],contacts[attacker])){int source=session.Rules.Foods[id].source;Vector3 from=motors[source].transform.position;Drop(id,from,from-motors[attacker].transform.position);}AudioConsumeHits(attacker);contacts[attacker].Clear();}
 void Drop(int id,Vector3 p,Vector3 away){away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();foodPositions[id]=p+Vector3.up*.28f+away*.25f;foodPops[id]=away*3.6f+Vector3.up*2.8f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}
 void ApplyPop(int id,Rigidbody body){if(!foodPops.TryGetValue(id,out var v))return;body.isKinematic=false;body.detectCollisions=true;if(foodPositions.TryGetValue(id,out var p))body.position=p;body.linearVelocity=v;body.angularVelocity=Vector3.Cross(Vector3.up,v)*2.2f;foodPops.Remove(id);}
 void ReceiveInput(ulong sender,FastBufferReader reader){if(!net.IsServer||!bound||!session.State.running)return;int slot=Array.IndexOf(session.State.clients,sender);if(slot<0)return;reader.ReadValueSafe(out string json);var f=JsonUtility.FromJson<InputFrame>(json);Accept(slot,f);}
 void Accept(int slot,InputFrame f){if(f==null||session.Rules.Winner>=0||!float.IsFinite(f.yaw)||!float.IsFinite(f.move.x)||!float.IsFinite(f.move.y)||f.sequence<=inputs[slot].sequence)return;f.move=Vector2.ClampMagnitude(f.move,1);inputs[slot]=f;lastInput[slot]=Time.unscaledTime;motors[slot].NetworkJump|=f.jump;if(f.drop&&(TossHeld(slot)||TossCarried(slot)))return;if(f.interact)Interact(slot);}
 bool TossHeld(int slot){int id=session.Rules.DropHeld(slot);if(id<0)return false;flights.Remove(id);Vector3 forward=motors[slot].transform.forward;forward.y=0;if(forward.sqrMagnitude<.0001f)forward=Vector3.forward;forward.Normalize();foodPositions[id]=motors[slot].transform.position+forward*.45f+Vector3.up*.35f;foodPops[id]=forward*2.2f+Vector3.up*1.4f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);return true;}
 bool TossCarried(int slot){int target=session.Rules.ThrowCarried(slot);if(target<0||motors[target]==null)return false;carriedArcs.Remove(target);var box=motors[target].GetComponent<BoxCollider>();if(box!=null)box.enabled=true;Vector3 forward=motors[slot].transform.forward;forward.y=0;if(forward.sqrMagnitude<.0001f)forward=Vector3.forward;forward.Normalize();motors[target].transform.position=motors[slot].transform.position+forward*.45f+Vector3.up*.35f;motors[target].Knock(forward);return true;}
 void ReleaseCarry(int player){int target=session.Rules.ThrowCarried(player);if(target<0)return;carriedArcs.Remove(target);var box=motors[target]!=null?motors[target].GetComponent<BoxCollider>():null;if(box!=null)box.enabled=true;}
 float Reach(int slot,Vector3 target){var p=motors[slot].transform.position;return Mathf.Abs(p.y-target.y)>3.5f?999:Vector2.Distance(new Vector2(p.x,p.z),new Vector2(target.x,target.z));}
 void RefreshOvenPoint(){if(ovenDoor==null)return;if(ovenPanels==null||ovenPanels.Length==0){stations[0]=ovenDoor.transform.position;ovenBoxReady=false;return;}Bounds box=ovenPanels[0].bounds;for(int i=1;i<ovenPanels.Length;i++)if(ovenPanels[i]!=null)box.Encapsulate(ovenPanels[i].bounds);ovenBox=box;ovenBoxReady=true;stations[0]=box.center;}
 float OvenDistance(int slot){var p=motors[slot].transform.position;if(!ovenBoxReady)return Reach(slot,stations[0]);if(Mathf.Abs(p.y-ovenBox.center.y)>3.5f)return 999f;float dx=Mathf.Max(0f,Mathf.Abs(p.x-ovenBox.center.x)-ovenBox.extents.x);float dz=Mathf.Max(0f,Mathf.Abs(p.z-ovenBox.center.z)-ovenBox.extents.z);return Mathf.Sqrt(dx*dx+dz*dz);}
 float StationDistance(int slot,int station)=>station==0?OvenDistance(slot):Reach(slot,stations[station]);
 float StationLimit(int station)=>station==0?1.6f:1f;
 void Interact(int slot){var rules=session.Rules;float best=999f;int kind=-1,id=-1;foreach(var f in rules.Foods.Values)if(f.location==Location.Ground&&!ovenEject.Contains(f.id)&&foodPositions.TryGetValue(f.id,out var p)&&Reach(slot,p)<1f&&Reach(slot,p)<best){best=Reach(slot,p);kind=0;id=f.id;}for(int i=0;i<2;i++){float d=StationDistance(slot,i);if(d<StationLimit(i)&&d<best){best=d;kind=1;id=i;}}for(int i=0;i<4;i++)if(Reach(slot,plates[i])<1f&&Reach(slot,plates[i])<best){best=Reach(slot,plates[i]);kind=2;id=i;}double now=Time.timeAsDouble;if(rules.CanAttack(slot)&&!rules.IsStunned(slot,now))for(int i=0;i<4;i++)if(i!=slot&&rules.IsStunned(i,now)&&rules.Players[i].carriedBy<0){float d=Reach(slot,motors[i].transform.position);if(d<1f&&d<best){best=d;kind=3;id=i;}}InteractTarget(slot,kind,id);}
 void InteractTarget(int slot,int kind,int id){if(session.Rules.IsStunned(slot,Time.timeAsDouble)){feedback[slot]="Down";return;}var rules=session.Rules;
  Vector3 target;
  if(kind==0){if(!rules.Foods.TryGetValue(id,out var item)||item.location!=Location.Ground||!foodPositions.TryGetValue(id,out target))return;}
  else if(kind==1&&id>=0&&id<2)target=stations[id];
  else if(kind==2&&id>=0&&id<4)target=plates[id];
  else if(kind==3&&id>=0&&id<4)target=motors[id].transform.position;
  else{feedback[slot]="Move closer to food / station / your plate";return;}
  if(kind==1?StationDistance(slot,id)>StationLimit(id):Reach(slot,target)>1f)return;
  bool ok=false;switch(kind){case 0:ok=rules.Pickup(slot,id);break;case 1:ok=rules.Players[slot].held>=0?rules.PutOnStation(slot,id,Time.timeAsDouble):rules.TakeFromStation(slot,id,Time.timeAsDouble);break;case 2:ok=rules.PutOnPlate(slot,id);break;case 3:ok=rules.LiftPlayer(slot,id,Time.timeAsDouble);if(ok){carriedArcs.Remove(id);var box=motors[id].GetComponent<BoxCollider>();if(box!=null)box.enabled=false;}break;}feedback[slot]=ok?"Done":kind<0?"Move closer to food / station / your plate":"Cannot use: check hands, recipe, cooking time or plate owner";if(ok&&session.State.bots[slot]){if(kind==0)aiPickups++;if(kind==1){aiCooking++;if(rules.Players[slot].held>=0)aiCookedTakes++;}if(kind==2)aiPlates++;}
 if(ok)Debug.Log("[PVP] INTERACT slot="+slot+" kind="+kind+" id="+id);}
 void Publish(){world=new WorldFrame{players=session.Rules.Players,winner=session.Rules.Winner,time=Time.timeAsDouble,feedback=feedback,testStage=testStage,actors=new ActorFrame[4],foods=session.Rules.Foods.Values.Select(f=>new FoodFrame{state=f,position=foodPositions.TryGetValue(f.id,out var p)?p:Vector3.zero}).ToArray()};for(int i=0;i<4;i++)world.actors[i]=new ActorFrame{position=motors[i].transform.position,rotation=motors[i].transform.rotation,scale=motors[i].transform.localScale,knife=knives[i].TotalDegrees,respawns=respawns[i],dash=motors[i].DashSerial,jump=motors[i].JumpSerial,land=motors[i].LandSerial,landImpact=motors[i].LastLandImpact};foreach(var id in session.State.clients)if(id!=net.LocalClientId)Send(WorldMessage,id,world);}
 void ReceiveWorld(ulong sender,FastBufferReader reader){if(net.IsServer||sender!=NetworkManager.ServerClientId||!bound)return;reader.ReadValueSafe(out string json);world=JsonUtility.FromJson<WorldFrame>(json);for(int i=0;i<4;i++){var a=world.actors[i];if(i!=local){motors[i].transform.SetPositionAndRotation(a.position,a.rotation);motors[i].transform.localScale=a.scale;}else if(world.players[i].stunUntil>world.time){motors[i].Locked=true;motors[i].ShowStun=true;motors[i].transform.SetPositionAndRotation(a.position,a.rotation);motors[i].transform.localScale=a.scale;}else if(respawns[i]!=a.respawns){respawns[i]=a.respawns;motors[i].Respawn(a.position);}else if(Vector3.Distance(a.position,motors[i].transform.position)>1.2f)motors[i].transform.position=a.position;knives[i].SetVisual(a.knife);}}
 void Send<T>(string name,ulong id,T value){if(net.ShutdownInProgress||net.CustomMessagingManager==null)return;using(var w=new FastBufferWriter(16384,Allocator.Temp)){w.WriteValueSafe(JsonUtility.ToJson(value));net.CustomMessagingManager.SendNamedMessage(name,id,w,NetworkDelivery.ReliableFragmentedSequenced);}}
 float DashReach(int a,int b){float Radius(int i){var box=motors[i].GetComponent<BoxCollider>();return box!=null?Mathf.Max(box.size.x,box.size.z)*.5f:.4f;}return Radius(a)+Radius(b)+.3f;}
 void PlaceCarried(){var players=net.IsServer?session.Rules.Players:world!=null?world.players:null;if(players==null)return;for(int i=0;i<4;i++){if(motors[i]==null)continue;int holder=players[i].carriedBy;bool carried=holder>=0&&holder<4&&motors[holder]!=null;var box=motors[i].GetComponent<BoxCollider>();if(box!=null&&box.enabled==carried)box.enabled=!carried;if(!carried){carriedArcs.Remove(i);continue;}if(!carriedArcs.TryGetValue(i,out var arc)||arc.holder!=holder)carriedArcs[i]=arc=new CarryArc{from=motors[i].transform.position,start=Time.time,duration=.42f,holder=holder};float t=Mathf.Clamp01((Time.time-arc.start)/Mathf.Max(.05f,arc.duration));Vector3 end=HeldBody(holder);var pos=Vector3.Lerp(arc.from,end,t);if(t<1f)pos.y+=Mathf.Sin(t*Mathf.PI)*.6f;else pos=end;motors[i].transform.position=pos;motors[i].transform.rotation=Quaternion.Euler(0f,motors[holder].transform.eulerAngles.y,0f);}}
 Vector3 HeldBody(int holder){var body=motors[holder].GetComponent<BoxCollider>();float top=body!=null?body.center.y+body.size.y*.5f:1f;return motors[holder].transform.position+Vector3.up*(top+.5f+Mathf.Sin(Time.time*2.2f)*.04f);}
 void RefreshPickupOutlines(){PickupOutlines.Clear();if(!bound||local<0||world==null||motors[local]==null)return;double now=net.IsServer?Time.timeAsDouble:world.time;var players=net.IsServer?session.Rules.Players:world.players;if(players==null||local>=players.Length||players[local]==null)return;if(players[local].held>=0||players[local].carry>=0||now<players[local].stunUntil)return;foreach(var ff in world.foods){var f=ff.state;if(net.IsServer&&session.Rules.Foods.TryGetValue(f.id,out var live))f=live;if(ovenEject.Contains(f.id))continue;bool ground=f.location==Location.Ground;bool ready=f.station>=0&&f.station<2&&now>=f.readyAt&&f.location!=Location.Hand&&f.location!=Location.Ground;float d=ground?(net.IsServer&&foodPositions.TryGetValue(f.id,out var p)?Reach(local,p):Reach(local,ff.position)):ready?StationDistance(local,f.station):999f;float limit=ready?StationLimit(f.station):1f;if(d<limit&&foodObjects.TryGetValue(f.id,out var obj))AddOutline(obj);}for(int i=0;i<4;i++)if(i!=local&&motors[i]!=null&&players[i].carriedBy<0&&now<players[i].stunUntil&&Reach(local,motors[i].transform.position)<1f)AddOutline(motors[i].gameObject);}
 void AddOutline(GameObject obj){if(obj==null)return;foreach(var r in obj.GetComponentsInChildren<Renderer>(true))if(r!=null&&r.enabled&&r.GetComponent<TextMesh>()==null&&r.GetComponentInParent<Canvas>()==null&&!r.gameObject.name.StartsWith("Hit")&&r.gameObject.name!="Fill")PickupOutlines.Targets.Add(r);}
 void DrawWorld(){if(world==null)return;PresentStun();SamplePan();for(int i=0;i<4;i++){bool holding=net.IsServer?session.Rules.Players[i].held>=0||session.Rules.Players[i].carry>=0||session.Rules.IsStunned(i,Time.timeAsDouble):world.players[i].held>=0||world.players[i].carry>=0||world.time<world.players[i].stunUntil;foreach(var knife in motors[i].GetComponentsInChildren<SideKnife>(true))foreach(var r in knife.GetComponentsInChildren<Renderer>(true))r.enabled=!holding;}foreach(var text in billboards)if(text!=null&&Camera.main!=null)text.transform.rotation=Quaternion.LookRotation(text.transform.position-Camera.main.transform.position);var alive=new HashSet<int>();foreach(var ff in world.foods){var f=ff.state;if(net.IsServer&&session.Rules.Foods.TryGetValue(f.id,out var live))f=live;alive.Add(f.id);if(!foodObjects.TryGetValue(f.id,out var obj)){obj=new GameObject("Food "+f.id+" "+f.ingredient);Model(assets.food[(int)f.ingredient],obj.transform,.4f).name="Food visual";foodObjects.Add(f.id,obj);var label=Label(obj.transform,f.ingredient.ToString(),Vector3.up*.4f,.055f,Colors[(int)f.ingredient]);obj.transform.position=ff.position;if(net.IsServer){var col=obj.AddComponent<SphereCollider>();col.radius=.16f;var body=obj.AddComponent<Rigidbody>();body.mass=.25f;body.linearDamping=.35f;body.angularDamping=.4f;body.collisionDetectionMode=CollisionDetectionMode.Continuous;body.interpolation=RigidbodyInterpolation.Interpolate;groundBodies[f.id]=body;ApplyPop(f.id,body);}}
   bool ready=f.cooked||f.station>=0&&world.time>=f.readyAt;
   if(ready&&f.ingredient==Ingredient.Patty&&cookedVisuals.Add(f.id)){Destroy(obj.transform.Find("Food visual").gameObject);Model(assets.cookedPatty,obj.transform,.4f).name="Cooked visual";}
   var caption=obj.GetComponentInChildren<TextMesh>();string nextCaption=f.ingredient+(ready?" / READY":(int)f.ingredient<2?" / RAW":"");if(caption!=null&&caption.text!=nextCaption)caption.text=nextCaption;
   bool ground=f.location==Location.Ground;bool pan=f.location==Location.Pan;bool carry=f.location==Location.Hand&&f.holder>=0&&f.holder<4;
   if(!carry)flights.Remove(f.id);else if(!flights.ContainsKey(f.id)&&Vector3.Distance(obj.transform.position,HeldFood(f.holder))>.35f)flights[f.id]=new CarryArc{from=obj.transform.position,start=Time.time,duration=.42f,holder=f.holder};
   CarryArc arc=null;bool flying=carry&&flights.TryGetValue(f.id,out arc);
   if(net.IsServer&&groundBodies.TryGetValue(f.id,out var rb)){bool physical=(ground||pan)&&!flying;rb.isKinematic=!physical;rb.detectCollisions=physical;if(ground)ApplyPop(f.id,rb);if(pan)HopOnPan(obj,rb);}
   if(flying){float t=Mathf.Clamp01((Time.time-arc.start)/Mathf.Max(.05f,arc.duration));Vector3 end=HeldFood(arc.holder);var pos=Vector3.Lerp(arc.from,end,t);pos.y+=Mathf.Sin(t*Mathf.PI)*.6f;obj.transform.position=pos;if(t>=1f)flights.Remove(f.id);}
   else if(pan){if(!net.IsServer)obj.transform.position=ff.position;}
   else if(!ground||!net.IsServer)obj.transform.position=ground?ff.position:carry?HeldFood(f.holder):stationSpots[Mathf.Clamp(f.station,0,1)]+Vector3.up*.3f;
  }
  foreach(var id in foodObjects.Keys.ToArray())if(!alive.Contains(id)){Destroy(foodObjects[id]);foodObjects.Remove(id);cookedVisuals.Remove(id);groundBodies.Remove(id);foodPositions.Remove(id);foodPops.Remove(id);flights.Remove(id);ovenEject.Remove(id);}
  for(int i=0;i<4;i++)for(int j=0;j<4;j++){
   bool filled=world.players[i].plate[j];layers[i,j].material.color=filled?Colors[j]:new Color(.12f,.14f,.17f);
   if(filled&&platedModels[i,j]==null){platedModels[i,j]=Model(j==1?assets.cookedPatty:assets.food[j],null,.55f);platedModels[i,j].transform.position=plates[i]+Vector3.up*(.06f+j*.1f);}
  }
  scoreboard.rotation=Quaternion.Euler(0,Mathf.Floor((float)world.time/4)*90,0);
  for(int i=0;i<2;i++){var f=world.foods.FirstOrDefault(x=>x.state.station==i);stationLabels[i].text=(i==0?"OVEN / BUN":"PAN / PATTY")+"\n"+(f==null?"E : cook":world.time>=f.state.readyAt?"E : TAKE / STEAL":Mathf.CeilToInt((float)(f.state.readyAt-world.time))+"s");}
  UpdateOvenDoor();
  PumpOvenEject();
 }
 void ReleaseFinishedPan(){int id=session.Rules.ReleaseFinishedPan(Time.timeAsDouble);if(id<0)return;if(fryingPan==null){var found=GameObject.Find("pan_B");if(found!=null)fryingPan=found.transform;}Vector3 origin=fryingPan!=null?fryingPan.position:stationSpots[1];Vector3 away=fryingPan!=null?fryingPan.forward:Vector3.forward;Spill(id,origin,away);}
 void ReleaseFinishedOven(){int id=session.Rules.ReleaseFinishedOven(Time.timeAsDouble);if(id>=0)ovenEject.Add(id);}
 void PumpOvenEject(){if(!net.IsServer||ovenEject.Count==0)return;bool open=ovenDoor==null||ovenDoor.Amount>=.72f;Vector3 pin=stationSpots[0]+Vector3.up*.28f;if(!open){foreach(int id in ovenEject){foodPositions[id]=pin;if(foodObjects.TryGetValue(id,out var obj))obj.transform.position=pin;if(groundBodies.TryGetValue(id,out var body)){body.isKinematic=true;body.linearVelocity=Vector3.zero;body.position=pin;}}return;}Vector3 away=Vector3.forward;if(ovenDoor!=null){away=ovenDoor.transform.position-stationSpots[0];away.y=0;}foreach(int id in ovenEject)PopOut(id,stationSpots[0],away);ovenEject.Clear();}
 void PopOut(int id,Vector3 p,Vector3 away){away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();if(session.Rules.Foods.TryGetValue(id,out var food))food.poppedAt=Time.timeAsDouble;foodPositions[id]=p+Vector3.up*.35f+away*.4f;foodPops[id]=away*2.8f+Vector3.up*1.8f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}
 void Spill(int id,Vector3 p,Vector3 away){away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();foodPositions[id]=p+Vector3.up*.18f+away*.05f;foodPops[id]=away*.55f+Vector3.up*.15f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}
 void UpdateOvenDoor(){if(ovenDoor==null)return;bool cooking=false;if(net.IsServer&&session.Rules.Stations.TryGetValue(0,out var station)&&station.food>=0&&session.Rules.Foods.TryGetValue(station.food,out var food))cooking=Time.timeAsDouble<food.readyAt;else if(world!=null){var item=world.foods.FirstOrDefault(x=>x.state.station==0);cooking=item!=null&&world.time<item.state.readyAt;}ovenDoor.Open=!cooking;}
 Vector3 HeldFood(int holder){var body=motors[holder].GetComponent<BoxCollider>();float top=body!=null?body.center.y+body.size.y*.5f:1f;return motors[holder].transform.position+Vector3.up*(top+.08f+Mathf.Sin(Time.time*2.2f)*.04f);}
 void SamplePan(){panDelta=Vector3.zero;panVelocity=Vector3.zero;if(fryingPan==null){var found=GameObject.Find("pan_B");if(found!=null)fryingPan=found.transform;}if(fryingPan==null)return;if(!fryingPanSeen){fryingPanPrevious=fryingPan.position;fryingPanSeen=true;return;}panDelta=fryingPan.position-fryingPanPrevious;panVelocity=panDelta/Mathf.Max(Time.deltaTime,.0001f);fryingPanPrevious=fryingPan.position;}
 void HopOnPan(GameObject obj,Rigidbody rb){if(fryingPan==null)return;Vector3 pos=obj.transform.position;float height=pos.y-(fryingPan.position.y+.08f);Vector3 flat=pos-fryingPan.position;flat.y=0;bool seated=height<.28f&&flat.magnitude<.5f&&rb.linearVelocity.y<panVelocity.y+.35f;if(panVelocity.y>.55f&&seated){rb.linearVelocity=new Vector3(panVelocity.x,panVelocity.y+1.8f,panVelocity.z);rb.angularVelocity=Vector3.Cross(Vector3.up,flat.sqrMagnitude>.01f?flat.normalized:Vector3.right)*6f;}else if(seated){pos+=new Vector3(panDelta.x,0,panDelta.z);if(height<.04f)pos.y=fryingPan.position.y+.12f;rb.position=pos;rb.linearVelocity=new Vector3(panVelocity.x,Mathf.Min(rb.linearVelocity.y,.2f),panVelocity.z);}flat=obj.transform.position-fryingPan.position;flat.y=0;if(flat.magnitude>.6f||obj.transform.position.y<fryingPan.position.y-.02f){obj.transform.position=Vector3.Lerp(obj.transform.position,fryingPan.position+Vector3.up*.16f,.4f);rb.linearVelocity=Vector3.up*.4f;}}
 void Freeze(){foreach(var m in motors)if(m!=null)m.enabled=false;foreach(var k in knives)if(k!=null)k.enabled=false;foreach(var b in groundBodies.Values)if(b!=null)b.isKinematic=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
 void OnDestroy(){if(audioSmoke)KitchenAudio.Played-=AudioSmokeOnPlayed;VfxUnbind();ReleaseHud();if(session!=null)session.SessionChanged-=SessionChanged;}
}}
