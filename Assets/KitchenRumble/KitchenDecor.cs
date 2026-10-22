using UnityEngine;

namespace KitchenRumble
{
    public static class KitchenDecor
    {
        static readonly Color Teal=new Color(.13f,.29f,.28f), Cream=new Color(.83f,.8f,.68f), Steel=new Color(.42f,.48f,.48f), Wood=new Color(.43f,.24f,.11f);
        static void Box(Transform p,string n,Vector3 v,Vector3 s,Color c,bool solid=false)=>FoodModels.Part(p,n,PrimitiveType.Cube,v,s,c,solid);
        public static void Label(Transform parent,string value,Vector3 p,float size,Color color)
        {
            var label=new GameObject(value).AddComponent<TextMesh>();label.transform.SetParent(parent,false);label.transform.localPosition=p;label.text=value;label.fontSize=64;label.characterSize=size;label.anchor=TextAnchor.MiddleCenter;label.color=color;
        }
        public static void Build(Transform root)
        {
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.63f,.69f,.72f);RenderSettings.ambientEquatorColor=new Color(.44f,.43f,.37f);RenderSettings.ambientGroundColor=new Color(.2f,.19f,.16f);
            var sun=new GameObject("Window daylight").AddComponent<Light>();sun.transform.SetParent(root);sun.type=LightType.Directional;sun.intensity=1.1f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(52,-35,0);
            var fill=new GameObject("Soft interior fill").AddComponent<Light>();fill.transform.SetParent(root);fill.type=LightType.Directional;fill.intensity=.65f;fill.color=new Color(.91f,.95f,1);fill.transform.rotation=Quaternion.Euler(38,160,0);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            {var lamp=new GameObject("Ceiling bounce light").AddComponent<Light>();lamp.transform.SetParent(root);lamp.transform.position=new Vector3(x*5,3.4f,z*3);lamp.type=LightType.Point;lamp.range=11;lamp.intensity=4;lamp.color=new Color(1,.92f,.8f);}
            Box(root,"Floor foundation",new Vector3(0,-.17f,0),new Vector3(20,.25f,16),Cream,true);
            for(int x=-10;x<10;x++)for(int z=-8;z<8;z++)
                Box(root,"Stone tile",new Vector3(x+.5f,-.035f,z+.5f),new Vector3(.985f,.03f,.985f),(x+z)%2==0?new Color(.58f,.58f,.5f):new Color(.43f,.48f,.43f));
            Box(root,"Ceiling",new Vector3(0,4.5f,0),new Vector3(20,.2f,16),new Color(.37f,.38f,.34f),true);
            Box(root,"Back wall",new Vector3(0,2.2f,8),new Vector3(20,4.4f,.2f),Cream,true);
            Box(root,"Front wall",new Vector3(0,2.2f,-8),new Vector3(20,4.4f,.2f),Cream,true);
            Box(root,"Left wall",new Vector3(-10,2.2f,0),new Vector3(.2f,4.4f,16),Teal,true);
            Box(root,"Right wall",new Vector3(10,2.2f,0),new Vector3(.2f,4.4f,16),Teal,true);
            for(int i=0;i<4;i++)
            {
                float x=-7.5f+i*5;Color cabinet=i==0?new Color(.65f,.29f,.12f):Teal;
                Box(root,"Counter cabinet",new Vector3(x,.49f,6.65f),new Vector3(4.1f,.98f,1.6f),cabinet,true);
                Box(root,"Stone worktop",new Vector3(x,1.01f,6.65f),new Vector3(4.22f,.12f,1.72f),new Color(.72f,.72f,.64f),true);
                for(int door=0;door<3;door++)
                {
                    float dx=x-1.35f+door*1.35f;
                    Box(root,"Shaker door",new Vector3(dx,.51f,5.83f),new Vector3(1.26f,.82f,.055f),cabinet*.82f);
                    Box(root,"Inset panel",new Vector3(dx,.51f,5.79f),new Vector3(1.08f,.64f,.035f),cabinet);
                    Box(root,"Brass handle",new Vector3(dx,.79f,5.74f),new Vector3(.36f,.035f,.045f),new Color(.65f,.49f,.24f));
                }
                Box(root,"Chopping board",new Vector3(x-.95f,1.1f,6.13f),new Vector3(1.15f,.075f,.7f),Wood);
                for(int grain=0;grain<9;grain++)Box(root,"Wood grain",new Vector3(x-1.45f+grain*.125f,1.139f,6.13f),new Vector3(.012f,.002f,.64f),Wood*.8f);
                Box(root,"Stove inset",new Vector3(x+.93f,1.085f,6.4f),new Vector3(1.45f,.025f,1.15f),new Color(.075f,.095f,.09f));
                for(int ring=0;ring<2;ring++)FoodModels.Part(root,"Burner",PrimitiveType.Cylinder,new Vector3(x+.9f,1.11f,6.13f+ring*.54f),new Vector3(.56f,.017f,.56f),Steel);
                FoodModels.Lathe(root,"Frying pan",new Vector3(x+.9f,1.14f,6.13f),Vector3.one,new[]{new Vector2(0,0),new Vector2(.32f,0),new Vector2(.38f,.1f),new Vector2(.36f,.12f),new Vector2(.3f,.035f),new Vector2(0,.035f)},new Color(.11f,.13f,.13f));
                Box(root,"Pan handle",new Vector3(x+1.48f,1.18f,6.13f),new Vector3(.5f,.065f,.09f),new Color(.13f,.1f,.07f));
                Box(root,"Hood",new Vector3(x+.9f,2.7f,6.8f),new Vector3(1.7f,.25f,1.6f),Steel);
                Box(root,"Hood vent",new Vector3(x+.9f,3.15f,7.25f),new Vector3(.75f,.7f,.7f),Steel*.8f);
                Label(root,i==0?"01 / YOUR KITCHEN":"0"+(i+1)+" / RIVAL",new Vector3(x,2.1f,7.87f),.045f,new Color(.13f,.21f,.19f));
                Label(root,"PREP",new Vector3(x-.95f,1.4f,7.87f),.026f,Teal);
                for(int tile=0;tile<8;tile++)Box(root,"Backsplash grout",new Vector3(x-2+tile*.52f,1.6f,7.86f),new Vector3(.012f,1,.01f),new Color(.56f,.58f,.5f));
                Box(root,"Backsplash grout",new Vector3(x,1.55f,7.85f),new Vector3(4.1f,.014f,.01f),new Color(.56f,.58f,.5f));
                var lamp=new GameObject("Warm task light").AddComponent<Light>();lamp.transform.SetParent(root);lamp.transform.position=new Vector3(x,3.5f,5.6f);lamp.type=LightType.Point;lamp.range=7;lamp.intensity=2;lamp.color=new Color(1,.83f,.61f);
            }
            Box(root,"Prep island",new Vector3(0,.46f,0),new Vector3(3,.92f,2),Teal,true);
            Box(root,"Prep island top",new Vector3(0,.97f,0),new Vector3(3.15f,.1f,2.15f),Wood,true);
            for(int i=0;i<4;i++)
            {
                float x=-6+i*4;
                Box(root,"Pendant shade",new Vector3(x,3.85f,-2),new Vector3(1.3f,.16f,.55f),new Color(.11f,.16f,.15f));
                Box(root,"Pendant diffuser",new Vector3(x,3.75f,-2),new Vector3(1.15f,.03f,.42f),new Color(1,.94f,.75f));
                Box(root,"Pendant cable",new Vector3(x,4.13f,-2),new Vector3(.02f,.5f,.02f),Steel);
                Box(root,"Upper cabinet",new Vector3(x,2.65f,-7.68f),new Vector3(3.2f,1.1f,.55f),Teal);
                for(int j=-1;j<=1;j+=2)
                {Box(root,"Cabinet inset",new Vector3(x+j*.79f,2.65f,-7.38f),new Vector3(1.44f,.92f,.04f),Teal*.8f);Box(root,"Cabinet handle",new Vector3(x+j*.16f,2.6f,-7.32f),new Vector3(.035f,.28f,.04f),Cream);}
            }
            // Shelves, jars and service window give the room a recognisable working-kitchen scale.
            Box(root,"Service window frame",new Vector3(9.85f,2.35f,-1),new Vector3(.1f,2.1f,5),Wood);
            Box(root,"Service window glass",new Vector3(9.77f,2.35f,-1),new Vector3(.05f,1.85f,4.75f),new Color(.47f,.66f,.68f));
            Box(root,"Window mullion",new Vector3(9.72f,2.35f,-1),new Vector3(.04f,1.88f,.08f),Cream);
            for(int shelf=0;shelf<2;shelf++)
            {
                Box(root,"Open shelf",new Vector3(-9.6f,1.6f+shelf*.8f,0),new Vector3(.65f,.08f,5),Wood);
                for(int j=0;j<7;j++)FoodModels.Part(root,"Storage jar",PrimitiveType.Cylinder,new Vector3(-9.6f,1.8f+shelf*.8f,-2+j*.65f),new Vector3(.3f,.17f,.3f),j%2==0?Cream:new Color(.52f,.32f,.16f));
            }
            Label(root,"THE CUTTING ROOM",new Vector3(0,1.55f,-7.87f),.08f,Cream);
        }
    }
}
