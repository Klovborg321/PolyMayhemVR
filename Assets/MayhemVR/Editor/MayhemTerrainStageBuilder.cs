using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 public static class MayhemTerrainStageBuilder
 {
  public const string Folder="Assets/MayhemVR/Terrains/";public const float Size=320,Vertical=48;
  public static readonly string[] Names={"Rolling Farmland","Dry Ravine Crossings","Terraced Highlands","Quarry Bowl","Wooded Valley"};
  static readonly Vector2[] Loop={new Vector2(-118,-12),new Vector2(-118,-70),new Vector2(-105,-105),new Vector2(0,-112),new Vector2(105,-105),new Vector2(118,-70),new Vector2(118,12),new Vector2(118,70),new Vector2(105,105),new Vector2(0,112),new Vector2(-105,105),new Vector2(-118,70),new Vector2(-118,-12)};
  static readonly Vector2[][] Lanes={new[]{new Vector2(-112,-12),new Vector2(-90,-32),new Vector2(-48,-28),new Vector2(-10,22),new Vector2(35,30),new Vector2(78,32),new Vector2(112,12)},new[]{new Vector2(-112,-12),new Vector2(-98,-60),new Vector2(-64,-84),new Vector2(-10,-64),new Vector2(40,-83),new Vector2(90,-60),new Vector2(112,12)},new[]{new Vector2(-112,-12),new Vector2(-98,60),new Vector2(-60,86),new Vector2(-10,65),new Vector2(45,82),new Vector2(90,60),new Vector2(112,12)}};
  static readonly Vector2[] Centres={new Vector2(-62,32),new Vector2(62,-32),new Vector2(-72,-136),new Vector2(72,-136),new Vector2(-72,136),new Vector2(72,136)};
  struct Pad{public Vector2 centre,size;public float height;}
  struct Road{public Vector2 a,b;public float ha,hb;}
  static float Smooth(float value){value=Mathf.Clamp01(value);return value*value*(3-2*value);}
  static float Hill(float x,float z,float cx,float cz,float sx,float sz,float height)=>height*Mathf.Exp(-((x-cx)*(x-cx)/(sx*sx)+(z-cz)*(z-cz)/(sz*sz)));
  static float Raw(int kind,float x,float z)
  {
   float n=(Mathf.PerlinNoise((x+1200+kind*131)*.018f,(z+900-kind*59)*.018f)-.5f)*1.6f;float h;
   if(kind==0){float ditch=z-23*Mathf.Sin(x/37);h=14+2.6f*Mathf.Sin(x/41)*Mathf.Cos(z/36)+Hill(x,z,-55,-20,26,22,6)+Hill(x,z,62,48,23,29,6)-3.8f*Mathf.Exp(-ditch*ditch/32)+Hill(x,z,0,0,15,19,10);}
   else if(kind==1){float ravine=x-18*Mathf.Sin(z/48);float crossing=0;foreach(float bridge in new[]{-72f,0f,72f})crossing=Mathf.Max(crossing,1-Smooth((Mathf.Abs(z-bridge)-5)/10));h=18+3*Mathf.Cos(z/41)+Hill(x,z,-65,53,28,30,4)+Hill(x,z,62,-55,25,35,5)-8*Mathf.Exp(-ravine*ravine/160)*(1-crossing)+Hill(x,z,0,0,15,18,8);}
   else if(kind==2){float terrace=6*Smooth((Mathf.Abs(x)-30)/38)+5*Smooth((Mathf.Abs(x)-78)/40);h=11+terrace+2*Mathf.Sin(z/45)+Hill(x,z,-52,-45,22,24,5)+Hill(x,z,58,50,24,22,5)+Hill(x,z,0,0,17,20,17);}
   else if(kind==3){float r=Mathf.Sqrt(x*x+z*z);h=20-10*Mathf.Exp(-r*r/4900)+6*Mathf.Exp(-(r-78)*(r-78)/250)+Hill(x,z,0,0,17,20,16)+Hill(x,z,-58,45,20,22,4);}
   else{float ditch=x-13*Mathf.Sin(z/31);h=14+10*(1-Mathf.Exp(-x*x/4000))+2*Mathf.Sin(z/43)-3.5f*Mathf.Exp(-ditch*ditch/40)+Hill(x,z,-52,55,22,28,6)+Hill(x,z,55,-55,22,28,6)+Hill(x,z,0,0,18,21,17);}
   float rim=6*Smooth((Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))-141)/18);return Mathf.Clamp(h+n+rim,3,39);
  }
  public static float Segment(Vector2 p,Vector2 a,Vector2 b,out float t){var d=b-a;t=d.sqrMagnitude>.001f?Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude):0;return Vector2.Distance(p,a+d*t);}
  static float RoadDistance(Vector2 p,bool loop){float best=10000,t;if(loop){for(int i=1;i<Loop.Length;i++)best=Mathf.Min(best,Segment(p,Loop[i-1],Loop[i],out t));}else foreach(var lane in Lanes)for(int i=1;i<lane.Length;i++)best=Mathf.Min(best,Segment(p,lane[i-1],lane[i],out t));return best;}
  static float PadWeight(Vector2 p,Pad pad){float x=Mathf.Max(0,Mathf.Abs(p.x-pad.centre.x)-pad.size.x*.5f-1.6f),z=Mathf.Max(0,Mathf.Abs(p.y-pad.centre.y)-pad.size.y*.5f-1.6f);return 1-Smooth(Mathf.Sqrt(x*x+z*z)/11);}
  static float Height(int kind,Vector2 p,Pad[] pads,List<Road> roads,float loopHeight)
  {
   float h=Raw(kind,p.x,p.y),sum=0,weight=0,presence=0;
   foreach(var road in roads){float d=Segment(p,road.a,road.b,out float t);if(d>11)continue;float w=Mathf.Exp(-d*d/18);sum+=Mathf.Lerp(road.ha,road.hb,t)*w;weight+=w;presence=Mathf.Max(presence,1-Smooth((d-3.5f)/7.5f));}
   if(weight>.00001f)h=Mathf.Lerp(h,sum/weight,presence);
   float ld=RoadDistance(p,true);h=Mathf.Lerp(h,loopHeight,1-Smooth((ld-4.8f)/13));
   foreach(var pad in pads)h=Mathf.Lerp(h,pad.height,PadWeight(p,pad));return Mathf.Clamp(h,2,43);
  }
  static TerrainLayer Layer(string name,Color colour)
  {
   string png=Folder+"Art/"+name+".png";if(!File.Exists(png)){var tex=new Texture2D(128,128,TextureFormat.RGB24,false);var pixels=new Color[128*128];for(int y=0;y<128;y++)for(int x=0;x<128;x++){float grain=.025f*Mathf.Sin(x*Mathf.PI/8)*Mathf.Cos(y*Mathf.PI/16)+.018f*Mathf.Sin((x+y)*Mathf.PI/4);pixels[y*128+x]=new Color(colour.r+grain,colour.g+grain,colour.b+grain,1);}tex.SetPixels(pixels);tex.Apply();File.WriteAllBytes(png,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(png);var importer=(TextureImporter)AssetImporter.GetAtPath(png);importer.wrapMode=TextureWrapMode.Repeat;importer.mipmapEnabled=true;importer.anisoLevel=1;importer.SaveAndReimport();}
   string path=Folder+"Art/"+name+".terrainlayer";var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);if(layer==null){layer=new TerrainLayer();AssetDatabase.CreateAsset(layer,path);}layer.diffuseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(png);layer.tileSize=new Vector2(12,12);layer.metallic=0;layer.smoothness=0;EditorUtility.SetDirty(layer);return layer;
  }
  static Transform Marker(Transform parent,string name,Vector3 position){var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=position;return t;}
  static Vector3 OnGround(Terrain terrain,Vector2 p,float lift=.05f)=>new Vector3(p.x,terrain.SampleHeight(new Vector3(p.x,0,p.y))+terrain.transform.position.y+lift,p.y);
  static Material TerrainMaterial(){var path=Folder+"Art/Countryside Terrain.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;}
  [MenuItem("Mayhem VR/Terrains/Create Five Countryside Stages (06-10)")]
  public static void Build()
  {
   if(!Application.isBatchMode&&Enumerable.Range(6,5).Any(i=>File.Exists("Assets/Scenes/Stage_"+i.ToString("00")+".unity"))){Debug.LogWarning("Stages 06-10 already exist. Edit their Terrain components or duplicate them; the builder will not overwrite authored stages from this menu.");return;}
   Directory.CreateDirectory(Folder+"Art");Directory.CreateDirectory(Folder+"Data");AssetDatabase.Refresh();var grass=Layer("Meadow grass",new Color(.38f,.46f,.23f));var soil=Layer("Packed earth",new Color(.42f,.31f,.20f));var rock=Layer("Weathered rock",new Color(.46f,.45f,.37f));var sand=Layer("Quarry sand",new Color(.61f,.52f,.34f));var mat=TerrainMaterial();
   for(int kind=0;kind<5;kind++)Create(kind,new[]{grass,kind==3?sand:soil,rock},mat);
   var list=Resources.Load<MayhemStageList>("MayhemStages");foreach(int i in Enumerable.Range(6,5)){string path="Assets/Scenes/Stage_"+i.ToString("00")+".unity";if(list!=null&&!list.scenes.Contains(path)){list.scenes.Add(path);EditorUtility.SetDirty(list);}if(!EditorBuildSettings.scenes.Any(s=>s.path==path))EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();}AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("Five 320 x 320 m terrain stages created and registered.");
  }
  static void Create(int kind,TerrainLayer[] layers,Material material)
  {
   var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);string id=(kind+6).ToString("00");float loopHeight=Loop.Take(Loop.Length-1).Select(p=>Raw(kind,p.x,p.y)).Average();
   var pads=new List<Pad>{new Pad{centre=new Vector2(-112,-12),size=new Vector2(38,30),height=loopHeight},new Pad{centre=new Vector2(112,12),size=new Vector2(38,30),height=loopHeight}};foreach(var centre in Centres)pads.Add(new Pad{centre=centre,size=new Vector2(32,26),height=Mathf.Abs(centre.y)>100?loopHeight:Raw(kind,centre.x,centre.y)});
   var roads=new List<Road>();foreach(var lane in Lanes)for(int i=1;i<lane.Length;i++)roads.Add(new Road{a=lane[i-1],b=lane[i],ha=i==1?loopHeight:Mathf.Clamp(Raw(kind,lane[i-1].x,lane[i-1].y),loopHeight-5,loopHeight+5),hb=i==lane.Length-1?loopHeight:Mathf.Clamp(Raw(kind,lane[i].x,lane[i].y),loopHeight-5,loopHeight+5)});
   string dataPath=Folder+"Data/Terrain_"+id+".asset";var data=AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);if(data==null){data=new TerrainData();AssetDatabase.CreateAsset(data,dataPath);}data.heightmapResolution=257;data.size=new Vector3(Size,Vertical,Size);data.alphamapResolution=128;data.baseMapResolution=512;data.terrainLayers=layers;
   var padArray=pads.ToArray();var heights=new float[257,257];for(int z=0;z<257;z++)for(int x=0;x<257;x++)heights[z,x]=Height(kind,new Vector2(x*Size/256-160,z*Size/256-160),padArray,roads,loopHeight)/Vertical;data.SetHeights(0,0,heights);
   var splat=new float[128,128,3];for(int z=0;z<128;z++)for(int x=0;x<128;x++){var p=new Vector2(x*Size/127-160,z*Size/127-160);float road=Mathf.Min(RoadDistance(p,true),RoadDistance(p,false)),plot=pads.Max(pad=>PadWeight(p,pad));float dirt=Mathf.Max(1-Smooth((road-3)/5),plot*.75f);if(kind==3)dirt=Mathf.Max(dirt,.65f*(1-Smooth((p.magnitude-65)/40)));float stone=Mathf.Clamp01((data.GetSteepness((p.x+160)/Size,(p.y+160)/Size)-24)/25)*.85f;splat[z,x,2]=stone;splat[z,x,1]=dirt*(1-stone);splat[z,x,0]=(1-dirt)*(1-stone);}data.SetAlphamaps(0,0,splat);EditorUtility.SetDirty(data);
   var root=new GameObject("Terrain "+id+" - "+Names[kind]);var layout=root.AddComponent<MayhemTerrainLayout>();layout.layoutName=Names[kind];var surface=Terrain.CreateTerrainGameObject(data);surface.name="Editable Unity Terrain";surface.transform.SetParent(root.transform,false);surface.transform.localPosition=new Vector3(-160,0,-160);var terrain=surface.GetComponent<Terrain>();terrain.materialTemplate=material;terrain.drawInstanced=true;terrain.heightmapPixelError=8;terrain.basemapDistance=140;terrain.detailObjectDistance=0;terrain.treeDistance=0;terrain.drawTreesAndFoliage=false;terrain.shadowCastingMode=ShadowCastingMode.On;surface.isStatic=true;layout.terrain=terrain;
   var spawnGroup=Marker(root.transform,"PvP spawn areas - keep clear",Vector3.zero);layout.spawnBlue=Marker(spawnGroup,"PvP Spawn A - Blue",OnGround(terrain,new Vector2(-112,-12)));layout.spawnRed=Marker(spawnGroup,"PvP Spawn B - Red",OnGround(terrain,new Vector2(112,12)));layout.spawnBlue.rotation=Quaternion.Euler(0,90,0);layout.spawnRed.rotation=Quaternion.Euler(0,270,0);
   var plots=Marker(root.transform,"Flat building plots - select layout for outlines",Vector3.zero);layout.buildingPlots=new Transform[6];layout.plotSizes=new Vector2[6];for(int i=0;i<6;i++){layout.buildingPlots[i]=Marker(plots,"Plot "+(i+1)+" - 32 x 26 metres",OnGround(terrain,Centres[i],.02f));layout.plotSizes[i]=new Vector2(32,26);}
   var route=Marker(root.transform,"Graded convoy loop",Vector3.zero);layout.convoyRoute=Loop.Select((p,i)=>Marker(route,"Road "+i.ToString("00"),OnGround(terrain,p,.04f))).ToArray();layout.walkingRoutes=new MayhemTerrainPath[3];for(int lane=0;lane<3;lane++){var holder=Marker(root.transform,"Walking lane "+(lane+1),Vector3.zero);layout.walkingRoutes[lane]=new MayhemTerrainPath{name="Lane "+(lane+1),points=Lanes[lane].Select((p,i)=>Marker(holder,"Path "+i,OnGround(terrain,p))).ToArray()};}
   AddCover(layout,kind,pads.ToArray());Boundary(layout,id);Physics.SyncTransforms();var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"Terrain_"+id+".prefab");UnityEngine.Object.DestroyImmediate(root);root=(GameObject)PrefabUtility.InstantiatePrefab(prefab);layout=root.GetComponent<MayhemTerrainLayout>();
   AddExampleLandmark(layout,kind);
   var stageObject=new GameObject("Mayhem Stage - "+Names[kind]);var stage=stageObject.AddComponent<MayhemStage>();stage.stageName=Names[kind];stage.groundedMovement=true;stage.availableMissions=new[]{MayhemMission.HiddenFlag,MayhemMission.Deathmatch};stage.mission=MayhemMission.Random;stage.playerSpawn=layout.spawnBlue;stage.pvpSpawnA=layout.spawnBlue;stage.pvpSpawnB=layout.spawnRed;stage.battleCenter=Marker(stageObject.transform,"Battle centre",OnGround(layout.terrain,Vector2.zero,.8f));stage.convoyRoute=layout.convoyRoute;
   var sun=new GameObject("Daylight").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.transform.rotation=Quaternion.Euler(43,-35,0);sun.shadows=LightShadows.Hard;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.7f,.72f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.72f,.81f,.82f);RenderSettings.fogDensity=.0018f;var cam=new GameObject("Main Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.transform.position=layout.spawnBlue.position+Vector3.up*1.65f;cam.transform.rotation=layout.spawnBlue.rotation;cam.clearFlags=CameraClearFlags.Skybox;cam.farClipPlane=500;EditorSceneManager.SaveScene(scene,"Assets/Scenes/Stage_"+id+".unity");
  }
  static T CountryAsset<T>(string relative) where T:UnityEngine.Object
  {
   var asset=AssetDatabase.LoadAssetAtPath<T>(MayhemCountrysideKitBuilder.Kit+relative);if(asset!=null)return asset;
   string filename=Path.GetFileName(relative),filter=typeof(T)==typeof(GameObject)?"Prefab":typeof(T).Name;
   foreach(var guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(relative)+" t:"+filter)){var path=AssetDatabase.GUIDToAssetPath(guid);if(Path.GetFileName(path).Equals(filename,StringComparison.OrdinalIgnoreCase))return AssetDatabase.LoadAssetAtPath<T>(path);}return null;
  }
  public static void AddExampleLandmark(MayhemTerrainLayout layout,int kind)
  {
   var names=new[]{"Barn_Red_Loft","Water_Tower_Ladder","Windmill_Loft","Grain_Silo_Ladder","Barn_Timber_Loft"};var asset=CountryAsset<GameObject>(names[kind]+".prefab");if(asset==null)return;var holder=new GameObject("Optional example landmark - replace or remove");var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);instance.transform.SetParent(holder.transform,false);instance.transform.position=layout.buildingPlots[0].position;layout.buildingPlots[0].name="Plot 1 - example landmark - replace freely";
  }
  static void AddCover(MayhemTerrainLayout layout,int kind,Pad[] pads)
  {
   var root=Marker(layout.transform,"Removable countryside cover - building plots remain empty",Vector3.zero);var random=new System.Random(606+kind*91);var cover=new[]{"Field_Boulder_Cluster","Hay_Bales_High_Stack","Hedgerow_Dense","Timber_Log_Pile","Timber_Barricade","Stone_Wall_High_Corner"};int count=0;
   for(int attempt=0;attempt<700&&count<54;attempt++){var p=new Vector2((float)random.NextDouble()*282-141,(float)random.NextDouble()*282-141);if(RoadDistance(p,true)<13||RoadDistance(p,false)<8||pads.Any(pad=>Mathf.Abs(p.x-pad.centre.x)<pad.size.x*.5f+6&&Mathf.Abs(p.y-pad.centre.y)<pad.size.y*.5f+6))continue;var data=layout.terrain.terrainData;if(data.GetSteepness((p.x+160)/Size,(p.y+160)/Size)>25)continue;string name=kind==4&&count%2==0?(count%4==0?"Oak_Tree":"Pine_Tree"):cover[count%cover.Length];var asset=CountryAsset<GameObject>(name+".prefab");if(asset==null)continue;var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);instance.transform.SetParent(root,false);instance.transform.localPosition=OnGround(layout.terrain,p,0);instance.transform.localRotation=Quaternion.Euler(0,random.Next(360),0);instance.transform.localScale=Vector3.one*(name=="Field_Boulder_Cluster"?1.2f:1);count++;}
   // Taller outer cover gives flag/search hiding spots beyond the central combat lanes.
   foreach(int side in new[]{-1,1})for(int i=0;i<5;i++){var p=new Vector2(side*143,-100+i*50);var asset=CountryAsset<GameObject>("Field_Boulder_Cluster.prefab");if(asset==null)continue;var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);instance.transform.SetParent(root,false);instance.transform.localPosition=OnGround(layout.terrain,p);instance.transform.localRotation=Quaternion.Euler(0,i*71,0);instance.transform.localScale=Vector3.one*1.4f;}
  }
  static void Boundary(MayhemTerrainLayout layout,string id)
  {
   var holder=Marker(layout.transform,"Outer map fence and safety boundary",Vector3.zero);var verts=new List<Vector3>();var tris=new List<int>();
   Action<Vector3,Vector3,float> beam=(a,b,width)=>{var d=(b-a).normalized;var side=Vector3.Cross(d,Vector3.up);if(side.sqrMagnitude<.1f)side=Vector3.right;side=side.normalized*width*.5f;var up=Vector3.Cross(side,d).normalized*width*.5f;int n=verts.Count;foreach(var p in new[]{a,b}){verts.Add(p-side-up);verts.Add(p+side-up);verts.Add(p+side+up);verts.Add(p-side+up);}foreach(int i in new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7})tris.Add(n+i);};
   for(int side=0;side<4;side++){var axis=Quaternion.Euler(0,side*90,0);for(int i=0;i<40;i++){var a=axis*new Vector3(-160+i*8,0,159);var b=axis*new Vector3(-152+i*8,0,159);a.y=layout.terrain.SampleHeight(a);b.y=layout.terrain.SampleHeight(b);beam(a,a+Vector3.up*2.6f,.2f);beam(a+Vector3.up*.9f,b+Vector3.up*.9f,.15f);beam(a+Vector3.up*1.9f,b+Vector3.up*1.9f,.15f);}var wall=Marker(holder,"Boundary collision "+side,axis*new Vector3(0,24,160));wall.rotation=Quaternion.Euler(0,side*90,0);var box=wall.gameObject.AddComponent<BoxCollider>();box.size=new Vector3(322,80,.4f);}
   var mesh=new Mesh{name="Terrain fence "+id};mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();string path=Folder+"Art/Terrain fence "+id+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old==null)AssetDatabase.CreateAsset(mesh,path);else{EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;EditorUtility.SetDirty(old);}var go=Marker(holder,"Combined timber perimeter",Vector3.zero).gameObject;go.layer=2;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=CountryAsset<Material>("Art/Farm timber.mat");go.isStatic=true;
  }
 }
 [CustomEditor(typeof(MayhemTerrainLayout))][UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp-Editor",sourceClassName:"WormTerrainLayoutInspector")]
    public sealed class MayhemTerrainLayoutInspector:UnityEditor.Editor
 {
  public override void OnInspectorGUI(){DrawDefaultInspector();EditorGUILayout.HelpBox("Green outlines are flat 32 x 26 m building plots. Leave the two spawn yards and marked road/walking routes clear. Terrain data is editable with Unity Terrain tools.",MessageType.Info);if(GUILayout.Button("Assign this terrain's spawns and route to Mayhem Stage")){QuestProjectSetup.AddStageMarkers();var stage=UnityEngine.Object.FindAnyObjectByType<MayhemStage>();var layout=(MayhemTerrainLayout)target;if(stage!=null){Undo.RecordObject(stage,"Use terrain layout");stage.pvpSpawnA=layout.spawnBlue;stage.pvpSpawnB=layout.spawnRed;stage.playerSpawn=layout.spawnBlue;stage.convoyRoute=layout.convoyRoute;stage.groundedMovement=true;EditorUtility.SetDirty(stage);EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);}}}
 }
}
