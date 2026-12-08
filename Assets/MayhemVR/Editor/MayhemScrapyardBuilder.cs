using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
    public static partial class MayhemScrapyardBuilder
    {
        public const string ScenePath="Assets/Scenes/Stage_05_zombies.unity";
        const string City="Assets/SimplePoly City - Low Poly Assets/Prefab/",Materials="Assets/MayhemVR/Materials/Scrapyard/";
        static readonly Dictionary<string,Material> palette=new Dictionary<string,Material>();
        static readonly List<Transform> hiding=new List<Transform>();
        static Material gravel,steel,rust,yellow,black,wood,concrete;
        static System.Random random;
        static float R(float min,float max)=>min+(float)random.NextDouble()*(max-min);
        static Material Mat(string name,Color colour)
        {
            if(palette.TryGetValue(name,out var found))return found;
            string path=Materials+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};AssetDatabase.CreateAsset(material,path);}
            material.color=colour;material.SetColor("_BaseColor",colour);material.enableInstancing=true;material.SetFloat("_Smoothness",.25f);EditorUtility.SetDirty(material);palette[name]=material;return material;
        }
        static Transform Group(Transform parent,string name,Vector3 position=default)
        {var go=new GameObject(name);if(parent!=null)go.transform.SetParent(parent,false);go.transform.localPosition=position;return go.transform;}
        static GameObject Shape(Transform root,string name,PrimitiveType type,Vector3 p,Vector3 size,Material material,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=p;go.transform.localScale=size;
            if(!solid){go.layer=2;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());}
            var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;return go;
        }
        static GameObject Box(Transform root,string name,Vector3 p,Vector3 size,Material material,bool solid=true)=>Shape(root,name,PrimitiveType.Cube,p,size,material,solid);
        static Bounds BoundsOf(GameObject go)
        {var renderers=go.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);return bounds;}
        static Material Weathered(Material source,int tint)
        {
            string key="Weathered_"+source.name.Replace('/','_')+"_"+tint;
            if(palette.TryGetValue(key,out var existing))return existing;
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Materials+key+".mat");
            if(mat==null)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Simple Lit")){name=key};
                var colour=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color;
                Color[] tints={Color.white,new Color(.72f,.60f,.48f),new Color(.66f,.49f,.37f),new Color(.71f,.73f,.65f)};
                mat.SetColor("_BaseColor",colour*tints[tint%4]);var texture=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture;if(texture!=null)mat.SetTexture("_BaseMap",texture);
                mat.enableInstancing=true;AssetDatabase.CreateAsset(mat,Materials+key+".mat");
            }
            palette[key]=mat;return mat;
        }
        static Transform Asset(Transform parent,string path,Vector3 position,float width,float yaw,string name,int tint=0,bool solid=true,Vector3 tilt=default)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab==null)throw new InvalidOperationException("Missing scrapyard asset: "+path);
            var wrapper=Group(parent,name);var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,wrapper);instance.transform.localPosition=Vector3.zero;instance.transform.localRotation=Quaternion.identity;
            foreach(var animator in instance.GetComponentsInChildren<Animator>())animator.enabled=false;
            foreach(var animation in instance.GetComponentsInChildren<Animation>())animation.enabled=false;
            var bounds=BoundsOf(instance);instance.transform.localScale*=width/Mathf.Max(.01f,bounds.size.x);bounds=BoundsOf(instance);instance.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach(var renderer in instance.GetComponentsInChildren<Renderer>())
            {renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>Weathered(m,tint)).ToArray();renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.gameObject.isStatic=true;if(!solid)renderer.gameObject.layer=2;}
            foreach(var collider in instance.GetComponentsInChildren<Collider>())collider.enabled=false;
            if(solid){bounds=BoundsOf(instance);var box=wrapper.gameObject.AddComponent<BoxCollider>();box.center=bounds.center;box.size=bounds.size;}
            wrapper.localRotation=Quaternion.Euler(tilt.x,yaw,tilt.z);wrapper.localPosition=position;bounds=BoundsOf(instance);wrapper.position+=Vector3.up*(position.y-bounds.min.y);
            return wrapper;
        }
        static void Beam(Transform root,string name,Vector3 a,Vector3 b,float width,Material material,bool solid=true)
        {var go=Box(root,name,(a+b)*.5f,new Vector3(width,width,(b-a).magnitude),material,solid);go.transform.localRotation=Quaternion.LookRotation(b-a);}
        static void Text(Transform parent,string name,string text,Vector3 position,float size,Color colour,Vector3 angles=default)
        {var label=Group(parent,name,position);label.gameObject.layer=2;label.localRotation=Quaternion.Euler(angles);var mesh=label.gameObject.AddComponent<TextMesh>();mesh.text=text;mesh.characterSize=size;mesh.fontSize=64;mesh.color=colour;mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;}
        static Mesh FenceMesh()
        {
            string path=Materials+"Chainlink fence panel.asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing!=null)return existing;
            var vertices=new List<Vector3>();var triangles=new List<int>();
            Action<Vector3,Vector3,float> strip=(a,b,width)=>{var side=Vector3.Cross((b-a).normalized,Vector3.forward)*width;int i=vertices.Count;vertices.Add(a-side);vertices.Add(a+side);vertices.Add(b-side);vertices.Add(b+side);triangles.AddRange(new[]{i,i+2,i+1,i+1,i+2,i+3});};
            for(int slope=-1;slope<=1;slope+=2)for(float intercept=-5;intercept<6;intercept+=.35f)
            {
                var points=new List<Vector3>();float y=slope*-2+intercept;if(y>=0&&y<=3)points.Add(new Vector3(-2,y,0));y=slope*2+intercept;if(y>=0&&y<=3)points.Add(new Vector3(2,y,0));
                float x=-intercept/slope;if(x>=-2&&x<=2)points.Add(new Vector3(x,0,0));x=(3-intercept)/slope;if(x>=-2&&x<=2)points.Add(new Vector3(x,3,0));if(points.Count>=2)strip(points[0],points[1],.012f);
            }
            Action<Vector3,Vector3,float> pipe=(a,b,radius)=>
            {
                var direction=(b-a).normalized;var side=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.right:Vector3.up).normalized;var other=Vector3.Cross(direction,side);int start=vertices.Count;
                for(int end=0;end<2;end++)for(int i=0;i<8;i++){float angle=i*Mathf.PI/4;vertices.Add((end==0?a:b)+(side*Mathf.Cos(angle)+other*Mathf.Sin(angle))*radius);}
                for(int i=0;i<8;i++){int j=(i+1)%8;triangles.AddRange(new[]{start+i,start+8+i,start+j,start+j,start+8+i,start+8+j});}
            };
            for(int side=-1;side<=1;side+=2){pipe(new Vector3(side*2,0,0),new Vector3(side*2,3.3f,0),.055f);pipe(new Vector3(side*2,3.3f,0),new Vector3(side*2,3.7f,.28f),.035f);}
            pipe(new Vector3(-2,3.05f,0),new Vector3(2,3.05f,0),.045f);pipe(new Vector3(-2,.12f,0),new Vector3(2,.12f,0),.035f);
            for(int i=0;i<3;i++)pipe(new Vector3(-2,3.35f+i*.12f,.05f+i*.10f),new Vector3(2,3.35f+i*.12f,.05f+i*.10f),.012f);
            var mesh=new Mesh{name="Woven metal security fence"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static void FenceSpan(Transform root,Vector3 a,Vector3 b,Mesh mesh)
        {
            int count=Mathf.CeilToInt(Vector3.Distance(a,b)/4);for(int i=0;i<count;i++)
            {
                var p=Vector3.Lerp(a,b,(i+.5f)/count);var segment=Group(root,"Metal mesh fence",p);segment.localRotation=Quaternion.LookRotation(Vector3.Cross((b-a).normalized,Vector3.up));segment.localScale=new Vector3(Vector3.Distance(a,b)/count/4,1,1);
                segment.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;segment.gameObject.AddComponent<MeshRenderer>().sharedMaterial=steel;segment.gameObject.AddComponent<MayhemFencePanel>();var collider=segment.gameObject.AddComponent<BoxCollider>();collider.center=Vector3.up*1.6f;collider.size=new Vector3(4,3.2f,.15f);segment.gameObject.isStatic=true;
            }
        }
        static void Tower(Transform root,Vector3 position,float yaw,int number)
        {
            var tower=Group(root,"Enterable sniper tower "+number,position);tower.localRotation=Quaternion.Euler(0,yaw,0);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Box(tower,"Steel tower leg",new Vector3(x*2.7f,4,z*2.7f),new Vector3(.28f,8,.28f),steel);
            for(int side=-1;side<=1;side+=2){Beam(tower,"Tower diagonal bracing",new Vector3(side*2.7f,.3f,-2.7f),new Vector3(side*2.7f,7.7f,2.7f),.13f,rust);Beam(tower,"Tower diagonal bracing",new Vector3(-2.7f,.3f,side*2.7f),new Vector3(2.7f,7.7f,side*2.7f),.13f,rust);}
            Box(tower,"Tower floor",new Vector3(0,7.88f,0),new Vector3(7,.24f,7),steel);
            for(int side=-1;side<=1;side+=2)
            {
                Box(tower,"Window sill wall",new Vector3(side*2.3f,8.45f,0),new Vector3(.16f,.9f,4.6f),rust);Box(tower,"Window upper wall",new Vector3(side*2.3f,10.8f,0),new Vector3(.16f,.6f,4.6f),steel);
                Box(tower,"Front door side cover",new Vector3(side*1.55f,9.3f,-2.3f),new Vector3(1.5f,2.6f,.16f),rust);
                for(int z=-1;z<=1;z+=2)Box(tower,"Cabin corner post",new Vector3(side*2.3f,9.5f,z*2.3f),new Vector3(.18f,3.1f,.18f),steel);
            }
            Box(tower,"Rear window sill wall",new Vector3(0,8.45f,2.3f),new Vector3(4.6f,.9f,.16f),rust);Box(tower,"Rear window upper wall",new Vector3(0,10.8f,2.3f),new Vector3(4.6f,.6f,.16f),steel);
            Box(tower,"Door lintel",new Vector3(0,10.85f,-2.3f),new Vector3(4.6f,.5f,.16f),steel);Box(tower,"Corrugated cabin roof",new Vector3(0,11.25f,0),new Vector3(5.2f,.20f,5.2f),steel);
            for(int i=0;i<12;i++)Box(tower,"Roof corrugation",new Vector3(-2.4f+i*.43f,11.39f,0),new Vector3(.07f,.09f,5.2f),rust,false);
            for(int flight=0;flight<2;flight++)for(int step=0;step<20;step++)
            {float y=flight*4+(step+1)*.2f,z=flight==0?-13+step*.5f:-3-step*.5f;Box(tower,"Stair tread",new Vector3(flight==0?4:6,y-.10f,z),new Vector3(1.8f,.2f,.52f),steel);}
            Box(tower,"Mid-stair landing",new Vector3(5,3.9f,-2.6f),new Vector3(3.8f,.2f,1.8f),steel);Box(tower,"Upper landing",new Vector3(7,7.9f,-13),new Vector3(3.8f,.2f,1.5f),steel);
            Box(tower,"Top access walkway",new Vector3(8,7.9f,-8),new Vector3(1.8f,.2f,10.5f),steel);Box(tower,"Cabin access bridge",new Vector3(4.8f,7.9f,-3),new Vector3(7.6f,.2f,1.8f),steel);
            Beam(tower,"Outer stair handrail",new Vector3(3,1,-13),new Vector3(3,5,-3),.08f,yellow);Beam(tower,"Outer stair handrail",new Vector3(7,5.4f,-4),new Vector3(7,8.6f,-12),.08f,yellow);Beam(tower,"Walkway handrail",new Vector3(9,9,-13),new Vector3(9,9,-3),.08f,yellow);
            var ladder=Group(tower,"Automatic tower ladder");var climb=ladder.gameObject.AddComponent<MayhemLadder>();climb.bottom=Group(ladder,"Ladder approach",new Vector3(0,.05f,-4.2f));climb.top=Group(ladder,"Tower landing",new Vector3(0,8.05f,-3));
            for(int side=-1;side<=1;side+=2)Beam(tower,"Ladder rail",new Vector3(side*.45f,.1f,-4.2f),new Vector3(side*.45f,8.8f,-4.2f),.07f,yellow,false);
            for(int rung=0;rung<28;rung++)Beam(tower,"Ladder rung",new Vector3(-.45f,.25f+rung*.3f,-4.2f),new Vector3(.45f,.25f+rung*.3f,-4.2f),.055f,steel,false);
            Box(tower,"Sniper rest shelf",new Vector3(0,8.95f,1.9f),new Vector3(2,.1f,.5f),wood);
        }
        [MenuItem("Mayhem VR/Stages/Rebuild Scrapyard")]
        public static void Build()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Materials);palette.Clear();hiding.Clear();random=new System.Random(9052026);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var root=Group(null,"IRON JACK - SCRAPYARD DEFENCE");
            gravel=Mat("Packed gravel",new Color(.34f,.30f,.24f));steel=Mat("Galvanised steel",new Color(.31f,.36f,.38f));steel.SetFloat("_Metallic",.7f);steel.SetFloat("_Cull",0);rust=Mat("Oxidised steel",new Color(.38f,.17f,.075f));yellow=Mat("Safety yellow",new Color(.92f,.63f,.08f));black=Mat("Rubber and asphalt",new Color(.055f,.065f,.07f));wood=Mat("Old timber",new Color(.29f,.19f,.10f));concrete=Mat("Concrete pads",new Color(.43f,.43f,.39f));
            Box(root,"Surrounding world ground",new Vector3(0,-.5f,0),new Vector3(640,1,640),Mat("Dry outskirts",new Color(.27f,.32f,.22f)));
            Box(root,"Scrapyard gravel",new Vector3(0,.015f,0),new Vector3(180,.03f,140),gravel,false);
            var streets=Group(root,"Road network and neighbourhood");var cars=Group(root,"Stacked wrecks and salvage rows");var junk=Group(root,"Scrap stockpiles and equipment");var fence=Group(root,"Six-opening metal security perimeter");
            var stage=new GameObject("Mayhem Stage").AddComponent<MayhemStage>();stage.stageName="Scrapyard";stage.groundedMovement=true;stage.mission=MayhemMission.Zombies;stage.availableMissions=new[]{MayhemMission.Zombies};stage.defenceCenter=Group(stage.transform,"Defended salvage office",new Vector3(0,0,40));stage.battleCenter=stage.defenceCenter;stage.playerSpawn=Group(stage.transform,"Player Spawn",new Vector3(4,.65f,20));stage.playerSpawn.localRotation=Quaternion.Euler(0,180,0);stage.defenceBoundary=Group(stage.transform,"Fence breach boundary");stage.defenceHalfSize=new Vector2(90,70);
            Vector3[] openings={new Vector3(-40,0,-70),new Vector3(40,0,-70),new Vector3(-90,0,0),new Vector3(90,0,0),new Vector3(-40,0,70),new Vector3(40,0,70)};
            stage.zombieGates=new Transform[6];stage.zombieEntryPoints=new Transform[6];
            for(int i=0;i<6;i++)
            {
                var outward=i<2?Vector3.back:i<4?(i==2?Vector3.left:Vector3.right):Vector3.forward;
                stage.zombieGates[i]=Group(stage.transform,"Breach opening "+(i+1),openings[i]);stage.zombieEntryPoints[i]=Group(stage.transform,"Distant zombie approach "+(i+1),openings[i]+outward*150);
                Box(root,"Gate hardstanding",openings[i]+Vector3.up*.04f,new Vector3(i==2||i==3?15:10,.08f,i==2||i==3?10:15),concrete,false);

            }
            var mesh=FenceMesh();for(int side=-1;side<=1;side+=2)
            {
                FenceSpan(fence,new Vector3(-90,0,side*70),new Vector3(-45,0,side*70),mesh);FenceSpan(fence,new Vector3(-35,0,side*70),new Vector3(35,0,side*70),mesh);FenceSpan(fence,new Vector3(45,0,side*70),new Vector3(90,0,side*70),mesh);
                FenceSpan(fence,new Vector3(side*90,0,-70),new Vector3(side*90,0,-5),mesh);FenceSpan(fence,new Vector3(side*90,0,5),new Vector3(side*90,0,70),mesh);
            }
            // The six approach roads remain clear from the distant spawns to the fence.
            var road=City+"Roads/Road Lane_01.prefab";
            for(int z=-270;z<=270;z+=20)foreach(float x in new[]{-40f,40f})if(Mathf.Abs(z)>=80)Asset(streets,road,new Vector3(x,.02f,z),20,0,"Approach road",0,false);
            for(int x=-270;x<=270;x+=20)if(Mathf.Abs(x)>=100)Asset(streets,road,new Vector3(x,.02f,0),20,90,"East-west approach road",0,false);
            for(int x=-100;x<=100;x+=20)for(int side=-1;side<=1;side+=2)Asset(streets,road,new Vector3(x,.02f,side*90),20,90,"Ring road",0,false);
            for(int z=-80;z<=80;z+=20)for(int side=-1;side<=1;side+=2)Asset(streets,road,new Vector3(side*110,.02f,z),20,0,"Ring road",0,false);
            for(int side=-1;side<=1;side+=2)for(int row=0;row<2;row++)for(int column=0;column<7;column++)
            {
                float x=-240+column*80;if(Mathf.Abs(x-40)<25||Mathf.Abs(x+40)<25)continue;
                Asset(streets,City+"Buildings/Building_House_0"+(1+column%4)+"_color0"+(1+(row+column)%3)+".prefab",new Vector3(x,0,side*(145+row*100)),R(17,24),side>0?180:0,"Outskirts house",0);
            }
            for(int side=-1;side<=1;side+=2)for(int i=0;i<4;i++)Asset(streets,City+"Buildings/Building_House_02_color02.prefab",new Vector3(side*(165+i%2*70),0,(i<2?-1:1)*65),22,side>0?90:-90,"Roadside house",0);
            for(int side=-1;side<=1;side+=2)for(int i=0;i<9;i++)Asset(streets,City+"Props/Props_Street Light.prefab",new Vector3(-100+i*25,0,side*104),1.2f,side>0?180:0,"Street lamp",0,false);
            for(int side=-1;side<=1;side+=2)for(int row=0;row<2;row++)for(int x=-270;x<=270;x+=20)Asset(streets,road,new Vector3(x,.02f,side*(125+row*100)),20,90,"Residential cross street",0,false);
            var office=Asset(root,City+"Buildings/Building_Auto Service.prefab",new Vector3(0,0,40),26,180,"Defended salvage office",1);stage.defenceStructure=office.gameObject;
            Asset(root,City+"Buildings/Building_Factory.prefab",new Vector3(-54,0,40),24,0,"Dismantling workshop",2);
            BuildCarMaze(cars,stage);
            for(int i=0;i<3;i++)Asset(cars,City+"Vehicles/Vehicle with Static Wheels/Vehicle_Bus_color0"+(1+i%3)+".prefab",new Vector3(-55+i*55,0,64),2.6f,90+R(-8,8),"Scrapped bus",2,true,new Vector3(0,0,0));
            for(int i=0;i<3;i++)Asset(cars,City+"Vehicles/Vehicle with Static Wheels/Vehicle_Container_color0"+(i+1)+".prefab",new Vector3(i==2?-85:85,0,i==0?-22:22),2.5f,0,"Salvage hauler",1);
            for(int i=0;i<4;i++)
            {
                var container=Group(junk,"Ribbed steel storage container",new Vector3(new[]{-65f,-15f,15f,65f}[i],0,-64));container.localRotation=Quaternion.Euler(0,90,0);
                if(i==7||i==8){UnityEngine.Object.DestroyImmediate(container.gameObject);continue;}
                var colour=Mat("Container "+i%3,i%3==0?new Color(.33f,.40f,.35f):i%3==1?new Color(.44f,.24f,.13f):new Color(.21f,.31f,.38f));Box(container,"Shipping container",new Vector3(0,1.3f,0),new Vector3(2.5f,2.6f,6),colour);
                for(int rib=0;rib<14;rib++)Box(container,"Pressed steel rib",new Vector3(0,1.3f,-2.8f+rib*.43f),new Vector3(2.58f,2.4f,.045f),steel,false);
                for(int side=-1;side<=1;side+=2)Box(container,"Container locking bar",new Vector3(side*.7f,1.3f,-3.04f),new Vector3(.035f,2.3f,.04f),yellow,false);
                hiding.Add(Group(stage.transform,"Container stash",container.TransformPoint(new Vector3(2,.9f,1.6f))));
            }
            for(int i=0;i<45;i++){var spill=Shape(junk,"Oil and grease stain",PrimitiveType.Sphere,new Vector3(R(-82,82),.041f,R(-60,60)),new Vector3(R(1,3),.007f,R(2,5)),black,false);spill.transform.localRotation=Quaternion.Euler(0,R(0,360),0);}
            var wheelPath="Assets/ithappy/Cartoon_City_Free/Prefabs/Cars/Car_19_Wheel_Front_Left.prefab";
            for(int pile=0;pile<12;pile++)for(int tyre=0;tyre<5;tyre++)Asset(junk,wheelPath,new Vector3(-77+pile%4*51+R(-2,2),tyre*.30f,-34+pile/4*34+R(-1,1)),.75f,R(0,360),"Discarded tyre and wheel",2,false,new Vector3(0,0,90));
            for(int i=0;i<36;i++)
            {
                var p=new Vector3(R(-82,82),0,R(-60,60));if(Mathf.Abs(p.z)<8||Mathf.Abs(Mathf.Abs(p.x)-40)<7)continue;
                Shape(junk,"Old oil drum",PrimitiveType.Cylinder,p+Vector3.up*.48f,new Vector3(.65f,.48f,.65f),i%3==0?steel:rust,false);for(int band=0;band<2;band++)Shape(junk,"Oil drum steel band",PrimitiveType.Cylinder,p+Vector3.up*(.2f+band*.55f),new Vector3(.69f,.04f,.69f),black,false);
                if(i%3==0)Asset(junk,"Assets/ithappy/Cartoon_City_Free/Prefabs/Props/Trash_0"+(2+i%5)+".prefab",p+Vector3.right*1.2f,1.2f,R(0,360),"Loose scrapyard rubbish",1,false);
            }
            for(int pile=0;pile<5;pile++)for(int level=0;level<4;level++)for(int slat=0;slat<6;slat++)Box(junk,"Old timber pallet",new Vector3(-60+pile*27+slat*.19f,.12f+level*.24f,-12),new Vector3(.15f,.12f,1.3f),wood,false);
            for(int pile=0;pile<4;pile++)for(int pipe=0;pipe<6;pipe++){var go=Shape(junk,"Discarded steel pipe",PrimitiveType.Cylinder,new Vector3(-65+pile*44,1+pipe%2*.5f,10+pipe/2*.5f),new Vector3(.38f,2.8f,.38f),steel,false);go.transform.localRotation=Quaternion.Euler(0,0,90);}
            var crane=Group(junk,"Scrap loading crane",new Vector3(58,0,-25));Box(crane,"Crane pedestal",new Vector3(0,1,0),new Vector3(4,2,4),rust);Box(crane,"Crane mast",new Vector3(0,6,0),new Vector3(.7f,10,.7f),yellow);Beam(crane,"Crane main boom",new Vector3(0,10,0),new Vector3(-12,13,0),.55f,yellow);Beam(crane,"Crane back brace",new Vector3(0,5,0),new Vector3(-12,13,0),.18f,steel);Beam(crane,"Suspended steel cable",new Vector3(-12,13,0),new Vector3(-12,4,0),.05f,black,false);
            for(int side=-1;side<=1;side+=2)Beam(crane,"Scrap grab claw",new Vector3(-12,4,0),new Vector3(-12+side*.8f,3,0),.17f,rust,false);
            var crusher=Group(junk,"Hydraulic car crusher",new Vector3(55,0,62));Box(crusher,"Crusher base",new Vector3(0,.4f,0),new Vector3(9,.8f,4),yellow);for(int side=-1;side<=1;side+=2)Box(crusher,"Crusher upright",new Vector3(side*4,2.8f,0),new Vector3(.5f,5,3.5f),steel);Box(crusher,"Crusher press plate",new Vector3(0,3.8f,0),new Vector3(8,.6f,3.7f),rust);
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2)Tower(root,new Vector3(side*76,0,end*53),end>0?0:180,(side+1)+(end+1)/2+1);
            Box(root,"Salvage yard sign",new Vector3(0,5,-70),new Vector3(23,3,.3f),steel,false);
            for(int side=-1;side<=1;side+=2)Box(root,"Sign support",new Vector3(side*10,2.4f,-70),new Vector3(.2f,4.8f,.2f),steel);
            Physics.SyncTransforms();float sight=-1;for(int yaw=0;yaw<360;yaw+=90){var direction=Quaternion.Euler(0,yaw,0)*Vector3.forward;float clear=Physics.SphereCast(stage.playerSpawn.position+Vector3.up*1.05f,.3f,direction,out var obstacle,40,~4,QueryTriggerInteraction.Ignore)?obstacle.distance:40;if(clear>sight){sight=clear;stage.playerSpawn.rotation=Quaternion.Euler(0,yaw,0);}}
            stage.hidingSpots=hiding.ToArray();var sun=new GameObject("Late afternoon sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.8f;sun.color=new Color(1,.86f,.69f);sun.shadows=LightShadows.None;sun.transform.rotation=Quaternion.Euler(40,-35,0);RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.53f,.59f,.64f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.0014f;RenderSettings.fogColor=new Color(.57f,.65f,.69f);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
        }
    }
}
