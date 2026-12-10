using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace MayhemVR
{
    public sealed class CityEnvironment : MonoBehaviour
    {
        readonly Dictionary<Material, List<CombineInstance>> batches = new Dictionary<Material, List<CombineInstance>>();
        readonly List<Material> materials = new List<Material>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Mesh cube;
        Material road, paving, wallA, wallB, metal, dark, windowA, windowB, cyan, amber, earth;
        Font font;
        int theme;
        System.Random random;
        public string ThemeName => theme == 0 ? "CITY INTERSECTION" : theme == 1 ? "INDUSTRIAL DOCKS" : "DESERT OUTPOST";
        public void Build(int level)
        {
            Clear(); theme = Mathf.Max(0, level - 1) % 3; random = new System.Random(5189 + level * 37);
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube); primitive.SetActive(false); cube = primitive.GetComponent<MeshFilter>().sharedMesh; Dispose(primitive);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            road = Mat("Asphalt", theme == 2 ? new Color(.22f,.20f,.18f) : new Color(.075f,.095f,.13f));
            paving = Mat("Concrete", theme == 2 ? new Color(.64f,.48f,.32f) : new Color(.60f,.66f,.69f));
            wallA = Mat("Facade A", theme == 2 ? new Color(.62f,.35f,.21f) : new Color(.26f,.49f,.65f));
            wallB = Mat("Facade B", theme == 2 ? new Color(.78f,.57f,.36f) : new Color(.88f,.48f,.33f));
            metal = Mat("Metal", new Color(.16f,.22f,.27f)); dark = Mat("Sign backing", new Color(.025f,.045f,.065f));
            windowA = Mat("Warm windows", new Color(1f,.61f,.24f),true); windowB = Mat("Cool windows", new Color(.23f,.67f,.82f),true);
            cyan = Mat("Cyan lights", new Color(.07f,.86f,1f),true); amber = Mat("Amber lights", new Color(1f,.42f,.09f),true);
            earth = Mat("Ground", theme == 2 ? new Color(.68f,.48f,.28f) : new Color(.12f,.17f,.20f));
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 36; RenderSettings.fogEndDistance = 105;
            RenderSettings.fogColor = theme == 2 ? new Color(.67f,.77f,.87f) : theme == 1 ? new Color(.34f,.52f,.68f) : new Color(.46f,.69f,.88f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = theme == 2 ? new Color(.65f,.53f,.40f) : new Color(.65f,.72f,.82f);
            if (theme == 0) BuildCity(); else if (theme == 1) BuildDocks(); else BuildDesert();
            Intersection(); Boundary(); Billboard(level); Flush();
            var floor = new GameObject("Playable Ground"); floor.transform.SetParent(transform,false);
            var collider = floor.AddComponent<BoxCollider>(); collider.center = new Vector3(0,-.12f,0); collider.size = new Vector3(25,.22f,29);
        }
        void Intersection()
        {
            Box(road,new Vector3(0,-.025f,0),new Vector3(23,.10f,29)); Box(road,new Vector3(0,-.03f,0),new Vector3(70,.10f,16));
            for(int z=-12;z<=15;z+=5) { if(Mathf.Abs(z)<6) continue; Box(windowA,new Vector3(-.16f,.035f,z),new Vector3(.075f,.012f,2.4f)); Box(windowA,new Vector3(.16f,.035f,z),new Vector3(.075f,.012f,2.4f)); }
            for(int x=-32;x<=32;x+=5) if(Mathf.Abs(x)>12) Box(windowA,new Vector3(x,.033f,0),new Vector3(2.4f,.012f,.10f));
            for(int i=-4;i<=4;i++) { Box(paving,new Vector3(i*1.1f,.038f,-9.5f),new Vector3(.65f,.014f,2)); Box(paving,new Vector3(i*1.1f,.038f,10.1f),new Vector3(.65f,.014f,2)); }
            for(int side=-1;side<=1;side+=2) for(int z=-10;z<=14;z+=8) Lamp(new Vector3(side*12.1f,0,z),side);
        }
        void BuildCity()
        {
            Box(earth,new Vector3(0,-.15f,0),new Vector3(125,.2f,125));
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2) Box(paving,new Vector3(x*25,.03f,z*23),new Vector3(25,.25f,29));
            for(int side=-1;side<=1;side+=2)
            {
                Building(new Vector3(side*18,0,15),9,8,17,side<0); Building(new Vector3(side*21,0,-13),12,12,20,side>0);
                Building(new Vector3(side*31,0,5),10,11,28,side<0); Building(new Vector3(side*17,0,31),10,12,31,side>0);
                Building(new Vector3(side*31,0,31),11,10,22,side<0); Bench(new Vector3(side*13.4f,.15f,-5)); Bench(new Vector3(side*13.4f,.15f,5));
            }
            for(int i=0;i<13;i++) { float h=20+random.Next(24); Box(i%2==0?wallA:wallB,new Vector3(-50+i*8,h*.5f,57),new Vector3(6+random.Next(5),h,10)); }
            ShopSign("NIGHT MARKET",new Vector3(-18,4.8f,10.8f),7.5f,amber); ShopSign("TRANSIT / 07",new Vector3(18,5.2f,10.8f),7.5f,cyan);
        }
        void BuildDocks()
        {
            Box(earth,new Vector3(0,-.15f,-12),new Vector3(105,.2f,60)); Box(windowB,new Vector3(0,-.38f,46),new Vector3(115,.12f,56));
            for(int side=-1;side<=1;side+=2)
            {
                Box(paving,new Vector3(side*24,.02f,26),new Vector3(23,.3f,32));
                for(int z=-15;z<=16;z+=10) for(int stack=0;stack<2;stack++) Container(new Vector3(side*(18+stack*1.5f),stack*3.2f,z),(z+stack)%3==0?wallB:wallA);
                Box(metal,new Vector3(side*26,10,30),new Vector3(1,20,1)); Box(amber,new Vector3(side*26,20,30),new Vector3(1.2f,.8f,1.2f));
                Box(metal,new Vector3(side*17,18.5f,30),new Vector3(20,1.2f,1.2f)); Box(metal,new Vector3(side*10,13.5f,30),new Vector3(.12f,9,.12f));
                Box(amber,new Vector3(side*10,9,30),new Vector3(1.5f,.4f,.6f)); Building(new Vector3(side*39,0,9),14,23,12,side<0);
            }
            for(int i=-3;i<=3;i++) Box(paving,new Vector3(i*12,4,57),new Vector3(10,8,12));
            ShopSign("DOCK 04",new Vector3(-18,7.5f,10.8f),7,amber); ShopSign("CARGO / RIFT",new Vector3(18,7.5f,10.8f),7,cyan);
        }
        void BuildDesert()
        {
            Box(earth,new Vector3(0,-.18f,0),new Vector3(130,.25f,130)); Box(road,new Vector3(0,-.04f,0),new Vector3(22,.1f,90));
            for(int side=-1;side<=1;side+=2)
            {
                for(int z=-13;z<=27;z+=13) { float h=5+random.Next(4); Building(new Vector3(side*20,0,z),12,9,h,side<0); Box(wallB,new Vector3(side*20,h+.25f,z),new Vector3(13,.5f,10)); }
                for(int i=0;i<4;i++) { Vector3 p=new Vector3(side*34,1.5f,-8+i*9); Box(metal,p,new Vector3(.25f,3,.25f)); Box(windowB,p+Vector3.up*1.5f,new Vector3(5,.15f,3),Quaternion.Euler(18,0,0)); }
                Box(metal,new Vector3(side*16,8,23),new Vector3(.3f,16,.3f)); Box(amber,new Vector3(side*16,16,23),new Vector3(.45f,.45f,.45f));
            }
            for(int i=-4;i<=4;i++) { float h=7+random.Next(12); Box(wallA,new Vector3(i*14,h*.5f,57),new Vector3(16,h,17),Quaternion.Euler(0,i*11,0)); Box(earth,new Vector3(i*14,h+.6f,57),new Vector3(17,1.2f,18),Quaternion.Euler(0,i*11,0)); }
            ShopSign("LAST STOP",new Vector3(-20,4,8.3f),7,amber); ShopSign("RIFT RESEARCH",new Vector3(20,4.3f,8.3f),8,cyan);
        }
        void Boundary()
        {
            Box(cyan,new Vector3(-10,.055f,-2),new Vector3(.055f,.025f,20));
            Box(cyan,new Vector3(10,.055f,-2),new Vector3(.055f,.025f,20));
            Box(cyan,new Vector3(0,.055f,-12),new Vector3(20,.025f,.055f));
            Box(cyan,new Vector3(0,.055f,8),new Vector3(20,.025f,.055f));
            for(int side=-1;side<=1;side+=2) for(int z=-12;z<=13;z+=3)
            { Box(metal,new Vector3(side*11.6f,.38f,z),new Vector3(.22f,.76f,.22f)); Box(cyan,new Vector3(side*11.6f,.78f,z),new Vector3(.25f,.06f,.25f)); }
            Box(cyan,new Vector3(0,.04f,-13.1f),new Vector3(23,.02f,.06f)); Box(cyan,new Vector3(0,.04f,13.7f),new Vector3(23,.02f,.06f));
        }
        void Building(Vector3 p,float width,float depth,float height,bool alternate)
        {
            Box(alternate?wallA:wallB,p+Vector3.up*height*.5f,new Vector3(width,height,depth));
            Box(metal,p+Vector3.up*(height+.15f),new Vector3(width+.4f,.3f,depth+.4f));
            int columns=Mathf.Max(2,Mathf.FloorToInt(width/2.2f)), rows=Mathf.Max(1,Mathf.FloorToInt((height-1)/2.5f));
            for(int row=0;row<rows;row++) for(int column=0;column<columns;column++)
            {
                if(random.NextDouble()<.18) continue;
                Material window=random.NextDouble()<.67?windowA:windowB;
                float x=(column-(columns-1)*.5f)*2.1f,y=1.7f+row*2.5f;
                Box(window,p+new Vector3(x,y,-depth*.5f-.025f),new Vector3(1.05f,1,.045f));
                float inner=p.x<0?1:-1,z=(column-(columns-1)*.5f)*Mathf.Min(2.1f,depth/columns);
                Box(window,p+new Vector3(inner*(width*.5f+.025f),y,z),new Vector3(.045f,1,1.05f));
            }
        }
        void Container(Vector3 p,Material color)
        { Box(color,p+Vector3.up*1.5f,new Vector3(7,3,5)); for(int i=-3;i<=3;i++) Box(metal,p+new Vector3(i,1.5f,-2.54f),new Vector3(.09f,2.8f,.08f)); Box(amber,p+new Vector3(0,.3f,-2.6f),new Vector3(6.7f,.12f,.04f)); }
        void Lamp(Vector3 p,int side)
        { Box(metal,p+Vector3.up*3,new Vector3(.16f,6,.16f)); Box(metal,p+new Vector3(-side*.65f,5.9f,0),new Vector3(1.4f,.14f,.18f)); Box(windowA,p+new Vector3(-side*1.2f,5.8f,0),new Vector3(.5f,.10f,.4f)); Box(paving,p+Vector3.up*.15f,new Vector3(.55f,.3f,.55f)); }
        void Bench(Vector3 p)
        { Box(wallB,p+Vector3.up*.5f,new Vector3(.8f,.14f,2.3f)); Box(metal,p+new Vector3(.32f,.8f,0),new Vector3(.12f,.6f,2.3f)); for(int side=-1;side<=1;side+=2) Box(metal,p+new Vector3(0,.25f,side*.8f),new Vector3(.55f,.5f,.14f)); }
        void Billboard(int level)
        {
            Box(dark,new Vector3(0,12,19),new Vector3(16,4.3f,.45f)); Box(cyan,new Vector3(0,14.15f,18.72f),new Vector3(16,.09f,.09f)); Box(amber,new Vector3(0,9.85f,18.72f),new Vector3(16,.09f,.09f));
            for(int side=-1;side<=1;side+=2) Box(metal,new Vector3(side*7.4f,5,19.2f),new Vector3(.32f,10,.32f));
            Text("MAYHEM",new Vector3(0,12.55f,18.72f),1.35f,Color.white);
            Text("SECTOR "+level.ToString("00")+"  /  "+ThemeName,new Vector3(0,10.8f,18.71f),.38f,new Color(.2f,.9f,1));
        }
        void ShopSign(string label,Vector3 p,float width,Material accent)
        { Box(dark,p+Vector3.forward*.1f,new Vector3(width,1.35f,.25f)); Box(accent,p+Vector3.down*.67f,new Vector3(width,.06f,.1f)); Text(label,p-Vector3.forward*.06f,.52f,accent.color); }
        void Text(string label,Vector3 p,float size,Color color)
        {
            if(font==null)return; // built-in font stripped: skip the sign text rather than throw
            var go=new GameObject(label); go.transform.SetParent(transform,false); go.transform.localPosition=p;
            var text=go.AddComponent<TextMesh>(); text.font=font; text.text=label; text.fontSize=64; text.characterSize=size; text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center; text.color=color;
            var renderer=go.GetComponent<MeshRenderer>(); renderer.sharedMaterial=font.material; renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            float targetWidth = label == "MAYHEM" ? 13f : label.StartsWith("SECTOR") ? 14f : 6.5f;
            if (renderer.bounds.size.x > targetWidth) go.transform.localScale *= targetWidth / renderer.bounds.size.x;
        }
        void Box(Material material,Vector3 p,Vector3 scale,Quaternion? rotation=null)
        {
            if(!batches.TryGetValue(material,out var instances)) batches.Add(material,instances=new List<CombineInstance>());
            instances.Add(new CombineInstance { mesh=cube,transform=Matrix4x4.TRS(p,rotation??Quaternion.identity,scale) });
        }
        void Flush()
        {
            foreach(var batch in batches)
            {
                var mesh=new Mesh { name=batch.Key.name+" geometry",indexFormat=IndexFormat.UInt32 }; mesh.CombineMeshes(batch.Value.ToArray(),true,true); mesh.RecalculateBounds(); mesh.UploadMeshData(true); /* no CPU copy: render-only, no colliders use it */ meshes.Add(mesh);
                var go=new GameObject(batch.Key.name); go.transform.SetParent(transform,false); go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=batch.Key; renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            }
            batches.Clear();
        }
        Material Mat(string label,Color color,bool emissive=false)
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Universal Render Pipeline/Simple Lit")??Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Standard"); var material=new Material(shader) {name=label,color=color};
            if(material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color); if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.25f);
            if(emissive) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor",color*.8f); }
            materials.Add(material); return material;
        }
        void Clear()
        {
            for(int i=transform.childCount-1;i>=0;i--) { var child=transform.GetChild(i).gameObject; child.SetActive(false); Dispose(child); }
            foreach(var mesh in meshes) Dispose(mesh); foreach(var material in materials) Dispose(material); meshes.Clear(); materials.Clear(); batches.Clear();
        }
        static void Dispose(UnityEngine.Object target) { if(target==null) return; if(Application.isPlaying) Destroy(target); else DestroyImmediate(target); }
        void OnDestroy() { foreach(var mesh in meshes) Dispose(mesh); foreach(var material in materials) Dispose(material); }
    }
}

