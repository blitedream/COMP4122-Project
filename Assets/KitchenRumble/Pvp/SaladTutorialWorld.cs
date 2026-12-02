using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld : MonoBehaviour
    {
        static readonly Vector3 KitchenOrigin = new Vector3(120,0,120);
        static readonly Vector3 Spawn = new Vector3(-1.35f,.46f,-2.75f);
        const float CounterTop = 1.12f, CoachLane = 1.87f, CoachHeight = 1.40f;
        Transform world, hand, supplyFood, boardFood, bowlFood, blade, coachArm;
        Transform coachTarget;
        ThirdPersonController motor;
        Camera view;
        Vector3 oldViewPosition;
        Quaternion oldViewRotation;
        SaladTutorialAssets assets;
        readonly Transform[] whole = new Transform[2], cut = new Transform[2];
        readonly Transform[] bowlServing = new Transform[2];
        readonly bool[] chopped = new bool[2];
        float stroke = 1f, strokeAdvance;
        bool inputEnabled, showKnifeDemo;

        public Transform Coach { get; private set; }
        public Transform Supply { get; private set; }
        public Transform Board { get; private set; }
        public Transform Bowl { get; private set; }
        public Vector3 PlayerPosition => motor.transform.position;

        public void Build()
        {
            if (world != null) return;
            assets = Resources.Load<SaladTutorialAssets>("SaladTutorialAssets");
            if (assets == null) throw new InvalidOperationException("Missing SaladTutorialAssets catalog.");
            world = Node("Salad teaching kitchen",transform,Vector3.zero);
            world.position = KitchenOrigin;
            LobbyCast.Hide();
            view = Camera.main;
            if (view == null) throw new InvalidOperationException("The teaching kitchen needs the gameplay camera.");
            oldViewPosition = view.transform.position;
            oldViewRotation = view.transform.rotation;
            BuildRoom();
            BuildStations();
            BuildCharacters();
            for (int i=0; i<2; i++)
            {
                whole[i] = Model(i==0 ? assets.lettuce : assets.tomato,world,Vector3.zero,i==0?.67f:.55f);
                cut[i] = Model(i==0 ? assets.choppedLettuce : assets.slicedTomato,world,Vector3.zero,i==0?.85f:.68f);
                whole[i].gameObject.SetActive(false);
                cut[i].gameObject.SetActive(false);
            }
            Physics.SyncTransforms();
        }

        static Transform Node(string name, Transform parent, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent,false);
            child.localPosition = position;
            return child;
        }

        // FBXs use different pivots. Measure the meshes in the holder's local space so the base
        // stays on the worktop even for rotated models and for food attached to a turning character.
        Transform Model(GameObject prefab, Transform parent, Vector3 basePosition, float footprint, float yaw=0, bool sizeLongestSide=false)
        {
            Transform root = Node(prefab.name,parent,basePosition);
            var art = Instantiate(prefab,root,false);
            foreach (var c in art.GetComponentsInChildren<Collider>()) { c.enabled=false; Destroy(c); }
            Bounds bounds = default;
            bool first = true;
            foreach (var mesh in art.GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.sharedMesh == null) continue;
                Bounds box = mesh.sharedMesh.bounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                for (int corner=0; corner<8; corner++)
                {
                    Vector3 point = toRoot.MultiplyPoint3x4(new Vector3((corner&1)==0?box.min.x:box.max.x,
                        (corner&2)==0?box.min.y:box.max.y,(corner&4)==0?box.min.z:box.max.z));
                    if (first) { bounds=new Bounds(point,Vector3.zero); first=false; }
                    else bounds.Encapsulate(point);
                }
            }
            float span = Mathf.Max(bounds.size.x,bounds.size.z);
            if (sizeLongestSide) span=Mathf.Max(span,bounds.size.y);
            float scale = footprint/Mathf.Max(.001f,span);
            art.transform.localPosition = (art.transform.localPosition-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z))*scale;
            art.transform.localScale *= scale;
            if (prefab==assets.lettuce || prefab==assets.choppedLettuce)
            {
                var leafTint=new MaterialPropertyBlock();
                leafTint.SetColor("_BaseColor",new Color(.59f,1f,.82f));
                foreach (var part in art.GetComponentsInChildren<MeshRenderer>()) part.SetPropertyBlock(leafTint);
            }
            root.localRotation = Quaternion.Euler(0,yaw,0);
            return root;
        }

        static float Top(Transform model)
        {
            float top = model.position.y;
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>()) top=Mathf.Max(top,part.bounds.max.y);
            return top;
        }

        void BuildStations()
        {
            Supply=Node("Produce tray",world,new Vector3(-2.8f,CounterTop,.65f));
            Board=Node("Cutting station",world,new Vector3(0,CounterTop,.65f));
            Bowl=Node("Serving station",world,new Vector3(2.8f,CounterTop,.65f));
            Box("Enamel tray",Supply,Vector3.up*.025f,new Vector3(1.66f,.05f,.86f),Steel);
            foreach (int side in new[]{-1,1})
            {
                Box("Tray edge",Supply,new Vector3(side*.81f,.09f,0),new Vector3(.045f,.15f,.86f),Pine);
                Box("Tray edge",Supply,new Vector3(0,.07f,side*.416f),new Vector3(1.66f,.093f,.045f),Pine);
            }
            supplyFood=Node("Ingredients on tray",Supply,Vector3.up*.052f);
            var board=Model(assets.cuttingBoard,Board,Vector3.zero,1.55f,0);
            boardFood=Node("Board surface",Board,Vector3.up*(Top(board)-Board.position.y+.012f));
            var bowl=Model(assets.saladBowl,Bowl,Vector3.zero,1.22f);
            bowlFood=Node("Salad in bowl",Bowl,Vector3.up*(Top(bowl)-Bowl.position.y-.10f));
            blade=Node("Prep knife grip",boardFood,new Vector3(.45f,.06f,.01f));
            var prepKnife=Model(assets.knife,blade,Vector3.zero,.68f,0,true);
            prepKnife.localRotation=Quaternion.Euler(7f,-15f,78f);
            BuildBowlServings();
            // An empty produce crate and a pair of kitchen jars dress the service end.
            Model(assets.crate,world,new Vector3(-5.24f,0,-.33f),1.16f,-12);
        }

        void BuildBowlServings()
        {
            var greens = bowlServing[0] = Node("Tossed leaves",bowlFood,Vector3.zero);
            Model(assets.choppedLettuce,greens,new Vector3(-.17f,.015f,.11f),.55f,47).localRotation=Quaternion.Euler(-13,47,9);
            Model(assets.choppedLettuce,greens,new Vector3(.19f,.02f,.07f),.51f,-32).localRotation=Quaternion.Euler(14,-32,-8);
            Model(assets.choppedLettuce,greens,new Vector3(-.01f,.008f,-.19f),.53f,109);
            var tomatoes = bowlServing[1] = Node("Tomato slices",bowlFood,Vector3.zero);
            Model(assets.tomatoSlice,tomatoes,new Vector3(-.25f,.12f,-.07f),.34f).localRotation=Quaternion.Euler(-24,17,18);
            Model(assets.tomatoSlice,tomatoes,new Vector3(.08f,.12f,-.23f),.38f).localRotation=Quaternion.Euler(-18,-27,-21);
            Model(assets.tomatoSlice,tomatoes,new Vector3(.18f,.15f,.15f),.35f).localRotation=Quaternion.Euler(26,14,19);
            greens.gameObject.SetActive(false);
            tomatoes.gameObject.SetActive(false);
        }

        void BuildCharacters()
        {
            var player = Node("Tomato apprentice",world,Spawn);
            var food = Model(assets.tomato,player,Vector3.zero,.82f);
            food.name="Ingredient body";
            Feet(player,.18f);
            var body = player.gameObject.AddComponent<BoxCollider>();
            body.size = new Vector3(.68f,.68f,.68f);
            body.center = Vector3.up*.28f;
            motor = player.gameObject.AddComponent<ThirdPersonController>();
            motor.cameraTransform = view.transform;
            motor.hoverHeight = .22f;
            motor.hoverAmplitude = .026f;
            motor.aimOffset = Vector3.up*1.18f;
            motor.cameraDistance = 3.7f;
            motor.moveSpeed = 3.6f;
            motor.maxDistance = 4.8f;
            HandOrGlove(player,new Vector3(-.42f,.22f,.055f));
            HandOrGlove(player,new Vector3(.42f,.22f,.055f));
            hand=Node("Held ingredient",player,new Vector3(.52f,.49f,.22f));
            player.gameObject.GetComponent<FoodFace>().Refresh();

            Coach = Node("Chef Lettuce",world,new Vector3(-2.8f,CoachHeight,CoachLane));
            var greens=Model(assets.lettuce,Coach,Vector3.zero,1.05f);
            greens.name="Ingredient body";
            float height=Top(greens)-Coach.position.y;
            Feet(Coach,.25f);
            Primitive("Chef neckerchief",Coach,PrimitiveType.Sphere,new Vector3(0,.08f,.02f),new Vector3(.72f,.21f,.64f),Peach);
            Box("Scarf tie",Coach,new Vector3(.15f,-.015f,.29f),new Vector3(.13f,.22f,.075f),Peach).localRotation=Quaternion.Euler(0,0,-23);
            Primitive("Toque band",Coach,PrimitiveType.Cylinder,new Vector3(0,height+.025f,0),new Vector3(.51f,.105f,.51f),Cream);
            for (int i=0; i<5; i++)
            {
                float angle=i*2*Mathf.PI/5;
                Primitive("Toque pleat",Coach,PrimitiveType.Sphere,new Vector3(Mathf.Cos(angle)*.135f,height+.19f,Mathf.Sin(angle)*.135f),new Vector3(.39f,.34f,.39f),Cream);
            }
            coachArm=Node("Chef's guiding arm",Coach,new Vector3(-.43f,height*.31f,.11f));
            Box("Sleeve",coachArm,new Vector3(-.025f,0,.15f),new Vector3(.19f,.21f,.30f),Cream);
            HandOrGlove(coachArm,new Vector3(-.03f,0,.29f));
            var coachKnife=Model(assets.knife,coachArm,new Vector3(-.02f,.055f,.31f),.49f,0,true);
            coachKnife.localRotation=Quaternion.Euler(55,0,-22);
            HandOrGlove(Coach,new Vector3(.46f,height*.36f,.08f));
            var face=Coach.gameObject.AddComponent<FoodFace>();
            var facePlane=Node("Chef expression",Coach,new Vector3(0,height*.54f,.543f));
            facePlane.localScale=new Vector3(.73f,.27f,1);
            face.UseBoard(facePlane,Vector3.forward,Vector3.right,Vector3.up,false);
            Coach.localRotation=Quaternion.Euler(0,180,0);
            coachTarget=Supply;
        }

        void Feet(Transform character,float spacing)
        {
            foreach (int side in new[]{-1,1})
                Primitive("Kitchen shoe",character,PrimitiveType.Sphere,new Vector3(spacing*side,-.025f,.06f),
                    new Vector3(.24f,.18f,.34f),Coal);
        }

        void HandOrGlove(Transform parent, Vector3 position)
        {
            Primitive("Chef's mitt",parent,PrimitiveType.Sphere,position,new Vector3(.23f,.20f,.24f),Cream);
        }

        public void ResetPlayer()
        {
            motor.Respawn(world.TransformPoint(Spawn));
            motor.transform.rotation=Quaternion.identity;
            motor.SetYaw(0f);
            Physics.SyncTransforms();
            motor.GameplayCameraPose(out Vector3 eye,out Quaternion rotation);
            view.transform.SetPositionAndRotation(eye,rotation);
            stroke=1f;
            strokeAdvance=0f;
        }

        public void SetInputEnabled(bool enabled)
        {
            inputEnabled=enabled;
            if (!enabled) motor.Halt();
            motor.enabled=enabled;
        }

        public void CueCoach(Transform target)
        {
            coachTarget=target;
        }

        public void ShowFood(SaladIngredient ingredient, SaladLocation location)
        {
            int slot=(int)ingredient;
            if (location==SaladLocation.Supply || location==SaladLocation.BoardWhole) chopped[slot]=false;
            if (location==SaladLocation.BoardCut || location==SaladLocation.Bowl) chopped[slot]=true;
            if (location==SaladLocation.BoardWhole) showKnifeDemo=true;
            else if(location!=SaladLocation.Supply || ingredient==SaladIngredient.Lettuce) showKnifeDemo=false;
            bowlServing[slot].gameObject.SetActive(location==SaladLocation.Bowl);
            whole[slot].gameObject.SetActive(location!=SaladLocation.Bowl && !chopped[slot]);
            cut[slot].gameObject.SetActive(location!=SaladLocation.Bowl && chopped[slot]);
            if(location==SaladLocation.Bowl) return;
            var model=chopped[slot]?cut[slot]:whole[slot];
            Transform anchor;
            Vector3 offset=Vector3.zero;
            switch (location)
            {
                case SaladLocation.Supply:
                    anchor=supplyFood;
                    offset.x=slot==0?-.38f:.37f;
                    break;
                case SaladLocation.Hand:
                    anchor=hand;
                    break;
                default:
                    anchor=boardFood;
                    break;
            }
            model.SetParent(anchor,false);
            model.localPosition=offset;
            model.localRotation=Quaternion.Euler(0,slot==0?-14:26,0);
            model.localScale=Vector3.one*(location==SaladLocation.Hand?.76f:1f);
        }

        public void ShowChop(float progress)
        {
            stroke=0f;
            strokeAdvance=Mathf.Clamp01(progress);
        }

        void Update()
        {
            if (world==null || motor==null) return;
            if (motor.transform.position.y<world.position.y-1.5f ||
                (motor.transform.position-world.position).sqrMagnitude>100f) ResetPlayer();
            if (!inputEnabled) return;
            if (coachTarget!=null)
            {
                var position=Coach.localPosition;
                position.x=Mathf.MoveTowards(position.x,world.InverseTransformPoint(coachTarget.position).x,2.9f*Time.deltaTime);
                position.y=CoachHeight+Mathf.Sin(Time.time*3)*.034f;
                Coach.localPosition=position;
                Vector3 towards=PlayerPosition-Coach.position;
                towards.y=0;
                if (towards.sqrMagnitude>.001f)
                    Coach.rotation=Quaternion.RotateTowards(Coach.rotation,Quaternion.LookRotation(towards),Time.deltaTime*180);
            }
            float gesture=showKnifeDemo?Mathf.Sin(Time.time*6)*37f:Mathf.Sin(Time.time*2.4f)*8f;
            coachArm.localRotation=Quaternion.Euler(-16f+gesture,0,-10f);
            stroke=Mathf.MoveTowards(stroke,1f,Time.deltaTime*3.5f);
            float lift=Mathf.Sin(stroke*Mathf.PI);
            blade.localPosition=new Vector3(.41f-strokeAdvance*.20f,.045f+lift*.46f,.01f);
            blade.localRotation=Quaternion.Euler(lift*-40f,0,lift*-24f);
        }

        void OnDestroy()
        {
            if (view!=null) view.transform.SetPositionAndRotation(oldViewPosition,oldViewRotation);
            if (world!=null) Destroy(world.gameObject);
            if (floorMesh!=null) Destroy(floorMesh);
            foreach(var material in finishes.Values) Destroy(material);
        }
    }
}
