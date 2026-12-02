using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld : MonoBehaviour
    {
        Transform world, hand, supplyFood, boardFood, bowlFood, blade;
        Rigidbody looseBody;
        float looseAge;
        bool holding;
        public Transform LooseFood { get; private set; }
        ThirdPersonController motor;
        Camera view;
        Vector3 oldViewPosition;
        Quaternion oldViewRotation;
        SaladTutorialAssets assets;
        readonly Transform[] whole = new Transform[2], cut = new Transform[2];
        readonly Transform[] bowlServing = new Transform[2];
        readonly bool[] chopped = new bool[2];
        bool inputEnabled;
        bool showingDish;
        float revealElapsed;
        Vector3 revealFrom;
        Quaternion revealRotation;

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
                cut[i] = BuildPortions((SaladIngredient)i);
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
            Supply=Node("Produce tray",world,SupplyPoint);
            Board=Node("Cutting station",world,BoardPoint);
            Bowl=Node("Serving station",world,BowlPoint);
            Supply.localScale = Vector3.one * .68f;
            Board.localScale = Vector3.one * .70f;
            Bowl.localScale = Vector3.one * .78f;
            var tray=Model(assets.producePlate,Supply,Vector3.zero,1.55f);
            supplyFood=Node("Ingredients on plate",Supply,Vector3.up*((Top(tray)-Supply.position.y)/Supply.lossyScale.y-.01f));
            var board=Model(assets.cuttingBoard,Board,Vector3.zero,1.55f,0);
            boardFood=Node("Board surface",Board,Vector3.up*((Top(board)-Board.position.y)/Board.lossyScale.y+.012f));
            var bowl=Model(assets.saladBowl,Bowl,Vector3.zero,1.22f);
            bowlFood=Node("Salad in bowl",Bowl,Vector3.up*((Top(bowl)-Bowl.position.y)/Bowl.lossyScale.y-.10f));
            blade=Node("Prep knife grip",boardFood,new Vector3(.45f,.06f,.01f));
            var prepKnife=Model(assets.knife,blade,Vector3.zero,.68f,0,true);
            prepKnife.localRotation=Quaternion.Euler(7f,-15f,78f);
            BuildBowlServings();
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

        public void ResetPlayer()
        {
            showingDish = false;
            motor.Respawn(world.TransformPoint(Spawn));
            motor.transform.rotation=world.rotation;
            motor.SetYaw(world.eulerAngles.y);
            Physics.SyncTransforms();
            motor.GameplayCameraPose(out Vector3 eye,out Quaternion rotation);
            view.transform.SetPositionAndRotation(eye,rotation);
            ResetPrepKnife();
        }

        public void SetInputEnabled(bool enabled)
        {
            inputEnabled=enabled;
            if (!enabled) motor.Halt();
            foreach(var knife in world.GetComponentsInChildren<SideKnife>(true))knife.enabled=enabled;
            motor.enabled=enabled;
        }

        public void SetBladeInput(bool playerReady, bool coachAttack)
        {
            if (motor != null)
                foreach (var knife in motor.GetComponentsInChildren<SideKnife>(true))
                    if (!knife.NetworkDriven) knife.CanAttack = playerReady;
            if (Coach != null)
                foreach (var knife in Coach.GetComponentsInChildren<SideKnife>(true))
                    knife.NetworkAttack = coachAttack;
        }

        internal void ResetFood()
        {
            ClearLoose();
            ShowFood(SaladIngredient.Lettuce,SaladLocation.Hidden);
            ShowFood(SaladIngredient.Tomato,SaladLocation.Hidden);
            playerWeapons.Reset();
            coachWeapons.Reset();
            ResetCoach();
        }

        void ClearLoose()
        {
            if(looseBody==null)return;
            LooseFood.SetParent(world,true);
            looseBody.gameObject.SetActive(false);
            Destroy(looseBody.gameObject);
            looseBody=null;
            LooseFood=null;
        }

        internal void DropPortion(SaladIngredient kind, Vector3 origin, Vector3 velocity)
        {
            ShowFood(kind,SaladLocation.Ground);
            var root=Node("Loose "+kind,world,Vector3.zero);
            root.position=origin;
            var collider=root.gameObject.AddComponent<SphereCollider>();
            collider.radius=.22f;
            looseBody=root.gameObject.AddComponent<Rigidbody>();
            looseBody.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            looseBody.interpolation=RigidbodyInterpolation.Interpolate;
            LooseFood=chopped[(int)kind]?cut[(int)kind]:whole[(int)kind];
            looseAge=0f;
            LooseFood.SetParent(root,false);
            LooseFood.localPosition=Vector3.down*.18f;
            LooseFood.localScale=Vector3.one*.75f;
            Physics.IgnoreCollision(collider,playerBody);
            looseBody.linearVelocity=velocity;
        }

        void TrackDrop()
        {
            if(looseBody==null)return;
            looseAge+=Time.deltaTime;
            if(world.InverseTransformPoint(looseBody.position).y > -.8f && looseAge < 14f)return;
            // Recover a toss onto inaccessible scenery at the reachable produce tray.
            looseBody.isKinematic=true;
            looseBody.position=supplyFood.position+Vector3.up*.22f;
            looseAge=0f;
        }

        public void PresentSalad()
        {
            revealElapsed = 0f;
            revealFrom = view.transform.position;
            revealRotation = view.transform.rotation;
            showingDish = true;
        }

        void LateUpdate()
        {
            if (!showingDish || PvpSession.Instance == null || PvpSession.Instance.MatchMenuOpen) return;
            revealElapsed += Time.deltaTime;
            Vector3 focus = bowlFood.position - Vector3.up * .06f;
            Vector3 eye = focus + world.right * .75f - world.forward * 1.65f + Vector3.up * 1.35f;
            float t = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(revealElapsed / .65f));
            view.transform.SetPositionAndRotation(Vector3.Lerp(revealFrom,eye,t),
                Quaternion.Slerp(revealRotation,Quaternion.LookRotation(focus-eye,Vector3.up),t));
        }

        public void ShowFood(SaladIngredient ingredient, SaladLocation location)
        {
            ClearLoose();
            holding=location==SaladLocation.Hand;
            int slot=(int)ingredient;
            UpdateBoardPresentation(slot, location);
            if (location==SaladLocation.Hidden || location==SaladLocation.BoardWhole) chopped[slot]=false;
            if (location==SaladLocation.BoardCut || location==SaladLocation.Bowl) chopped[slot]=true;
            bowlServing[slot].gameObject.SetActive(location==SaladLocation.Bowl);
            whole[slot].gameObject.SetActive(location!=SaladLocation.Bowl && !chopped[slot]);
            cut[slot].gameObject.SetActive(location!=SaladLocation.Bowl && chopped[slot]);
            if(location==SaladLocation.Hidden)
            {
                whole[slot].gameObject.SetActive(false);
                cut[slot].gameObject.SetActive(false);
                return;
            }
            if(location==SaladLocation.Bowl)return;
            var model=chopped[slot]?cut[slot]:whole[slot];
            Transform anchor;
            Vector3 offset=Vector3.zero;
            switch (location)
            {
                case SaladLocation.Ground:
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
            model.localRotation=chopped[slot] ? Quaternion.identity : Quaternion.Euler(0,slot==0?-14:26,0);
            model.localScale=Vector3.one*(location==SaladLocation.Hand?.76f:1f);
        }

        void Update()
        {
            if (world==null || motor==null) return;
            // Let the player explore the kitchen aisles; only recover a fall below the map.
            if (motor.transform.position.y < world.TransformPoint(Spawn).y - 4f) ResetPlayer();
            if (!inputEnabled) return;
            AnimateCoach();
            TrackDrop();
            motor.CanUseDash=!holding && !coachCarried;
            AnimatePrepKnife();
        }

        void OnDestroy()
        {
            if (view!=null) view.transform.SetPositionAndRotation(oldViewPosition,oldViewRotation);
            if (world!=null) Destroy(world.gameObject);
        }
    }
}
