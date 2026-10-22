using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble
{
    public class JuiceEffects : MonoBehaviour
    {
        class Droplet { public Transform model; public Vector3 velocity; public Color color; public float age; }
        readonly List<Droplet> droplets=new List<Droplet>();
        readonly Queue<GameObject> stains=new Queue<GameObject>();
        public void Burst(Vector3 point,Vector3 direction,int kind)
        {
            // Blood for the cow; tomato juice, leaf sap and bread crumbs for the other foods.
            Color color=kind==2?new Color(.38f,.012f,.018f):kind==0?new Color(.68f,.025f,.01f):kind==3?new Color(.21f,.39f,.035f):new Color(.67f,.36f,.11f);
            for(int i=0;i<20;i++)
            {
                if(droplets.Count>=180){Destroy(droplets[0].model.gameObject);droplets.RemoveAt(0);}
                float size=Random.Range(.018f,.065f);
                var model=FoodModels.Part(transform,"Ballistic droplet",PrimitiveType.Sphere,point,Vector3.one*size,color).transform;
                droplets.Add(new Droplet{model=model,color=color,velocity=direction*Random.Range(.8f,3.8f)+Random.insideUnitSphere*2.5f+Vector3.up*Random.Range(.8f,2.5f)});
            }
        }
        void Update()
        {
            for(int i=droplets.Count-1;i>=0;i--)
            {
                var d=droplets[i];d.age+=Time.deltaTime;d.velocity+=Vector3.down*12*Time.deltaTime;
                Vector3 step=d.velocity*Time.deltaTime;
                if(Physics.Raycast(d.model.position,step.normalized,out var hit,step.magnitude+.02f) && !(hit.collider is CharacterController))
                {
                    Splat(hit.point,hit.normal,d.color);Destroy(d.model.gameObject);droplets.RemoveAt(i);continue;
                }
                d.model.position+=step;if(step.sqrMagnitude>.0001f)d.model.rotation=Quaternion.LookRotation(step);
                var scale=d.model.localScale;scale.z=Mathf.Clamp(d.velocity.magnitude*.018f,.025f,.14f);d.model.localScale=scale;
                if(d.age>2.5f){Destroy(d.model.gameObject);droplets.RemoveAt(i);}
            }
        }
        void Splat(Vector3 p,Vector3 normal,Color c)
        {
            var root=FoodModels.Group(transform,"Impact splatter",p+normal*.008f);root.rotation=Quaternion.FromToRotation(Vector3.up,normal);
            for(int j=0;j<5;j++)
            {
                float radius=j==0?Random.Range(.07f,.16f):Random.Range(.015f,.04f);Vector2 offset=j==0?Vector2.zero:Random.insideUnitCircle*.17f;
                FoodModels.Part(root,"Wet stain",PrimitiveType.Sphere,new Vector3(offset.x,0,offset.y),new Vector3(radius,.006f,radius*Random.Range(.6f,1.4f)),c);
            }
            stains.Enqueue(root.gameObject);Destroy(root.gameObject,22);
            while(stains.Count>75){var old=stains.Dequeue();if(old!=null)Destroy(old);}
        }
    }
}
