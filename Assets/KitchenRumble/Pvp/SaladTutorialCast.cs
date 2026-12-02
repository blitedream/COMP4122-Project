using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld
    {
        PvpGame.TutorialWeapons playerWeapons, coachWeapons;
        BoxCollider coachBody, playerBody;
        bool coachCarried, coachThrown;
        Vector3 tossStart, tossEnd;
        float tossAge;
        public ThirdPersonController Motor => motor;
        internal PvpGame.TutorialWeapons Loadout => playerWeapons;
        internal PvpGame.TutorialWeapons CoachLoadout => coachWeapons;
        internal Bounds CoachBounds => coachBody.bounds;
        internal Bounds PlayerBounds => playerBody.bounds;
        internal bool CoachBusy => coachCarried || coachThrown;

        void BuildCharacters()
        {
            Transform tomato = null;
            foreach (var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                switch (candidate.name)
                {
                    case "Tomato": tomato = candidate; break;
                    case "Bun": case "Steak": case "Cheese": candidate.gameObject.SetActive(false); break;
                }
            }
            if (tomato == null || !tomato.TryGetComponent(out motor))
                throw new InvalidOperationException("Teaching kitchen requires the scene Tomato player.");
            foreach (var other in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))
                if (other!=motor) other.gameObject.SetActive(false);

            tomato.SetParent(world,true);
            tomato.name="Tomato apprentice";
            tomato.localPosition=Spawn;
            tomato.localRotation=Quaternion.identity;
            tomato.gameObject.SetActive(true);
            motor.cameraTransform=view.transform;
            motor.NetworkDriven=false;
            motor.LocalView=true;
            motor.cameraDistance=1.8f;
            motor.Deform=1.32f;
            motor.Recover=1.4f;
            motor.enabled=true;
            playerBody=tomato.GetComponent<BoxCollider>();
            hand=Node("Held ingredient",tomato,playerBody.center+new Vector3(playerBody.size.x*.65f,0,.22f));
            var scale=tomato.lossyScale;
            hand.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);

            Coach=Node("Coach Lettuce",world,CoachStart);
            var greens=Model(assets.lettuce,Coach,Vector3.zero,.9f,14);
            greens.name="Ingredient body";
            var leaves=greens.GetComponentsInChildren<MeshRenderer>();
            Bounds box=leaves[0].bounds;
            foreach (var leaf in leaves) box.Encapsulate(leaf.bounds);
            coachBody=Coach.gameObject.AddComponent<BoxCollider>();
            coachBody.isTrigger=true;
            coachBody.center=Coach.InverseTransformPoint(box.center);
            coachBody.size=new Vector3(.9f,box.size.y,.84f);
            var pivots=tomato.GetComponentsInChildren<SideKnife>(true);
            foreach(var source in pivots)
            {
                source.gameObject.SetActive(true);
                source.enabled=true;
                source.CanAttack=true;
                foreach(var collider in source.GetComponentsInChildren<Collider>()) collider.enabled=false;
                var copy=Instantiate(source.gameObject,Coach).GetComponent<SideKnife>();
                copy.transform.localPosition=Vector3.Scale(source.transform.localPosition,scale);
                copy.transform.localRotation=source.transform.localRotation;
                copy.transform.localScale=Vector3.Scale(source.transform.localScale,scale);
                copy.NetworkDriven=true;
                copy.NetworkAttack=false;
            }
            Coach.gameObject.AddComponent<FoodFace>().Refresh();
            var match=PvpSession.Instance.GetComponent<PvpGame>();
            playerWeapons=new PvpGame.TutorialWeapons(match,tomato);
            coachWeapons=new PvpGame.TutorialWeapons(match,Coach);
            motor.GetComponent<FoodFace>()?.Refresh();
            ResetCoach();
        }

        internal void ResetCoach()
        {
            coachCarried=coachThrown=false;
            Coach.SetParent(world,false);
            Coach.SetLocalPositionAndRotation(CoachStart,Quaternion.Euler(0,180,0));
        }

        internal void LiftCoach()
        {
            coachCarried=true;
            Coach.SetParent(hand,true);
            Coach.position=playerBody.bounds.max+Vector3.up*.12f;
        }

        internal void TossCoach()
        {
            coachCarried=false;
            coachThrown=true;
            tossAge=0f;
            tossStart=Coach.position;
            tossEnd=world.TransformPoint(CoachStart);
            Coach.SetParent(world,true);
        }

        void AnimateCoach()
        {
            if(coachCarried)return;
            if(coachThrown)
            {
                tossAge+=Time.deltaTime;
                float t=Mathf.Clamp01(tossAge/.72f);
                Coach.position=Vector3.Lerp(tossStart,tossEnd,t)+Vector3.up*(2.3f*t*(1-t));
                if(t>=1f)ResetCoach();
                return;
            }
            Vector3 toward=PlayerPosition-Coach.position;
            toward.y=0;
            if(toward.sqrMagnitude>.002f)
                Coach.rotation=Quaternion.RotateTowards(Coach.rotation,Quaternion.LookRotation(toward)*Quaternion.Euler(0,23,0),Time.deltaTime*270f);
        }
    }
}
