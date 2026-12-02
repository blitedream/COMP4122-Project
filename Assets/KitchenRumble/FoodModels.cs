using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble
{
    // Small procedural meshes give each ingredient a distinct silhouette without external assets.
    public static class FoodModels
    {
        public static Material Template;
        public static Material Outline;
        public static void ResetMaterials(){materials.Clear();}
        static void AddOutline(GameObject source)
        {
            if(Outline==null)return;
            var line=new GameObject("Ink outline");line.transform.SetParent(source.transform,false);
            line.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            var renderer=line.AddComponent<MeshRenderer>();renderer.sharedMaterial=Outline;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        public static readonly string[] Names = { "TOMATO", "BUN", "COW", "LETTUCE" };
        public static readonly Color[] Colours = { new Color(.91f,.115f,.07f), new Color(.83f,.43f,.13f), new Color(.96f,.91f,.79f), new Color(.23f,.59f,.08f) };
        static readonly Color Ink = new Color(.10f,.075f,.065f), Cream = new Color(1,.91f,.69f);
        static Material Mat(Color c)
        {
            if(materials.TryGetValue(c,out var m) && m != null)return m;
            if(Template != null) m = new Material(Template);
            else { var shader = Shader.Find("Universal Render Pipeline/Lit"); if (shader == null) return null; m = new Material(shader); }
            m.color=c;m.SetFloat("_Smoothness",.28f);materials[c]=m;return m;
        }
        public static GameObject Part(Transform parent,string name,PrimitiveType shape,Vector3 pos,Vector3 scale,Color colour,bool solid=false)
        {
            var g=GameObject.CreatePrimitive(shape);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=scale;
            g.GetComponent<Renderer>().sharedMaterial=Mat(colour);
            if(scale.x>.07f&&scale.y>.07f&&scale.z>.07f&&scale.magnitude<8)AddOutline(g);
            if(!solid){g.GetComponent<Collider>().enabled=false;Object.Destroy(g.GetComponent<Collider>());}
            return g;
        }
        public static Transform Group(Transform parent,string name,Vector3 position)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=position;return t;
        }
        static GameObject MeshPart(Transform parent,string name,Vector3 pos,Vector3 scale,List<Vector3> vertices,List<int> triangles,Color color)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=scale;
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=Mat(color);
            if(name!="Curled leaf")AddOutline(g);return g;
        }
        // Profile is (radius, height); double sided triangles are unnecessary for closed lathed food.
        public static GameObject Lathe(Transform parent,string name,Vector3 position,Vector3 scale,Vector2[] profile,Color color,float lobes=0)
        {
            const int sides=48;var v=new List<Vector3>();var t=new List<int>();
            for(int row=0;row<profile.Length;row++)for(int j=0;j<=sides;j++)
            {float a=j*2*Mathf.PI/sides;float radius=profile[row].x*(1+lobes*Mathf.Cos(a*5));v.Add(new Vector3(Mathf.Cos(a)*radius,profile[row].y,Mathf.Sin(a)*radius));}
            for(int row=0;row<profile.Length-1;row++)for(int j=0;j<sides;j++)
            {int a=row*(sides+1)+j,b=a+sides+1;t.Add(a);t.Add(b);t.Add(a+1);t.Add(a+1);t.Add(b);t.Add(b+1);}
            return MeshPart(parent,name,position,scale,v,t,color);
        }
        public static GameObject Leaf(Transform parent,Vector3 position,Vector3 scale,Color color,float curl=0)
        {
            const int rows=16,cols=12;var v=new List<Vector3>();var t=new List<int>();
            for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++)
            {
                float u=x/(float)cols*2-1,h=y/(float)rows;
                float width=Mathf.Sin(h*Mathf.PI)*(.47f+.07f*Mathf.Sin(h*23));
                v.Add(new Vector3(u*width,h,.13f*u*u+.04f*Mathf.Sin(u*17+h*29)*Mathf.Abs(u)+curl*h*h));
            }
            for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
            {int a=y*(cols+1)+x,b=a+cols+1;t.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
            var leaf=MeshPart(parent,"Curled leaf",position,scale,v,t,color);
            leaf.GetComponent<Renderer>().sharedMaterial.SetFloat("_Cull",0);
            return leaf;
        }
        public static Transform Make(Transform parent,int kind,bool character)
        {
            var root=Group(parent,Names[kind]+(character?" chef":" ingredient"),Vector3.zero);
            Color c=Colours[kind];
            if(kind==0)
            {
                Lathe(root,"Lobed tomato",Vector3.zero,Vector3.one,new[]{new Vector2(0,-.46f),new Vector2(.32f,-.44f),new Vector2(.52f,-.3f),new Vector2(.61f,-.05f),new Vector2(.58f,.2f),new Vector2(.43f,.39f),new Vector2(.17f,.41f),new Vector2(0,.36f)},c,.045f);
                for(int i=0;i<6;i++){var leaf=Leaf(root,new Vector3(0,.4f,0),new Vector3(.24f,.47f,.8f),new Color(.13f,.36f,.045f),.15f);leaf.transform.localRotation=Quaternion.Euler(80,i*60,0);}
                var stem=Part(root,"Curved stalk",PrimitiveType.Capsule,new Vector3(.02f,.52f,0),new Vector3(.08f,.12f,.08f),new Color(.19f,.32f,.05f));stem.transform.localRotation=Quaternion.Euler(0,0,-18);
            }
            if(kind==1)
            {
                Lathe(root,"Golden domed upper bun",new Vector3(0,.03f,0),Vector3.one,new[]{new Vector2(0,0),new Vector2(.56f,0),new Vector2(.62f,.07f),new Vector2(.59f,.2f),new Vector2(.48f,.36f),new Vector2(.28f,.45f),new Vector2(0,.48f)},c);
                Lathe(root,"Soft cut bread seam",Vector3.zero,Vector3.one,new[]{new Vector2(0,-.045f),new Vector2(.58f,-.045f),new Vector2(.59f,.025f),new Vector2(0,.025f)},Cream);
                Lathe(root,"Lower bun",Vector3.zero,Vector3.one,new[]{new Vector2(0,-.28f),new Vector2(.44f,-.28f),new Vector2(.59f,-.19f),new Vector2(.6f,-.06f),new Vector2(0,-.06f)},new Color(.75f,.34f,.085f));
                for(int i=0;i<30;i++){float a=i*2.399f,r=.5f*Mathf.Sqrt((i+.5f)/30f);float y=.51f-.3f*Mathf.Pow(r/.6f,2);var seed=Part(root,"Sesame seed",PrimitiveType.Sphere,new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r),new Vector3(.025f,.015f,.065f),Cream);seed.transform.localRotation=Quaternion.Euler(0,i*41,0);}
            }
            if(kind==2 && !character)
            {
                Lathe(root,"Raw beef",Vector3.zero,new Vector3(1,.9f,.8f),new[]{new Vector2(0,-.13f),new Vector2(.42f,-.13f),new Vector2(.51f,-.05f),new Vector2(.48f,.12f),new Vector2(0,.15f)},new Color(.64f,.19f,.18f),.055f);
                for(int i=0;i<5;i++){var fat=Part(root,"Marbling",PrimitiveType.Capsule,new Vector3(-.28f+i*.14f,.14f,0),new Vector3(.025f,.19f,.018f),new Color(.95f,.61f,.52f));fat.transform.localRotation=Quaternion.Euler(90,0,i*13-25);}
            }
            if(kind==2 && character)
            {
                Part(root,"Pear shaped cow",PrimitiveType.Sphere,new Vector3(0,-.05f,0),new Vector3(.95f,1.05f,.8f),c);
                Part(root,"Cow head",PrimitiveType.Sphere,new Vector3(0,.3f,.12f),new Vector3(1.07f,.85f,.85f),c);
                Part(root,"Soft pink muzzle",PrimitiveType.Sphere,new Vector3(0,.07f,.54f),new Vector3(.72f,.36f,.3f),new Color(.94f,.55f,.49f));
                // Thin patches hug the skin rather than protruding like extra spheres.
                var patch=Part(root,"Eye patch",PrimitiveType.Sphere,new Vector3(-.25f,.39f,.46f),new Vector3(.34f,.36f,.055f),Ink);patch.transform.localRotation=Quaternion.Euler(0,-20,-18);
                for(int side=-1;side<=1;side+=2)
                {
                    var ear=Part(root,"Ear",PrimitiveType.Sphere,new Vector3(side*.59f,.48f,.03f),new Vector3(.38f,.15f,.23f),c);ear.transform.localRotation=Quaternion.Euler(0,0,side*20);
                    Part(root,"Ear lining",PrimitiveType.Sphere,new Vector3(side*.59f,.5f,.09f),new Vector3(.24f,.08f,.13f),new Color(.85f,.47f,.41f));
                    Lathe(root,"Tapered horn",new Vector3(side*.34f,.58f,.02f),Vector3.one,new[]{new Vector2(0,0),new Vector2(.08f,.015f),new Vector2(.065f,.13f),new Vector2(.025f,.25f),new Vector2(0,.28f)},new Color(.87f,.7f,.39f));
                    Part(root,"Nostril",PrimitiveType.Sphere,new Vector3(side*.17f,.09f,.684f),new Vector3(.085f,.055f,.018f),new Color(.41f,.2f,.17f));
                    var flank=Part(root,"Flat flank marking",PrimitiveType.Sphere,new Vector3(side*.405f,-.1f,-.04f),new Vector3(.055f,.35f,.31f),Ink);flank.transform.localRotation=Quaternion.Euler(0,0,side*-13);
                }
                var tail=Part(root,"Tail",PrimitiveType.Capsule,new Vector3(.18f,-.25f,-.49f),new Vector3(.055f,.24f,.055f),c);tail.transform.localRotation=Quaternion.Euler(-35,0,-15);
                Part(root,"Tail tuft",PrimitiveType.Sphere,new Vector3(.24f,-.45f,-.62f),new Vector3(.11f,.18f,.1f),Ink);
            }
            if(kind==3)
            {
                Part(root,"Lettuce heart",PrimitiveType.Sphere,new Vector3(0,.03f,0),new Vector3(.83f,.9f,.72f),new Color(.55f,.77f,.17f));
                for(int ring=0;ring<2;ring++)for(int i=0;i<8;i++)
                {
                    float a=(i*45+ring*22.5f)*Mathf.Deg2Rad;
                    var leaf=Leaf(root,new Vector3(Mathf.Sin(a)*.12f,-.43f,Mathf.Cos(a)*.12f),new Vector3(ring==0?.94f:.69f,ring==0?1.08f:1.0f,1),Color.Lerp(c,new Color(.62f,.82f,.2f),ring*.55f+(i%3)*.07f),.38f);
                    leaf.transform.localRotation=Quaternion.Euler(ring==0?20:4,i*45+ring*22.5f,0);
                }
            }
            if(character)
            {
                float eyeY=kind==2?.35f:.13f,eyeZ=kind==2?.53f:kind==3?.51f:.57f;
                for(int side=-1;side<=1;side+=2)
                {
                    Part(root,"Eye",PrimitiveType.Sphere,new Vector3(side*.18f,eyeY,eyeZ),new Vector3(.14f,.18f,.065f),Ink);
                    Part(root,"Eye glint",PrimitiveType.Sphere,new Vector3(side*.18f-.022f,eyeY+.035f,eyeZ+.034f),new Vector3(.035f,.04f,.018f),Color.white);
                    if(kind!=2)Part(root,"Cheek",PrimitiveType.Sphere,new Vector3(side*.34f,eyeY-.14f,eyeZ-.03f),new Vector3(.16f,.075f,.025f),kind==0?new Color(1,.4f,.25f):new Color(.95f,.49f,.32f));
                    var arm=Group(root,side<0?"Arm L":"Arm R",new Vector3(side*.53f,-.15f,0));
                    var sleeve=Part(arm,"Sleeve",PrimitiveType.Capsule,new Vector3(side*.06f,-.11f,0),new Vector3(.17f,.17f,.17f),Cream);sleeve.transform.localRotation=Quaternion.Euler(0,0,side*20);
                    Part(arm,"Mitten",PrimitiveType.Sphere,new Vector3(side*.12f,-.32f,.06f),new Vector3(.21f,.23f,.2f),new Color(1,.97f,.88f));
                    Part(arm,"Thumb",PrimitiveType.Sphere,new Vector3(side*.04f,-.29f,.15f),new Vector3(.1f,.12f,.11f),new Color(1,.97f,.88f));
                    var leg=Group(root,side<0?"Leg L":"Leg R",new Vector3(side*.24f,-.4f,0));
                    Part(leg,"Trouser",PrimitiveType.Capsule,new Vector3(0,-.2f,0),new Vector3(.19f,.21f,.19f),new Color(.18f,.25f,.25f));
                    Part(leg,"Boot",PrimitiveType.Sphere,new Vector3(0,-.48f,.09f),new Vector3(.29f,.25f,.4f),new Color(.19f,.12f,.08f));
                    Part(leg,"Sole",PrimitiveType.Cube,new Vector3(0,-.575f,.09f),new Vector3(.25f,.045f,.33f),new Color(.1f,.07f,.05f));
                }
                if(kind!=2)
                {
                    var smile=Part(root,"Smile",PrimitiveType.Sphere,new Vector3(0,-.11f,eyeZ+.015f),new Vector3(.14f,.065f,.025f),Ink);
                    Part(root,"Smile highlight",PrimitiveType.Sphere,new Vector3(0,-.095f,eyeZ+.029f),new Vector3(.1f,.025f,.015f),Cream);
                }
                // Small apron and pocket tie the four characters into one kitchen cast.
                Part(root,"Apron bib",PrimitiveType.Sphere,new Vector3(0,-.29f,.42f),new Vector3(.44f,.3f,.07f),Cream);
                Part(root,"Apron pocket",PrimitiveType.Cube,new Vector3(0,-.32f,.46f),new Vector3(.2f,.11f,.02f),new Color(.29f,.42f,.38f));
            }
            return root;
        }
        public static Transform Prepared(Transform parent,int kind,int cuts)
        {
            var root=Group(parent,"Prepared "+Names[kind],Vector3.zero);
            int count=Mathf.Clamp(cuts+1,2,4);
            if(kind==0)
            {
                for(int i=0;i<count;i++)
                {
                    Vector3 p=new Vector3((i-(count-1)*.5f)*.25f,.04f,i%2*.08f);
                    Part(root,"Tomato slice",PrimitiveType.Cylinder,p,new Vector3(.48f,.04f,.48f),Colours[0]);
                    Part(root,"Juicy center",PrimitiveType.Cylinder,p+Vector3.up*.042f,new Vector3(.37f,.005f,.37f),new Color(1,.43f,.23f));
                    for(int j=0;j<5;j++){float a=j*1.256f;Part(root,"Seed",PrimitiveType.Sphere,p+new Vector3(Mathf.Cos(a)*.13f,.05f,Mathf.Sin(a)*.13f),new Vector3(.025f,.015f,.05f),Cream);}
                }
            }
            else if(kind==1)
            {
                for(int side=-1;side<=1;side+=2)
                {Part(root,"Cut bun half",PrimitiveType.Sphere,new Vector3(side*.24f,.07f,0),new Vector3(.43f,.15f,.48f),Colours[1]);Part(root,"Bread crumb",PrimitiveType.Cylinder,new Vector3(side*.24f,.13f,0),new Vector3(.36f,.01f,.4f),Cream);}
            }
            else if(kind==2)
            {
                for(int i=0;i<count*3;i++)Part(root,"Chopped beef",PrimitiveType.Cube,new Vector3((i%4-1.5f)*.14f,.05f,(i/4-1)*.13f),new Vector3(.12f,.1f,.11f),new Color(.64f+(i%2)*.08f,.22f,.19f));
            }
            else
            {
                for(int i=0;i<count*2;i++){var leaf=Leaf(root,new Vector3((i%4-1.5f)*.14f,.02f,(i/4-1)*.15f),new Vector3(.25f,.35f,.3f),Color.Lerp(Colours[3],Cream,.15f*(i%3)),.2f);leaf.transform.localRotation=Quaternion.Euler(85,i*39,0);}
            }
            return root;
        }
        public static void Animate(Transform model,float phase,float speed)
        {
            foreach(string limb in new[]{"Arm L","Arm R","Leg L","Leg R"})
            {var t=model.Find(limb);if(t!=null)t.localRotation=Quaternion.Euler(Mathf.Sin(phase+(limb.EndsWith("L")?0:Mathf.PI))*(limb.StartsWith("Arm")?-18:24)*speed,0,0);}
        }
    }
}
