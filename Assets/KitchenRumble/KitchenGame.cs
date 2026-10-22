using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace KitchenRumble
{
    public class KitchenGame : MonoBehaviour
    {
        public Material modelMaterial;
        public class Chef
        {
            public Transform root,model,boardVisual; public CharacterController motor;
            public int kind,hits,score,boardKind=-1,boardCuts;
            public int[] bag=new int[4],prepared=new int[4];
            public float attackAt,cooking,stunned,prepAt,pickupAt,stepPhase;
            public Vector3 station;
            public Vector3 Board => station+new Vector3(-.95f,0,0);
            public Vector3 Stove => station+new Vector3(.9f,0,0);
        }
        public class Drop { public Transform root;public int kind;public float born; }
        readonly List<Chef> chefs=new List<Chef>();readonly List<Drop> drops=new List<Drop>();
        Camera view;Transform knife;JuiceEffects juice;AudioSource audioSource;AudioClip chopSound,stepSound,pickupSound;
        Vector3 velocity;float pitch,vertical,swing,remaining=180,noticeUntil,hurtUntil,bobPhase,landing,roll,bobStrength=.6f;
        bool started,ended,smoke,groundedLast;int selected,lastFootstep;
        string notice="E: pick up. E at board: place. Left click: cut. Hold E at stove: cook.";
        GUIStyle title,text,small;readonly Color ink=new Color(.065f,.105f,.10f);
        void Start()
        {
            FoodModels.Template=modelMaterial;Application.runInBackground=true;Application.targetFrameRate=120;KitchenDecor.Build(transform);
            juice=gameObject.AddComponent<JuiceEffects>();
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.spatialBlend=0;
            chopSound=Sound("Knife impact",.09f,125,.7f);stepSound=Sound("Footstep",.075f,68,.3f);pickupSound=Sound("Pickup",.1f,650,.02f);
            for(int i=0;i<4;i++)CreateChef(i);
            view=new GameObject("First person camera").AddComponent<Camera>();view.tag="MainCamera";view.gameObject.AddComponent<AudioListener>();view.nearClipPlane=.035f;view.fieldOfView=76;
            view.transform.SetParent(chefs[0].root,false);view.transform.localPosition=Vector3.up*1.55f;
            knife=FoodModels.Group(view.transform,"Hands and chef knife",Vector3.zero);
            FoodModels.Part(knife,"Right sleeve",PrimitiveType.Capsule,new Vector3(.33f,-.41f,.36f),new Vector3(.13f,.24f,.14f),new Color(.2f,.29f,.25f)).transform.localRotation=Quaternion.Euler(65,0,0);
            FoodModels.Part(knife,"Right glove",PrimitiveType.Sphere,new Vector3(.32f,-.27f,.49f),new Vector3(.13f,.15f,.18f),new Color(.95f,.9f,.78f));
            FoodModels.Part(knife,"Knife grip",PrimitiveType.Cube,new Vector3(.33f,-.19f,.5f),new Vector3(.055f,.19f,.045f),new Color(.18f,.1f,.065f));
            FoodModels.Part(knife,"Steel blade",PrimitiveType.Cube,new Vector3(.35f,-.005f,.5f),new Vector3(.11f,.23f,.009f),new Color(.65f,.72f,.72f)).transform.localRotation=Quaternion.Euler(0,0,-7);
            FoodModels.Part(knife,"Blade edge",PrimitiveType.Cube,new Vector3(.404f,-.004f,.501f),new Vector3(.012f,.22f,.012f),new Color(.93f,.96f,.96f)).transform.localRotation=Quaternion.Euler(0,0,-7);
            for(int i=0;i<2;i++)FoodModels.Part(knife,"Grip rivet",PrimitiveType.Sphere,new Vector3(.33f,-.15f-i*.07f,.474f),Vector3.one*.015f,new Color(.8f,.8f,.75f));
            FoodModels.Part(knife,"Left glove",PrimitiveType.Sphere,new Vector3(-.32f,-.36f,.42f),new Vector3(.13f,.14f,.19f),new Color(.95f,.9f,.78f));
            noticeUntil=8;smoke=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-kitchenSmoke")>=0;
            if(smoke)StartCoroutine(SmokeCheck());
        }
        AudioClip Sound(string name,float length,float frequency,float noise)
        {
            const int rate=22050;var values=new float[(int)(length*rate)];
            for(int i=0;i<values.Length;i++){float t=i/(float)rate;values[i]=(Mathf.Sin(t*frequency*2*Mathf.PI)*(1-noise)+Random.Range(-1f,1f)*noise)*Mathf.Exp(-t/length*6)*.38f;}
            var clip=AudioClip.Create(name,values.Length,1,rate,false);clip.SetData(values,0);return clip;
        }
        void CreateChef(int kind)
        {
            var c=new Chef{kind=kind,station=new Vector3(-7.5f+kind*5,0,5.15f)};
            c.root=FoodModels.Group(transform,"Chef "+kind,kind==0?new Vector3(-6,0,-4):new Vector3(-5+kind*3,0,-1-kind));
            c.motor=c.root.gameObject.AddComponent<CharacterController>();c.motor.height=1.8f;c.motor.radius=.4f;c.motor.center=Vector3.up*.9f;c.motor.stepOffset=.28f;c.motor.minMoveDistance=0;
            c.model=FoodModels.Make(c.root,kind,true);c.model.localPosition=Vector3.up*1.02f;if(kind==0)c.model.gameObject.SetActive(false);chefs.Add(c);
        }
        void Update()
        {
            var k=Keyboard.current;var mouse=Mouse.current;
            if(!smoke && k!=null && k.escapeKey.wasPressedThisFrame){started=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;chefs[0].cooking=0;velocity=Vector3.zero;}
            if(!started||ended||smoke)return;
            remaining=Mathf.Max(0,remaining-Time.deltaTime);if(remaining<=0){ended=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;return;}
            var me=chefs[0];Vector2 look=mouse!=null?mouse.delta.ReadValue()*.105f:Vector2.zero;
            me.root.Rotate(0,look.x,0);pitch=Mathf.Clamp(pitch-look.y,-80,80);
            Vector3 input=Vector3.zero;bool sprint=false,jump=false;
            if(k!=null)
            {
                input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                sprint=k.leftShiftKey.isPressed && input.z>0;jump=k.spaceKey.wasPressedThisFrame;
                if(k.fKey.wasPressedThisFrame)Attack(me,true);
                if(k.eKey.wasPressedThisFrame)Interact(me);
                Cook(me,k.eKey.isPressed);
            }
            if(mouse!=null && mouse.leftButton.wasPressedThisFrame)
            {if(NearBoard(me)&&me.boardKind>=0&&FacingBoard())ChopBoard(me);else Attack(me,false);}
            MovePlayer(me,input,sprint,jump,look);
            for(int i=1;i<chefs.Count;i++)Bot(chefs[i],i);
            TickDrops();
        }
        void MovePlayer(Chef me,Vector3 input,bool sprint,bool jump,Vector2 look)
        {
            float dt=Time.deltaTime;bool grounded=me.motor.isGrounded;
            if(grounded&&!groundedLast&&vertical<-4)landing=Mathf.Min(.13f,-vertical*.009f);
            if(grounded){vertical=-2;if(jump)vertical=6.4f;}
            groundedLast=grounded;vertical-=20*dt;
            Vector3 desired=me.root.TransformDirection(Vector3.ClampMagnitude(input,1))*(sprint?6.5f:3.7f)*(Time.time<me.stunned?.5f:1);
            velocity=Vector3.MoveTowards(velocity,desired,(input.sqrMagnitude>0?20:28)*dt);
            me.motor.Move((velocity+Vector3.up*vertical)*dt);
            float actual=new Vector2(me.motor.velocity.x,me.motor.velocity.z).magnitude;
            float amount=Mathf.Clamp01(actual/6.5f)*(grounded?1:0);
            bobPhase+=dt*(sprint?13:9)*Mathf.Clamp01(actual/.8f);
            int foot=Mathf.FloorToInt(bobPhase/Mathf.PI);if(foot!=lastFootstep&&grounded&&actual>.3f){audioSource.pitch=sprint?1.08f:.92f;audioSource.PlayOneShot(stepSound,.5f);lastFootstep=foot;}
            landing=Mathf.MoveTowards(landing,0,dt*.48f);
            Vector3 cameraPos=new Vector3(Mathf.Sin(bobPhase)*.026f*amount,1.55f+Mathf.Cos(bobPhase*2)*.026f*amount-landing,0);
            view.transform.localPosition=Vector3.Lerp(Vector3.up*1.55f,cameraPos,bobStrength);
            roll=Mathf.Lerp(roll,(-input.x*1.6f-look.x*.22f)*bobStrength,dt*8);
            view.transform.localRotation=Quaternion.Euler(pitch+Mathf.Sin(bobPhase*2)*.35f*amount*bobStrength,0,roll);
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,sprint&&actual>3?83:76,dt*5);
            swing=Mathf.MoveTowards(swing,0,dt*3.8f);float arc=Mathf.Sin(swing*Mathf.PI);
            knife.localRotation=Quaternion.Euler(-arc*28+Mathf.Sin(bobPhase)*2*amount,-arc*14,-arc*58-Mathf.Sin(bobPhase)*4*amount);
            knife.localPosition=new Vector3(-arc*.09f+Mathf.Sin(bobPhase)*.018f*amount,-arc*.06f+Mathf.Cos(bobPhase*2)*.019f*amount,arc*.13f);
        }
        bool NearBoard(Chef c)=>Vector3.Distance(c.root.position,c.Board)<1.35f;
        bool NearStove(Chef c)=>Vector3.Distance(c.root.position,c.Stove)<1.05f;
        bool FacingBoard()=>Vector3.Dot(view.transform.forward,(chefs[0].Board+new Vector3(0,1.2f,.98f)-view.transform.position).normalized)>.55f;
        bool Ready(Chef c){for(int i=0;i<4;i++)if(c.prepared[i]<1)return false;return true;}
        bool Stocked(Chef c){for(int i=0;i<4;i++)if(c.bag[i]+c.prepared[i]+(c.boardKind==i?1:0)<1)return false;return true;}
        bool Needs(Chef c,int kind)=>c.bag[kind]+c.prepared[kind]+(c.boardKind==kind?1:0)==0;
        public static string IngredientName(int kind)=>kind==2?"BEEF":kind==1?"BUN":FoodModels.Names[kind];
        Drop NearbyDrop(Chef c,bool aimed)
        {
            Drop result=null;float nearest=1.85f;
            foreach(var d in drops)
            {
                float distance=Vector3.Distance(c.root.position+Vector3.up*.25f,d.root.position);
                if(Time.time-d.born<.45f||distance>=nearest||c.bag[d.kind]+c.prepared[d.kind]>=3)continue;
                if(aimed && Vector3.Dot(view.transform.forward,(d.root.position-view.transform.position).normalized)<.65f)continue;
                Vector3 origin=c.root.position+Vector3.up*1.4f;
                if(Physics.Linecast(origin,d.root.position,out var hit) && Vector3.Distance(hit.point,d.root.position)>.15f)continue;
                nearest=distance;result=d;
            }
            return result;
        }
        bool Pickup(Chef c,Drop d)
        {
            // An explicit interaction consumes one shared object. No overlap-trigger auto pickup.
            if(d==null||!drops.Contains(d)||Time.time-d.born<.45f||Vector3.Distance(c.root.position+Vector3.up*.25f,d.root.position)>1.85f||c.bag[d.kind]+c.prepared[d.kind]>=3)return false;
            Vector3 origin=c.root.position+Vector3.up*1.4f;
            if(Physics.Linecast(origin,d.root.position,out var hit)&&Vector3.Distance(hit.point,d.root.position)>.15f)return false;
            c.bag[d.kind]++;drops.Remove(d);Destroy(d.root.gameObject);
            if(c==chefs[0]){Notify("Picked up raw "+IngredientName(d.kind)+". Take it to your cutting board.");audioSource.pitch=1;audioSource.PlayOneShot(pickupSound);}
            return true;
        }
        void Interact(Chef c)
        {
            var d=NearbyDrop(c,c==chefs[0]);if(d!=null){Pickup(c,d);return;}
            if(NearBoard(c))PlaceOnBoard(c);
        }
        bool PlaceOnBoard(Chef c)
        {
            if(!NearBoard(c)||c.boardKind>=0)return false;
            int kind=-1;for(int i=0;i<4;i++)if(c.bag[i]>0&&c.prepared[i]==0){kind=i;break;}
            if(kind<0)for(int i=0;i<4;i++)if(c.bag[i]>0){kind=i;break;}
            if(kind<0)return false;
            c.bag[kind]--;c.boardKind=kind;c.boardCuts=0;UpdateBoard(c);
            if(c==chefs[0])Notify("Left click to cut "+IngredientName(kind)+"  0 / 3");return true;
        }
        void UpdateBoard(Chef c)
        {
            if(c.boardVisual!=null)Destroy(c.boardVisual.gameObject);
            if(c.boardKind<0){c.boardVisual=null;return;}
            c.boardVisual=c.boardCuts==0?FoodModels.Make(transform,c.boardKind,false):FoodModels.Prepared(transform,c.boardKind,c.boardCuts);
            float rawBase=c.boardKind==0?.46f:c.boardKind==1?.28f:c.boardKind==2?.13f:.43f;
            c.boardVisual.position=c.Board+new Vector3(0,1.14f+(c.boardCuts==0?rawBase*.58f:0),.98f);c.boardVisual.localScale=Vector3.one*.58f;
        }
        bool ChopBoard(Chef c)
        {
            if(!NearBoard(c)||c.boardKind<0||Time.time<c.prepAt||Time.time<c.stunned)return false;
            c.prepAt=Time.time+.38f;c.boardCuts++;
            if(c==chefs[0]){swing=1;audioSource.pitch=Random.Range(.9f,1.1f);audioSource.PlayOneShot(chopSound);}
            UpdateBoard(c);
            if(c.boardCuts>=3)
            {
                int kind=c.boardKind;c.prepared[kind]++;c.boardKind=-1;c.boardCuts=0;
                if(c.boardVisual!=null)Destroy(c.boardVisual.gameObject,1);c.boardVisual=null;
                if(c==chefs[0])Notify(IngredientName(kind)+" prepared! E: place the next ingredient.");
                RefreshTray(c);
            }
            else if(c==chefs[0])Notify("Cutting "+IngredientName(c.boardKind)+"  "+c.boardCuts+" / 3");
            return true;
        }
        void RefreshTray(Chef c)
        {
            string name="Prepared tray "+chefs.IndexOf(c);var previous=transform.Find(name);if(previous!=null){previous.name="Old tray";Destroy(previous.gameObject);}
            var tray=FoodModels.Group(transform,name,c.station+new Vector3(-.75f,1.12f,1.9f));
            for(int i=0;i<4;i++)if(c.prepared[i]>0){var food=FoodModels.Prepared(tray,i,3);food.localScale=Vector3.one*.3f;food.localPosition=new Vector3((i%2)*.55f,0,(i/2)*.3f);}
        }
        void Cook(Chef c,bool held)
        {
            if(!held||!Ready(c)||!NearStove(c)||Time.time<c.stunned){c.cooking=0;return;}
            c.cooking+=Time.deltaTime;
            if(c.cooking>=3)
            {for(int i=0;i<4;i++)c.prepared[i]--;c.score++;c.cooking=0;RefreshTray(c);ShowBurger(c);if(c==chefs[0])Notify("BURGER SERVED! +1");}
        }
        void ShowBurger(Chef c)
        {
            var plate=FoodModels.Group(transform,"Served burger",c.station+new Vector3(1,1.16f,1.7f));
            FoodModels.Part(plate,"Ceramic plate",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.95f,.025f,.95f),new Color(.94f,.91f,.8f));
            Color[] layers={FoodModels.Colours[1],FoodModels.Colours[3],new Color(.23f,.09f,.035f),FoodModels.Colours[0],FoodModels.Colours[1]};
            for(int i=0;i<5;i++)FoodModels.Part(plate,"Burger layer",PrimitiveType.Sphere,Vector3.up*(.09f+i*.09f),new Vector3(.65f,i==4?.24f:.12f,.6f),layers[i]);Destroy(plate.gameObject,12);
        }
        void Bot(Chef c,int index)
        {
            Vector3 target=Ready(c)?c.Stove:c.Board;Chef victim=null;Drop wanted=null;
            if(!Stocked(c)&&c.boardKind<0)
            {
                float best=float.MaxValue;
                foreach(var d in drops)if(Needs(c,d.kind)){float distance=Vector3.Distance(c.root.position,d.root.position);if(distance<best){best=distance;wanted=d;target=d.root.position;}}
                if(wanted==null)foreach(var other in chefs)if(Needs(c,other.kind)){float distance=Vector3.Distance(c.root.position,other.root.position);if(distance<best){best=distance;victim=other;target=other.root.position;}}
            }
            Vector3 delta=target-c.root.position;delta.y=0;
            if(wanted!=null&&delta.magnitude<1.4f)
            {
                if(c.pickupAt==0)c.pickupAt=Time.time+.45f;
                if(Time.time>=c.pickupAt){Pickup(c,wanted);c.pickupAt=0;}
            }
            else c.pickupAt=0;
            if(victim!=null&&delta.magnitude<1.9f)Attack(c,victim==c);
            bool moving=delta.magnitude>.65f && !(wanted!=null&&delta.magnitude<1.4f);
            if(moving)
            {
                // Two waypoints keep racers out of the central island and its countertop.
                if(Mathf.Abs(c.root.position.x)<2.2f && Mathf.Abs(c.root.position.z)<2.1f && Mathf.Abs(target.z-c.root.position.z)>1)
                    delta=new Vector3((c.root.position.x>=0?2.6f:-2.6f)-c.root.position.x,0,0);
                else if(Physics.SphereCast(c.root.position+Vector3.up*.55f,.36f,delta.normalized,out var obstruction,1.1f) && !(obstruction.collider is CharacterController))
                    delta=Vector3.Cross(Vector3.up,delta)*(index%2==0?1:-1);
                c.root.rotation=Quaternion.Slerp(c.root.rotation,Quaternion.LookRotation(delta),Time.deltaTime*9);
                c.motor.Move((delta.normalized*(Time.time<c.stunned?1.4f:4.1f)+Vector3.down*5)*Time.deltaTime);
            }
            else if(NearBoard(c)||NearStove(c))c.root.rotation=Quaternion.Slerp(c.root.rotation,Quaternion.identity,Time.deltaTime*8);
            float actual=new Vector2(c.motor.velocity.x,c.motor.velocity.z).magnitude;
            c.stepPhase+=Time.deltaTime*12*(moving?1:0);
            FoodModels.Animate(c.model,c.stepPhase,moving?1:0);
            c.model.localPosition=Vector3.up*(1.02f+(moving?Mathf.Abs(Mathf.Sin(c.stepPhase))*.045f:0));
            c.model.localRotation=Quaternion.Euler(moving?7:0,0,moving?Mathf.Sin(c.stepPhase)*2:0);
            if(Stocked(c)||c.boardKind>=0){if(c.boardKind<0)PlaceOnBoard(c);ChopBoard(c);}
            Cook(c,true);
        }
        void TickDrops()
        {
            for(int i=drops.Count-1;i>=0;i--)
            {
                var d=drops[i];var p=d.root.position;p.y=.26f+Mathf.Sin((Time.time-d.born)*2)*.025f;d.root.position=p;d.root.Rotate(0,20*Time.deltaTime,0);
                if(Time.time-d.born>45){Destroy(d.root.gameObject);drops.RemoveAt(i);}
            }
        }
        void Attack(Chef attacker,bool self)
        {
            if(Time.time<attacker.attackAt)return;attacker.attackAt=Time.time+.55f;
            if(attacker==chefs[0])swing=1;Chef target=self?attacker:null;
            if(!self)
            {
                Vector3 origin=attacker==chefs[0]?view.transform.position:attacker.root.position+Vector3.up*1.3f;
                Vector3 direction=attacker==chefs[0]?view.transform.forward:attacker.root.forward;
                if(Physics.SphereCast(origin,.23f,direction,out var hit,2.1f))foreach(var c in chefs)if(c!=attacker&&hit.collider.transform==c.root)target=c;
            }
            if(target==null)return;
            target.hits++;target.stunned=Time.time+.25f;target.cooking=0;
            Vector3 spray=(target.root.position-attacker.root.position).normalized;if(self)spray=attacker.root.forward;
            juice.Burst(target.root.position+Vector3.up*1.15f,spray+Vector3.up*.2f,target.kind);
            if(target==chefs[0]){hurtUntil=Time.time+.24f;landing=.07f;}
            if(attacker==chefs[0]){Notify((self?"Self chop":"Hit "+FoodModels.Names[target.kind])+"  "+target.hits+" / 3");audioSource.pitch=.75f;audioSource.PlayOneShot(chopSound);}
            if(target.hits<3)return;target.hits=0;
            var root=FoodModels.Group(transform,"Free ingredient",Vector3.zero);Vector2 offset=Random.insideUnitCircle.normalized*.85f;
            root.position=new Vector3(Mathf.Clamp(target.root.position.x+offset.x,-9,9),.27f,Mathf.Clamp(target.root.position.z+offset.y,-7,5.4f));FoodModels.Make(root,target.kind,false).localScale=Vector3.one*.44f;
            drops.Add(new Drop{root=root,kind=target.kind,born=Time.time});
            if(attacker==chefs[0]||target==chefs[0])Notify("Food dropped. Look at it and press E to pick up!");
        }
        void Notify(string message){notice=message;noticeUntil=Time.time+2.7f;}
        string Prompt()
        {
            var c=chefs[0];var drop=NearbyDrop(c,true);if(drop!=null)return "[ E ]  PICK UP "+IngredientName(drop.kind);
            if(NearBoard(c))return c.boardKind>=0?"[ LEFT CLICK ]  CUT "+IngredientName(c.boardKind)+"   "+c.boardCuts+" / 3":"[ E ]  PLACE RAW INGREDIENT ON BOARD";
            if(NearStove(c))return Ready(c)?"[ HOLD E ]  COOK  "+Mathf.RoundToInt(c.cooking/3*100)+"%":"Prepare all four ingredients at the cutting board first.";
            return "";
        }
        void OnGUI()
        {
            if(chefs.Count==0)return;
            if(title==null){title=new GUIStyle(GUI.skin.label){fontSize=34,fontStyle=FontStyle.Bold};text=new GUIStyle(GUI.skin.label){fontSize=18};small=new GUIStyle(GUI.skin.label){fontSize=14};}
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1280f,Screen.height/800f,1));GUI.backgroundColor=ink;
            if(!started||ended)
            {
                Panel(new Rect(240,65,800,675));GUI.Label(new Rect(285,96,720,55),"THE CUTTING ROOM",title);
                GUI.Label(new Rect(285,160,720,42),ended?"TIME! You served "+chefs[0].score+" burgers.":"Kitchen Rumble / Chop. Steal. Prepare. Cook.",text);
                GUI.Label(new Rect(285,222,720,175),"WASD Move  /  Mouse Look  /  Shift Run  /  Space Jump\nLeft click: swing knife    F: chop yourself\nLook at dropped food and press E to pick it up.\nAt your board: E to place, then left click three times to cut.\nPrepare all four ingredients. Hold E at your stove to cook.\nHits interrupt cooking. No deaths. Three-minute round.",text);
                if(!ended&&remaining==180){GUI.Label(new Rect(285,405,650,30),"CHOOSE YOUR CHARACTER",small);for(int i=0;i<4;i++)if(GUI.Button(new Rect(285+i*178,440,167,42),(selected==i?"> ":"")+FoodModels.Names[i]))Select(i);}
                GUI.Label(new Rect(285,510,400,30),"Camera motion  "+Mathf.RoundToInt(bobStrength*100)+"%",small);bobStrength=GUI.HorizontalSlider(new Rect(600,519,360,20),bobStrength,0,1);
                if(GUI.Button(new Rect(285,568,710,60),ended?"PLAY AGAIN":remaining<180?"CONTINUE":"ENTER THE KITCHEN"))
                {if(ended)SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);else{started=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}}
                GUI.Label(new Rect(285,665,710,35),"1 player + 3 competing chefs  /  Shared loot  /  Manual food preparation",small);return;
            }
            Panel(new Rect(22,20,290,87));GUI.Label(new Rect(38,28,280,30),"THE CUTTING ROOM",text);GUI.Label(new Rect(38,65,280,30),Mathf.CeilToInt(remaining)+" SEC    /    "+chefs[0].score+" BURGERS",small);
            Panel(new Rect(1030,20,228,142));for(int i=0;i<4;i++)GUI.Label(new Rect(1046,30+i*30,210,28),(i==0?"YOU":FoodModels.Names[chefs[i].kind])+"    "+chefs[i].score,small);
            GUI.Label(new Rect(633,385,30,30),"+",text);
            Panel(new Rect(22,677,1236,104));
            for(int i=0;i<4;i++)
            {
                GUI.contentColor=chefs[0].prepared[i]>0?new Color(.69f,.89f,.47f):Color.white;
                GUI.Label(new Rect(42+i*300,689,280,28),IngredientName(i),text);GUI.Label(new Rect(42+i*300,723,280,25),"RAW "+chefs[0].bag[i]+"    /    PREPARED "+chefs[0].prepared[i],small);
            }
            GUI.contentColor=Color.white;string prompt=Prompt();if(prompt!=""){Panel(new Rect(300,556,680,46));GUI.Label(new Rect(320,565,650,35),prompt,text);}
            if(Time.time<noticeUntil)GUI.Label(new Rect(260,626,980,36),notice,small);
            if(Time.time<hurtUntil){GUI.color=new Color(.65f,.015f,.01f,.45f);GUI.DrawTexture(new Rect(0,0,1280,14),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,786,1280,14),Texture2D.whiteTexture);GUI.color=Color.white;}
        }
        void Panel(Rect rect){GUI.color=new Color(.04f,.075f,.065f,.91f);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;}
        void Select(int kind)
        {
            selected=kind;for(int i=0;i<4;i++){var c=chefs[i];c.kind=(kind+i)%4;Destroy(c.model.gameObject);c.model=FoodModels.Make(c.root,c.kind,true);c.model.localPosition=Vector3.up*1.02f;if(i==0)c.model.gameObject.SetActive(false);}
        }
        void Teleport(Chef c,Vector3 position){c.motor.enabled=false;c.root.position=position;c.motor.enabled=true;}
        void Check(bool condition,string message){if(!condition)throw new System.Exception("Kitchen check failed: "+message);}
        IEnumerator SmokeCheck()
        {
            yield return null;
            var me=chefs[0];var rival=chefs[1];
            for(int i=0;i<3;i++){me.attackAt=0;Attack(me,true);}Check(drops.Count==1,"three hits produce one ingredient");
            var d=drops[0];Teleport(me,d.root.position-Vector3.up*.27f);yield return new WaitForSeconds(.55f);TickDrops();
            Check(me.bag[0]==0&&drops.Count==1,"walking over food must not auto-pickup");
            Teleport(rival,new Vector3(5,0,-6));Check(!Pickup(rival,d),"remote pickup rejected");
            Teleport(me,new Vector3(-8,0,-6));Teleport(rival,d.root.position-Vector3.up*.26f);Check(Pickup(rival,d),"rival may explicitly claim dropped food");Check(!Pickup(me,d)&&drops.Count==0,"single claim only");
            for(int i=0;i<4;i++)me.bag[i]=1;
            Teleport(me,me.Stove);me.stunned=0;me.cooking=3;Cook(me,true);Check(me.score==0&&me.cooking==0,"raw ingredients cannot cook");
            Teleport(me,me.Board);
            for(int i=0;i<4;i++)
            {
                Check(PlaceOnBoard(me),"place raw food");Check(me.boardKind==i,"ingredient selection");
                Check(!PlaceOnBoard(me),"occupied board must not consume more food");
                me.prepAt=0;Check(ChopBoard(me),"first cut");Check(!ChopBoard(me),"cut cooldown enforced");
                me.prepAt=0;ChopBoard(me);Check(me.prepared[i]==0,"two cuts not enough");
                me.prepAt=0;ChopBoard(me);Check(me.prepared[i]==1&&me.bag[i]==0&&me.boardKind<0,"third cut prepares exactly one item");
            }
            Check(Ready(me),"all four must be prepared");Teleport(me,me.Stove);me.cooking=2;Cook(me,false);Check(me.cooking==0,"release cancels cooking");
            me.cooking=3;Cook(me,true);Check(me.score==1&&!Ready(me),"cook consumes prepared recipe and scores");
            Debug.Log("[Kitchen] SMOKE PASS: manual-only pickup, range, rival claim, no duplicates, raw food blocked, occupied board, three timed cuts, prepared recipe, cancelled cooking, scoring.");
            for(int i=1;i<4;i++)Teleport(chefs[i],new Vector3(4+i,0,-6));
            Teleport(me,new Vector3(-7,0,-6));me.root.rotation=Quaternion.identity;
            Physics.SyncTransforms();
            float runUntil=Time.time+1;float initialZ=me.root.position.z,minHead=10,maxHead=0;
            while(Time.time<runUntil){MovePlayer(me,Vector3.forward,true,false,Vector2.zero);minHead=Mathf.Min(minHead,view.transform.localPosition.y);maxHead=Mathf.Max(maxHead,view.transform.localPosition.y);yield return null;}
            Debug.Log("[Kitchen motion] position="+me.root.position+" velocity="+velocity+" actual="+me.motor.velocity+" dt="+Time.deltaTime+" head="+minHead+"/"+maxHead);
            Check(me.root.position.z-initialZ>3,"sprint travels forward");Check(maxHead-minHead>.01f&&view.fieldOfView>79,"running has camera bob and FOV response");
            velocity=Vector3.zero;vertical=0;view.transform.localPosition=Vector3.up*1.55f;
            Debug.Log("[Kitchen] MOTION PASS: accelerated running, camera bob, sprint field of view.");
            // Exercise autonomous movement and prep for a short real-time run.
            for(int i=1;i<4;i++){for(int j=0;j<4;j++)chefs[i].bag[j]=1;Teleport(chefs[i],chefs[i].Board);}
            float deadline=Time.time+15;
            while(Time.time<deadline && chefs[1].score==0){for(int i=1;i<4;i++)Bot(chefs[i],i);TickDrops();yield return null;}
            Check(chefs[1].score>0,"bot must prepare and cook through the same rules");
            Debug.Log("[Kitchen] BOT PASS: board preparation, movement to stove, cooking.");
            // A clean camera render shows the updated models and kitchen without relying on window visibility.
            Teleport(me,new Vector3(-2.4f,0,-6.8f));me.root.rotation=Quaternion.identity;view.transform.localRotation=Quaternion.Euler(6,0,0);
            for(int i=1;i<4;i++){Teleport(chefs[i],new Vector3(-5.1f+i*1.8f,0,-1.6f));chefs[i].root.rotation=Quaternion.Euler(0,180,0);FoodModels.Animate(chefs[i].model,0,0);}
            var tomato=FoodModels.Make(transform,0,true);tomato.position=new Vector3(-5.1f,1.02f,-1.6f);tomato.rotation=Quaternion.Euler(0,180,0);
            started=true;yield return new WaitForEndOfFrame();Capture("KitchenPreview.png");
            Teleport(me,me.Board);me.root.rotation=Quaternion.identity;view.transform.localRotation=Quaternion.Euler(28,0,0);me.bag[0]=1;PlaceOnBoard(me);me.prepAt=0;ChopBoard(me);
            yield return new WaitForEndOfFrame();Capture("KitchenPrepPreview.png");
            yield return new WaitForSeconds(.3f);Application.Quit();
        }
        void Capture(string name)
        {
            var render=new RenderTexture(1440,900,24);view.targetTexture=render;view.Render();var previous=RenderTexture.active;RenderTexture.active=render;
            var pixels=new Texture2D(1440,900,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1440,900),0,0);pixels.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"../"+name),pixels.EncodeToPNG());view.targetTexture=null;RenderTexture.active=previous;render.Release();Destroy(render);Destroy(pixels);
        }
        void OnDestroy(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
}
