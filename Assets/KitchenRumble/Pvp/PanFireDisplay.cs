using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Pvp
{
    public sealed class PanFireDisplay : MonoBehaviour
    {
        sealed class Plume
        {
            public Transform ball, square;
            public ParticleSystem tail, flames;
            public int serial;
        }
        readonly ParticleSystem[] coats = new ParticleSystem[4];
        Plume[] plumes = new Plume[0];
        Material bed, magma, flame;
        void Awake()
        {
            var heat = Resources.Load<Shader>("KitchenFireTile");
            bed = new Material(heat);
            magma = new Material(heat); magma.SetFloat("_Molten",1);
            flame = new Material(Resources.Load<Shader>("KitchenEventParticle"));
            flame.SetFloat("_Shape",1);
        }

        public void Present(PvpGame.FireFrame state, ThirdPersonController[] actors, double now)
        {
            var cells = state.cells;
            int count = cells.Length + state.incoming.Length;
            if (count > plumes.Length) System.Array.Resize(ref plumes,count);
            for (int i=0; i<plumes.Length; i++)
            {
                var c = i < cells.Length ? cells[i] : i < count ? state.incoming[i-cells.Length] : default;
                var p = plumes[i];
                if (c.serial == 0 || now < c.launch || now >= c.expires)
                {
                    if (p != null){Active(p.ball,false); Active(p.square,false);}
                    continue;
                }
                if (p == null)
                {
                    p = plumes[i] = new Plume();
                    p.ball = Shape("Airborne fireball", PrimitiveType.Sphere, magma);
                    p.square = new GameObject("Burning patch").transform;
                    p.square.SetParent(transform,false);
                    p.square.gameObject.SetActive(false);
                    float tileWidth = PvpGame.FirePatchWidth*.5f;
                    for (int z=0; z<2; z++)
                    for (int x=0; x<2; x++)
                    {
                        var tile = Shape("Burning checker tile", PrimitiveType.Quad, bed);
                        tile.SetParent(p.square,false);
                        tile.localRotation = Quaternion.Euler(90,0,0);
                        tile.localScale = Vector3.one * (tileWidth*.99f);
                        tile.localPosition = new Vector3(x-.5f,0,z-.5f)*tileWidth;
                        tile.gameObject.SetActive(true);
                    }
                    p.tail = Flames(p.ball, .18f, .48f, 38, false);
                    var tailMain = p.tail.main;
                    tailMain.startLifetime = new ParticleSystem.MinMaxCurve(.12f,.22f);
                    var tailEmission = p.tail.emission;
                    tailEmission.rateOverDistance = 9f;
                    p.flames = Flames(p.square, .45f, .46f, 67, true);
                }
                if (p.serial != c.serial)
                {
                    p.flames.Clear(true);
                    p.tail.Clear(true);
                    p.serial = c.serial;
                }
                bool inFlight = now < c.lands;
                if (inFlight)
                {
                    float u = Mathf.Clamp01((float)((now-c.launch)/(c.lands-c.launch)));
                    // A bright core and a world-space trail trace the high arc from the skillet.
                    var pos = Vector3.Lerp(c.source,c.center+Vector3.up*.12f,u);
                    pos.y += 4f*u*(1f-u)*Mathf.Clamp(1.1f+Vector3.Distance(c.source,c.center)*.16f,1.3f,3.5f);
                    p.ball.position = pos;
                    p.ball.localScale = Vector3.one*(.37f+.055f*Mathf.Sin(8*u+c.serial));
                }
                else p.square.position = c.center;
                Active(p.ball,inFlight);
                Active(p.square,!inFlight);
            }
            for (int i=0; i<actors.Length; i++)
            {
                bool burn = state.douse[i]>=0 && actors[i]!=null;
                if (burn && coats[i]==null)
                {
                    var collar = new GameObject("Fire on "+actors[i].name).transform;
                    collar.SetParent(transform,false);
                    coats[i]=Flames(collar,.28f,.52f,25,false);
                    // Keep the emitter upright even when its owner rolls over.
                }
                if (coats[i]==null) continue;
                var holder=coats[i].transform.parent;
                if(burn) holder.position=actors[i].GetComponent<BoxCollider>().bounds.center;
                Active(holder,burn);
            }
        }

        Transform Shape(string name, PrimitiveType type, Material material)
        {
            var go=GameObject.CreatePrimitive(type);
            go.name=name;
            var col=go.GetComponent<Collider>();
            col.enabled=false; Destroy(col);
            go.transform.SetParent(transform,false);
            var r=go.GetComponent<Renderer>();
            r.sharedMaterial=material; r.shadowCastingMode=ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        ParticleSystem Flames(Transform anchor, float radius, float size, int rate, bool box)
        {
            var emitter = new GameObject("Flames").transform;
            emitter.SetParent(anchor,false);
            emitter.rotation=Quaternion.identity;
            var ps=emitter.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=true;main.loop=true;main.scalingMode=ParticleSystemScalingMode.Shape;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0;main.maxParticles=48;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.35f,.62f);
            main.startSize=new ParticleSystem.MinMaxCurve(size*.53f,size);
            var shape=ps.shape;shape.shapeType=box?ParticleSystemShapeType.Box:ParticleSystemShapeType.Sphere;
            shape.radius=radius;shape.scale=box?new Vector3(PvpGame.FirePatchWidth-.1f,.04f,PvpGame.FirePatchWidth-.1f):Vector3.one;
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.y=1.18f;velocity.x=0;velocity.z=0;
            var grad=new Gradient();
            grad.SetKeys(new[]{new GradientColorKey(new Color(1,.91f,.35f),0),new GradientColorKey(new Color(1,.42f,.045f),.42f),new GradientColorKey(new Color(.91f,.13f,.025f),1)},
                new[]{new GradientAlphaKey(.95f,0),new GradientAlphaKey(.90f,.58f),new GradientAlphaKey(0,1)});
            var color=ps.colorOverLifetime;color.enabled=true;color.color=grad;
            var life=ps.sizeOverLifetime;life.enabled=true;life.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,1,1,.35f));
            var emission=ps.emission;emission.rateOverTime=rate;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=flame;renderer.shadowCastingMode=ShadowCastingMode.Off;
            if(anchor.gameObject.activeInHierarchy)ps.Play();
            return ps;
        }

        static void Active(Transform t, bool enabled)
        {
            if(t.gameObject.activeSelf!=enabled)t.gameObject.SetActive(enabled);
        }
        void OnDestroy(){if(bed!=null)Destroy(bed);if(magma!=null)Destroy(magma);if(flame!=null)Destroy(flame);}
    }
}
