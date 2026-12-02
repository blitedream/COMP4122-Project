using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed class WalkingBinArt : MonoBehaviour
    {
        sealed class Limb
        {
            public Transform upper,lower,end,shin,boot,leg;
        }
        readonly Limb[] sides={new Limb(),new Limb()};
        Transform face;
        float width,depth,height;
        Material paint,particles;
        ParticleSystem crumbs;
        static readonly Color Green=new Color32(30,93,79,255), Dark=new Color32(42,49,61,255),
            Cream=new Color32(252,223,120,255), Palm=new Color32(87,158,121,255);

        public void Build(Vector3 mouth)
        {
            width=mouth.x/.62f*.5f;depth=mouth.z/.62f*.5f;height=mouth.y/.72f;
            paint=Resources.Load<Material>("ServingPlate");
            face=new GameObject("Scowling face").transform;
            face.SetParent(transform,false);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                var eye=Part(face,"Amber eye",PrimitiveType.Sphere,Cream);
                eye.localPosition=new Vector3(s*.24f,.06f,0);eye.localScale=new Vector3(.28f,.29f,.11f);
                var pupil=Part(face,"Pupil",PrimitiveType.Sphere,Dark);
                pupil.localPosition=eye.localPosition+new Vector3(-s*.035f,.01f,.048f);pupil.localScale=new Vector3(.095f,.19f,.055f);
                var brow=Part(face,"Heavy brow",PrimitiveType.Cube,Dark);
                brow.localPosition=eye.localPosition+new Vector3(0,.14f,.05f);brow.localRotation=Quaternion.Euler(0,0,18f*s);
                brow.localScale=new Vector3(.36f,.08f,.12f);
                var l=sides[i];
                l.upper=Part(transform,"Upper arm",PrimitiveType.Capsule,Green);
                l.lower=Part(transform,"Forearm",PrimitiveType.Capsule,Palm);
                l.end=Part(transform,"Mitten",PrimitiveType.Sphere,Palm);
                l.end.localScale=new Vector3(.26f,.27f,.29f);
                var thumb=Part(l.end,"Thumb",PrimitiveType.Sphere,Palm);
                thumb.localPosition=new Vector3(-s*.38f,.18f,.21f);thumb.localScale=Vector3.one*.54f;
                l.leg=Part(transform,"Leg",PrimitiveType.Capsule,Dark);
                l.shin=Part(transform,"Shin",PrimitiveType.Capsule,Green);
                l.boot=Part(transform,"Boot",PrimitiveType.Sphere,Dark);
                l.boot.localScale=new Vector3(.34f,.18f,.55f);
            }
            var fx=new GameObject("Swallowed crumbs").AddComponent<ParticleSystem>();
            fx.transform.SetParent(transform,false);
            fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=fx.main;main.playOnAwake=false;main.loop=false;main.startLifetime=new ParticleSystem.MinMaxCurve(.35f,.72f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(2.1f,4.8f);main.startSize=new ParticleSystem.MinMaxCurve(.08f,.24f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.43f,.91f,.45f),new Color(.78f,.36f,1f));
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=.65f;
            var emission=fx.emission;emission.rateOverTime=0;
            var shape=fx.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=64;shape.radius=.24f;
            var size=fx.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
            particles=new Material(Resources.Load<Shader>("KitchenEventParticle"));particles.SetFloat("_Shape",2);
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles;
            crumbs=fx;
        }

        Transform Part(Transform parent,string label,PrimitiveType kind,Color color)
        {
            var go=GameObject.CreatePrimitive(kind);
            go.name=label;
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);
            go.transform.SetParent(parent,false);
            var r=go.GetComponent<Renderer>();r.sharedMaterial=paint;
            var properties=new MaterialPropertyBlock();properties.SetColor("_BaseColor",color);r.SetPropertyBlock(properties);
            return go.transform;
        }

        static void Bone(Transform part,Vector3 a,Vector3 b,float thickness)
        {
            Vector3 axis=b-a;
            part.localPosition=(a+b)*.5f;
            part.localScale=new Vector3(thickness,Mathf.Max(.02f,axis.magnitude*.5f),thickness);
            part.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
        }

        public void Pose(Vector3 bodyBase,float yaw,float stride,float grab,float bite)
        {
            transform.SetPositionAndRotation(bodyBase,Quaternion.Euler(0,yaw,0));
            var forward=transform.forward;
            float front=Mathf.Min(width/Mathf.Max(.001f,Mathf.Abs(forward.x)),depth/Mathf.Max(.001f,Mathf.Abs(forward.z)));
            float side=Mathf.Min(width/Mathf.Max(.001f,Mathf.Abs(forward.z)),depth/Mathf.Max(.001f,Mathf.Abs(forward.x)));
            float chew=Mathf.Sin(bite*Mathf.PI);
            face.localPosition=new Vector3(0,height*.62f,front+.025f);
            face.localScale=new Vector3(1+.15f*chew,1-.42f*chew,1)*Mathf.Clamp(width,.65f,1.2f);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1,beat=s*Mathf.Sin(stride);
                var l=sides[i];
                var hip=new Vector3(s*side*.67f,.11f,.12f);
                var foot=new Vector3(hip.x,-.51f+Mathf.Max(0,beat)*.20f,beat*.28f+.26f);
                var knee=(hip+foot)*.5f+new Vector3(s*.09f,-.02f,.13f);
                Bone(l.leg,hip,knee,.13f);Bone(l.shin,knee,foot,.12f);
                l.boot.localPosition=foot;
                var shoulder=new Vector3(s*side*.98f,height*.55f,0);
                var hand=shoulder+new Vector3(s*.28f,-.42f,-beat*.28f);
                if(grab>=0)
                {
                    var reach=new Vector3(s*.35f,height*.55f,front+.52f);
                    var lift=new Vector3(s*.34f,height*1.10f,front+.22f);
                    hand=Vector3.Lerp(reach,lift,Mathf.SmoothStep(0,1,grab/.48f));
                    hand=Vector3.Lerp(hand,shoulder+new Vector3(s*.31f,.28f,.32f),Mathf.InverseLerp(.62f,1f,grab));
                }
                var elbow=(shoulder+hand)*.5f+new Vector3(s*.24f,-.04f,-.10f);
                if(grab>=0)elbow=new Vector3(s*(side+.22f),Mathf.Lerp(shoulder.y-.10f,hand.y-.05f,.65f),front*.81f);
                Bone(l.upper,shoulder,elbow,.15f);Bone(l.lower,elbow,hand,.14f);
                l.end.localPosition=hand;
            }
        }

        public void Swallow(Vector3 mouth)
        {
            crumbs.transform.SetPositionAndRotation(mouth,Quaternion.LookRotation(Vector3.up,Vector3.forward));
            crumbs.Emit(35);
        }

        void OnDestroy(){if(particles!=null)Destroy(particles);}
    }
}
