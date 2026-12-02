using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Pvp
{
    public sealed class KitchenHazardArt : MonoBehaviour
    {
        enum Sprite { Mist, Flame, Spark, Ring }
        readonly Dictionary<Sprite,Material> sprites = new Dictionary<Sprite,Material>();
        readonly List<GameObject> frostShells = new List<GameObject>();
        Material surface;
        Transform movingPan, flameRoot, eyes;
        Mesh floorMesh;

        public void Build(KitchenEventKind kind, Bounds floor, Vector3 edge, Vector3 puddle, float radius,
            Transform pan, Vector3 panFallback, Bounds bin, Transform fridge, ThirdPersonController[] motors)
        {
            switch (kind)
            {
                case KitchenEventKind.Flood:
                    Vector3 flow = Vector3.ProjectOnPlane(puddle-edge, Vector3.up).normalized;
                    FloorCoat(floor, true, puddle, radius, flow);
                    var drops = Particles("Water spilling over sink", edge, Sprite.Spark, new Color(.28f,.85f,1), Color.white,
                        .48f, .10f, .25f, 66, .44f, flow*2.3f + Vector3.down*.3f);
                    var rain = drops.main;
                    rain.gravityModifier = .7f;
                    Particles("Splash at the floor", puddle+Vector3.up*.04f, Sprite.Mist,
                        new Color(.72f,.96f,1,.7f),Color.white,.53f,.13f,.37f,25,.49f,Vector3.up*.85f);
                    break;
                case KitchenEventKind.PanFire:
                    movingPan = pan;
                    flameRoot = Child("Flare above skillet",pan != null ? pan.position : panFallback);
                    flameRoot.position += Vector3.up*.26f;
                    var flash = Particles("Initial flare",flameRoot.position, Sprite.Ring,new Color(1,.84f,.24f),new Color(1,.36f,.06f),
                        .48f,.6f,3.2f,0,.02f,Vector3.up*.6f);
                    var flashMain=flash.main;
                    flashMain.loop=false;
                    var emission=flash.emission;
                    emission.SetBursts(new[]{new ParticleSystem.Burst(0f,1)});
                    AddFire("Outer flames",Sprite.Flame,new Color(1,.24f,.035f), new Color(1,.12f,.015f,.8f),.78f,.7f,1.0f,31,.64f,1.48f);
                    AddFire("Golden core",Sprite.Flame,new Color(1,1,.56f),new Color(1,.66f,.04f),.45f,.39f,.61f,28,.38f,1.35f);
                    AddFire("Rising cinders",Sprite.Spark,new Color(1,.85f,.2f),new Color(1,.30f,.035f),1.35f,.06f,.12f,10,.55f,1.8f);
                    break;
                case KitchenEventKind.HauntedBin:
                    Vector3 mouth = new Vector3(bin.center.x,bin.max.y+.12f,bin.center.z);
                    var wisps = Particles("Spirits circling the bin",mouth,Sprite.Flame,new Color(.41f,.12f,.76f),new Color(.90f,.41f,1),
                        1.5f,.32f,.56f,17,.68f,Vector3.up*.37f);
                    var spiral = wisps.velocityOverLifetime;
                    spiral.orbitalY = 1.4f;
                    eyes = Child("Possessed bin eyes",mouth+Vector3.up*.18f);
                    for (int side=-1;side<=1;side+=2)
                    {
                        var eye=Particles("Glowing eye",eyes.position,Sprite.Spark,new Color(1,.93f,.48f),new Color(1,.85f,.20f),
                            .40f,.21f,.23f,9,0,Vector3.zero);
                        eye.transform.SetParent(eyes,false);
                        eye.transform.localPosition=new Vector3(side*.17f,0,.16f);
                        var main=eye.main;
                        main.simulationSpace=ParticleSystemSimulationSpace.Local;
                        main.startRotation=side*.35f;
                    }
                    break;
                case KitchenEventKind.Ice:
                    FloorCoat(floor,false,Vector3.zero,0,Vector3.zero);
                    if (fridge != null)
                    {
                        Bounds box = new Bounds(fridge.position,Vector3.zero);
                        foreach (var part in fridge.GetComponentsInChildren<MeshFilter>())
                        {
                            if(part.sharedMesh==null || !part.TryGetComponent<MeshRenderer>(out var source)) continue;
                            box.Encapsulate(source.bounds);
                            var glaze=new GameObject("Rime on "+part.name,typeof(MeshFilter),typeof(MeshRenderer));
                            glaze.transform.SetParent(part.transform,false);
                            glaze.GetComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                            var renderer=glaze.GetComponent<MeshRenderer>();
                            var materials=new Material[part.sharedMesh.subMeshCount];
                            for(int i=0;i<materials.Length;i++) materials[i]=surface;
                            renderer.sharedMaterials=materials;
                            renderer.shadowCastingMode=ShadowCastingMode.Off;
                            frostShells.Add(glaze);
                        }
                        Vector3 intoRoom=Vector3.ProjectOnPlane(floor.center-box.center,Vector3.up).normalized;
                        Vector3 cold=box.ClosestPoint(box.center+intoRoom*5f)+intoRoom*.2f;
                        cold.y=box.min.y+.55f;
                        Particles("Cold air from fridge",cold,Sprite.Mist,new Color(.73f,.94f,1,.73f),Color.white,
                            1.65f,.28f,.65f,20,.47f,intoRoom*.7f);
                    }
                    break;
                case KitchenEventKind.LowGravity:
                    foreach(var motor in motors)
                    {
                        if (motor==null) continue;
                        var motes=Particles("Floating motes",motor.transform.position,Sprite.Ring,
                            new Color(.62f,1,.92f),new Color(.55f,.82f,1,.75f),1.7f,.09f,.21f,7,.55f,Vector3.up*.86f);
                        // Attach only the emitter. Released rings drift freely in world space.
                        motes.transform.SetParent(motor.transform,true);
                        frostShells.Add(motes.gameObject);
                    }
                    break;
            }
            foreach(var system in GetComponentsInChildren<ParticleSystem>()) system.Play(false);
            foreach(var item in frostShells) if(item.TryGetComponent<ParticleSystem>(out var system)) system.Play(false);
        }

        void AddFire(string name,Sprite shape,Color start,Color end,float life,float min,float max,float rate,float radius,float lift)
        {
            var ps=Particles(name,flameRoot.position,shape,start,end,life,min,max,rate,radius,Vector3.up*lift);
            ps.transform.SetParent(flameRoot,true);
        }

        Transform Child(string label,Vector3 position)
        {
            var item=new GameObject(label).transform;
            item.SetParent(transform,false);
            item.position=position;
            return item;
        }

        void FloorCoat(Bounds floor,bool water,Vector3 center,float radius,Vector3 direction)
        {
            surface=new Material(Resources.Load<Shader>("KitchenEventSurface"));
            surface.SetFloat("_Water",water?1:0);
            surface.SetVector("_Origin",new Vector4(center.x,center.y,center.z,radius));
            surface.SetVector("_Flow",direction);
            var deck=Child(water?"Spreading puddle":"Frosted floor",new Vector3(floor.center.x,floor.max.y+.018f,floor.center.z));
            float x=floor.extents.x, z=floor.extents.z;
            floorMesh=new Mesh{name="Floor glaze",vertices=new[]{new Vector3(-x,0,-z),new Vector3(-x,0,z),new Vector3(x,0,z),new Vector3(x,0,-z)},
                normals=new[]{Vector3.up,Vector3.up,Vector3.up,Vector3.up},triangles=new[]{0,1,2,0,2,3}};
            deck.gameObject.AddComponent<MeshFilter>().sharedMesh=floorMesh;
            var renderer=deck.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=surface;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        ParticleSystem Particles(string label,Vector3 pos,Sprite sprite,Color start,Color end,float lifetime,float minSize,float maxSize,
            float rate,float radius,Vector3 velocity)
        {
            var t=Child(label,pos);
            var ps=t.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0;
            main.startLifetime=lifetime;
            main.startSize=new ParticleSystem.MinMaxCurve(minSize,maxSize);
            main.maxParticles=Mathf.Max(12,Mathf.CeilToInt(rate*lifetime)+5);
            var emit=ps.emission; emit.rateOverTime=rate;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Circle;shape.rotation=new Vector3(90,0,0);shape.radius=radius;
            var drift=ps.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;
            drift.x=velocity.x;drift.y=velocity.y;drift.z=velocity.z;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(start,0),new GradientColorKey(end,1)},
                new[]{new GradientAlphaKey(start.a,0),new GradientAlphaKey(end.a*.86f,.57f),new GradientAlphaKey(0,1)});
            var color=ps.colorOverLifetime;color.enabled=true;color.color=gradient;
            if (sprite==Sprite.Ring && rate==0)
            {
                main.startSize=maxSize;
                var size=ps.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.15f,1,1));
            }
            if(!sprites.TryGetValue(sprite,out var mat))
            {
                mat=new Material(Resources.Load<Shader>("KitchenEventParticle"));
                mat.SetFloat("_Shape",(int)sprite);sprites.Add(sprite,mat);
            }
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
            return ps;
        }

        void LateUpdate()
        {
            if(movingPan!=null && flameRoot!=null) flameRoot.position=movingPan.position+Vector3.up*.26f;
            if(eyes!=null && Camera.main!=null)
            {
                var look=Vector3.ProjectOnPlane(Camera.main.transform.position-eyes.position,Vector3.up);
                if(look.sqrMagnitude>.001f) eyes.rotation=Quaternion.LookRotation(look);
            }
        }

        void OnDisable() { foreach(var go in frostShells) if(go!=null) go.SetActive(false); }

        void OnDestroy()
        {
            foreach(var go in frostShells) if(go!=null) Destroy(go);
            foreach(var mat in sprites.Values) Destroy(mat);
            if(surface!=null) Destroy(surface);
            if(floorMesh!=null) Destroy(floorMesh);
        }
    }
}
