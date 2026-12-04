using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace KitchenRumble.Pvp {
[DefaultExecutionOrder(-100)]
public sealed partial class PvpGame : MonoBehaviour {
 [Serializable] public class InputFrame {public Vector2 move;public float yaw;public bool jump,shift,attack,attackPressed,interact,drop,throwWeapon,inspect;public uint sequence;public int weapon,extinguishTaps;}
 [Serializable] public class ActorFrame {public Vector3 position,scale;public Quaternion rotation;public float knife;public int respawns,weapon;public long dash,jump,land;public float landImpact;public double inspectStarted;public bool handsSwapped;}
 [Serializable] public class FoodFrame {public FoodState state;public Vector3 position;}
 [Serializable] public class WorldFrame {public int hitsToDrop;public PlayerState[] players;public ActorFrame[] actors;public WeaponThrowFrame[] weaponThrows;public FoodFrame[] foods;public int winner=-1;public bool over;public double time,roundEnds;public KitchenEventState kitchenEvent;public FireFrame fire;public BinEventFrame binEvent,stoveBinEvent;public Vector3 stoveBinHome;public string[] feedback;public int testStage;}
 PvpSession session; NetworkManager net; PvpAssets assets;
 ThirdPersonController[] motors=new ThirdPersonController[4]; SideKnife[] knives=new SideKnife[4];
 readonly InputFrame[] inputs={new InputFrame(),new InputFrame(),new InputFrame(),new InputFrame()};
 readonly HashSet<int>[] contacts={new HashSet<int>(),new HashSet<int>(),new HashSet<int>(),new HashSet<int>()};
 readonly long[] turns=new long[4];readonly float[] lastInput=new float[4]; readonly int[] respawns=new int[4];
 readonly Dictionary<int,GameObject> foodObjects=new Dictionary<int,GameObject>();
 readonly Dictionary<int,Vector3> foodPositions=new Dictionary<int,Vector3>();
 readonly Dictionary<int,Rigidbody> groundBodies=new Dictionary<int,Rigidbody>();
 readonly Dictionary<int,Vector3> foodPops=new Dictionary<int,Vector3>();
 readonly Dictionary<int,CarryArc> flights=new Dictionary<int,CarryArc>();
 readonly Dictionary<int,CarryArc> carriedArcs=new Dictionary<int,CarryArc>();
 Transform fryingPan;
 Vector3 fryingPanPrevious, panDelta, panVelocity;
 bool fryingPanSeen;
 OvenDoor ovenDoor;
 CheeseTorch torch;
 KitchenSink sink;
 Bounds sinkBox;
 bool sinkBoxReady;
 sealed class CarryArc { public Vector3 from; public float start,duration; public int holder; }
 Vector3[] spawn=new Vector3[4],stations=new Vector3[4],stationSpots=new Vector3[4],plates=new Vector3[4];
 GameObject[,] platedModels=new GameObject[4,4]; readonly GameObject[] bunTops=new GameObject[4]; readonly List<TextMesh> billboards=new List<TextMesh>(); readonly List<StackFade> fadingStacks=new List<StackFade>(); readonly int[] shownBurgers=new int[4]; TextMesh[] stationLabels=new TextMesh[4]; readonly Transform[] posePivot=new Transform[4]; readonly TextMesh[] nameTags=new TextMesh[4]; readonly Vector3[] netScale={Vector3.one,Vector3.one,Vector3.one,Vector3.one}; readonly bool[] stunHeld=new bool[4]; readonly float[] stunRise=new float[4]; float introPose=1f; readonly Dictionary<Transform,Vector3> knifeHomeScale=new Dictionary<Transform,Vector3>();
 sealed class StackFade { public Transform root; public float start; }
 Vector3 tableCenter; bool intro,introNamesParked; float introAt; int countShown=-1; Vector3 introFromPos,introTopPos; Quaternion introFromRot,introTopRot;
 GameObject portraitRoot; RenderTexture scoreSheet; float scoreCellAspect=1f; const int PortraitLayer=8;
 const float IntroRise=2.8f,IntroPop=.8f,IntroSettle=1.9f,IntroCount=3f;
 KitchenEventState activeKitchenEvent;
 double snapshotReceivedAt;
 int eventSecondsLeft, queuedExtinguishTaps;
 bool kitchenEventsStopped;
 double KitchenEventAge => activeKitchenEvent.kind == KitchenEventKind.None ? 0 :
  Math.Clamp(WeaponPresentationTime - activeKitchenEvent.endsAt + MatchRules.EventDuration, 0, MatchRules.EventDuration);
 float LocalDouseProgress {
  get { var fire = net.IsServer ? panFireFrame : world?.fire;
   return fire != null && local >= 0 ? fire.DouseProgress(local,WeaponPresentationTime) : -1f; }
 }
 WorldFrame world; int local=-1; bool bound,registered;float sendAt;uint sequence;bool queuedJump,queuedInteract,queuedDrop,queuedWeaponThrow,queuedInspect,queuedAttackPress; float attackPressTime;
 string[] feedback={"","","",""};
 const string InputMessage="pvp/input",WorldMessage="pvp/world";
 static readonly Color[] Colors={new Color(1,.72f,.3f),new Color(.7f,.32f,.22f),new Color(1,.9f,.15f),new Color(1,.22f,.24f)};
 void Awake(){session=GetComponent<PvpSession>();net=session.Manager; assets=Resources.Load<PvpAssets>("PvpAssets");session.SessionChanged+=SessionChanged;AudioSmokeInit();VfxBind();}
 void SessionChanged(PvpSession.LobbyState state){if(state.running&&!bound)Bind();if(state.aborted)Freeze();}
 void Register(){if(registered||net.CustomMessagingManager==null)return;net.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage,ReceiveInput);net.CustomMessagingManager.RegisterNamedMessageHandler(WorldMessage,ReceiveWorld);net.CustomMessagingManager.RegisterNamedMessageHandler(SinkSplashMessage,ReceiveSinkSplash);registered=true;}
 void Bind(){Vector3 lobbyPos=default;Quaternion lobbyRot=default;bool fromLobby=false;var lobbyCam=GameObject.Find("大厅相机");if(lobbyCam!=null&&lobbyCam.activeInHierarchy){fromLobby=true;lobbyPos=lobbyCam.transform.position;lobbyRot=lobbyCam.transform.rotation;}LobbyCast.Hide();
  Register();local=session.RoleOf(net.LocalClientId);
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
  var plateAnchor=FindNamed("plate");Vector3 plateCenter=plateAnchor!=null?plateAnchor.position:origin+new Vector3(0,0,-4);tableCenter=plateCenter;SolidCenterTable(plateCenter);
  for(int i=0;i<4;i++){plates[i]=plateCenter+Quaternion.Euler(0,i*90,0)*new Vector3(0,0,1.60f);spawn[i]=plates[i]+Vector3.up*.06f;}
  for(int i=0;i<4;i++){
   var reference=placed[i];
   Vector3 inward=plateCenter-spawn[i];inward.y=0f;if(inward.sqrMagnitude<.0001f)inward=Vector3.forward;Quaternion look=Quaternion.LookRotation(inward,Vector3.up);
   var root=new GameObject("P"+(i+1)+" "+(Ingredient)i);root.SetActive(false);root.transform.position=spawn[i];root.transform.rotation=look;
   var box=root.AddComponent<BoxCollider>();box.size=new Vector3(.65f,.65f,.65f);box.center=new Vector3(0,.325f,0);
   GameObject visual;
   if(reference!=null){visual=Instantiate(reference.gameObject,root.transform);visual.name="Ingredient body";foreach(var oldKnife in visual.GetComponentsInChildren<SideKnife>(true))DestroyImmediate(oldKnife.gameObject);foreach(var c in visual.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);foreach(var b in visual.GetComponentsInChildren<MonoBehaviour>(true))DestroyImmediate(b);visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.Inverse(facing)*reference.rotation;visual.transform.localScale=i==2?reference.localScale:reference.lossyScale;if(reference.GetComponent<ThirdPersonController>()==null)reference.gameObject.SetActive(false);}
   else{visual=Model(assets.characters[i],root.transform,.8f);visual.name="Ingredient body";}
   Vector3 tomatoScale=template.transform.lossyScale;
   if(tomatoKnives.Length>0){foreach(var source in tomatoKnives){var blade=Instantiate(source.gameObject,root.transform);blade.transform.localPosition=Vector3.Scale(source.transform.localPosition,tomatoScale);blade.transform.localRotation=source.transform.localRotation;blade.transform.localScale=Vector3.Scale(source.transform.localScale,tomatoScale);var knife=blade.GetComponent<SideKnife>();if(knives[i]==null)knives[i]=knife;else knife.enabled=false;}}
   else{var pivot=new GameObject("Knife pivot");pivot.transform.SetParent(root.transform,false);pivot.transform.localPosition=new Vector3(.4f,.4f,0);knives[i]=pivot.AddComponent<SideKnife>();var blade=Shape(PrimitiveType.Cube,pivot.transform,new Vector3(.07f,.08f,.7f),Color.white);blade.transform.localPosition=new Vector3(0,0,.35f);}
   motors[i]=root.AddComponent<ThirdPersonController>();JsonUtility.FromJsonOverwrite(motorJson,motors[i]);motors[i].cameraDistance=1.8f;motors[i].NetworkDriven=true;motors[i].LocalView=i==local;motors[i].cameraTransform=i==local?Camera.main.transform:null;motors[i].enabled=net.IsServer||i==local;
   foreach(var knife in root.GetComponentsInChildren<SideKnife>(true))foreach(var weaponCollider in knife.GetComponentsInChildren<Collider>())weaponCollider.enabled=false;
   knives[i].NetworkDriven=true;knives[i].enabled=net.IsServer;
   int slot=i;knives[i].TurnCompleted+=()=>KnifeTurn(slot);
   root.SetActive(true);
   motors[i].SetYaw(look.eulerAngles.y);
   FitBody(root.transform,box,visual);
   posePivot[i]=MakePose(root.transform,box);
   foreach(var blade in root.GetComponentsInChildren<SideKnife>(true)){if(blade.transform.parent!=root.transform)blade.transform.SetParent(root.transform,true);knifeHomeScale[blade.transform]=blade.transform.localScale;}
   motors[i].Deform=i==1?0.62f:i==3?1.32f:i==0?1.08f:0.92f;motors[i].Recover=i==1?0.68f:i==3?1.4f:i==0?1.2f:1f;
   PrepareWeapons(i);
   if(i==1)visual.transform.position+=Vector3.up*.15f;
   root.GetComponent<FoodFace>()?.Refresh();
  }
  foreach(var old in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))if(!motors.Contains(old))old.gameObject.SetActive(false);
  foreach(var old in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))old.enabled=false;
  var all=FindObjectsByType<Transform>(FindObjectsSortMode.None);
  var oven=all.FirstOrDefault(t=>t.name=="oven");
  stations[0]=oven!=null?oven.position:origin+new Vector3(-3,0,-8);
  var pan=all.FirstOrDefault(t=>t.name=="pan_B");
  fryingPan=pan;
  if (pan != null) pan.TryGetComponent(out panSurface);
  var toss=pan!=null?pan.GetComponent<FryingPanMover>():null;
  stations[1]=toss!=null?toss.RestPosition:pan!=null?pan.position:origin+new Vector3(3,0,-8);
  stationSpots[0]=stations[0];stationSpots[1]=stations[1];
  var ovenDoorTransform=all.FirstOrDefault(t=>t.name=="oven_door");
  ConfigureOvenCollision(oven,ovenDoorTransform);
  if(ovenDoorTransform!=null){ovenDoor=ovenDoorTransform.gameObject.AddComponent<OvenDoor>();ovenDoor.Bind(ovenDoorTransform);}
  stations[1]+=Vector3.forward*1.2f;
  var fire=FindNamed("fire");
  if(fire==null)foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(string.Equals(t.name,"fire",StringComparison.OrdinalIgnoreCase)){fire=t;break;}
  if(fire!=null){
   torch=fire.GetComponent<CheeseTorch>();
   if(torch==null)torch=fire.gameObject.AddComponent<CheeseTorch>();
   torch.Bind();
   stations[2]=torch.WorkPoint;
  }
  else if(matchSmoke){stations[2]=spawn[0]+new Vector3(2f,.8f,0f);Debug.LogWarning("[PVP] MATCH SMOKE torch fallback");}
  else Debug.LogError("[PVP] 场景里没有叫 fire 的喷灯");
  stationSpots[2]=stations[2];
  for(int i=0;i<3;i++){if(i==2&&fire==null&&!matchSmoke)continue;var marker=new GameObject(i==0?"Oven interaction":i==1?"Pan interaction":"Torch interaction");marker.transform.position=stationSpots[i];stationLabels[i]=Label(marker.transform,"",new Vector3(0,1.1f,0),.2f,new Color(.98f,.95f,.88f));if(net.IsServer)session.Rules.AddStation(i,(Ingredient)i);}
  BindSink();
  BuildServingPlates(plateAnchor);
  BuildArenaFixtures();HideScoreboard();BuildPortraits();
  AudioBind();bound=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}if(local>=0&&!Application.isBatchMode&&!matchSmoke&&!audioSmoke)BeginIntro(fromLobby,lobbyPos,lobbyRot);Debug.Log("[PVP] GAME BOUND local="+local);
 }
 static Transform FindNamed(string name){foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(t.name==name)return t;return null;}
 void SolidCenterTable(Vector3 center){Transform table=null;float best=9f;foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)){if(t.name.IndexOf("kitchentable",StringComparison.OrdinalIgnoreCase)<0)continue;float d=Vector2.Distance(new Vector2(t.position.x,t.position.z),new Vector2(center.x,center.z));if(d>=best)continue;best=d;table=t;}if(table==null)return;var rs=table.GetComponentsInChildren<Renderer>();if(rs.Length==0)return;var b=rs[0].bounds;for(int i=1;i<rs.Length;i++)if(rs[i]!=null)b.Encapsulate(rs[i].bounds);float bottom=b.min.y-.08f;var solid=new GameObject("Table solid");solid.transform.position=new Vector3(b.center.x,(bottom+b.max.y)*.5f,b.center.z);solid.AddComponent<BoxCollider>().size=new Vector3(b.size.x,b.max.y-bottom,b.size.z);}
 void HideScoreboard(){var board=FindNamed("jifenban");if(board==null)return;var spin=board.GetComponent<UfoFloat>();if(spin!=null)spin.enabled=false;board.gameObject.SetActive(false);}
 void BuildPortraits(){
  int bit=1<<PortraitLayer;
  foreach(var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))cam.cullingMask&=~bit;
  string[] names={"Bun","Steak","Cheese","Tomato"};
  portraitRoot=new GameObject("Score portraits");
  var stages=new Transform[4]; var faces=new FoodFace[4];
  for(int i=0;i<4;i++){
   if(posePivot[i]==null)continue;
   var stage=new GameObject("Portrait "+names[i]);stage.layer=PortraitLayer;stage.transform.SetParent(portraitRoot.transform,false);stage.transform.position=tableCenter+new Vector3(30f,8f,24f);stages[i]=stage.transform;
   var copy=Instantiate(posePivot[i].gameObject,stage.transform);copy.name="Pose";copy.transform.localPosition=posePivot[i].localPosition;copy.transform.localRotation=Quaternion.identity;copy.transform.localScale=Vector3.one;
   foreach(var knife in copy.GetComponentsInChildren<SideKnife>(true))DestroyImmediate(knife.gameObject);
   Canvas saved=null;foreach(var canvas in copy.GetComponentsInChildren<Canvas>(true))if(canvas.name=="Face")saved=canvas;
   Transform space=copy.transform;Vector3 lp=new Vector3(0f,.2f,.2f);Quaternion lr=Quaternion.Euler(0f,180f,0f);Vector3 ls=Vector3.one*.001f;
   if(saved!=null){space=saved.transform.parent;lp=saved.transform.localPosition;lr=saved.transform.localRotation;ls=saved.transform.localScale;}
   foreach(var canvas in copy.GetComponentsInChildren<Canvas>(true))DestroyImmediate(canvas.gameObject);
   var face=stage.AddComponent<FoodFace>();face.Follow(motors[i]);face.SnapTo(space,lp,lr,ls);faces[i]=face;
   foreach(var t in stage.GetComponentsInChildren<Transform>(true))t.gameObject.layer=PortraitLayer;
   foreach(var r in stage.GetComponentsInChildren<Renderer>(true)){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;var mats=r.materials;for(int m=0;m<mats.Length;m++)if(mats[m]!=null&&mats[m].HasProperty("_PortraitLight"))mats[m].SetFloat("_PortraitLight",1f);r.materials=mats;}
   Vector3 flat=Vector3.ProjectOnPlane(face.ExpressionForward,Vector3.up);if(flat.sqrMagnitude>.0001f)stage.transform.rotation=Quaternion.FromToRotation(flat.normalized,Vector3.back)*stage.transform.rotation;
  }
  float halfX=.2f,halfY=.2f;
  for(int i=0;i<4;i++){
   if(stages[i]==null||faces[i]==null)continue;
   Vector3 at=faces[i].ExpressionPosition;if(!PortraitBounds(stages[i].gameObject,out var box))box=new Bounds(at,Vector3.one*.8f);
   Vector2 text=faces[i].ExpressionSize;
   halfX=Mathf.Max(halfX,Mathf.Max(text.x*.5f,Mathf.Max(Mathf.Abs(box.max.x-at.x),Mathf.Abs(at.x-box.min.x))));
   halfY=Mathf.Max(halfY,Mathf.Max(text.y*.5f,Mathf.Max(Mathf.Abs(box.max.y-at.y),Mathf.Abs(at.y-box.min.y))));
  }
  float cellW=halfX*2.24f,cellH=halfY*2.12f;scoreCellAspect=cellW/Mathf.Max(.01f,cellH);float slot=cellH;
  Vector3 origin=tableCenter+new Vector3(30f,16f+slot*4f,24f);
  for(int i=0;i<4;i++){if(stages[i]==null||faces[i]==null)continue;Vector3 slotCenter=origin+Vector3.down*((i+.5f)*slot);stages[i].position+=slotCenter-faces[i].ExpressionPosition;}
  if(faces[2]!=null)faces[2].Nudge(Vector3.right*faces[2].ExpressionSize.x*.1f);
  int rtW=Mathf.Clamp(Mathf.RoundToInt(512f*scoreCellAspect),64,2048);
  scoreSheet=new RenderTexture(rtW,2048,16,RenderTextureFormat.ARGB32){name="Score sheet",antiAliasing=1,useMipMap=false};scoreSheet.Create();
  var viewObject=new GameObject("Portrait camera");viewObject.transform.SetParent(portraitRoot.transform,false);var view=viewObject.AddComponent<Camera>();
  Vector3 mid=origin+Vector3.down*(slot*2f);view.transform.position=mid+Vector3.forward*4f;view.transform.rotation=Quaternion.LookRotation(Vector3.back,Vector3.up);
  view.orthographic=true;view.orthographicSize=slot*2f;view.nearClipPlane=.01f;view.farClipPlane=12f;view.cullingMask=bit;view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(0f,0f,0f,0f);view.targetTexture=scoreSheet;view.allowHDR=false;view.allowMSAA=false;view.depth=-20f;view.useOcclusionCulling=false;
  var extra=view.GetUniversalAdditionalCameraData();extra.renderPostProcessing=false;extra.renderShadows=false;extra.antialiasing=AntialiasingMode.None;
 }
 static bool PortraitBounds(GameObject obj,out Bounds bounds){bounds=new Bounds();Renderer first=null;foreach(var r in obj.GetComponentsInChildren<Renderer>(true)){if(r==null||r is ParticleSystemRenderer)continue;if(first==null){first=r;bounds=r.bounds;}else bounds.Encapsulate(r.bounds);}return first!=null;}
 void ReleasePortraits(){if(scoreSheet!=null){scoreSheet.Release();Destroy(scoreSheet);scoreSheet=null;}if(portraitRoot!=null){Destroy(portraitRoot);portraitRoot=null;}}
 void BeginIntro(bool fromLobby,Vector3 lobbyPos,Quaternion lobbyRot){var cam=Camera.main;if(cam==null||motors[local]==null)return;intro=true;SetRoofVisible(false);introAt=Time.unscaledTime;introFromPos=fromLobby?lobbyPos:cam.transform.position;introFromRot=fromLobby?lobbyRot:cam.transform.rotation;cam.transform.SetPositionAndRotation(introFromPos,introFromRot);Vector3 toSelf=spawn[local]-tableCenter;toSelf.y=0f;if(toSelf.sqrMagnitude<.01f)toSelf=Vector3.back;introTopPos=tableCenter+Vector3.up*6.4f;introTopRot=Quaternion.LookRotation(Vector3.down,-toSelf.normalized);motors[local].HoldCamera=true;for(int i=0;i<4;i++){if(posePivot[i]==null)continue;if(nameTags[i]!=null)nameTags[i].transform.SetParent(posePivot[i],true);}introPose=0f;introNamesParked=true;}
 void HoldIntro(){queuedExtinguishTaps=0;queuedJump=queuedInteract=queuedDrop=queuedWeaponThrow=queuedInspect=queuedAttackPress=false;for(int i=0;i<4;i++){if(motors[i]==null)continue;motors[i].NetworkMove=Vector2.zero;motors[i].NetworkShift=false;motors[i].NetworkJump=false;motors[i].CanUseDash=false;motors[i].Locked=true;motors[i].ShowStun=false;if(knives[i]!=null){knives[i].NetworkAttack=false;knives[i].CanAttack=false;}}}
 void PlayIntro(){float t=Time.unscaledTime-introAt;var cam=Camera.main;if(cam==null||motors[local]==null){EndIntro();return;}float arrive=IntroRise+IntroPop+IntroSettle;if(t<IntroRise){float u=Smooth(t/IntroRise);cam.transform.SetPositionAndRotation(Vector3.Lerp(introFromPos,introTopPos,u),Quaternion.Slerp(introFromRot,introTopRot,u));SetPoseScale(0f);}else if(t<IntroRise+IntroPop){cam.transform.SetPositionAndRotation(introTopPos,introTopRot);SetPoseScale(Pop(Mathf.Clamp01((t-IntroRise)/IntroPop)));}else if(t<arrive){ReleaseNames();float u=Smooth((t-IntroRise-IntroPop)/IntroSettle);motors[local].GameplayCameraPose(out Vector3 pos,out Quaternion rot);cam.transform.SetPositionAndRotation(Vector3.Lerp(introTopPos,pos,u),Quaternion.Slerp(introTopRot,rot,u));SetPoseScale(1f);}else if(t<arrive+IntroCount){motors[local].GameplayCameraPose(out Vector3 pos,out Quaternion rot);cam.transform.SetPositionAndRotation(pos,rot);SetPoseScale(1f);int n=3-Mathf.FloorToInt(t-arrive);if(n!=countShown){countShown=n;ShowCountdown(n);KitchenAudio.Play("plate_place",null,.9f);}}else EndIntro();}
 void EndIntro(){intro=false;SetRoofVisible(true);countShown=-1;HideCountdown();SetPoseScale(1f);ReleaseNames();queuedExtinguishTaps=0;queuedJump=queuedInteract=queuedDrop=queuedWeaponThrow=queuedInspect=queuedAttackPress=false;if(motors[local]==null)return;motors[local].HoldCamera=false;if(Camera.main==null)return;motors[local].GameplayCameraPose(out Vector3 pos,out Quaternion rot);Camera.main.transform.SetPositionAndRotation(pos,rot);}
 void SetPoseScale(float scale){introPose=Mathf.Max(0f,scale);}
 void ReleaseNames(){if(!introNamesParked)return;introNamesParked=false;for(int i=0;i<4;i++)if(nameTags[i]!=null&&motors[i]!=null)nameTags[i].transform.SetParent(motors[i].transform,true);}
 static float Smooth(float t){t=Mathf.Clamp01(t);return t*t*(3f-2f*t);}
 static float Pop(float t){const float c1=1.70158f;float c3=c1+1f;return 1f+c3*Mathf.Pow(t-1f,3f)+c1*Mathf.Pow(t-1f,2f);}
 static Transform MakePose(Transform root,BoxCollider box){var pose=new GameObject("Pose").transform;pose.SetParent(root,false);float bottom=box.center.y-box.size.y*.5f;pose.localPosition=new Vector3(0f,bottom,0f);var children=new List<Transform>();foreach(Transform child in root)if(child!=pose)children.Add(child);foreach(var child in children)child.SetParent(pose,true);return pose;}
 void PresentStun(){double now=net.IsServer?Time.timeAsDouble:world.time;var players=net.IsServer?session.Rules.Players:world.players;for(int i=0;i<4;i++){if(posePivot[i]==null||players==null||players[i]==null)continue;bool down=now<players[i].stunUntil;float age=down?(float)(now-(players[i].stunUntil-5)):0f;float pitch;if(down){stunHeld[i]=true;stunRise[i]=0f;pitch=TipPitch(age);}else if(stunHeld[i]){stunRise[i]+=Time.deltaTime;float u=stunRise[i]/0.48f;pitch=RisePitch(u);if(u>=1f)stunHeld[i]=false;}else pitch=0f;float follow=down?20f:10f;posePivot[i].localRotation=Quaternion.Slerp(posePivot[i].localRotation,Quaternion.Euler(pitch,0f,0f),1f-Mathf.Exp(-follow*Time.deltaTime));if(!net.IsServer&&motors[i]!=null){motors[i].ShowStun=down;if(i!=local)motors[i].Locked=down;}}}
 static float TipPitch(float age){const float hold=0.08f;const float dur=0.32f;if(age<=hold)return 0f;float u=Mathf.Clamp01((age-hold)/dur);float s=1f-Mathf.Pow(1f-u,3f);return -80f*s-Mathf.Sin(u*Mathf.PI)*12f;}
 static float RisePitch(float u){u=Mathf.Clamp01(u);float s=u*u*(3f-2f*u);float nod=u>0.75f?Mathf.Sin((u-0.75f)/0.25f*Mathf.PI)*5f:0f;return Mathf.Lerp(-80f,0f,s)+nod;}
 void ApplyPoses(){var players=net.IsServer?session.Rules.Players:world!=null?world.players:null;double now=net.IsServer?Time.timeAsDouble:world!=null?world.time:0;for(int i=0;i<4;i++){if(posePivot[i]==null)continue;Vector3 scale=motors[i]!=null&&(net.IsServer||i==local)?motors[i].VisualScale:netScale[i];if(scale.sqrMagnitude<0.01f)scale=Vector3.one;if(players!=null&&players[i]!=null&&now<players[i].stunUntil){float age=(float)(now-(players[i].stunUntil-5));if(age>=0f&&age<0.1f){float u=1f-age/0.1f;float soft=motors[i]!=null?Mathf.Clamp(motors[i].Deform,0.45f,1.45f):1f;float y=Mathf.Lerp(1f,Mathf.Lerp(1f,0.62f,soft),u);y=Mathf.Clamp(y,0.38f,1.65f);float w=1f/Mathf.Sqrt(y);scale=Vector3.Scale(scale,new Vector3(w,y,w));}}posePivot[i].localScale=scale*(intro?introPose:1f);}float shown=intro?introPose:1f;foreach(var pair in knifeHomeScale)if(pair.Key!=null)pair.Key.localScale=pair.Value*shown;}
 static void FitBody(Transform root,BoxCollider box,GameObject visual){
  var bounds=new Bounds();bool found=false;
  foreach(var mesh in visual.GetComponentsInChildren<MeshFilter>()){
   if(mesh.sharedMesh==null || mesh.GetComponentInParent<Canvas>()!=null)continue;
   var b=mesh.sharedMesh.bounds;
   var toRoot=root.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
   for(int j=0;j<8;j++){
    var corner=new Vector3((j&1)==0?b.min.x:b.max.x,(j&2)==0?b.min.y:b.max.y,(j&4)==0?b.min.z:b.max.z);
    Vector3 point=toRoot.MultiplyPoint3x4(corner);
    if(found)bounds.Encapsulate(point);else{bounds=new Bounds(point,Vector3.zero);found=true;}
   }
  }
  if(found){box.center=bounds.center;box.size=Vector3.Max(Vector3.one*.12f,bounds.size);}
 }
 static GameObject Model(GameObject prefab,Transform parent,float width){var obj=PvpAssets.InstantiateVisual(prefab,parent);obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one;var rs=obj.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);float scale=width/Mathf.Max(.01f,Mathf.Max(b.size.x,b.size.z));obj.transform.localScale=Vector3.one*scale;obj.transform.localPosition-=new Vector3(b.center.x-obj.transform.position.x,b.min.y-obj.transform.position.y,b.center.z-obj.transform.position.z)*scale;}return obj;}
 static GameObject Shape(PrimitiveType type,Transform parent,Vector3 scale,Color color){var o=GameObject.CreatePrimitive(type);o.transform.SetParent(parent,false);o.transform.localScale=scale;Destroy(o.GetComponent<Collider>());var renderer=o.GetComponent<Renderer>();var shader=Shader.Find("Universal Render Pipeline/Lit");var m=shader!=null?new Material(shader):renderer.material;if(m!=null){m.color=color;renderer.material=m;}return o;}
 TextMesh Label(Transform parent,string text,Vector3 position,float size,Color color,bool billboard=true){var o=new GameObject("Timer");o.transform.SetParent(parent,false);o.transform.localPosition=position;var label=o.AddComponent<TextMesh>();var font=Resources.Load<Font>("LilitaOne-Regular");if(font!=null){font.RequestCharactersInTexture("0123456789s",64,FontStyle.Normal);label.font=font;var renderer=label.GetComponent<MeshRenderer>();if(renderer!=null)renderer.sharedMaterial=font.material;}label.text=text;label.fontSize=64;label.characterSize=size*.2f;label.anchor=TextAnchor.MiddleCenter;label.color=color;if(billboard)billboards.Add(label);return label;}
 static Font statusFont;
 TextMesh FoodStatus(Transform parent){var o=new GameObject("Status");o.transform.SetParent(parent,false);o.transform.localPosition=Vector3.up*.42f;var label=o.AddComponent<TextMesh>();if(statusFont==null)statusFont=Resources.Load<Font>("LilitaOne-Regular");if(statusFont!=null){statusFont.RequestCharactersInTexture("rawcookedwashed",64,FontStyle.Normal);label.font=statusFont;var renderer=label.GetComponent<MeshRenderer>();if(renderer!=null)renderer.sharedMaterial=statusFont.material;}label.text="raw";label.fontSize=64;label.characterSize=.018f;label.anchor=TextAnchor.MiddleCenter;label.color=new Color(.98f,.95f,.88f);billboards.Add(label);return label;}
 void Update(){
  SmokeTick();
  AiTestTick();
  AudioSmokeTick();
  if(net.IsListening)Register();if(!bound||!session.State.running||local<0)return;RecoverOvenOccupants();
  if(!intro&&net.IsServer&&session.Rules!=null)session.Rules.Tick(Time.timeAsDouble);
  bool ended=world!=null&&(world.winner>=0||world.over)||net.IsServer&&session.Rules!=null&&session.Rules.MatchOver;if(ended){Freeze();return;}
  if(intro){HoldIntro();return;}
  UpdateKitchenEvents();
  if(net.IsServer){ReleaseFinishedPan();ReleaseFinishedOven();ReleaseFinishedTorch();ReleaseFinishedSink();}
  var k=Application.isBatchMode?null:Keyboard.current;var m=Application.isBatchMode?null:Mouse.current;
  if (k != null && Cursor.lockState == CursorLockMode.Locked && !session.MatchMenuOpen) {
   if (k.hKey.wasPressedThisFrame && LocalDouseProgress >= 0) {
    queuedExtinguishTaps++;
    lastTapAt = Time.unscaledTime;
   }
   if (k.digit1Key.wasPressedThisFrame) selectedWeapon = 0;
   if (k.digit2Key.wasPressedThisFrame) selectedWeapon = 1;
   if (k.digit3Key.wasPressedThisFrame) selectedWeapon = 2;
   if (k.digit4Key.wasPressedThisFrame) selectedWeapon = 3;
  }
  var input=new InputFrame{sequence=++sequence,yaw=motors[local].ViewYaw,weapon=selectedWeapon};
  if(k!=null&&Cursor.lockState==CursorLockMode.Locked&&!session.MatchMenuOpen){input.move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));input.shift=k.leftShiftKey.isPressed||k.rightShiftKey.isPressed;queuedJump|=k.spaceKey.wasPressedThisFrame;queuedInteract|=k.eKey.wasPressedThisFrame;queuedDrop|=k.qKey.wasPressedThisFrame;queuedWeaponThrow|=k.vKey.wasPressedThisFrame;queuedInspect|=k.fKey.wasPressedThisFrame;if(m!=null){if(m.leftButton.wasPressedThisFrame){queuedAttackPress=true;attackPressTime=Time.unscaledTime;}input.attack=m.leftButton.isPressed&&Time.unscaledTime-attackPressTime>=KnifeSwingCycle.HoldToRepeatSeconds;}}
  input.attackPressed=queuedAttackPress;input.jump=queuedJump;input.interact=queuedInteract;input.drop=queuedDrop;input.throwWeapon=queuedWeaponThrow;input.inspect=queuedInspect;input.extinguishTaps=queuedExtinguishTaps;
  SmokeInput(input);
  if(ovenProbeActive) ApplyOvenProbeInput(input);
  motors[local].NetworkMove=input.move;motors[local].NetworkShift=input.shift;motors[local].NetworkJump|=input.jump;
  if(Time.unscaledTime>=sendAt){sendAt=Time.unscaledTime+.033f;if(net.IsServer)Accept(local,input);else Send(InputMessage,0,input);queuedExtinguishTaps=0;queuedJump=queuedInteract=queuedDrop=queuedWeaponThrow=queuedInspect=queuedAttackPress=false;}
  if(net.IsServer)TickBots();
  if(net.IsServer)for(int i=0;i<4;i++){bool down=session.Rules.IsStunned(i,Time.timeAsDouble);bool binned=Binned(i)||IsBinGrabbed(i);bool act=session.Rules.CanAttack(i)&&!down&&!binned;if(Time.unscaledTime-lastInput[i]>.3f||down||binned){inputs[i].move=Vector2.zero;inputs[i].shift=inputs[i].attack=false;}motors[i].NetworkMove=inputs[i].move;motors[i].NetworkShift=inputs[i].shift;motors[i].NetworkYaw=inputs[i].yaw;motors[i].NetworkJump&=!down&&!binned;motors[i].CanUseDash=act;bool canSwing=act&&!WeaponAway(i);knives[i].NetworkAttack=inputs[i].attack&&canSwing;knives[i].CanAttack=canSwing;SettleInspection(i,!canSwing||session.Rules.Players[i].carriedBy>=0);motors[i].Locked=down||binned;motors[i].ShowStun=down&&!binned;}
  else if(world!=null){bool down=world.players[local].stunUntil>world.time;bool binned=Binned(local)||IsBinGrabbed(local);if(binned)motors[local].Halt();motors[local].CanUseDash=world.players[local].held<0&&world.players[local].carry<0&&!down&&!binned;motors[local].Locked=down||binned;motors[local].ShowStun=down&&!binned;}
 }
 float snapshotAt;
 void LateUpdate(){UpdateHud();TickMatchGuide();
  if (!Application.isBatchMode && bound && session.State.running) DrawKitchenEventHud(activeKitchenEvent.kind,eventSecondsLeft,activeKitchenEvent.ordinal);
  if(!bound||!session.State.running){PickupOutlines.Clear();return;}if(intro)PlayIntro();for(int i=0;i<4;i++)if(knives[i]!=null)foreach(var extra in motors[i].GetComponentsInChildren<SideKnife>(true))if(extra!=knives[i])extra.transform.localRotation=knives[i].transform.localRotation;  if(net.IsServer&&!session.Rules.MatchOver){
  Physics.SyncTransforms();
  for(int i=0;i<4;i++){
   if(UpdateBinPlayer(i)){throwProgress[i]=1f;continue;}
   AdvanceWeaponThrow(i);
   bool open=session.Rules.CanAttack(i)&&!session.Rules.IsStunned(i,Time.timeAsDouble);
   if(!open)contacts[i].Clear();
   for(int j=0;j<4;j++){if(i==j||IsBinGrabbed(j)||session.Rules.Players[j].respawnAt>0)continue;var delta=motors[j].transform.position-motors[i].transform.position;
    // Accumulate actual blade bounds contacts for the current full rotation.
    if(knives[i].IsSpinning&&open&&!WeaponAway(i)&&delta.magnitude<2f&&BladeTouches(i,j)&&ClearBetween(i,j))contacts[i].Add(j);
    var flat=delta;flat.y=0;if(open&&motors[i].DashedThisFrame&&Mathf.Abs(delta.y)<1f&&flat.magnitude<DashReach(i,j)&&ClearBetween(i,j)){Vector3 away=flat.sqrMagnitude>.0001f?flat.normalized:motors[i].transform.forward;double now=Time.timeAsDouble;bool down=session.Rules.IsStunned(j,now);int dropped=session.Rules.DashContact(i,j,motors[i].DashSerial,now,Mathf.Atan2(away.x,away.z)*Mathf.Rad2Deg);if(dropped>=0)Drop(dropped,motors[j].transform.position,motors[j].transform.position-motors[i].transform.position);if(!down&&session.Rules.IsStunned(j,now)){motors[j].Knock(away);ReleaseCarry(j);}}
   }
   var pos=motors[i].transform.position;if(!Binned(i)&&(pos.y<0||Mathf.Abs(pos.x)>30||Mathf.Abs(pos.z+11)>30)){session.Rules.FallOut(i);motors[i].Respawn(spawn[i]);respawns[i]++;}
  }
  foreach(var entry in groundBodies.ToArray())if(session.Rules.Foods.TryGetValue(entry.Key,out var f)&&(f.location==Location.Ground||f.location==Location.Pan)){foodPositions[entry.Key]=entry.Value.position;if(f.location==Location.Ground&&(InBin(entry.Value.position)||entry.Value.position.y<0||Mathf.Abs(entry.Value.position.x)>30||Mathf.Abs(entry.Value.position.z+11)>30))session.Rules.LoseFood(entry.Key);}
 }
 PlaceCarried();if(net.IsServer)for(int i=0;i<4;i++)if(session.Rules.Players[i].carriedBy>=0&&!session.Rules.IsStunned(i,Time.timeAsDouble))ReleaseCarry(session.Rules.Players[i].carriedBy);if(net.IsServer){PlaceTorchFood();PlaceSinkFood();}if(net.IsServer&&Time.unscaledTime>=snapshotAt){snapshotAt=Time.unscaledTime+.05f;Publish();}
 DrawWorld();ApplyPoses();if(!intro&&!RoundOver&&!session.State.aborted)TickSinkEntries();if(!Application.isBatchMode&&world!=null&&!world.over&&!session.State.aborted)PresentWeaponThrows();RefreshPickupOutlines();UpdateTorchFlame();UpdateSinkWater();AudioTick();}
 bool BladeTouches(int a,int b){var body=motors[b].GetComponent<BoxCollider>().bounds;foreach(var mount in weaponMounts[a])if(mount.Touches(body))return true;return false;}
 bool ClearBetween(int a,int b){Vector3 from=motors[a].transform.position+Vector3.up*.35f,to=motors[b].transform.position+Vector3.up*.35f;foreach(var hit in Physics.RaycastAll(from,to-from,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore))if(!hit.transform.IsChildOf(motors[a].transform)&&!hit.transform.IsChildOf(motors[b].transform))return false;return true;}
 void KnifeTurn(int attacker){if(!bound||!net.IsServer||!session.State.running||WeaponAway(attacker))return;foreach(int id in session.Rules.CompleteKnifeTurn(attacker,++turns[attacker],contacts[attacker],Time.timeAsDouble)){int source=session.Rules.Foods[id].source;Vector3 from=motors[source].transform.position;Drop(id,from,from-motors[attacker].transform.position);}AudioConsumeHits(attacker);contacts[attacker].Clear();}
 void Drop(int id,Vector3 p,Vector3 away){away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();foodPositions[id]=p+Vector3.up*.28f+away*.25f;foodPops[id]=away*3.6f+Vector3.up*2.8f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}
 void ApplyPop(int id,Rigidbody body){if(!foodPops.TryGetValue(id,out var v))return;body.isKinematic=false;body.detectCollisions=true;if(foodPositions.TryGetValue(id,out var p))body.position=p;body.linearVelocity=v;body.angularVelocity=Vector3.Cross(Vector3.up,v)*2.2f;foodPops.Remove(id);}
 void ReceiveInput(ulong sender,FastBufferReader reader){if(!net.IsServer||!bound||!session.State.running)return;int slot=session.RoleOf(sender);if(slot<0)return;reader.ReadValueSafe(out string json);var f=JsonUtility.FromJson<InputFrame>(json);Accept(slot,f);}
 void Accept(int slot,InputFrame f){if(f==null||IsBinGrabbed(slot)||session.Rules.Players[slot].respawnAt>0||session.Rules.MatchOver||!float.IsFinite(f.yaw)||!float.IsFinite(f.move.x)||!float.IsFinite(f.move.y)||f.sequence<=inputs[slot].sequence)return;if(f.attackPressed)knives[slot].QueueNetworkPress();UpdateInspectionInput(slot,f);if(!WeaponAway(slot))SetWeapon(slot, f.weapon);
  f.move=Vector2.ClampMagnitude(f.move,1);inputs[slot]=f;lastInput[slot]=Time.unscaledTime;
  for(int tap=0;tap<Mathf.Clamp(f.extinguishTaps,0,10);tap++) ExtinguishTap(slot);
  motors[slot].NetworkJump|=f.jump;if(f.drop&&(TryBinDeposit(slot)||TossHeld(slot)||TossCarried(slot)))return;if(f.interact)Interact(slot);if(f.throwWeapon)StartWeaponThrow(slot, f.yaw);}
 bool TossHeld(int slot){int id=session.Rules.DropHeld(slot);if(id<0)return false;flights.Remove(id);Vector3 forward=motors[slot].transform.forward;forward.y=0;if(forward.sqrMagnitude<.0001f)forward=Vector3.forward;forward.Normalize();foodPositions[id]=motors[slot].transform.position+forward*.45f+Vector3.up*.35f;foodPops[id]=forward*2.2f+Vector3.up*1.4f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);return true;}
 bool TossCarried(int slot){int target=session.Rules.ThrowCarried(slot);if(target<0||motors[target]==null)return false;carriedArcs.Remove(target);var box=motors[target].GetComponent<BoxCollider>();if(box!=null)box.enabled=true;Vector3 forward=motors[slot].transform.forward;forward.y=0;if(forward.sqrMagnitude<.0001f)forward=Vector3.forward;forward.Normalize();motors[target].transform.position=motors[slot].transform.position+forward*.45f+Vector3.up*.35f;motors[target].Knock(forward);return true;}
 void ReleaseCarry(int player){int target=session.Rules.ThrowCarried(player);if(target<0)return;carriedArcs.Remove(target);var box=motors[target]!=null?motors[target].GetComponent<BoxCollider>():null;if(box!=null)box.enabled=true;}
 const float InteractionHeight = 3.5f;
 float Reach(int slot,Vector3 target){var p=motors[slot].transform.position;return Mathf.Abs(p.y-target.y)>InteractionHeight?999:Vector2.Distance(new Vector2(p.x,p.z),new Vector2(target.x,target.z));}
 float StationDistance(int slot,int station)=>station==0?OvenDistance(slot):station==3?SinkDistance(slot):Reach(slot,stations[station]);
 float SinkDistance(int slot){var p=motors[slot].transform.position;if(!sinkBoxReady)return Reach(slot,stations[3]);if(Mathf.Abs(p.y-sinkBox.center.y)>InteractionHeight)return 999f;float dx=Mathf.Max(0f,Mathf.Abs(p.x-sinkBox.center.x)-sinkBox.extents.x);float dz=Mathf.Max(0f,Mathf.Abs(p.z-sinkBox.center.z)-sinkBox.extents.z);return Mathf.Sqrt(dx*dx+dz*dz);}
 float StationLimit(int station)=>station==1?1f:1.6f;
 bool TorchStation=>torch!=null||matchSmoke;
 bool SinkStation=>sink!=null||matchSmoke;
 bool StationOpen(int i)=>i==0||i==1||(i==2&&TorchStation)||(i==3&&SinkStation&&activeHazard!=KitchenEventKind.Ice);
 void Interact(int slot)
 {
  var rules=session.Rules;
  var player=rules.Players[slot];
  double now=Time.timeAsDouble;
  if (player.respawnAt > 0) return;
  if(rules.IsStunned(slot,now)){feedback[slot]="Down";return;}
  if(player.carry>=0){if(!TryBinDeposit(slot))feedback[slot]="Q to throw, or use the bin";return;}
  if(rules.Foods.TryGetValue(player.held,out var held))
  {
   if(held.charred){if(!TryBinDeposit(slot))feedback[slot]="Burnt patty - Q to drop or E at the bin";return;}
   if(held.ingredient==Ingredient.Patty&&rules.CurrentEvent.kind==KitchenEventKind.PanFire&&StationDistance(slot,1)<=StationLimit(1)){feedback[slot]="Pan on fire";return;}
   int kind=(int)held.ingredient;
   if(!held.cooked)
   {
    if(StationOpen(kind) && StationDistance(slot,kind)<=StationLimit(kind))InteractTarget(slot,1,kind);
    else if(!TryBinDeposit(slot))feedback[slot]=RawIngredientHint(held.ingredient);
   }
   else if(Reach(slot,plates[slot])<=1f)InteractTarget(slot,2,slot);
   else if(!TryBinDeposit(slot))feedback[slot]="Take the ingredient to YOUR PLATE";
   return;
  }
  float best=float.MaxValue;
  int targetKind=-1,targetId=-1;
  void Consider(float distance,float reach,int kind,int id)
  {
   if(distance>reach||distance>=best)return;
   best=distance;targetKind=kind;targetId=id;
  }
  foreach(var f in rules.Foods.Values)
  {
   if(f.location==Location.Ground&&foodPositions.TryGetValue(f.id,out var p))
    Consider(Reach(slot,p),1f,0,f.id);
   else if(f.station>=0&&now>=f.readyAt)
    Consider(StationDistance(slot,f.station),StationLimit(f.station),1,f.station);
  }
  for(int i=0;i<4;i++)
   if(i!=slot&&rules.IsStunned(i,now)&&rules.Players[i].carriedBy<0&&rules.Players[i].respawnAt<=0)
    Consider(Reach(slot,motors[i].transform.position),1f,3,i);
  InteractTarget(slot,targetKind,targetId);
 }
 static string RawIngredientHint(Ingredient kind)
 {
  switch (kind)
  {
   case Ingredient.Bun: return "Take the bun to the oven";
   case Ingredient.Patty: return "Take the patty to the pan";
   case Ingredient.Cheese: return "Take the cheese to the torch";
   default: return "Wash the tomato in the sink";
  }
 }
 void InteractTarget(int slot,int kind,int id){if(Binned(slot)||IsBinGrabbed(slot))return;if(session.Rules.IsStunned(slot,Time.timeAsDouble)){feedback[slot]="Down";return;}var rules=session.Rules;
  Vector3 target;
  if(kind==0){if(!rules.Foods.TryGetValue(id,out var item)||item.location!=Location.Ground||!foodPositions.TryGetValue(id,out target))return;}
  else if(kind==1&&StationOpen(id))target=stations[id];
  else if(kind==2&&id>=0&&id<4)target=plates[id];
  else if(kind==3&&id>=0&&id<4)target=motors[id].transform.position;
  else{feedback[slot]="Move closer to food / station / your plate";return;}
  if(kind==1?StationDistance(slot,id)>StationLimit(id):Reach(slot,target)>1f)return;
  if(kind==1 && id==0 && rules.Players[slot].held<0){ReleaseFinishedOven();return;}
  bool ok=false;switch(kind){case 0:ok=rules.Pickup(slot,id);break;case 1:ok=rules.Players[slot].held>=0?rules.PutOnStation(slot,id,Time.timeAsDouble):rules.TakeFromStation(slot,id,Time.timeAsDouble);break;case 2:ok=rules.PutOnPlate(slot,id);break;case 3:ok=!IsBinGrabbed(id)&&rules.LiftPlayer(slot,id,Time.timeAsDouble);if(ok){carriedArcs.Remove(id);var box=motors[id].GetComponent<BoxCollider>();if(box!=null)box.enabled=false;}break;}feedback[slot]=ok?"Done":kind<0?"Move closer to food / station / your plate":"Cannot use: check hands, recipe, cooking time or plate owner";if(ok&&session.State.bots[slot]){if(kind==0){aiPickups++;if(rules.Foods[id].cooked)aiCookedTakes++;}if(kind==1){aiCooking++;if(rules.Players[slot].held>=0)aiCookedTakes++;}if(kind==2)aiPlates++;}
 if(ok)Debug.Log("[PVP] INTERACT slot="+slot+" kind="+kind+" id="+id);}
 void Publish(){world=new WorldFrame{hitsToDrop=session.Rules.HitsToDrop,players=session.Rules.Players,weaponThrows=weaponThrows,winner=session.Rules.Winner,over=session.Rules.MatchOver,roundEnds=session.Rules.RoundEnds,kitchenEvent=session.Rules.CurrentEvent,fire=panFireFrame,binEvent=bins[0].frame,stoveBinEvent=bins[1].frame,stoveBinHome=bins[1].home,time=Time.timeAsDouble,feedback=feedback,testStage=testStage,actors=new ActorFrame[4],foods=session.Rules.Foods.Values.Select(f=>new FoodFrame{state=f,position=foodPositions.TryGetValue(f.id,out var p)?p:Vector3.zero}).ToArray()};for(int i=0;i<4;i++)world.actors[i]=new ActorFrame{position=motors[i].transform.position,rotation=motors[i].transform.rotation,scale=motors[i].VisualScale,knife=knives[i].TotalDegrees,inspectStarted=inspectStarted[i],handsSwapped=handsSwapped[i],respawns=respawns[i],dash=motors[i].DashSerial,jump=motors[i].JumpSerial,land=motors[i].LandSerial,landImpact=motors[i].LastLandImpact,weapon=equippedWeapons[i]};foreach(var id in session.State.clients)if(id!=net.LocalClientId)Send(WorldMessage,id,world);}
 void ReceiveWorld(ulong sender,FastBufferReader reader){if(net.IsServer||sender!=NetworkManager.ServerClientId||!bound)return;reader.ReadValueSafe(out string json);world=JsonUtility.FromJson<WorldFrame>(json);snapshotReceivedAt=Time.timeAsDouble;for(int i=0;i<4;i++){var a=world.actors[i];netScale[i]=a.scale.sqrMagnitude>0.0001f?a.scale:Vector3.one;if(i!=local)motors[i].transform.SetPositionAndRotation(a.position,a.rotation);else if(world.players[i].respawnAt>0){motors[i].Halt();motors[i].Locked=true;motors[i].transform.SetPositionAndRotation(a.position,a.rotation);}else if(world.players[i].stunUntil>world.time){motors[i].Locked=true;motors[i].ShowStun=true;motors[i].transform.SetPositionAndRotation(a.position,a.rotation);}else if(respawns[i]!=a.respawns){respawns[i]=a.respawns;motors[i].Respawn(a.position);}else if(Vector3.Distance(a.position,motors[i].transform.position)>1.2f)motors[i].transform.position=a.position;SetWeapon(i,a.weapon);knives[i].SetVisual(a.knife);}}
 void Send<T>(string name,ulong id,T value){if(net.ShutdownInProgress||net.CustomMessagingManager==null)return;var json=JsonUtility.ToJson(value);using(var w=new FastBufferWriter(FastBufferWriter.GetWriteSize(json),Allocator.Temp)){w.WriteValueSafe(json);net.CustomMessagingManager.SendNamedMessage(name,id,w,NetworkDelivery.ReliableFragmentedSequenced);}}
 float DashReach(int a,int b){float Radius(int i){var box=motors[i].GetComponent<BoxCollider>();return box!=null?Mathf.Max(box.size.x,box.size.z)*.5f:.4f;}return Radius(a)+Radius(b)+.3f;}
 void PlaceCarried(){var players=net.IsServer?session.Rules.Players:world!=null?world.players:null;if(players==null)return;for(int i=0;i<4;i++){if(motors[i]==null)continue;int holder=players[i].carriedBy;bool absent=players[i].respawnAt>0;
  if(posePivot[i].gameObject.activeSelf==absent)posePivot[i].gameObject.SetActive(!absent);
  bool carried=holder>=0&&holder<4&&motors[holder]!=null;var box=motors[i].GetComponent<BoxCollider>();bool grabbed=IsBinGrabbed(i);if(box!=null)box.enabled=!carried&&!absent&&!grabbed;if(grabbed){PlaceBinVictim(i);continue;}if(!carried){carriedArcs.Remove(i);continue;}if(!carriedArcs.TryGetValue(i,out var arc)||arc.holder!=holder)carriedArcs[i]=arc=new CarryArc{from=motors[i].transform.position,start=Time.time,duration=.42f,holder=holder};float t=Mathf.Clamp01((Time.time-arc.start)/Mathf.Max(.05f,arc.duration));Vector3 end=HeldBody(holder);var pos=Vector3.Lerp(arc.from,end,t);if(t<1f)pos.y+=Mathf.Sin(t*Mathf.PI)*.6f;else pos=end;motors[i].transform.position=pos;motors[i].transform.rotation=Quaternion.Euler(0f,motors[holder].transform.eulerAngles.y,0f);}}
 Vector3 HeldBody(int holder){var body=motors[holder].GetComponent<BoxCollider>();float top=body!=null?body.center.y+body.size.y*.5f:1f;return motors[holder].transform.position+Vector3.up*(top+.5f+Mathf.Sin(Time.time*2.2f)*.04f);}
 void RefreshPickupOutlines(){PickupOutlines.Clear();if(!bound||local<0||world==null||motors[local]==null)return;double now=net.IsServer?Time.timeAsDouble:world.time;var players=net.IsServer?session.Rules.Players:world.players;if(players==null||local>=players.Length||players[local]==null)return;if(players[local].respawnAt>0||players[local].held>=0||players[local].carry>=0||now<players[local].stunUntil)return;foreach(var ff in world.foods){var f=ff.state;if(net.IsServer&&session.Rules.Foods.TryGetValue(f.id,out var live))f=live;bool ground=f.location==Location.Ground;bool ready=f.station>=0&&StationOpen(f.station)&&now>=f.readyAt&&f.location!=Location.Hand&&f.location!=Location.Ground;float d=ground?(net.IsServer&&foodPositions.TryGetValue(f.id,out var p)?Reach(local,p):Reach(local,ff.position)):ready?StationDistance(local,f.station):999f;float limit=ready?StationLimit(f.station):1f;if(d<limit&&foodObjects.TryGetValue(f.id,out var obj))AddOutline(obj);}for(int i=0;i<4;i++)if(i!=local&&motors[i]!=null&&players[i].carriedBy<0&&now<players[i].stunUntil&&Reach(local,motors[i].transform.position)<1f)AddOutline(motors[i].gameObject);}
 void AddOutline(GameObject obj){if(obj==null)return;foreach(var r in obj.GetComponentsInChildren<Renderer>(true))if(r!=null&&r.enabled&&r.GetComponent<TextMesh>()==null&&r.GetComponentInParent<Canvas>()==null&&!r.gameObject.name.StartsWith("Hit")&&r.gameObject.name!="Fill")PickupOutlines.Targets.Add(r);}
 void DrawWorld(){if(world==null)return;PresentStun();SamplePan();for(int i=0;i<4;i++){bool holding=net.IsServer?session.Rules.Players[i].held>=0||session.Rules.Players[i].carry>=0||session.Rules.IsStunned(i,Time.timeAsDouble):world.players[i].held>=0||world.players[i].carry>=0||world.time<world.players[i].stunUntil;DrawWeapon(i,!holding&&!Binned(i)&&!IsBinGrabbed(i)&&!WeaponAway(i));}foreach(var text in billboards)if(text!=null&&Camera.main!=null)text.transform.rotation=Quaternion.LookRotation(text.transform.position-Camera.main.transform.position);var alive=new HashSet<int>();foreach(var ff in world.foods){var f=ff.state;if(net.IsServer&&session.Rules.Foods.TryGetValue(f.id,out var live))f=live;alive.Add(f.id);if(!foodObjects.TryGetValue(f.id,out var obj)){obj=new GameObject("Food "+f.id+" "+f.ingredient);Model(assets.food[(int)f.ingredient],obj.transform,.4f).name="Food visual";foodObjects.Add(f.id,obj);FoodStatus(obj.transform);obj.transform.position=ff.position;if(net.IsServer){var col=obj.AddComponent<SphereCollider>();col.radius=.16f;var body=obj.AddComponent<Rigidbody>();body.mass=.25f;body.linearDamping=.35f;body.angularDamping=.4f;body.collisionDetectionMode=CollisionDetectionMode.Continuous;body.interpolation=RigidbodyInterpolation.Interpolate;groundBodies[f.id]=body;ApplyPop(f.id,body);}}
   bool ready=f.cooked||f.station>=0&&world.time>=f.readyAt;
   if (f.ingredient==Ingredient.Patty && (f.location==Location.Pan || f.cooked || f.charred)) {
    if (!obj.TryGetComponent<PattyBrowning>(out var sear)) sear=obj.AddComponent<PattyBrowning>();
    sear.Show(assets.cookedPatty, f.PanProgress(net.IsServer ? Time.timeAsDouble : world.time), f.charred);
   }
   if(f.ingredient==Ingredient.Bun||f.ingredient==Ingredient.Patty||f.ingredient==Ingredient.Cheese||f.ingredient==Ingredient.Tomato){var status=obj.GetComponentInChildren<TextMesh>();string next=f.charred?"burnt":ready?(f.ingredient==Ingredient.Tomato?"washed":"cooked"):f.location==Location.Pan?"frying":"raw";if(status!=null&&status.text!=next)status.text=next;}
   bool ground=f.location==Location.Ground;bool pan=f.location==Location.Pan;bool heating=f.location==Location.Torch;bool washing=f.location==Location.Sink;bool carry=f.location==Location.Hand&&f.holder>=0&&f.holder<4;
   if(!carry)flights.Remove(f.id);else if(!flights.ContainsKey(f.id)&&Vector3.Distance(obj.transform.position,HeldFood(f.holder))>.35f)flights[f.id]=new CarryArc{from=obj.transform.position,start=Time.time,duration=.42f,holder=f.holder};
   CarryArc arc=null;bool flying=carry&&flights.TryGetValue(f.id,out arc);
   if(net.IsServer&&groundBodies.TryGetValue(f.id,out var rb)){bool physical=(ground||pan)&&!flying;rb.isKinematic=!physical;rb.detectCollisions=physical;if(ground)ApplyPop(f.id,rb);if(pan)HopOnPan(obj,rb);}
   if(flying){float t=Mathf.Clamp01((Time.time-arc.start)/Mathf.Max(.05f,arc.duration));Vector3 end=HeldFood(arc.holder);var pos=Vector3.Lerp(arc.from,end,t);pos.y+=Mathf.Sin(t*Mathf.PI)*.6f;obj.transform.position=pos;if(t>=1f)flights.Remove(f.id);}
   else if(heating){Vector3 hover=CheeseHover();obj.transform.position=hover;if(net.IsServer){foodPositions[f.id]=hover;if(groundBodies.TryGetValue(f.id,out var body))body.position=hover;}}
   else if(washing){Vector3 basin=SinkBasin();Quaternion spin=sink!=null?sink.TomatoSpin:Quaternion.identity;obj.transform.SetPositionAndRotation(basin,spin);var status=obj.GetComponentInChildren<TextMesh>();if(status!=null&&Camera.main!=null)status.transform.rotation=Quaternion.LookRotation(status.transform.position-Camera.main.transform.position);if(net.IsServer){foodPositions[f.id]=basin;if(groundBodies.TryGetValue(f.id,out var body)){body.position=basin;body.rotation=spin;}}}
   else if(pan){if(!net.IsServer)obj.transform.position=ff.position;}
   else if(!ground||!net.IsServer)obj.transform.position=ground?ff.position:carry?HeldFood(f.holder):stationSpots[Mathf.Clamp(f.station,0,1)]+Vector3.up*.3f;
  }
  foreach(var id in foodObjects.Keys.ToArray())if(!alive.Contains(id)){Destroy(foodObjects[id]);foodObjects.Remove(id);groundBodies.Remove(id);foodPositions.Remove(id);foodPops.Remove(id);flights.Remove(id);}
  for(int i=0;i<4;i++){int count=world.players[i].burgers;if(count>shownBurgers[i]){for(int j=0;j<4;j++)if(platedModels[i,j]==null)platedModels[i,j]=PlateModel(i,j);StackPlate(i);var root=new GameObject("Served burger").transform;root.position=plates[i];for(int j=0;j<4;j++)if(platedModels[i,j]!=null){platedModels[i,j].transform.SetParent(root,true);platedModels[i,j]=null;}if(bunTops[i]!=null){bunTops[i].transform.SetParent(root,true);bunTops[i]=null;}fadingStacks.Add(new StackFade{root=root,start=Time.time});shownBurgers[i]=count;}}
  for(int n=fadingStacks.Count-1;n>=0;n--){var fade=fadingStacks[n];float u=Mathf.Clamp01((Time.time-fade.start)/.45f);if(fade.root!=null)fade.root.localScale=Vector3.one*(1f-u*u);if(u>=1f){if(fade.root!=null)Destroy(fade.root.gameObject);fadingStacks.RemoveAt(n);}}
  SyncServingPlates();
  for(int i=0;i<stationLabels.Length;i++){if(stationLabels[i]==null)continue;if(i==3&&activeHazard==KitchenEventKind.Ice){stationLabels[i].text="FROZEN";continue;}var f=world.foods.FirstOrDefault(x=>x.state.station==i);stationLabels[i].text=f!=null&&world.time<f.state.readyAt?Mathf.CeilToInt((float)(f.state.readyAt-world.time))+"s":(i==2?"TORCH [E]":"");}
  UpdateOvenDoor();
 }
 void ReleaseFinishedPan()
 {
  int id=session.Rules.ReleaseFinishedPan(Time.timeAsDouble);
  if(id<0)return;
  // The animated pan may be at the apex of its toss. Serve on the aisle side of the worktop.
  Vector3 front=Vector3.ProjectOnPlane(tableCenter-stationSpots[1],Vector3.up).normalized;
  PopOut(id,stationSpots[1]+front*.75f,front);
 }
 GameObject PlateModel(int player,int layer){GameObject prefab=layer==1?assets.cookedPatty:assets.food[layer];if(layer==0&&assets.bunBottom!=null)prefab=assets.bunBottom;var obj=Model(prefab,null,.55f);obj.transform.position=plates[player];if(layer==0&&assets.bunTop!=null){var top=Model(assets.bunTop,null,.55f);top.transform.position=plates[player];if(bunTops[player]!=null)Destroy(bunTops[player]);bunTops[player]=top;}return obj;}
 void StackPlate(int player){float y=plateSurface[player];y=Sit(platedModels[player,0],player,y);for(int j=1;j<4;j++)y=Sit(platedModels[player,j],player,y);Sit(bunTops[player],player,y);}
 float Sit(GameObject obj,int player,float y){if(obj==null||!MeshBounds(obj,out var bounds))return y;obj.transform.position+=new Vector3(plates[player].x-bounds.center.x,y-bounds.min.y,plates[player].z-bounds.center.z);return MeshBounds(obj,out bounds)?bounds.max.y:y;}
 static bool MeshBounds(GameObject obj,out Bounds bounds){bounds=new Bounds();var rs=obj.GetComponentsInChildren<Renderer>();Renderer first=null;for(int i=0;i<rs.Length;i++){if(rs[i]==null||rs[i] is ParticleSystemRenderer)continue;if(first==null){first=rs[i];bounds=rs[i].bounds;}else bounds.Encapsulate(rs[i].bounds);}return first!=null;}
 Vector3 CheeseHover(){return torch!=null?torch.CheesePoint:stations[2]+Vector3.up*.35f;}
 void ReleaseFinishedTorch()
 {
  int id=session.Rules.ReleaseFinishedTorch(Time.timeAsDouble);
  if(id<0)return;
  DropTorch(id,CheeseHover(),tableCenter-stations[2]);
 }
 void DropTorch(int id,Vector3 p,Vector3 away){away.y=0f;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();foodPositions[id]=p;foodPops[id]=away*.45f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}
 void PlaceTorchFood(){if(session.Rules==null)return;foreach(var f in session.Rules.Foods.Values){if(f.location!=Location.Torch)continue;Vector3 hover=CheeseHover();foodPositions[f.id]=hover;if(foodObjects.TryGetValue(f.id,out var obj))obj.transform.position=hover;if(groundBodies.TryGetValue(f.id,out var body)){body.isKinematic=true;body.detectCollisions=false;body.position=hover;}}}
 void UpdateTorchFlame(){if(torch==null)return;bool on=false;double now=net.IsServer?Time.timeAsDouble:world!=null?world.time:0;if(net.IsServer&&session.Rules!=null&&session.Rules.Stations.TryGetValue(2,out var station)&&station.food>=0&&session.Rules.Foods.TryGetValue(station.food,out var food))on=now<food.readyAt;else if(world!=null&&world.foods!=null)foreach(var ff in world.foods)if(ff.state!=null&&ff.state.location==Location.Torch&&now<ff.state.readyAt)on=true;torch.SetSpraying(on);}
 void BindSink(){var found=FindNamed("sink");if(found==null)foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(string.Equals(t.name,"sink",StringComparison.OrdinalIgnoreCase)){found=t;break;}if(found!=null){sink=found.GetComponent<KitchenSink>();if(sink==null)sink=found.gameObject.AddComponent<KitchenSink>();sink.Bind();stations[3]=found.position;sinkBox=sink.Box;sinkBoxReady=true;}else if(matchSmoke){stations[3]=spawn[0]+new Vector3(-2f,.8f,0f);Debug.LogWarning("[PVP] MATCH SMOKE sink fallback");}else Debug.LogError("[PVP] 场景里没有叫 sink 的水槽");stationSpots[3]=stations[3];if(found==null&&!matchSmoke)return;var marker=new GameObject("Sink interaction");if(sink!=null){marker.transform.SetParent(sink.transform,false);marker.transform.localPosition=Vector3.zero;marker.transform.localRotation=Quaternion.identity;}else marker.transform.position=stationSpots[3];stationLabels[3]=Label(marker.transform,"",new Vector3(0,1.1f,0),.2f,new Color(.98f,.95f,.88f));if(net.IsServer)session.Rules.AddStation(3,Ingredient.Tomato);}
 Vector3 SinkBasin(){return sink!=null?sink.BasinPoint:stations[3]+Vector3.up*.2f;}
 void ReleaseFinishedSink(){int id=session.Rules.ReleaseFinishedSink(Time.timeAsDouble);if(id<0)return;Vector3 away=sink!=null?sink.Front:Vector3.forward;DropTorch(id,SinkBasin()+away*.28f,away);}
 void PlaceSinkFood(){if(session.Rules==null)return;foreach(var f in session.Rules.Foods.Values){if(f.location!=Location.Sink)continue;Vector3 basin=SinkBasin();Quaternion spin=sink!=null?sink.TomatoSpin:Quaternion.identity;foodPositions[f.id]=basin;if(foodObjects.TryGetValue(f.id,out var obj))obj.transform.SetPositionAndRotation(basin,spin);if(groundBodies.TryGetValue(f.id,out var body)){body.isKinematic=true;body.detectCollisions=false;body.position=basin;body.rotation=spin;}}}
 void UpdateSinkWater(){if(sink==null)return;bool on=false;double now=net.IsServer?Time.timeAsDouble:world!=null?world.time:0;if(net.IsServer&&session.Rules!=null&&session.Rules.Stations.TryGetValue(3,out var station)&&station.food>=0&&session.Rules.Foods.TryGetValue(station.food,out var food))on=now<food.readyAt;else if(world!=null&&world.foods!=null)foreach(var ff in world.foods)if(ff.state!=null&&ff.state.location==Location.Sink&&now<ff.state.readyAt)on=true;sink.SetRunning(on);}
 void ReleaseFinishedOven()
 {
  int id=session.Rules.ReleaseFinishedOven(Time.timeAsDouble);
  if(id<0)return;
  if(ovenDoor!=null)ovenDoor.Open=true;
  PopOut(id,ovenMouth,ovenFront);
 }
 void PopOut(int id,Vector3 p,Vector3 away){away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.forward;away.Normalize();if(session.Rules.Foods.TryGetValue(id,out var food))food.poppedAt=Time.timeAsDouble;foodPositions[id]=p+Vector3.up*.35f+away*.4f;foodPops[id]=away*2.8f+Vector3.up*1.8f;if(groundBodies.TryGetValue(id,out var body))ApplyPop(id,body);}

 void UpdateOvenDoor(){if(ovenDoor==null)return;bool cooking=false;if(net.IsServer&&session.Rules.Stations.TryGetValue(0,out var station)&&station.food>=0&&session.Rules.Foods.TryGetValue(station.food,out var food))cooking=Time.timeAsDouble<food.readyAt;else if(world!=null){var item=world.foods.FirstOrDefault(x=>x.state.station==0);cooking=item!=null&&world.time<item.state.readyAt;}ovenDoor.Open=!cooking;}
 Vector3 HeldFood(int holder){var body=motors[holder].GetComponent<BoxCollider>();float top=body!=null?body.center.y+body.size.y*.5f:1f;return motors[holder].transform.position+Vector3.up*(top+.08f+Mathf.Sin(Time.time*2.2f)*.04f);}
 void SamplePan(){panDelta=Vector3.zero;panVelocity=Vector3.zero;if(fryingPan==null){var found=GameObject.Find("pan_B");if(found!=null)fryingPan=found.transform;}if(fryingPan==null)return;if(!fryingPanSeen){fryingPanPrevious=fryingPan.position;fryingPanSeen=true;return;}panDelta=fryingPan.position-fryingPanPrevious;panVelocity=panDelta/Mathf.Max(Time.deltaTime,.0001f);fryingPanPrevious=fryingPan.position;}
 void HopOnPan(GameObject obj,Rigidbody rb){if(fryingPan==null)return;Vector3 pos=obj.transform.position;float height=pos.y-(fryingPan.position.y+.08f);Vector3 flat=pos-fryingPan.position;flat.y=0;bool seated=height<.28f&&flat.magnitude<.5f&&rb.linearVelocity.y<panVelocity.y+.35f;if(panVelocity.y>.55f&&seated){rb.linearVelocity=new Vector3(panVelocity.x,panVelocity.y+1.8f,panVelocity.z);rb.angularVelocity=Vector3.Cross(Vector3.up,flat.sqrMagnitude>.01f?flat.normalized:Vector3.right)*6f;}else if(seated){pos+=new Vector3(panDelta.x,0,panDelta.z);if(height<.04f)pos.y=fryingPan.position.y+.12f;rb.position=pos;rb.linearVelocity=new Vector3(panVelocity.x,Mathf.Min(rb.linearVelocity.y,.2f),panVelocity.z);}flat=obj.transform.position-fryingPan.position;flat.y=0;if(flat.magnitude>.6f||obj.transform.position.y<fryingPan.position.y-.02f){obj.transform.position=Vector3.Lerp(obj.transform.position,fryingPan.position+Vector3.up*.16f,.4f);rb.linearVelocity=Vector3.up*.4f;}}
 void AddTrashShell(Transform bin,Bounds box){var shell=new GameObject("Trash solid").transform;shell.SetParent(bin,false);shell.SetPositionAndRotation(box.center,Quaternion.identity);Vector3 lossy=bin.lossyScale;shell.localScale=new Vector3(1f/Mathf.Max(.0001f,Mathf.Abs(lossy.x)),1f/Mathf.Max(.0001f,Mathf.Abs(lossy.y)),1f/Mathf.Max(.0001f,Mathf.Abs(lossy.z)));float hx=box.size.x*.5f,hy=box.size.y*.5f,hz=box.size.z*.5f;float wall=Mathf.Clamp(Mathf.Min(box.size.x,box.size.z)*.14f,.05f,Mathf.Min(hx,hz)*.45f);float lip=Mathf.Max(wall,box.size.y*.22f);float wallH=Mathf.Max(.05f,box.size.y-wall-lip);float floorY=-hy+wall*.5f;float wallY=-hy+wall+wallH*.5f;TrashBox(shell,new Vector3(0f,floorY,0f),new Vector3(box.size.x,wall,box.size.z));TrashBox(shell,new Vector3(0f,wallY,hz-wall*.5f),new Vector3(box.size.x,wallH,wall));TrashBox(shell,new Vector3(0f,wallY,-hz+wall*.5f),new Vector3(box.size.x,wallH,wall));TrashBox(shell,new Vector3(hx-wall*.5f,wallY,0f),new Vector3(wall,wallH,box.size.z-wall*2f));TrashBox(shell,new Vector3(-hx+wall*.5f,wallY,0f),new Vector3(wall,wallH,box.size.z-wall*2f));}
 static void TrashBox(Transform parent,Vector3 center,Vector3 size){var o=new GameObject("Trash wall");o.transform.SetParent(parent,false);o.transform.localPosition=center;o.transform.localRotation=Quaternion.identity;o.transform.localScale=Vector3.one;var c=o.AddComponent<BoxCollider>();c.center=Vector3.zero;c.size=size;}
 bool Binned(int slot)
 {
  if (net.IsServer) return session.Rules != null && session.Rules.Players[slot].respawnAt > 0;
  return world != null && world.players[slot].respawnAt > 0;
 }
 void UpdateKitchenEvents()
 {
  var state = net.IsServer ? session.Rules.CurrentEvent : world != null ? world.kitchenEvent : default;
  double now = net.IsServer || world == null ? Time.timeAsDouble : world.time + (Time.timeAsDouble - snapshotReceivedAt);
  activeKitchenEvent = now < state.endsAt ? state : default;
  eventSecondsLeft = (int)Math.Ceiling(Math.Max(0, activeKitchenEvent.endsAt - now));
  ApplyKitchenHazards(activeKitchenEvent.kind);
  TickPanFire(activeKitchenEvent.kind==KitchenEventKind.PanFire);
  TickRoamingBin(activeKitchenEvent.kind==KitchenEventKind.HauntedBin);
 }
 void StopKitchenEvents()
 {
  if(kitchenEventsStopped)return;
  kitchenEventsStopped=true;
  activeKitchenEvent = default;
  eventSecondsLeft = 0;
  ReleaseRoamingBin();
  ClearPanFire();
  ClearKitchenHazards();
  ReleaseKitchenEventHud();
 }
 void Freeze(){ReleaseThrownWeaponVisuals();StopKitchenEvents();foreach(var m in motors)if(m!=null)m.enabled=false;foreach(var k in knives)if(k!=null)k.enabled=false;foreach(var b in groundBodies.Values)if(b!=null)b.isKinematic=true;if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
 void OnDestroy(){ReleaseMatchGuide();ReleaseThrownWeaponVisuals();StopKitchenEvents();if(audioSmoke)KitchenAudio.Played-=AudioSmokeOnPlayed;VfxUnbind();ReleasePortraits();ReleaseHud();if(session!=null)session.SessionChanged-=SessionChanged;}
}}
