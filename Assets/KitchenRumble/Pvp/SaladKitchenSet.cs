using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld : MonoBehaviour
    {
        static readonly Color32 Cream = new Color32(248, 235, 201, 255);
        static readonly Color32 Mint = new Color32(115, 186, 157, 255);
        static readonly Color32 Pine = new Color32(40, 95, 84, 255);
        static readonly Color32 Coal = new Color32(40, 52, 49, 255);
        static readonly Color32 Peach = new Color32(232, 119, 77, 255);
        static readonly Color32 Steel = new Color32(191, 204, 195, 255);
        static readonly Color32 Maple = new Color32(217, 162, 97, 255);
        readonly Dictionary<Color32, Material> finishes = new Dictionary<Color32, Material>();
        Mesh floorMesh;

        Material Finish(Color32 color)
        {
            if (finishes.TryGetValue(color, out var material)) return material;
            material = new Material(assets.trim);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Width", .55f);
            finishes.Add(color, material);
            return material;
        }

        Transform Primitive(string label, Transform parent, PrimitiveType kind, Vector3 point,
            Vector3 size, Color32 color, bool solid = false)
        {
            GameObject part = GameObject.CreatePrimitive(kind);
            part.name = label;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = point;
            part.transform.localScale = size;
            var collider = part.GetComponent<Collider>();
            if (!solid) { collider.enabled = false; Destroy(collider); }
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = Finish(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part.transform;
        }

        Transform Box(string label, Transform parent, Vector3 point, Vector3 size, Color32 color, bool solid = false)
        {
            return Primitive(label, parent, PrimitiveType.Cube, point, size, color, solid);
        }

        void BuildRoom()
        {
            var room = Node("Teaching kitchen", world, Vector3.zero);
            Box("Grouted floor", room, new Vector3(0,-.12f,-1),new Vector3(13,.24f,12),Steel,true);
            BuildFloor(room);

            // The back wall is a tiled service area, with a glazed window above the prep island.
            Box("Back wall",room,new Vector3(0,2.5f,4.92f),new Vector3(13,5,.2f),Cream,true);
            Box("Entrance wall",room,new Vector3(0,2.5f,-6.92f),new Vector3(13,5,.2f),Cream,true);
            foreach (int side in new[] {-1,1})
            {
                Box("Side wall",room,new Vector3(side*6.45f,2.5f,-1),new Vector3(.2f,5,12),Cream,true);
                Box("Painted wainscot",room,new Vector3(side*6.34f,.75f,-1),new Vector3(.05f,1.5f,11.9f),Mint);
                Box("Chair rail",room,new Vector3(side*6.29f,1.53f,-1),new Vector3(.08f,.09f,11.85f),Pine);
            }
            Box("Back wall tile",room,new Vector3(0,1.13f,4.79f),new Vector3(12.84f,2.26f,.06f),Mint);
            Box("Back rail",room,new Vector3(0,2.25f,4.72f),new Vector3(12.84f,.08f,.08f),Pine);
            Box("Ceiling",room,new Vector3(0,5.05f,-1),new Vector3(13,.18f,12),Cream,true);
            Box("Instructor platform",room,new Vector3(0,.60f,2.12f),new Vector3(7.8f,1.20f,1.10f),Maple,true);
            Window(room);
            Clock(room);

            Model(assets.fridge,room,new Vector3(-5.00f,.02f,3.92f),1.8f,178f);
            Model(assets.sink,room,new Vector3(-2.72f,.02f,4.00f),2.35f,180f);
            Model(assets.plates,room,new Vector3(-2.12f,1.08f,4.18f),.62f,155f);
            Model(assets.stove,room,new Vector3(4.56f,.02f,3.92f),2.14f,180f);
            Model(assets.hood,room,new Vector3(4.56f,2.18f,4.23f),2.30f,180f);
            Model(assets.shelf,room,new Vector3(-4.03f,2.44f,4.42f),1.70f,180f);
            var backdropSolid = Node("Back appliances collision",room,new Vector3(0,.66f,4));
            backdropSolid.gameObject.AddComponent<BoxCollider>().size=new Vector3(12,1.3f,1.52f);
            Box("Service counter",room,new Vector3(.65f,.66f,4.02f),new Vector3(3.85f,1.30f,1.23f),Mint);
            Box("Back worktop",room,new Vector3(.65f,1.32f,4.01f),new Vector3(3.98f,.1f,1.31f),Maple);
            for(int i=0;i<3;i++) Model(assets.jar,room,new Vector3(.42f+i*.35f,1.38f,4.24f),.23f);

            var island = Node("Salad prep island",room,new Vector3(0,0,.77f));
            Box("Recessed toe kick",island,new Vector3(0,.09f,0),new Vector3(8.2f,.18f,1.14f),Coal);
            Box("Cabinet",island,new Vector3(0,.55f,0),new Vector3(8.35f,.92f,1.26f),Pine,true);
            Box("End grain",island,new Vector3(0,1.02f,0),new Vector3(8.52f,.13f,1.38f),Maple,true);
            Box("Prep surface",island,new Vector3(0,1.095f,0),new Vector3(8.52f,.045f,1.38f),Cream);
            for(int i=-3;i<=3;i++)
            {
                Box("Cabinet door",island,new Vector3(i*1.16f,.55f,-.646f),new Vector3(1.115f,.76f,.035f),Mint);
                Box("Drawer pull",island,new Vector3(i*1.16f,.76f,-.687f),new Vector3(.27f,.045f,.06f),Steel);
            }

            for(int i=-1;i<=1;i++)
            {
                var socket = Node("Pendant",room,new Vector3(i*3.1f,4.98f,.75f));
                Box("Cable",socket,new Vector3(0,-.3f,0),new Vector3(.022f,.62f,.022f),Coal);
                Primitive("Enamel shade",socket,PrimitiveType.Sphere,new Vector3(0,-.66f,0),new Vector3(.72f,.32f,.72f),Pine);
                Primitive("Diffuser",socket,PrimitiveType.Cylinder,new Vector3(0,-.73f,0),new Vector3(.68f,.035f,.68f),Cream);
            }
        }

        void Window(Transform room)
        {
            var window = Node("Garden window",room,new Vector3(.44f,3.00f,4.71f));
            Box("Frame",window,Vector3.zero,new Vector3(4.8f,1.83f,.15f),Pine);
            Box("Glass",window,new Vector3(0,0,-.09f),new Vector3(4.64f,1.68f,.04f),new Color32(150,209,220,255));
            for(int i=0;i<7;i++)
            {
                float height=.34f+(i%3)*.13f;
                Primitive("Garden canopy",window,PrimitiveType.Sphere,new Vector3(-1.91f+i*.63f,-.78f+height*.35f,-.12f),
                    new Vector3(.83f,height,.13f),i%2==0?Mint:Pine);
            }
            for(int i=-1;i<=1;i++) Box("Mullion",window,new Vector3(i*1.16f,0,-.18f),new Vector3(.047f,1.71f,.045f),Cream);
            Box("Sill",window,new Vector3(0,-.92f,-.07f),new Vector3(4.98f,.12f,.38f),Maple);
        }

        void Clock(Transform room)
        {
            var clock = Node("Wall clock",room,new Vector3(4.43f,3.78f,4.7f));
            Primitive("Rim",clock,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.68f,.045f,.68f),Peach).localRotation=Quaternion.Euler(90,0,0);
            Primitive("Dial",clock,PrimitiveType.Cylinder,new Vector3(0,0,-.052f),new Vector3(.58f,.015f,.58f),Cream).localRotation=Quaternion.Euler(90,0,0);
            Box("Hours",clock,new Vector3(-.045f,.046f,-.08f),new Vector3(.034f,.15f,.02f),Coal).localRotation=Quaternion.Euler(0,0,40);
            Box("Minutes",clock,new Vector3(.056f,.087f,-.083f),new Vector3(.025f,.22f,.02f),Coal).localRotation=Quaternion.Euler(0,0,-33);
        }

        void BuildFloor(Transform room)
        {
            var surface = Node("Checker tile",room,Vector3.zero);
            var vertices = new List<Vector3>();
            var triangles = new[] {new List<int>(),new List<int>()};
            const float tile=1f, inset=.012f;
            for(int x=0;x<13;x++)
                for(int z=0;z<12;z++)
                {
                    float left=x-6.5f, back=z-7f;
                    int first=vertices.Count;
                    vertices.Add(new Vector3(left+inset,.007f,back+inset));
                    vertices.Add(new Vector3(left+inset,.007f,back+tile-inset));
                    vertices.Add(new Vector3(left+tile-inset,.007f,back+tile-inset));
                    vertices.Add(new Vector3(left+tile-inset,.007f,back+inset));
                    triangles[(x+z)%2].AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
                }
            floorMesh = new Mesh {name="Prep kitchen tiles",subMeshCount=2};
            floorMesh.SetVertices(vertices);
            floorMesh.SetTriangles(triangles[0],0);
            floorMesh.SetTriangles(triangles[1],1);
            floorMesh.RecalculateNormals();
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh=floorMesh;
            surface.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{Finish(new Color32(223,227,203,255)),Finish(new Color32(177,200,182,255))};
        }
    }
}
