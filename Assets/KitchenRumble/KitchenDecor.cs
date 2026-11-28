using UnityEngine;
namespace KitchenRumble
{
 public static class KitchenDecor
 {
  static readonly Color Steel=new Color(.66f,.76f,.79f), Edge=new Color(.86f,.92f,.91f), Dark=new Color(.13f,.21f,.25f), Tile=new Color(.92f,.93f,.85f), Wood=new Color(.73f,.44f,.19f), Accent=new Color(.9f,.35f,.12f);
  static GameObject Box(Transform p,string n,Vector3 v,Vector3 s,Color c,bool solid=false)=>FoodModels.Part(p,n,PrimitiveType.Cube,v,s,c,solid);
  static void Rod(Transform p,string n,Vector3 a,Vector3 b,float radius,Color c)
  {var rod=FoodModels.Part(p,n,PrimitiveType.Cylinder,(a+b)*.5f,new Vector3(radius*2,Vector3.Distance(a,b)*.5f,radius*2),c);rod.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);}
  public static void Label(Transform parent,string value,Vector3 p,float size,Color color)
  {var label=new GameObject(value).AddComponent<TextMesh>();label.transform.SetParent(parent,false);label.transform.localPosition=p;label.text=value;label.fontSize=64;label.characterSize=size;label.anchor=TextAnchor.MiddleCenter;label.color=color;}
  static void Obstacle(Transform parent,string name,Vector3 center,Vector3 size)
  {var block=FoodModels.Group(parent,name,center);block.gameObject.AddComponent<BoxCollider>().size=size;}
  static void Table(Transform parent,Vector3 center,float width,float length)
  {
   var t=FoodModels.Group(parent,"Stainless prep table",center);
   Obstacle(t,"Table collision",new Vector3(0,.55f,0),new Vector3(width,1.1f,length));
   Box(t,"Rolled steel worktop",new Vector3(0,1.04f,0),new Vector3(width,.1f,length),Edge);
   Box(t,"Worktop front edge",new Vector3(0,.97f,-length*.5f),new Vector3(width,.045f,.045f),Dark);
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
   {
    Vector3 foot=new Vector3(x*(width*.5f-.12f),0,z*(length*.5f-.14f));
    Rod(t,"Tubular steel leg",foot+Vector3.up*.08f,foot+Vector3.up*1.01f,.045f,Steel);
    FoodModels.Part(t,"Adjustable foot",PrimitiveType.Cylinder,foot+Vector3.up*.055f,new Vector3(.11f,.055f,.11f),Dark);
    for(int j=0;j<2;j++)FoodModels.Part(t,"Leg collar",PrimitiveType.Cylinder,foot+Vector3.up*(.28f+j*.38f),new Vector3(.104f,.025f,.104f),Edge);
   }
   Box(t,"Lower shelf",new Vector3(0,.3f,0),new Vector3(width-.14f,.045f,length-.22f),Steel);
   Box(t,"Shelf rolled lip",new Vector3(0,.34f,-length*.5f+.11f),new Vector3(width-.14f,.07f,.03f),Edge);
   for(int i=-1;i<=1;i++)
   {
    Box(t,"Stacked ingredient crate",new Vector3(0,.48f,i*length*.28f),new Vector3(width*.65f,.29f,.65f),i==0?new Color(.58f,.7f,.52f):new Color(.85f,.67f,.37f));
    Box(t,"Crate handle",new Vector3(0,.5f,i*length*.28f-.33f),new Vector3(.25f,.055f,.015f),Dark);
   }
   for(int j=0;j<2;j++)
   {
    float z=(j==0?-1:1)*length*.28f;
    Box(t,"Cutting board",new Vector3(0,1.11f,z),new Vector3(width*.6f,.05f,.8f),Wood);
    for(int i=0;i<3;i++)FoodModels.Part(t,"Ingredient bowl",PrimitiveType.Sphere,new Vector3(width*.27f,1.2f,z-.28f+i*.25f),new Vector3(.21f,.14f,.21f),Edge);
   }
  }
  static void Rack(Transform parent,Vector3 p)
  {
   var rack=FoodModels.Group(parent,"Pantry rack",p);Obstacle(rack,"Rack collision",new Vector3(0,1.15f,0),new Vector3(2,2.3f,3.4f));
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Rod(rack,"Rack upright",new Vector3(x*.94f,.05f,z*1.64f),new Vector3(x*.94f,2.35f,z*1.64f),.035f,Dark);
   for(int level=0;level<4;level++)
   {
    float y=.28f+level*.59f;Box(rack,"Steel rack shelf",new Vector3(0,y,0),new Vector3(2,.05f,3.4f),Steel);
    for(int row=0;row<4;row++)for(int side=-1;side<=1;side+=2)
    {
     Color contents=row%2==0?new Color(.87f,.62f,.2f):new Color(.7f,.27f,.13f);
     FoodModels.Part(rack,"Labelled food tin",PrimitiveType.Cylinder,new Vector3(side*.45f,y+.2f,-1.2f+row*.77f),new Vector3(.36f,.17f,.36f),contents);
     FoodModels.Part(rack,"Tin rim",PrimitiveType.Cylinder,new Vector3(side*.45f,y+.38f,-1.2f+row*.77f),new Vector3(.38f,.018f,.38f),Edge);
    }
   }
  }
  static void Pot(Transform parent,Vector3 p)
  {
   FoodModels.Lathe(parent,"Stock pot",p,Vector3.one,new[]{new Vector2(0,0),new Vector2(.29f,0),new Vector2(.3f,.47f),new Vector2(.27f,.48f),new Vector2(.27f,.07f),new Vector2(0,.07f)},Steel);
   FoodModels.Part(parent,"Pot lid",PrimitiveType.Sphere,p+Vector3.up*.49f,new Vector3(.63f,.1f,.63f),Edge);
   FoodModels.Part(parent,"Lid knob",PrimitiveType.Sphere,p+Vector3.up*.56f,new Vector3(.13f,.08f,.13f),Dark);
   for(int s=-1;s<=1;s+=2)Box(parent,"Pot handle",p+new Vector3(s*.36f,.32f,0),new Vector3(.18f,.055f,.09f),Dark);
  }
  static void Station(Transform root,int index)
  {
   float x=-7.5f+index*5;
   Box(root,"Commercial range body",new Vector3(x,.51f,6.65f),new Vector3(4.1f,1.02f,1.6f),Steel,true);
   Box(root,"Stainless counter",new Vector3(x,1.035f,6.65f),new Vector3(4.22f,.07f,1.72f),Edge,true);
   for(int door=0;door<3;door++)
   {
    float dx=x-1.35f+door*1.35f;Box(root,"Cabinet reveal",new Vector3(dx,.44f,5.83f),new Vector3(1.28f,.76f,.055f),Dark);
    Box(root,"Brushed steel door",new Vector3(dx,.44f,5.79f),new Vector3(1.23f,.71f,.04f),Steel);
    Rod(root,"Cabinet pull",new Vector3(dx-.42f,.76f,5.71f),new Vector3(dx+.42f,.76f,5.71f),.024f,Edge);
   }
   Box(root,"Control fascia",new Vector3(x,.93f,5.77f),new Vector3(4.04f,.13f,.06f),Dark);
   for(int j=0;j<6;j++){var knob=FoodModels.Part(root,"Range knob",PrimitiveType.Cylinder,new Vector3(x-1.65f+j*.65f,.93f,5.71f),new Vector3(.09f,.025f,.09f),j%3==0?Accent:Edge);knob.transform.localRotation=Quaternion.Euler(90,0,0);}
   Box(root,"Chopping board",new Vector3(x-.95f,1.1f,6.13f),new Vector3(1.15f,.075f,.7f),Wood);
   for(int grain=0;grain<7;grain++)Box(root,"Board grain",new Vector3(x-1.43f+grain*.16f,1.139f,6.13f),new Vector3(.007f,.002f,.64f),Wood*.8f);
   Box(root,"Black enamel stove",new Vector3(x+.93f,1.085f,6.45f),new Vector3(1.5f,.025f,1.2f),Dark);
   for(int j=0;j<2;j++)
   {
    float z=6.13f+j*.64f;FoodModels.Part(root,"Burner ring",PrimitiveType.Cylinder,new Vector3(x+.9f,1.115f,z),new Vector3(.58f,.018f,.58f),Steel);
    for(int a=0;a<2;a++){var grate=Box(root,"Cast iron trivet",new Vector3(x+.9f,1.14f,z),new Vector3(.65f,.04f,.04f),Dark);grate.transform.localRotation=Quaternion.Euler(0,a*90,0);}
   }
   FoodModels.Lathe(root,"Frying pan",new Vector3(x+.9f,1.17f,6.13f),Vector3.one,new[]{new Vector2(0,0),new Vector2(.32f,0),new Vector2(.38f,.1f),new Vector2(.36f,.12f),new Vector2(.3f,.035f),new Vector2(0,.035f)},Dark);
   Box(root,"Pan handle",new Vector3(x+1.48f,1.22f,6.13f),new Vector3(.5f,.065f,.09f),Dark);Pot(root,new Vector3(x+.9f,1.17f,6.82f));
   Box(root,"Extractor hood",new Vector3(x,2.9f,7.1f),new Vector3(4.3f,.28f,1.65f),Edge);
   Box(root,"Hood black intake",new Vector3(x,2.75f,7.06f),new Vector3(4.05f,.035f,1.4f),Dark);
   for(int slat=0;slat<24;slat++){var vent=Box(root,"Angled baffle",new Vector3(x-1.95f+slat*.17f,2.72f,7.06f),new Vector3(.055f,.085f,1.28f),Steel);vent.transform.localRotation=Quaternion.Euler(0,0,-20);}
   Box(root,"Extractor duct",new Vector3(x,3.58f,7.45f),new Vector3(1.4f,1.1f,.75f),Steel);
   Box(root,"Station number plate",new Vector3(x,2.17f,7.82f),new Vector3(3.3f,.5f,.08f),index==0?Accent:Dark);
   Label(root,index==0?"01 / YOUR STATION":"0"+(index+1)+" / RIVAL",new Vector3(x,2.17f,7.76f),.043f,Tile);
   Label(root,"PREP",new Vector3(x-.95f,1.5f,7.79f),.025f,Dark);
   Label(root,"COOK",new Vector3(x+.9f,1.5f,7.79f),.025f,Dark);
   for(int j=0;j<3;j++)
   {float dx=x-1.7f+j*.35f;FoodModels.Part(root,"Oil bottle",PrimitiveType.Cylinder,new Vector3(dx,1.27f,7.12f),new Vector3(.14f,.18f,.14f),j==0?new Color(.37f,.43f,.12f):new Color(.63f,.22f,.1f));FoodModels.Part(root,"Bottle cap",PrimitiveType.Cylinder,new Vector3(dx,1.47f,7.12f),new Vector3(.06f,.035f,.06f),Dark);}
  }
  public static void Build(Transform root)
  {
   RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.white;
   var sun=new GameObject("Cel key light").AddComponent<Light>();sun.transform.SetParent(root);sun.type=LightType.Directional;sun.intensity=1.25f;sun.transform.rotation=Quaternion.Euler(48,-35,0);
   Box(root,"Floor foundation",new Vector3(0,-.17f,0),new Vector3(20,.25f,16),Tile,true);
   for(int x=-10;x<10;x++)for(int z=-8;z<8;z++)Box(root,"Porcelain tile",new Vector3(x+.5f,-.035f,z+.5f),new Vector3(.988f,.03f,.988f),(x+z)%2==0?new Color(.76f,.82f,.8f):new Color(.86f,.89f,.83f));
   Box(root,"Ceiling",new Vector3(0,4.5f,0),new Vector3(20,.2f,16),new Color(.8f,.87f,.85f),true);
   Box(root,"Back wall",new Vector3(0,2.2f,8),new Vector3(20,4.4f,.2f),Tile,true);
   Box(root,"Front wall",new Vector3(0,2.2f,-8),new Vector3(20,4.4f,.2f),Tile,true);
   Box(root,"Left wall",new Vector3(-10,2.2f,0),new Vector3(.2f,4.4f,16),Tile,true);
   Box(root,"Right wall",new Vector3(10,2.2f,0),new Vector3(.2f,4.4f,16),Tile,true);
   for(int row=0;row<5;row++)for(int side=-1;side<=1;side+=2)
   {
    Box(root,"Wall tile seam",new Vector3(0,.65f+row*.65f,side*7.88f),new Vector3(20,.014f,.015f),Steel);
    Box(root,"Wall tile seam",new Vector3(side*9.88f,.65f+row*.65f,0),new Vector3(.015f,.014f,16),Steel);
   }
   for(int column=-9;column<=9;column++)Box(root,"Tile vertical joint",new Vector3(column,2.2f,7.88f),new Vector3(.014f,4.4f,.015f),Steel);
   for(int i=0;i<4;i++)Station(root,i);
   // 7.4 m islands define a long centre lane. Side racks pinch the side lanes to 1.2 m.
   Table(root,new Vector3(-3.1f,0,-.8f),2.4f,7.4f);Table(root,new Vector3(3.1f,0,-.8f),2.4f,7.4f);
   Rack(root,new Vector3(-6.5f,0,-.5f));Rack(root,new Vector3(6.5f,0,-.5f));
   for(int s=-1;s<=1;s+=2)
   {
    for(int j=0;j<7;j++)Box(root,"Safety lane marker",new Vector3(s*4.9f,-.015f,-3.7f+j),new Vector3(.06f,.004f,.55f),Accent);
    Box(root,"Lane sign",new Vector3(s*4.9f,3.2f,-3),new Vector3(1.35f,.4f,.06f),Dark);
    Label(root,"NARROW",new Vector3(s*4.9f,3.2f,-3.04f),.032f,Tile);
   }
   Box(root,"Central lane sign",new Vector3(0,3.2f,-3),new Vector3(2.3f,.4f,.06f),Accent);Label(root,"SERVICE RUN",new Vector3(0,3.2f,-3.04f),.036f,Tile);
   for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z+=2)
   {
    Box(root,"Strip light casing",new Vector3(x*6,4.15f,z*3),new Vector3(2.6f,.12f,.4f),Dark);
    Box(root,"White diffuser",new Vector3(x*6,4.08f,z*3),new Vector3(2.4f,.015f,.3f),Color.white);
    Rod(root,"Suspension",new Vector3(x*6,4.2f,z*3),new Vector3(x*6,4.5f,z*3),.015f,Steel);
   }
   // Reference-inspired wash-up station along the south wall.
   var sink=FoodModels.Group(root,"Wash-up counter",new Vector3(-6.5f,0,-7.35f));
   Box(sink,"Sink cabinet",new Vector3(0,.5f,0),new Vector3(4,1,1),Steel,true);
   Box(sink,"Sink rim",new Vector3(0,1.04f,0),new Vector3(4.1f,.08f,1.1f),Edge);
   for(int i=-1;i<=1;i+=2)
   {Box(sink,"Sink basin shadow",new Vector3(i*.95f,1.085f,0),new Vector3(1.4f,.015f,.75f),Dark);Box(sink,"Sink interior",new Vector3(i*.95f,1.093f,0),new Vector3(1.2f,.015f,.56f),Steel);
    Rod(sink,"Tap neck",new Vector3(i*.95f,1.08f,-.4f),new Vector3(i*.95f,1.56f,-.4f),.028f,Edge);Rod(sink,"Tap spout",new Vector3(i*.95f,1.56f,-.4f),new Vector3(i*.95f,1.56f,-.05f),.028f,Edge);}
   var oven=FoodModels.Group(root,"Combi oven",new Vector3(7.9f,0,-7.25f));
   Box(oven,"Oven housing",new Vector3(0,1.2f,0),new Vector3(2.2f,2.4f,1.2f),Steel,true);
   Box(oven,"Black oven gasket",new Vector3(-.2f,1.3f,.62f),new Vector3(1.55f,1.65f,.035f),Dark);
   Box(oven,"Oven glass",new Vector3(-.2f,1.3f,.65f),new Vector3(1.29f,1.38f,.025f),new Color(.19f,.35f,.39f));
   Rod(oven,"Oven door pull",new Vector3(.54f,.8f,.75f),new Vector3(.54f,1.8f,.75f),.035f,Edge);
   for(int i=0;i<5;i++)Box(oven,"Control button",new Vector3(.85f,1.8f-i*.24f,.64f),new Vector3(.18f,.1f,.05f),i==0?Accent:Dark);
   Label(root,"THE CUTTING ROOM",new Vector3(0,2.8f,-7.8f),.09f,Dark);
   root.Find("THE CUTTING ROOM").localRotation=Quaternion.Euler(0,180,0);
   Collide(root);
  }
  static void Collide(Transform root)
  {
   foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
   {
    var go=filter.gameObject;
    if(go.GetComponent<Collider>()!=null||go.GetComponent<TextMesh>()!=null)continue;
    if(go.name=="Ink outline"||go.name=="Porcelain tile"||go.name=="Wall tile seam"||go.name=="Tile vertical joint"||go.name=="Safety lane marker"||go.name=="Board grain")continue;
    var mesh=filter.sharedMesh;if(mesh==null)continue;
    switch(mesh.name)
    {
     case "Cube":go.AddComponent<BoxCollider>();break;
     case "Sphere":go.AddComponent<SphereCollider>();break;
     case "Capsule":
     case "Cylinder":go.AddComponent<CapsuleCollider>();break;
     default:var hit=go.AddComponent<MeshCollider>();hit.sharedMesh=mesh;break;
    }
   }
  }
 }
}
