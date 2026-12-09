using System;using System.Collections.Generic;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// The five extra race maps, each built from nothing into its own scene (Stage_12 to Stage_16) by
 /// Mayhem VR > Race > Build Race Maps: Palm Beach, Alpine Pass, Frost Forest, Neon Skyway and Downtown.
 /// Every map is a long closed loop (3 to 4 km) with the same race kit as Canyon Rally: road, start gantry and
 /// grid, pickups and boost pads (placed by the game from the track), and lots of themed set dressing from the
 /// project's own packs. Safe to run again: each scene is remade from scratch.
 /// </summary>
 public static partial class MayhemRaceTrackBuilder
 {
  public sealed class RaceMap{public string key,title;public int stage;public string Path=>"Assets/Scenes/Stage_"+stage+".unity";}
  public static readonly RaceMap[] RaceMaps=
  {
   new RaceMap{key="beach",stage=12,title="Palm Beach"},new RaceMap{key="mountain",stage=13,title="Alpine Pass"},new RaceMap{key="snow",stage=14,title="Frost Forest"},
   new RaceMap{key="neon",stage=15,title="Neon Skyway"},new RaceMap{key="city",stage=16,title="Downtown"},new RaceMap{key="summit",stage=17,title="Summit Switchbacks"},
  };
  const string MapArt="Assets/MayhemVR/Race/Maps/";
  const string PalmovP="Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/",SimpleP="Assets/SimplePoly City - Low Poly Assets/Prefab/",HappyP="Assets/ithappy/Cartoon_City_Free/Prefabs/",SkydenP="Assets/Skyden_Games/Low Poly Environment/Prefabs/",CountryP="Assets/Countryside/",KitP="Assets/ConstructionKit/";
  [MenuItem("Mayhem VR/Race/Build Race Maps (all five)")]
  static void BuildMapsMenu()=>Debug.Log("RACE MAPS\n"+BuildMaps("all"));
  public static string BuildMaps(string which)
  {
   var log=new List<string>();
   foreach(var m in RaceMaps)
   {
    if(which!="all"&&which!=m.key)continue;var started=DateTime.Now;
    try{log.Add(m.title+": "+BuildMap(m)+" ("+(DateTime.Now-started).TotalSeconds.ToString("0")+" s)");}catch(Exception e){log.Add(m.title+": FAILED "+e);}
   }
   AssetDatabase.SaveAssets();return string.Join("\n",log);
  }
  static string BuildMap(RaceMap m)
  {
   Directory.CreateDirectory(MapArt);Directory.CreateDirectory(Folder+"Art");AssetDatabase.Refresh();
   var open=SceneManager.GetSceneByPath(m.Path);if(open.IsValid()&&open.isLoaded&&SceneManager.sceneCount>1)EditorSceneManager.CloseScene(open,true);
   var previous=SceneManager.GetActiveScene();Scene scene;string log;
   // Unity refuses a new additive scene while an untitled scene is open: rebuild inside the saved map scene instead.
   if(File.Exists(m.Path)&&SceneManager.GetActiveScene().path==""){scene=EditorSceneManager.OpenScene(m.Path,OpenSceneMode.Additive);foreach(var r in scene.GetRootGameObjects())UnityEngine.Object.DestroyImmediate(r);}
   else scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
   try
   {
    SceneManager.SetActiveScene(scene);
    switch(m.key)
    {
     case "beach":log=BuildBeach(scene,m);break;
     case "mountain":log=BuildMountain(scene,m);break;
     case "snow":log=BuildSnow(scene,m);break;
     case "neon":log=BuildNeon(scene,m);break;
     case "summit":log=BuildSummit(scene,m);break;
     default:log=BuildCity(scene,m);break;
    }
    EditorSceneManager.SaveScene(scene,m.Path);
   }
   finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
   AssetDatabase.SaveAssets();log+=Relink(m);RegisterScene(m.Path);return log;
  }
  /// <summary>Reopens the saved map and points its terrain at the saved ground asset again if the link came back empty
  /// (seen on the beach map: the ground asset is replaced during the build and the scene kept a stale reference).</summary>
  static string Relink(RaceMap m)
  {
   var scene=EditorSceneManager.OpenScene(m.Path,OpenSceneMode.Additive);string note="";
   try
   {
    var data=AssetDatabase.LoadAssetAtPath<TerrainData>(MapArt+m.key+" terrain.asset");
    foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true)))
    {
     if(t.terrainData!=null||data==null)continue;t.terrainData=data;var c=t.GetComponent<TerrainCollider>();if(c!=null)c.terrainData=data;note=" (ground relinked)";
    }
    if(note!=""){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
   }
   finally{EditorSceneManager.CloseScene(scene,true);}
   return note;
  }
  internal static void RegisterScene(string path)
  {
   var list=Resources.Load<MayhemStageList>("MayhemStages");
   if(list!=null&&!list.scenes.Contains(path)){list.scenes.Add(path);EditorUtility.SetDirty(list);}
   if(!EditorBuildSettings.scenes.Any(s=>s.path==path))EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();
  }
  /// <summary>Pictures for the map picker: Resources/ArcadeTiles/map_Stage_N.png for every race map.</summary>
  [MenuItem("Mayhem VR/Race/Capture Race Map Pictures")]
  static void CaptureMenu()=>Debug.Log("RACE MAP PICTURES\n"+CaptureMapPictures("all"));
  public static string CaptureMapPictures(string which)
  {
   var lines=new List<string>();var paths=new List<string>{ScenePath};paths.AddRange(RaceMaps.Where(m=>which=="all"||which==m.key).Select(m=>m.Path));
   // "every": a picture for every map in the build (the map board of every game shows them), not just the race maps.
   if(which=="every")paths=EditorBuildSettings.scenes.Where(e=>e.enabled&&!e.path.Contains("lobby")).Select(e=>e.path).ToList();
   if(which.StartsWith("only:"))paths=which.Substring(5).Split(',').Select(k=>"Assets/Scenes/Stage_"+k+".unity").ToList();
   foreach(var path in paths){using var hide=new OnlyScene(path);var id="map_"+System.IO.Path.GetFileNameWithoutExtension(path);try{lines.Add(id+": "+MayhemArcadeTileCapture.Capture(new MayhemArcadeGame{id=id,pictureScene=path}));}catch(Exception e){lines.Add(id+": failed "+e.Message);}}
   AssetDatabase.Refresh();return string.Join("\n",lines);
  }
  /// <summary>While alive, hides every loaded scene's objects (the scene you have open), so pictures of another map show only that map.</summary>
  public sealed class OnlyScene:IDisposable
  {
   readonly List<GameObject> hidden=new List<GameObject>();
   public OnlyScene(string keep=null){for(int i=0;i<SceneManager.sceneCount;i++){var s=SceneManager.GetSceneAt(i);if(!s.isLoaded||s.path==keep)continue;foreach(var r in s.GetRootGameObjects())if(r.activeSelf){r.SetActive(false);hidden.Add(r);}}}
   public void Dispose(){foreach(var r in hidden)if(r!=null)r.SetActive(true);}
  }
  // ------------------------------------------------------------------ track shapes
  static Vector2[] Resample(List<Vector2> dense,float spacing)
  {
   int n=dense.Count;float total=0;for(int i=0;i<n;i++)total+=Vector2.Distance(dense[i],dense[(i+1)%n]);
   int count=Mathf.Max(40,Mathf.RoundToInt(total/spacing));float step=total/count;var o=new Vector2[count];int seg=0;float segStart=0,segLen=Vector2.Distance(dense[0],dense[1%n]);
   for(int k=0;k<count;k++){float s=k*step;while(segStart+segLen<s&&seg<n-1){segStart+=segLen;seg++;segLen=Vector2.Distance(dense[seg],dense[(seg+1)%n]);}o[k]=Vector2.Lerp(dense[seg],dense[(seg+1)%n],segLen>0?(s-segStart)/segLen:0);}
   return o;
  }
  static Vector2[] SmoothLoop(Vector2[] p,int passes){int n=p.Length;for(int k=0;k<passes;k++){var q=new Vector2[n];for(int i=0;i<n;i++)q[i]=(p[(i-1+n)%n]+p[i]*2+p[(i+1)%n])*.25f;p=q;}return p;}
  static float MinBendRadius(Vector2[] p)
  {
   int n=p.Length;float best=float.MaxValue;
   for(int i=0;i<n;i++){var a=p[(i-3+n)%n];var b=p[i];var c=p[(i+3)%n];float ab=(b-a).magnitude,bc=(c-b).magnitude,ca=(a-c).magnitude;float area=Mathf.Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))*.5f;if(area<1e-3f)continue;best=Mathf.Min(best,ab*bc*ca/(4*area));}
   return best;
  }
  static float MinSeparation(Vector2[] p,int skip){int n=p.Length;float best=float.MaxValue;for(int i=0;i<n;i+=2)for(int j=i+skip;j<n;j+=2){if(n-(j-i)<skip)continue;best=Mathf.Min(best,(p[i]-p[j]).sqrMagnitude);}return Mathf.Sqrt(best);}
  /// <summary>A long wobbly loop round the origin (star shaped, so it never crosses itself), points about 6 m apart.</summary>
  static Vector2[] PolarLoop(int seed,float radius,float wobble,Vector2 stretch,float minRadius)
  {
   var rnd=new System.Random(seed);var amp=new float[8];var phase=new float[8];
   for(int k=2;k<8;k++){amp[k]=(float)(rnd.NextDouble()*.6+.4)/k*(k>=6?.6f:1);phase[k]=(float)(rnd.NextDouble()*Math.PI*2);}
   Vector2[] best=null;float scale=wobble;
   for(int attempt=0;attempt<30;attempt++,scale*=.9f)
   {
    var dense=new List<Vector2>();
    for(int i=0;i<3000;i++){float t=i/3000f*Mathf.PI*2,r=1;for(int k=2;k<8;k++)r+=scale*amp[k]*Mathf.Cos(k*t+phase[k]);dense.Add(new Vector2(Mathf.Cos(t)*stretch.x,Mathf.Sin(t)*stretch.y)*radius*r);}
    best=SmoothLoop(Resample(dense,6),6);best=Resample(best.ToList(),6);
    if(MinBendRadius(best)>=minRadius&&MinSeparation(best,25)>=55)return best;
   }
   return best;
  }
  /// <summary>Track radius by angle (720 bins) for a loop round the origin.</summary>
  static float[] AngleRadii(Vector2[] p)
  {
   var bins=new float[720];for(int i=0;i<720;i++)bins[i]=-1;int n=p.Length;
   for(int i=0;i<n;i++)for(int k=0;k<4;k++){var q=Vector2.Lerp(p[i],p[(i+1)%n],k/4f);int b=Mod(Mathf.FloorToInt((Mathf.Atan2(q.y,q.x)/(Mathf.PI*2)+1)*720),720);bins[b]=q.magnitude;}
   for(int pass=0;pass<720;pass++){bool any=false;for(int i=0;i<720;i++)if(bins[i]<0){float a=bins[Mod(i-1,720)],b=bins[Mod(i+1,720)];if(a>=0||b>=0){bins[i]=a>=0&&b>=0?(a+b)*.5f:Mathf.Max(a,b);}else any=true;}if(!any)break;}
   return bins;
  }
  static float RadiusAt(float[] bins,float angle){float f=(angle/(Mathf.PI*2)+1)*720;int i=Mathf.FloorToInt(f);return Mathf.Lerp(bins[Mod(i,720)],bins[Mod(i+1,720)],f-i);}
  static Vector3[] To3(Vector2[] p,Func<Vector2,float> height)=>p.Select(q=>new Vector3(q.x,height(q),q.y)).ToArray();
  /// <summary>Distance from the centre line on a coarse grid, for terrain shaping and painting (exact enough at 8 m).</summary>
  sealed class DistanceField
  {
   readonly float[,] d;readonly float cell;readonly Vector2 min;readonly int nx;
   public DistanceField(Vector2[] p,Vector2 min,float size,float cell)
   {
    this.min=min;this.cell=cell;nx=Mathf.CeilToInt(size/cell)+2;d=new float[nx,nx];int n=p.Length;
    for(int z=0;z<nx;z++)for(int x=0;x<nx;x++)
    {
     var q=new Vector2(min.x+x*cell,min.y+z*cell);float best=float.MaxValue;
     for(int i=0;i<n;i++){var a=p[i];var e=p[(i+1)%n]-a;float t=Mathf.Clamp01(Vector2.Dot(q-a,e)/Mathf.Max(.0001f,e.sqrMagnitude));best=Mathf.Min(best,(q-a-e*t).sqrMagnitude);}
     d[x,z]=Mathf.Sqrt(best);
    }
   }
   public float At(float wx,float wz)
   {
    float fx=Mathf.Clamp((wx-min.x)/cell,0,nx-1.001f),fz=Mathf.Clamp((wz-min.y)/cell,0,nx-1.001f);int x=(int)fx,z=(int)fz;fx-=x;fz-=z;
    return Mathf.Lerp(Mathf.Lerp(d[x,z],d[x+1,z],fx),Mathf.Lerp(d[x,z+1],d[x+1,z+1],fx),fz);
   }
  }
  static float Ridged(float x,float z,int octaves){float sum=0,amp=.5f,total=0,f=1;for(int o=0;o<octaves;o++){float r=1-Mathf.Abs(Mathf.PerlinNoise(x*f+o*31.7f,z*f-o*17.1f)*2-1);sum+=amp*r*r;total+=amp;amp*=.5f;f*=2.03f;}return sum/total;}
  // ------------------------------------------------------------------ terrain
  static Terrain NewTerrain(Scene scene,string key,float size,float height,float baseY,Func<float,float,float> heightAt)
  {
   string path=MapArt+key+" terrain.asset";AssetDatabase.DeleteAsset(path);
   var data=new TerrainData{heightmapResolution=1025};data.size=new Vector3(size,height,size);var origin=new Vector3(-size/2,baseY,-size/2);
   int res=data.heightmapResolution;var h=new float[res,res];
   for(int z=0;z<res;z++)for(int x=0;x<res;x++)h[z,x]=Mathf.Clamp01((heightAt(origin.x+x/(res-1f)*size,origin.z+z/(res-1f)*size)-baseY)/height);
   data.SetHeights(0,0,h);AssetDatabase.CreateAsset(data,path);
   var go=Terrain.CreateTerrainGameObject(data);go.name="Terrain";SceneManager.MoveGameObjectToScene(go,scene);go.transform.position=origin;go.isStatic=true;
   var t=go.GetComponent<Terrain>();t.materialTemplate=TerrainMaterial();t.drawInstanced=true;t.heightmapPixelError=6;t.basemapDistance=250;t.treeDistance=1200;t.treeBillboardDistance=2000;t.shadowCastingMode=ShadowCastingMode.Off;
   return t;
  }
  /// <summary>Road heights: the ground under the line, averaged over about 90 m, with climbs held to a sensible grade.</summary>
  static float[] Profile(Terrain terrain,Vector2[] flat,float maxGrade)
  {
   int n=flat.Length;var p=new float[n];for(int i=0;i<n;i++)p[i]=terrain.SampleHeight(new Vector3(flat[i].x,0,flat[i].y))+terrain.transform.position.y;
   for(int pass=0;pass<3;pass++){var q=new float[n];for(int i=0;i<n;i++){float s=0;for(int k=-7;k<=7;k++)s+=p[Mod(i+k,n)];q[i]=s/15;}p=q;}
   // Grade limit round the closed loop: the average of the highest and the lowest line that never climbs more than g per
   // point (cuts through hills, fills hollows half each). Both are exactly g-limited all the way round, so the average is too.
   float g=maxGrade*6;var low=new float[n];var high=new float[n];
   for(int i=0;i<n;i++){float lo=float.MaxValue,hi=float.MinValue;for(int j=0;j<n;j++){int d=Mathf.Abs(i-j);d=Mathf.Min(d,n-d);lo=Mathf.Min(lo,p[j]+g*d);hi=Mathf.Max(hi,p[j]-g*d);}low[i]=lo;high[i]=hi;}
   for(int i=0;i<n;i++)p[i]=(low[i]+high[i])*.5f;
   for(int pass=0;pass<2;pass++){var q=new float[n];for(int i=0;i<n;i++)q[i]=(p[Mod(i-2,n)]+p[Mod(i-1,n)]+p[i]+p[Mod(i+1,n)]+p[Mod(i+2,n)])/5;p=q;}
   return p;
  }
  /// <summary>Paints the terrain: the delegate gets world x, z, steepness (degrees), height and distance from the road, and returns four layer weights.</summary>
  static void PaintMap(Terrain terrain,DistanceField df,TerrainLayer[] layers,Func<float,float,float,float,float,Vector4> weights)
  {
   var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;
   data.terrainLayers=layers;data.alphamapResolution=1024;data.baseMapResolution=1024;int res=data.alphamapResolution;var a=new float[res,res,4];
   for(int z=0;z<res;z++)for(int x=0;x<res;x++)
   {
    float nx=x/(res-1f),nz=z/(res-1f),wx=origin.x+nx*size.x,wz=origin.z+nz*size.z;
    var w=weights(wx,wz,data.GetSteepness(nx,nz),data.GetInterpolatedHeight(nx,nz)+origin.y,df.At(wx,wz));
    w=Vector4.Max(w,Vector4.zero);float sum=w.x+w.y+w.z+w.w;if(sum<=0){w=new Vector4(1,0,0,0);sum=1;}
    a[z,x,0]=w.x/sum;a[z,x,1]=w.y/sum;a[z,x,2]=w.z/sum;a[z,x,3]=w.w/sum;
   }
   data.SetAlphamaps(0,0,a);EditorUtility.SetDirty(data);
  }
  static Vector4 RoadBed(Vector4 rest,float d,float fine){float bed=1-Smooth01((d-RoadWidth*.5f+.6f-(fine-.5f)*1.2f)/1.8f);return rest*(1-bed)+new Vector4(0,0,0,bed);}
  // ------------------------------------------------------------------ track object, road and stage
  static MayhemRaceTrack MakeTrack(GameObject root,Vector3[] points,float width)
  {
   var track=root.AddComponent<MayhemRaceTrack>();track.points=points;track.roadWidth=width;track.laps=3;track.modelFacesBack=true;
   track.carPrefabs=new[]{"Car","Car_1","Car_2","Car_3"}.Select(c=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Race Car Package/Prefab/"+c+".prefab")).Where(c=>c!=null).ToArray();
   track.boostMaterial=BoostMaterial();return track;
  }
  static float Length(MayhemRaceTrack t){float s=0;for(int i=0;i<t.Count;i++)s+=Vector3.Distance(t.Point(i),t.Point(i+1));return s;}
  /// <summary>A road surface following the centre line; <paramref name="place"/> puts each vertex (on the ground, or banked in the air).</summary>
  static GameObject RoadRibbon(Transform root,MayhemRaceTrack track,float width,Material material,string asset,Func<Vector3,Vector3,float,Vector3> place,float repeatsPerWidth=1)
  {
   AssetDatabase.DeleteAsset(asset);var holder=new GameObject("Road");holder.transform.SetParent(root,false);
   int n=track.Count,sub=3,across=7,rowsTotal=n*sub,chunkRows=40*sub;Mesh first=null;
   var centres=new Vector3[rowsTotal];var rights=new Vector3[rowsTotal];var vs=new float[rowsTotal+1];
   for(int r=0;r<rowsTotal;r++){int i=r/sub;float f=(r%sub)/(float)sub;centres[r]=Vector3.Lerp(track.Point(i),track.Point(i+1),f);rights[r]=Vector3.Slerp(track.Right(i),track.Right(i+1),f).normalized;}
   for(int r=1;r<=rowsTotal;r++)vs[r]=vs[r-1]+Vector3.Distance(centres[r-1],centres[r%rowsTotal])/(width*repeatsPerWidth);
   float fit=Mathf.Max(1,Mathf.Round(vs[rowsTotal]))/vs[rowsTotal];
   for(int start=0;start<rowsTotal;start+=chunkRows)
   {
    int end=Mathf.Min(rowsTotal,start+chunkRows);var verts=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();
    for(int r=start;r<=end;r++){int w=r%rowsTotal;for(int k=0;k<across;k++){float x=k/(float)(across-1);verts.Add(place(centres[w],rights[w],(x-.5f)*width));uvs.Add(new Vector2(x,vs[r]*fit));}}
    int rows=end-start+1;for(int r=1;r<rows;r++)for(int k=1;k<across;k++){int a=(r-1)*across+k-1,b=a+1,c=r*across+k-1,d=c+1;tris.AddRange(new[]{a,c,b,b,c,d});}
    var mesh=new Mesh{name="Road "+(start/sub)};mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
    if(mesh.normals[across/2].y<0){for(int t=0;t<tris.Count;t+=3){int tmp=tris[t+1];tris[t+1]=tris[t+2];tris[t+2]=tmp;}mesh.SetTriangles(tris,0);mesh.RecalculateNormals();}
    mesh.RecalculateTangents();mesh.RecalculateBounds();
    if(first==null){AssetDatabase.CreateAsset(mesh,asset);first=mesh;}else AssetDatabase.AddObjectToAsset(mesh,first);
    var go=new GameObject(mesh.name);go.layer=2;go.transform.SetParent(holder.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=material;mr.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;
   }
   return holder;
  }
  static Material AsphaltMaterial()
  {
   var path=Folder+"Art/Asphalt road.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EasyRoads3D/textures/roads/road2Lane_A.tga");var bump=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EasyRoads3D/textures/roads/road_N.png");
   if(albedo!=null){m.SetTexture("_BaseMap",albedo);m.mainTexture=albedo;}if(bump!=null){m.SetTexture("_BumpMap",bump);m.EnableKeyword("_NORMALMAP");}
   m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.3f);m.EnableKeyword("_ALPHATEST_ON");m.renderQueue=(int)RenderQueue.AlphaTest;m.SetOverrideTag("RenderType","TransparentCutout");
   m.SetColor("_BaseColor",new Color(.92f,.92f,.92f));m.SetFloat("_Smoothness",.12f);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
  }
  static void MapStage(Scene scene,Transform root,MayhemRaceTrack track,string title,Func<Vector3,Vector3> ground)
  {
   var go=new GameObject("Mayhem Stage - "+title);SceneManager.MoveGameObjectToScene(go,scene);var stage=go.AddComponent<MayhemStage>();
   Transform Marker(string name,Vector3 position,float yaw){var t=new GameObject(name).transform;t.SetParent(root,false);t.position=position;t.rotation=Quaternion.Euler(0,yaw,0);return t;}
   var a=track.GridPosition(0,out float yawA);var b=track.GridPosition(1,out float yawB);
   stage.stageName=title;stage.groundedMovement=true;
   stage.availableMissions=new[]{MayhemMission.Race,MayhemMission.FastestLap,MayhemMission.Elimination,MayhemMission.BattleRace,MayhemMission.TeamRace,MayhemMission.CheckpointRush};stage.mission=MayhemMission.Random;
   stage.playerSpawn=Marker("Race grid - slot 1",ground(a)+Vector3.up*.05f,yawA);stage.pvpSpawnA=stage.playerSpawn;stage.pvpSpawnB=Marker("Race grid - slot 2",ground(b)+Vector3.up*.05f,yawB);
   stage.battleCenter=Marker("Start line centre",ground(track.Point(0))+Vector3.up*.8f,track.Yaw(0));EditorUtility.SetDirty(stage);
  }
  static Material Sky(string key,Color tint,Color groundColour,float exposure,float thickness,bool sun)
  {
   var path=MapArt+key+" sky.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(m,path);}
   m.SetFloat("_SunDisk",sun?2:0);m.SetFloat("_SunSize",.05f);m.SetFloat("_AtmosphereThickness",thickness);m.SetColor("_SkyTint",tint);m.SetColor("_GroundColor",groundColour);m.SetFloat("_Exposure",exposure);EditorUtility.SetDirty(m);return m;
  }
  static void MapLighting(Scene scene,Color sunColour,float intensity,Vector3 angles,Color sky,Color equator,Color groundColour,Color fog,float density,Material skybox)
  {
   var go=new GameObject("Sun");SceneManager.MoveGameObjectToScene(go,scene);var sun=go.AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=intensity;sun.color=sunColour;sun.shadows=LightShadows.Soft;go.transform.rotation=Quaternion.Euler(angles);
   RenderSettings.sun=sun;RenderSettings.skybox=skybox;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=sky;RenderSettings.ambientEquatorColor=equator;RenderSettings.ambientGroundColor=groundColour;
   RenderSettings.fog=density>0;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=fog;RenderSettings.fogDensity=density;
  }
  static Material Unlit(string name,Color colour)
  {
   var path=MapArt+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(m,path);}
   m.SetColor("_BaseColor",colour);m.color=colour;m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
  }
  static Material Water(string name,Color colour,float smooth)
  {
   var path=MapArt+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);
   m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent;
   m.SetColor("_BaseColor",colour);m.color=colour;m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",0);EditorUtility.SetDirty(m);return m;
  }
  static GameObject Sheet(Transform parent,string name,Vector3 centre,Vector2 size,Material material)
  {
   var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.layer=2;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.transform.SetParent(parent,false);
   go.transform.SetPositionAndRotation(centre,Quaternion.Euler(90,0,0));go.transform.localScale=new Vector3(size.x,size.y,1);var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;return go;
  }
  // ------------------------------------------------------------------ prop placement (shared by all maps)
  static Transform propHolder;static Func<Vector3,float> groundAt;static Func<Vector3,float> slopeAt;static System.Random rnd;static int propCount;
  static readonly Dictionary<long,List<Vector4>> taken=new Dictionary<long,List<Vector4>>();static float takenMax;const float TakenCell=16;
  static long Cell(int x,int z)=>((long)x<<32)^(uint)z;
  static void BeginProps(Transform holder,Func<Vector3,float> ground,Func<Vector3,float> slope,int seed){propHolder=holder;groundAt=ground;slopeAt=slope;rnd=new System.Random(seed);propCount=0;taken.Clear();takenMax=0;}
  static void Take(Vector3 p,float r){var k=Cell(Mathf.FloorToInt(p.x/TakenCell),Mathf.FloorToInt(p.z/TakenCell));if(!taken.TryGetValue(k,out var l))taken[k]=l=new List<Vector4>();l.Add(new Vector4(p.x,p.y,p.z,r));takenMax=Mathf.Max(takenMax,r);}
  static bool Free(Vector3 p,float r)
  {
   int reach=Mathf.CeilToInt((r+takenMax)/TakenCell),cx=Mathf.FloorToInt(p.x/TakenCell),cz=Mathf.FloorToInt(p.z/TakenCell);
   for(int z=cz-reach;z<=cz+reach;z++)for(int x=cx-reach;x<=cx+reach;x++)if(taken.TryGetValue(Cell(x,z),out var l))foreach(var o in l){float dx=o.x-p.x,dz=o.z-p.z,rr=o.w+r;if(dx*dx+dz*dz<rr*rr)return false;}
   return true;
  }
  static float R01()=>(float)rnd.NextDouble();
  static float Rng(float a,float b)=>a+(b-a)*(float)rnd.NextDouble();
  static T Pick<T>(IList<T> list)=>list[rnd.Next(list.Count)];
  static Bounds WorldBounds(GameObject go){var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
  static GameObject Asset(string path)=>AssetDatabase.LoadAssetAtPath<GameObject>(path);
  /// <summary>Places a prefab sized by height (or longest side), standing on the lowest ground under its footprint (or on
  /// <paramref name="bottom"/>). Solid ones get a box collider if they have none; decoration goes on the ignore-raycast
  /// layer with no collider so cars and wheels pass through it.</summary>
  static GameObject Put(GameObject prefab,Vector3 p,float yaw,float size,bool byHeight,bool solid,float radius,float sink=.05f,float? bottom=null,float tilt=0)
  {
   if(prefab==null)return null;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,propHolder.gameObject.scene);go.transform.SetParent(propHolder,true);go.transform.SetPositionAndRotation(p,Quaternion.Euler(tilt,yaw,tilt*.6f));go.transform.localScale=Vector3.one;
   if(go.GetComponentsInChildren<Renderer>().Length==0){UnityEngine.Object.DestroyImmediate(go);return null;}
   if(size>0){var b0=WorldBounds(go);float now=byHeight?b0.size.y:Mathf.Max(b0.size.x,b0.size.z);if(now>.01f)go.transform.localScale=Vector3.one*(size/now);}
   var b=WorldBounds(go);float ground;
   if(bottom.HasValue)ground=bottom.Value;else{ground=float.MaxValue;for(int i=0;i<=2;i++)for(int j=0;j<=2;j++)ground=Mathf.Min(ground,groundAt(new Vector3(Mathf.Lerp(b.min.x,b.max.x,i/2f),0,Mathf.Lerp(b.min.z,b.max.z,j/2f))));}
   go.transform.position+=Vector3.up*(ground-sink-b.min.y);
   if(!solid){foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.layer=2;}
   else if(go.GetComponentInChildren<Collider>()==null)
   {
    var inv=go.transform.worldToLocalMatrix;bool any=false;var lb=new Bounds();
    foreach(var mf in go.GetComponentsInChildren<MeshFilter>()){if(mf.sharedMesh==null)continue;var m=inv*mf.transform.localToWorldMatrix;var mb=mf.sharedMesh.bounds;for(int c=0;c<8;c++){var corner=m.MultiplyPoint3x4(mb.center+Vector3.Scale(mb.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1)));if(!any){lb=new Bounds(corner,Vector3.zero);any=true;}else lb.Encapsulate(corner);}}
    // Colliders follow the visible mesh (a box round the whole bounds made trees solid 3 m out from the trunk).
    if(any)foreach(var mf in go.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh!=null)mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
   }
   foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.isStatic=true;
   if(radius>0)Take(p,radius);propCount++;return go;
  }
  /// <summary>Scatters prefabs at random inside <paramref name="area"/>, between minD and maxD from the road (denser near it).</summary>
  static int Scatter(IList<GameObject> kinds,int want,DistanceField df,Rect area,float minD,float maxD,float falloff,float maxSlope,float minH,float maxH,float spacing,bool solid,Func<Vector3,bool> ok=null,float sink=-1)
  {
   kinds=kinds.Where(k=>k!=null).ToList();if(kinds.Count==0)return 0;int got=0;
   for(int attempt=0;attempt<want*30&&got<want;attempt++)
   {
    var p=new Vector3(Rng(area.xMin,area.xMax),0,Rng(area.yMin,area.yMax));float d=df.At(p.x,p.z);if(d<minD||d>maxD)continue;
    if(falloff>0&&R01()>Mathf.Exp(-(d-minD)/falloff))continue;if(slopeAt(p)>maxSlope)continue;p.y=groundAt(p);
    if(ok!=null&&!ok(p))continue;if(!Free(p,spacing*.5f))continue;
    float h=Rng(minH,maxH);if(Put(Pick(kinds),p,Rng(0,360),h,true,solid,spacing*.5f,sink>=0?sink:(solid&&maxH<6?h*.12f:h*.03f))!=null)got++;
   }
   return got;
  }
  /// <summary>Terrain trees (cheap, drawn instanced) for the far forest; prefabs with no renderer on the root are skipped.</summary>
  static int TerrainTrees(Terrain terrain,IList<GameObject> kinds,int want,DistanceField df,float minD,float maxD,float maxSlope,float minH,float maxH,Func<Vector3,bool> ok=null)
  {
   var valid=kinds.Where(k=>k!=null&&(k.GetComponent<MeshRenderer>()!=null&&k.GetComponent<MeshFilter>()!=null||k.GetComponent<LODGroup>()!=null)).ToList();if(valid.Count==0)return 0;
   var data=terrain.terrainData;var protos=data.treePrototypes.ToList();int first=protos.Count;foreach(var k in valid)protos.Add(new TreePrototype{prefab=k});data.treePrototypes=protos.ToArray();
   var natural=valid.Select(k=>{var mf=k.GetComponent<MeshFilter>();return mf!=null&&mf.sharedMesh!=null?mf.sharedMesh.bounds.size.y*k.transform.localScale.y:8f;}).ToArray();
   var list=data.treeInstances.ToList();var o=terrain.transform.position;var size=data.size;int got=0;
   for(int attempt=0;attempt<want*6&&got<want;attempt++)
   {
    float nx=Rng(.01f,.99f),nz=Rng(.01f,.99f);var p=new Vector3(o.x+nx*size.x,0,o.z+nz*size.z);float d=df.At(p.x,p.z);if(d<minD||d>maxD)continue;
    if(data.GetSteepness(nx,nz)>maxSlope)continue;p.y=terrain.SampleHeight(p)+o.y;if(ok!=null&&!ok(p))continue;if(!Free(p,2))continue;
    int k=rnd.Next(valid.Count);float s=Rng(minH,maxH)/Mathf.Max(.5f,natural[k]);
    list.Add(new TreeInstance{position=new Vector3(nx,data.GetInterpolatedHeight(nx,nz)/size.y,nz),prototypeIndex=first+k,widthScale=s,heightScale=s,rotation=Rng(0,Mathf.PI*2),color=Color.white,lightmapColor=Color.white});got++;
   }
   data.SetTreeInstances(list.ToArray(),true);var tc=terrain.GetComponent<TerrainCollider>();if(tc!=null)tc.terrainData=data;return got;
  }
  static void ReserveRoad(MayhemRaceTrack track,float extra){for(int i=0;i<track.Count;i++)Take(track.Point(i),track.roadWidth*.5f+extra);}
  static void AdoptReserved(List<Vector4> reserved){foreach(var r in reserved)Take(new Vector3(r.x,r.y,r.z),r.w);}
  static Vector3 Ground(Vector3 p)=>new Vector3(p.x,groundAt(p),p.z);
  // ------------------------------------------------------------------ small procedural props
  static Mesh coneMesh;
  static Mesh Cone()
  {
   if(coneMesh!=null)return coneMesh;const int seg=12;var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
   for(int i=0;i<seg;i++){float a0=i*Mathf.PI*2/seg,a1=(i+1)*Mathf.PI*2/seg;int b=v.Count;v.Add(new Vector3(0,1,0));v.Add(new Vector3(Mathf.Cos(a0),0,Mathf.Sin(a0)));v.Add(new Vector3(Mathf.Cos(a1),0,Mathf.Sin(a1)));float u=i%2==0?.25f:.75f;uv.Add(new Vector2(u,1));uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,0));t.AddRange(new[]{b,b+2,b+1,b,b+1,b+2});}
   coneMesh=new Mesh{name="Umbrella cone"};coneMesh.SetVertices(v);coneMesh.SetUVs(0,uv);coneMesh.SetTriangles(t,0);coneMesh.RecalculateNormals();
   var path=MapArt+"Shapes.asset";AssetDatabase.DeleteAsset(path);AssetDatabase.CreateAsset(coneMesh,path);return coneMesh;
  }
  static readonly Color[] Candy={new Color(.95f,.25f,.25f),new Color(.2f,.55f,.95f),new Color(.98f,.8f,.15f),new Color(.25f,.8f,.45f),new Color(.95f,.45f,.75f),new Color(.98f,.55f,.15f)};
  static readonly Dictionary<int,Material> stripeCache=new Dictionary<int,Material>();
  static Material Stripes(int k){k%=Candy.Length;if(stripeCache.TryGetValue(k,out var cached)&&cached!=null)return cached;var c=Candy[k];var tex=Pattern("Stripes "+k,16,4,(x,y)=>(x/4)%2==0?c:Color.white,true);return stripeCache[k]=Lit("Stripes "+k,Color.white,tex,.2f);}
  static GameObject Part(Transform parent,string name,Vector3 local,Vector3 euler,Vector3 scale,Material m,bool solid=false)
  {
   var go=Box(parent,name,parent.TransformPoint(local),parent.rotation*Quaternion.Euler(euler),scale,m,solid);go.transform.SetParent(parent,true);if(!solid)go.layer=2;return go;
  }
  static Transform Group(string name,Vector3 at,float yaw){var t=new GameObject(name).transform;t.SetParent(propHolder,false);t.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));t.gameObject.isStatic=true;propCount++;return t;}
  /// <summary>A beach umbrella with a towel and a lounger.</summary>
  static void Umbrella(Vector3 at,float yaw,int colour)
  {
   var g=Group("Beach umbrella",at,yaw);var pole=Lit("Umbrella pole",new Color(.92f,.92f,.9f),null,.3f);
   Part(g,"Pole",new Vector3(0,1.25f,0),Vector3.zero,new Vector3(.07f,2.5f,.07f),pole);
   var cone=new GameObject("Canopy");cone.layer=2;cone.transform.SetParent(g,false);cone.transform.localPosition=new Vector3(0,2.15f,0);cone.transform.localScale=new Vector3(1.5f,.55f,1.5f);cone.AddComponent<MeshFilter>().sharedMesh=Cone();cone.AddComponent<MeshRenderer>().sharedMaterial=Stripes(colour);cone.isStatic=true;
   Part(g,"Towel",new Vector3(1.3f,.03f,.3f),new Vector3(0,15,0),new Vector3(.9f,.03f,1.8f),Lit("Towel "+colour%6,Candy[(colour+2)%Candy.Length],null,.1f));
   Part(g,"Lounger",new Vector3(-1.2f,.3f,0),new Vector3(-8,0,0),new Vector3(.7f,.12f,1.9f),Lit("Lounger",new Color(.96f,.96f,.94f),null,.3f));
   Part(g,"Lounger back",new Vector3(-1.2f,.55f,.85f),new Vector3(-55,0,0),new Vector3(.7f,.1f,.6f),Lit("Lounger",new Color(.96f,.96f,.94f),null,.3f));
   Take(at,3);
  }
  /// <summary>A vendor hut: posts, a counter, a striped awning, a sign and crates.</summary>
  static void Kiosk(Vector3 at,float yaw,int colour)
  {
   var g=Group("Vendor hut",at,yaw);var wood=Lit("Hut wood",new Color(.55f,.38f,.22f),null,.1f);var body=Lit("Hut paint "+colour%6,Color.Lerp(Candy[colour%Candy.Length],Color.white,.35f),null,.15f);
   foreach(var x in new[]{-1.6f,1.6f})foreach(var z in new[]{-1.2f,1.2f})Part(g,"Post",new Vector3(x,1.4f,z),Vector3.zero,new Vector3(.16f,2.8f,.16f),wood);
   Part(g,"Counter",new Vector3(0,.55f,-1.1f),Vector3.zero,new Vector3(3.4f,1.1f,.5f),body,true);
   Part(g,"Back wall",new Vector3(0,1.3f,1.2f),Vector3.zero,new Vector3(3.4f,2.6f,.12f),body,true);
   Part(g,"Side wall",new Vector3(-1.65f,1.3f,.1f),Vector3.zero,new Vector3(.1f,2.6f,2.3f),body);
   Part(g,"Roof",new Vector3(0,2.9f,0),new Vector3(-6,0,0),new Vector3(3.8f,.14f,2.9f),wood);
   Part(g,"Awning",new Vector3(0,2.45f,-1.85f),new Vector3(28,0,0),new Vector3(3.8f,.06f,1.3f),Stripes(colour));
   Part(g,"Sign",new Vector3(0,3.35f,-1.2f),Vector3.zero,new Vector3(2.2f,.6f,.08f),Lit("Hut sign "+colour%6,Candy[(colour+3)%Candy.Length],null,.3f));
   for(int k=0;k<3;k++)Part(g,"Crate",new Vector3(2.1f+k%2*.5f,.25f+k/2*.5f,-.6f+k*.3f),new Vector3(0,k*20,0),Vector3.one*.48f,wood);
   Take(at,4);
  }
  static void Surfboards(Vector3 at,float yaw)
  {
   var g=Group("Surfboards",at,yaw);for(int k=0;k<4;k++)Part(g,"Board",new Vector3(k*.6f-.9f,1.05f,0),new Vector3(-12,0,(k-1.5f)*4),new Vector3(.5f,2.1f,.07f),Lit("Board "+k,Candy[(k*2+1)%Candy.Length],null,.6f));
   Part(g,"Rack",new Vector3(0,.6f,.2f),Vector3.zero,new Vector3(2.8f,.1f,.1f),Lit("Hut wood",new Color(.55f,.38f,.22f),null,.1f));Take(at,2);
  }
  static void VolleyballNet(Vector3 at,float yaw)
  {
   var g=Group("Volleyball net",at,yaw);var post=Lit("Umbrella pole",new Color(.92f,.92f,.9f),null,.3f);
   foreach(var x in new[]{-4.5f,4.5f})Part(g,"Post",new Vector3(x,1.25f,0),Vector3.zero,new Vector3(.1f,2.5f,.1f),post);
   Part(g,"Net",new Vector3(0,2.05f,0),Vector3.zero,new Vector3(9,.9f,.03f),Lit("Net",new Color(.15f,.15f,.15f),null,.1f));
   var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);ball.name="Ball";ball.layer=2;UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());ball.transform.SetParent(g,false);ball.transform.localPosition=new Vector3(2,.12f,1.5f);ball.transform.localScale=Vector3.one*.24f;ball.GetComponent<Renderer>().sharedMaterial=Lit("Ball",new Color(.98f,.9f,.3f),null,.4f);
   Take(at,6);
  }
  // ------------------------------------------------------------------ terrain textures per theme
  static TerrainLayer[] ThemeLayers(string key)
  {
   (Color,float) Grassy(float u,float v,Color a,Color b,Color dryC,int seed){float base_=TileFbm(u,v,6,5,seed),dry=TileFbm(u,v,3,3,seed+12),blade=Hash(Mathf.FloorToInt(u*TexSize),Mathf.FloorToInt(v*TexSize),seed+5);var c=Color.Lerp(a,b,base_);c=Color.Lerp(c,dryC,Smooth01((dry-.55f)/.2f)*.5f);c*=.88f+.24f*blade;return (c,base_*.5f+blade*.5f);}
   (Color,float) Rocky(float u,float v,Color a,Color b,int seed){float warp=TileFbm(u,v,4,4,seed),strata=Mathf.Sin((v*5+warp*1.6f)*Mathf.PI*2)*.5f+.5f,grain=TileFbm(u,v,24,3,seed+2);Cells(u,v,8,seed+6,out float near,out float edge,out float id);float crack=1-Smooth01(edge/.06f);var c=Color.Lerp(a,b,strata*.6f+warp*.4f);c*=(.86f+.24f*grain)*(1-crack*.45f)*(.92f+.16f*id);return (c,strata*.3f+grain*.35f+(1-crack)*.5f-near*.15f);}
   (Color,float) Gritty(float u,float v,Color a,Color b,int seed,int cells){Cells(u,v,cells,seed,out float near,out float edge,out float id);float grain=TileFbm(u,v,32,2,seed+3);float stone=Smooth01((edge-.04f)/.12f);var c=Color.Lerp(a,Color.Lerp(b,a,id*.5f),stone)*(.9f+.2f*grain);return (c,stone*(1-near*.6f)+grain*.15f);}
   (Color,float) Snowy(float u,float v,Color a,Color b,int seed){float base_=TileFbm(u,v,5,5,seed),drift=TileFbm(u,v,2,3,seed+4),spark=Hash(Mathf.FloorToInt(u*TexSize),Mathf.FloorToInt(v*TexSize),seed+9);var c=Color.Lerp(a,b,base_*.6f+drift*.4f);if(spark>.992f)c=Color.white*1.05f;return (c,base_*.6f+drift*.4f);}
   Texture2D d0,n0,d1,n1,d2,n2,d3,n3;string p=key+" ";
   switch(key)
   {
    case "beach":
     Make(p+"grass",(u,v)=>Grassy(u,v,new Color(.22f,.42f,.12f),new Color(.45f,.64f,.2f),new Color(.7f,.66f,.4f),101),1.5f,out d0,out n0);
     Make(p+"rock",(u,v)=>Rocky(u,v,new Color(.38f,.36f,.34f),new Color(.6f,.56f,.5f),111),6,out d1,out n1);
     Make(p+"sand",(u,v)=>{float warp=TileFbm(u,v,3,3,121),rip=Mathf.Sin((v*14+warp*2.2f)*Mathf.PI*2)*.5f+.5f,grain=Hash(Mathf.FloorToInt(u*TexSize),Mathf.FloorToInt(v*TexSize),123);var c=Color.Lerp(new Color(.84f,.75f,.56f),new Color(.95f,.88f,.7f),TileFbm(u,v,5,4,125)*.7f+rip*.3f)*(.94f+.1f*grain);return (c,rip*.5f+grain*.2f);},1.2f,out d2,out n2);
     Make(p+"road bed",(u,v)=>Gritty(u,v,new Color(.62f,.55f,.43f),new Color(.8f,.74f,.62f),131,30),3,out d3,out n3);
     return new[]{Layer(p+"grass",d0,n0,9),Layer(p+"rock",d1,n1,14),Layer(p+"sand",d2,n2,7),Layer(p+"road bed",d3,n3,4)};
    case "mountain":
     Make(p+"grass",(u,v)=>{var r=Grassy(u,v,new Color(.2f,.38f,.12f),new Color(.4f,.58f,.2f),new Color(.55f,.55f,.3f),201);float f=Hash(Mathf.FloorToInt(u*128),Mathf.FloorToInt(v*128),207);if(f>.985f)r.Item1=f>.995f?new Color(.95f,.9f,.3f):f>.99f?new Color(.75f,.55f,.9f):Color.white*.95f;return r;},1.5f,out d0,out n0);
     Make(p+"rock",(u,v)=>Rocky(u,v,new Color(.36f,.37f,.39f),new Color(.6f,.6f,.62f),211),6,out d1,out n1);
     Make(p+"snow",(u,v)=>Snowy(u,v,new Color(.84f,.88f,.95f),new Color(.98f,.99f,1),221),1,out d2,out n2);
     Make(p+"gravel",(u,v)=>Gritty(u,v,new Color(.35f,.34f,.33f),new Color(.6f,.59f,.57f),231,26),5,out d3,out n3);
     return new[]{Layer(p+"grass",d0,n0,9),Layer(p+"rock",d1,n1,18),Layer(p+"snow",d2,n2,10),Layer(p+"gravel",d3,n3,4)};
    case "snow":
     Make(p+"snow",(u,v)=>Snowy(u,v,new Color(.85f,.89f,.96f),new Color(.98f,.99f,1),301),1.2f,out d0,out n0);
     Make(p+"rock",(u,v)=>{var r=Rocky(u,v,new Color(.27f,.28f,.3f),new Color(.45f,.46f,.48f),311);float patch=TileFbm(u,v,6,3,315);r.Item1=Color.Lerp(r.Item1,new Color(.9f,.93f,.98f),Smooth01((patch-.55f)/.08f));return r;},5,out d1,out n1);
     Make(p+"forest floor",(u,v)=>{var s=Snowy(u,v,new Color(.82f,.86f,.92f),new Color(.95f,.97f,1),321);float needles=TileFbm(u,v,10,4,325);s.Item1=Color.Lerp(s.Item1,new Color(.4f,.34f,.27f),Smooth01((needles-.6f)/.12f)*.45f);return s;},2,out d2,out n2);
     Make(p+"packed snow",(u,v)=>Gritty(u,v,new Color(.66f,.7f,.76f),new Color(.84f,.87f,.92f),331,34),2,out d3,out n3);
     return new[]{Layer(p+"snow",d0,n0,8),Layer(p+"rock",d1,n1,14),Layer(p+"forest floor",d2,n2,6),Layer(p+"packed snow",d3,n3,4)};
    default:
     Make(p+"grass",(u,v)=>Grassy(u,v,new Color(.2f,.4f,.13f),new Color(.38f,.56f,.2f),new Color(.5f,.5f,.3f),401),1.5f,out d0,out n0);
     Make(p+"rock",(u,v)=>Rocky(u,v,new Color(.4f,.38f,.36f),new Color(.6f,.58f,.55f),411),6,out d1,out n1);
     Make(p+"dirt",(u,v)=>Gritty(u,v,new Color(.38f,.3f,.22f),new Color(.52f,.44f,.34f),421,30),3,out d2,out n2);
     Make(p+"concrete",(u,v)=>Gritty(u,v,new Color(.5f,.5f,.5f),new Color(.62f,.62f,.62f),431,40),1,out d3,out n3);
     return new[]{Layer(p+"grass",d0,n0,9),Layer(p+"rock",d1,n1,14),Layer(p+"dirt",d2,n2,6),Layer(p+"concrete",d3,n3,4)};
   }
  }
  // ------------------------------------------------------------------ the three terrain maps share this
  sealed class TerrainMap{public Scene scene;public RaceMap map;public Terrain terrain;public Vector2[] flat;public DistanceField df;public GameObject root;public MayhemRaceTrack track;public Rect area;public float half;}
  static TerrainMap StartTerrainMap(Scene scene,RaceMap m,Vector2[] flat,float size,float height,float baseY,Func<DistanceField,Func<float,float,float>> shape,float maxGrade,Material road,int seed)
  {
   var t=new TerrainMap{scene=scene,map=m,flat=flat};t.df=new DistanceField(flat,new Vector2(-size/2,-size/2),size,8);t.area=new Rect(-size/2+10,-size/2+10,size-20,size-20);
   t.terrain=NewTerrain(scene,m.key,size,height,baseY,shape(t.df));
   var segments=new Segments(flat,40);var prof=Profile(t.terrain,flat,maxGrade);Grade(t.terrain,segments,prof);EditorUtility.SetDirty(t.terrain.terrainData);AssetDatabase.SaveAssetIfDirty(t.terrain.terrainData); // saved now: importing textures later must not bring back the ungraded heights
   t.terrain.GetComponent<TerrainCollider>().terrainData=t.terrain.terrainData;Physics.SyncTransforms();
   var terrain=t.terrain;var points=To3(flat,q=>terrain.SampleHeight(new Vector3(q.x,0,q.y))+terrain.transform.position.y);
   t.root=new GameObject(m.title+" - generated");SceneManager.MoveGameObjectToScene(t.root,scene);t.track=MakeTrack(t.root,points,RoadWidth);t.half=RoadWidth*.5f;
   RoadRibbon(t.root.transform,t.track,RoadWidth+3,road,MapArt+m.key+" road.asset",(c,r,x)=>OnGround(terrain,c+r*x,.05f));
   StartGantry(t.root.transform,terrain,t.track);BendSigns(t.root.transform,terrain,t.track);
   var holder=new GameObject("Scenery").transform;holder.SetParent(t.root.transform,false);
   var data=terrain.terrainData;var o=terrain.transform.position;
   BeginProps(holder,p=>terrain.SampleHeight(p)+o.y,p=>data.GetSteepness(Mathf.Clamp01((p.x-o.x)/data.size.x),Mathf.Clamp01((p.z-o.z)/data.size.z)),seed);
   var reserved=new List<Vector4>();MayhemRaceTrackside.Decorate(t.root.transform,terrain,t.track,reserved);AdoptReserved(reserved);ReserveRoad(t.track,1.5f);
   return t;
  }
  static string FinishTerrainMap(TerrainMap t,string extra)
  {
   MapStage(t.scene,t.root.transform,t.track,t.map.title,p=>OnGround(t.terrain,p,0));
   EditorUtility.SetDirty(t.terrain.terrainData);
   float worst=0;for(int i=0;i<t.track.Count;i++){var p=t.track.Point(i);worst=Mathf.Max(worst,Mathf.Abs(t.terrain.SampleHeight(p)+t.terrain.transform.position.y-p.y));}
   float steep=0;for(int i=0;i<t.track.Count;i++){var a=t.track.Point(i);var b=t.track.Point(i+1);steep=Mathf.Max(steep,Mathf.Abs(b.y-a.y)/Mathf.Max(.1f,new Vector2(b.x-a.x,b.z-a.z).magnitude));}
   return "(race line vs ground "+worst.ToString("F2")+" m, steepest "+(steep*100).ToString("0")+"%) "+t.track.Count+" points, "+Length(t.track).ToString("0")+" m per lap, "+propCount+" props"+extra;
  }
  static GameObject[] Many(params string[] paths)=>Prefabs(paths).ToArray();
  // ------------------------------------------------------------------ PALM BEACH
  static string BuildBeach(Scene scene,RaceMap m)
  {
   var flat=PolarLoop(1201,470,.5f,new Vector2(1.15f,.88f),34);var radii=AngleRadii(flat);
   float CoastGap(float a)=>Mathf.Lerp(26,210,Smooth01(.5f+.6f*Mathf.Sin(a*2+.7f)+.25f*Mathf.Sin(a*5+2)));
   float Coast(float a)=>RadiusAt(radii,a)+CoastGap(a);
   float H(float x,float z)
   {
    float rho=Mathf.Sqrt(x*x+z*z),a=Mathf.Atan2(z,x),coast=Coast(a),tr=RadiusAt(radii,a);
    if(rho>coast)return -.6f-11*Smooth01((rho-coast)/90);
    float beach=Mathf.Lerp(-.6f,2.4f,Smooth01((coast-rho)/45));if(rho>coast-45)return beach;
    float inland=Smooth01((coast-45-rho)/90),dunes=Mathf.Max(0,Fbm(x*.006f+10,z*.006f-4,4)-.35f)*24*inland;
    float hill=62*Mathf.Exp(-(rho*rho)/(2*(tr*.33f)*(tr*.33f)));
    return 2.4f+dunes+hill;
   }
   var t=StartTerrainMap(scene,m,flat,1700,120,-14,df=>H,.09f,AsphaltMaterial(),1202);var terrain=t.terrain;var df=t.df;
   PaintMap(terrain,df,ThemeLayers("beach"),(x,z,steep,h,d)=>{float fine=Mathf.PerlinNoise(x*.13f+300,z*.13f-200);float sand=1-Smooth01((h-3.4f-(fine-.5f)*2)/1.4f);float rock=Smooth01((steep-28)/10);var w=new Vector4((1-sand)*(1-rock),rock,sand*(1-rock),0);return RoadBed(w,d,fine);});
   // Sea, out to the horizon.
   Sheet(t.root.transform,"Sea",new Vector3(0,0,0),new Vector2(6000,6000),Water("Sea",new Color(.12f,.55f,.68f,.82f),.95f));
   Sheet(t.root.transform,"Shallows",new Vector3(0,-.25f,0),new Vector2(6000,6000),Water("Shallows",new Color(.35f,.85f,.8f,.35f),.6f));
   // Things on the sand all round the coast: umbrellas, vendor huts, surfboards, nets, tents and fires, lifeguard towers, palms.
   var palms=Many(PalmovP+"Trees/Palm trees");var cacti=Many(PalmovP+"Plants/Cacti");
   var shops=Many(SimpleP+"Buildings/Building_Coffee Shop.prefab",SimpleP+"Buildings/Building_Fast Food.prefab",SimpleP+"Buildings/Building_Pizza.prefab",SimpleP+"Buildings/Building_Chicken Shop.prefab",SimpleP+"Buildings/Building_Fruits  Shop.prefab",SimpleP+"Buildings/Building_Bar.prefab",SimpleP+"Buildings/Building_Gift Shop.prefab",SimpleP+"Buildings/Building_Restaurant.prefab");
   int huts=0,umbrellas=0;float lastTower=-99;
   for(int k=0;k<720;k++)
   {
    float a=k/720f*Mathf.PI*2;var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));float coast=Coast(a);var arc=a*coast;
    for(int row=0;row<3;row++)
    {
     float rho=coast-Rng(8,44);var q=dir*rho;var p=new Vector3(q.x,0,q.y);if(df.At(p.x,p.z)<t.half+6)continue;p.y=groundAt(p);if(p.y<.5f||p.y>3.2f)continue;
     float yaw=Mathf.Atan2(-dir.x,-dir.y)*Mathf.Rad2Deg+180; // facing the sea
     float roll=R01();
     if(roll<.42f){if(Free(p,3)){Umbrella(p,yaw+Rng(-30,30),rnd.Next(12));umbrellas++;}}
     else if(roll<.52f){if(Free(p,4)){Kiosk(p,yaw,rnd.Next(12));huts++;var s=p+Quaternion.Euler(0,yaw,0)*new Vector3(3.2f,0,0);s.y=groundAt(s);if(R01()<.5f&&Free(s,1.5f))Surfboards(s,yaw+180);}}
     else if(roll<.58f){if(Free(p,7))Put(Pick(shops),p,yaw+180,Rng(6,7.5f),true,true,7);}
     else if(roll<.8f){if(Free(p,2.5f))Put(Pick(palms),p,Rng(0,360),Rng(7,13),true,true,2.5f,.4f);}
     else if(roll<.83f){if(Free(p,6))VolleyballNet(p,yaw+90);}
     else if(roll<.88f){if(Free(p,6)){Put(Asset(PalmovP+"Environment/Camping environment/bonfire.prefab"),p,0,1.3f,false,false,1.2f);for(int j=0;j<2;j++){var tp=p+Quaternion.Euler(0,yaw+60+j*120,0)*Vector3.forward*4;tp.y=groundAt(tp);if(Free(tp,2.4f))Put(Asset(PalmovP+"Environment/Camping environment/camping tent "+(j==0?"red":"yellow")+".prefab"),tp,yaw+180+j*40,4.4f,false,true,2.4f);}}}
     else if(roll<.92f){if(Free(p,1.5f))Put(Asset(PalmovP+(R01()<.5f?"Environment/chest.prefab":"Environment/Barrels/barrel.prefab")),p,Rng(0,360),1.2f,false,true,1.2f);}
     else if(arc-lastTower>220&&Free(p,6)){if(Put(Asset(SkydenP+"Watch Tower .prefab"),p,yaw+180,10,true,true,6)!=null)lastTower=arc;}
    }
   }
   // Piers into the sea with boats, a shipwreck on the shore, islands offshore.
   int piers=0;
   for(int k=0;k<12&&piers<6;k++)
   {
    float a=(k*.53f+.2f)%1*Mathf.PI*2;if(CoastGap(a)<60)continue;var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));float coast=Coast(a);float yaw=Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg;
    var start=dir*(coast-12);if(!Free(new Vector3(start.x,0,start.y),5))continue;piers++;
    for(int s=0;s<8;s++){var q=dir*(coast-12+s*4);Put(Asset(PalmovP+"Environment/wooden pier.prefab"),new Vector3(q.x,0,q.y),yaw,4,false,true,2.6f,0,-2.4f);}
    var boatAt=dir*(coast+14)+new Vector2(dir.y,-dir.x)*5;Put(Asset(PalmovP+"Vehicles/"+(piers%2==0?"boat":"japanese boat")+".prefab"),new Vector3(boatAt.x,0,boatAt.y),yaw+Rng(-20,20),piers%2==0?5.5f:9,false,true,4,0,-.6f);
   }
   for(int k=0;k<2;k++){float a=(.31f+k*.47f)*Mathf.PI*2;var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var q=dir*(Coast(a)+6);Put(Asset(PalmovP+"Vehicles/destroyed ship.prefab"),new Vector3(q.x,0,q.y),Rng(0,360),16,false,true,9,1.6f,null,8);}
   foreach(var (name,a,dist,size) in new[]{("treasure Island",.12f,320f,170f),("japanes island",.58f,300f,140f),("treasure Island",.83f,380f,120f)})
   {var dir=new Vector2(Mathf.Cos(a*Mathf.PI*2),Mathf.Sin(a*Mathf.PI*2));var q=dir*(Coast(a*Mathf.PI*2)+dist);Put(Asset(PalmovP+"Islands/"+name+".prefab"),new Vector3(q.x,0,q.y),Rng(0,360),size,false,true,0,0,-7);}
   // Inland: palm groves, cacti and dry stones on the dunes, rocks on the headlands, a little beach town.
   int palmCount=Scatter(palms,520,df,t.area,t.half+5,260,90,26,7,14,5,true,p=>p.y>.6f);
   int cactusCount=Scatter(cacti,260,df,t.area,t.half+5,260,120,30,1.5f,4.5f,3,true,p=>p.y>4);
   Scatter(Many(PalmovP+"Stones/Desert stones",SkydenP+"Rock 1 .prefab",SkydenP+"Rock 2 .prefab",SkydenP+"Rock 3 .prefab"),180,df,t.area,t.half+6,260,120,40,.8f,3.5f,3,true,p=>p.y>.8f);
   Scatter(Many(PalmovP+"Plants/Grass yellow",PalmovP+"Plants/Grass brown",PalmovP+"Plants/bush plant.prefab",PalmovP+"Plants/plants yellow.prefab"),420,df,t.area,t.half+3,140,60,30,.5f,1.4f,2,false,p=>p.y>1.5f);
   Scatter(Many(SkydenP+"Cliff 4.prefab",SkydenP+"Cliff 5.prefab",SkydenP+"Cliff 6.prefab",SkydenP+"Cliff 7.prefab"),40,df,t.area,t.half+30,400,0,40,8,16,16,true,p=>p.y>1&&p.y<6);
   int town=0;int ti=t.track.Straightest(t.track.IndexAt(.6f),12);
   var houses=Many(SimpleP+"Buildings/Building_House_01_color01.prefab",SimpleP+"Buildings/Building_House_02_color02.prefab",SimpleP+"Buildings/Building_House_03_color03.prefab",SimpleP+"Buildings/Building_House_04_color01.prefab",SimpleP+"Buildings/Building_Gas Station.prefab",SimpleP+"Buildings/Building_Super Market.prefab");
   for(int k=-20;k<=20;k+=4)foreach(int side in new[]{-1,1}){var p=t.track.Lateral(ti+k,side*(t.half+18));if(slopeAt(p)>14||!Free(p,9))continue;p.y=groundAt(p);if(p.y<1.5f)continue;var face=-t.track.Right(ti+k)*side;if(Put(Pick(houses),p,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,0,true,true,9,.2f)!=null)town++;}
   int far=TerrainTrees(terrain,palms,1400,df,260,1200,30,8,14,p=>p.y>2.5f);
   MapLighting(scene,new Color(1,.95f,.85f),1.35f,new Vector3(48,-30,0),new Color(.55f,.72f,.92f),new Color(.72f,.74f,.7f),new Color(.6f,.55f,.45f),new Color(.78f,.86f,.92f),.0009f,Sky("beach",new Color(.45f,.6f,.85f),new Color(.4f,.38f,.35f),1.3f,.8f,true));
   t.track.resetBelow=-1.2f;
   return FinishTerrainMap(t,": "+umbrellas+" umbrellas, "+huts+" vendor huts, "+piers+" piers, "+palmCount+" palms + "+far+" far palms, "+cactusCount+" cacti, "+town+" town buildings");
  }
  // ------------------------------------------------------------------ ALPINE PASS
  static string BuildMountain(Scene scene,RaceMap m)
  {
   var flat=PolarLoop(1301,520,.55f,new Vector2(1,1.08f),30);
   float Valley(float a)=>150+70*Mathf.Sin(a+.5f)+22*Mathf.Sin(3*a+1.3f);
   Func<float,float,float> Shape(DistanceField df)=>(x,z)=>
   {
    float d=df.At(x,z),a=Mathf.Atan2(z,x);
    float rolling=(Fbm(x*.004f,z*.004f,4)-.5f)*26*Smooth01((d-15)/60);
    float hills=Fbm(x*.0025f+7,z*.0025f-3,4)*70*Smooth01((d-40)/150);
    float peaks=Ridged(x*.0018f,z*.0018f,5)*430*Smooth01((d-70)/280);
    return Valley(a)+rolling+hills+peaks;
   };
   var t=StartTerrainMap(scene,m,flat,1900,700,0,Shape,.11f,AsphaltMaterial(),1302);var terrain=t.terrain;var df=t.df;
   float SnowLine(float x,float z)=>360+Fbm(x*.01f,z*.01f,3)*80;
   PaintMap(terrain,df,ThemeLayers("mountain"),(x,z,steep,h,d)=>{float fine=Mathf.PerlinNoise(x*.13f+300,z*.13f-200);float snow=Smooth01((h-SnowLine(x,z))/30)*(1-Smooth01((steep-42)/8));float rock=Smooth01((steep-30-(fine-.5f)*10)/9)*(1-snow);float scree=Smooth01((steep-20)/10)*.35f*(1-rock-snow);var w=new Vector4(Mathf.Max(0,1-snow-rock-scree),rock,snow,scree);return RoadBed(w,d,fine);});
   var firs=Many(PalmovP+"Trees/Fir trees",CountryP+"Pine_Tree.prefab",SimpleP+"Natures/Natures_Fir Tree.prefab");
   bool Low(Vector3 p,float below)=>p.y<SnowLine(p.x,p.z)-below;
   // Alpine villages on two flat stretches: chalets, barns, a mill, fences, hay, horses and a tractor.
   int village=0;var chalets=Many(SkydenP+"House 1 .prefab",SkydenP+"House 2 .prefab",SkydenP+"House 3 .prefab",SkydenP+"House 4 .prefab",SkydenP+"House 5 .prefab",SkydenP+"Mill .prefab",CountryP+"Farmhouse_Enterable.prefab",CountryP+"Barn_Red_Loft.prefab",CountryP+"Barn_Timber_Loft.prefab",CountryP+"Granary_Mezzanine.prefab",CountryP+"Windmill_Loft.prefab",SkydenP+"Warehouse01.prefab");
   var farm=Many(CountryP+"Hay_Bales_High_Stack.prefab",CountryP+"Hay_Bales_Round_Pair.prefab",CountryP+"Tractor.prefab",CountryP+"Feed_Sacks_Stack.prefab",CountryP+"Timber_Log_Pile.prefab",CountryP+"Water_Trough.prefab",CountryP+"Stone_Well.prefab",SkydenP+"Water Well.prefab",SkydenP+"Doghouse.prefab",SkydenP+"Cart01.prefab",SkydenP+"Basket01.prefab");
   var horses=Many(PalmovP+"Animals");var fences=Many(SkydenP+"Fence01.prefab",SkydenP+"Fence02.prefab",SkydenP+"Fence04.prefab");
   foreach(float at in new[]{.18f,.62f})
   {
    int c=t.track.Straightest(t.track.IndexAt(at),14);
    for(int k=-26;k<=26;k+=3)foreach(int side in new[]{-1,1})
    {
     var p=t.track.Lateral(c+k,side*(t.half+Rng(16,34)));if(slopeAt(p)>16||!Free(p,8))continue;var face=-t.track.Right(c+k)*side;float yaw=Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg;
     if(Put(Pick(chalets),p,yaw+Rng(-8,8),0,true,true,8,.3f)!=null)village++;
     var f=t.track.Lateral(c+k,side*(t.half+7));if(Free(f,1.8f)&&slopeAt(f)<25)Put(Pick(fences),f,Mathf.Atan2(t.track.Forward(c+k).x,t.track.Forward(c+k).z)*Mathf.Rad2Deg+90,3.9f,false,true,1.8f,.1f);
     var b=p+Quaternion.Euler(0,yaw,0)*new Vector3(Rng(-9,9),0,Rng(6,12));if(slopeAt(b)<18&&Free(b,2))Put(Pick(farm),b,Rng(0,360),0,true,true,2);
    }
    for(int k=0;k<6;k++){var p=t.track.Lateral(c+rnd.Next(-20,21),(k%2==0?1:-1)*(t.half+Rng(40,70)));if(slopeAt(p)<15&&Free(p,2))Put(Pick(horses),p,Rng(0,360),0,true,true,1.5f);}
   }
   // Power line along the road, forests below the tree line, rocks and meadow flowers, waterfalls and lakes.
   for(int i=0;i<t.track.Count;i+=8){var p=t.track.Lateral(i,-(t.half+6.5f));if(slopeAt(p)<28&&Free(p,1))Put(Asset(PalmovP+"Environment/electric pole.prefab"),p,t.track.Yaw(i)+90,8,true,true,1,.2f);}
   int near=Scatter(firs,700,df,t.area,t.half+9,190,70,32,9,17,6,true,p=>Low(p,90)&&Fbm(p.x*.01f+50,p.z*.01f+50,2)>.42f);
   int rocks=Scatter(Many(SkydenP+"Rock 1 .prefab",SkydenP+"Rock 2 .prefab",SkydenP+"Rock 3 .prefab",SkydenP+"Rock 4 .prefab",SkydenP+"Rock 5 .prefab",PalmovP+"Stones/Stones large gray blue",CountryP+"Field_Boulder_Cluster.prefab"),300,df,t.area,t.half+8,260,110,45,1.5f,6,6,true);
   rocks+=Scatter(Many(SkydenP+"Cliff 4.prefab",SkydenP+"Cliff 5.prefab",SkydenP+"Cliff 6.prefab"),40,df,t.area,t.half+35,300,120,45,6,12,24,true);
   Scatter(Many(PalmovP+"Plants/Grass",PalmovP+"Plants/plants yellow.prefab",PalmovP+"Plants/bush plant.prefab",PalmovP+"Plants/shrub.prefab",PalmovP+"Plants/Mushrooms brown"),500,df,t.area,t.half+3,120,50,30,.4f,1.3f,2,false,p=>Low(p,120));
   for(int k=0,got=0;k<400&&got<4;k++){int i=rnd.Next(t.track.Count);int side=rnd.Next(2)*2-1;var p=t.track.Lateral(i,side*(t.half+Rng(45,80)));if(slopeAt(p)<28||!Free(p,16))continue;var face=-t.track.Right(i)*side;if(Put(Asset(SkydenP+"Water Fall.prefab"),p,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,30,false,true,16,1.5f)!=null)got++;}
   for(int k=0,got=0;k<600&&got<2;k++){var p=new Vector3(Rng(-700,700),0,Rng(-700,700));float d=df.At(p.x,p.z);if(d<40||d>160||slopeAt(p)>6||!Free(p,40))continue;if(Put(Asset(SkydenP+"Lake.prefab"),p,Rng(0,360),80,false,true,40,.4f)!=null)got++;}
   Scatter(Many(SkydenP+"Watch Tower .prefab"),2,df,t.area,t.half+25,60,0,12,16,20,20,true);
   int far=TerrainTrees(terrain,firs.Where(f=>f.name!="Pine_Tree").ToArray(),6000,df,190,1200,34,9,18,p=>Low(p,70)&&Fbm(p.x*.008f,p.z*.008f,2)>.38f);
   MapLighting(scene,new Color(1,.97f,.9f),1.3f,new Vector3(40,-140,0),new Color(.55f,.68f,.88f),new Color(.66f,.7f,.72f),new Color(.35f,.36f,.3f),new Color(.74f,.8f,.88f),.0011f,Sky("mountain",new Color(.38f,.55f,.9f),new Color(.36f,.36f,.34f),1.25f,.7f,true));
   return FinishTerrainMap(t,": "+village+" village buildings, "+near+" firs by the road + "+far+" in the forests, "+rocks+" rocks");
  }
  // ------------------------------------------------------------------ FROST FOREST
  static string BuildSnow(Scene scene,RaceMap m)
  {
   var flat=PolarLoop(1401,460,.55f,new Vector2(1.1f,.95f),30);
   Func<float,float,float> Shape(DistanceField df)=>(x,z)=>
   {
    float d=df.At(x,z),r=Mathf.Sqrt(x*x+z*z);
    float h=40+(Fbm(x*.0025f,z*.0025f,4)-.5f)*90+Fbm(x*.01f,z*.01f,3)*10*Smooth01((d-12)/40)+Ridged(x*.003f,z*.003f,4)*90*Smooth01((d-60)/220);
    float lake=34+(Fbm(0,0,4)-.5f)*90;return r<190?Mathf.Lerp(lake-3,h,Smooth01((r-130)/60)):h;
   };
   var road=Lit("Snow road",Color.white,null,.15f);
   Make("Snow road",(u,v)=>{float rut=Mathf.Min(Mathf.Abs(u-.3f),Mathf.Abs(u-.7f));float r=1-Smooth01(rut/.07f);float grain=TileFbm(u,v,24,3,341);var c=Color.Lerp(new Color(.88f,.91f,.97f),new Color(.55f,.55f,.58f),r*.75f)*(.94f+.1f*grain);return (c,1-r*.6f+grain*.2f);},2,out var snowTex,out var snowNormal);
   road.SetTexture("_BaseMap",snowTex);road.mainTexture=snowTex;road.SetTexture("_BumpMap",snowNormal);road.EnableKeyword("_NORMALMAP");
   var t=StartTerrainMap(scene,m,flat,1700,260,-20,Shape,.1f,road,1402);var terrain=t.terrain;var df=t.df;
   float lakeLevel=34+(Fbm(0,0,4)-.5f)*90-.6f;
   PaintMap(terrain,df,ThemeLayers("snow"),(x,z,steep,h,d)=>{float fine=Mathf.PerlinNoise(x*.13f+300,z*.13f-200);float rock=Smooth01((steep-32-(fine-.5f)*10)/8);float forest=Smooth01((Fbm(x*.01f+50,z*.01f+50,2)-.6f)/.08f)*Smooth01((d-14)/10)*(1-rock)*.7f;var w=new Vector4((1-rock)*(1-forest),rock,forest,0);return RoadBed(w,d,fine);});
   var ice=Sheet(t.root.transform,"Frozen lake",new Vector3(0,lakeLevel,0),new Vector2(300,300),Lit("Ice",new Color(.62f,.8f,.96f),null,.35f));
   var circle=Pattern("Lake mask",64,64,(x,y)=>{float dx=x-31.5f,dy=y-31.5f;return Mathf.Sqrt(dx*dx+dy*dy)<31?Color.white:new Color(1,1,1,0);},false);
   var iceMat=ice.GetComponent<Renderer>().sharedMaterial;iceMat.SetTexture("_BaseMap",circle);iceMat.mainTexture=circle;iceMat.SetFloat("_AlphaClip",1);iceMat.SetFloat("_Cutoff",.5f);iceMat.EnableKeyword("_ALPHATEST_ON");iceMat.renderQueue=(int)RenderQueue.AlphaTest;
   Take(Vector3.zero,150);
   var firs=Many(PalmovP+"Trees/Fir trees winter");var trunks=Many(PalmovP+"Trees/Tree trunks");
   var houses=Many(PalmovP+"Houses/Wooden winter houses");var winter=PalmovP+"Environment/Winter environment/";
   // Two snowy villages beside the road: log cabins with garlands, a Christmas tree with a star, a well, snowmen and lamps.
   int village=0,snowmen=0;
   foreach(float at in new[]{.25f,.7f})
   {
    int c=t.track.Straightest(t.track.IndexAt(at),12);var cabins=new List<Vector3>();
    for(int k=-24;k<=24;k+=4)foreach(int side in new[]{-1,1})
    {
     var p=t.track.Lateral(c+k,side*(t.half+Rng(13,22)));if(slopeAt(p)>18||!Free(p,6))continue;var face=-t.track.Right(c+k)*side;
     var house=Put(Pick(houses),p,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg+Rng(-6,6),Rng(6.5f,8.5f),true,true,6,.3f);if(house==null)continue;village++;cabins.Add(p);
     var lamp=t.track.Lateral(c+k+2,side*(t.half+4));if(Free(lamp,1)&&slopeAt(lamp)<25)Put(Asset(PalmovP+"Environment/lamppost.prefab"),lamp,0,5,true,true,1);
     var sm=p+Quaternion.Euler(0,Rng(0,360),0)*Vector3.forward*6;if(slopeAt(sm)<20&&Free(sm,1)){Put(Asset(winter+"snowman.prefab"),sm,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,Rng(1.6f,2.2f),true,true,1);snowmen++;}
    }
    for(int k=1;k<cabins.Count;k++){var a=cabins[k-1];var b=cabins[k];if((a-b).magnitude>16)continue;var mid=(a+b)*.5f;mid.y=Mathf.Max(groundAt(a),groundAt(b))+5.2f;var dir=b-a;Put(Asset(winter+"Garlands/garland.prefab"),mid,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg+90,(a-b).magnitude*.8f,false,false,0,0,mid.y-.6f);}
    int side2=-1;var square=t.track.Lateral(c,side2*(t.half+30));if(slopeAt(square)>15){side2=1;square=t.track.Lateral(c,t.half+30);}
    if(Free(square,5)){var tree=Put(Asset(PalmovP+"Trees/christmas tree.prefab"),square,0,11,true,true,5,.2f);if(tree!=null){var top=WorldBounds(tree).max.y;Put(Asset(winter+"star bethlehem.prefab"),square,0,1.4f,true,false,0,0,top-.3f);}
     var well=square+new Vector3(7,0,3);if(Free(well,2))Put(Asset(winter+"winter well.prefab"),well,30,2.8f,true,true,2);}
   }
   // A camp in the woods, snowmen, stones and fallen trunks along the road, deep forest everywhere else.
   { int i=t.track.IndexAt(.47f);var p=t.track.Lateral(i,t.half+26);if(slopeAt(p)<15&&Free(p,6)){Put(Asset(PalmovP+"Environment/Camping environment/bonfire.prefab"),p,0,1.4f,false,false,1);Put(Asset(PalmovP+"Environment/Camping environment/cauldron.prefab"),p+new Vector3(1.4f,0,.4f),0,.7f,true,false,0);
     for(int k=0;k<3;k++){var tp=p+Quaternion.Euler(0,k*120,0)*Vector3.forward*5;if(Free(tp,2.4f))Put(Asset(PalmovP+"Environment/Camping environment/camping tent "+new[]{"red","blue","yellow"}[k]+".prefab"),tp,k*120+180,4.4f,false,true,2.4f);}
     Put(Asset(CountryP+"Timber_Log_Pile.prefab"),p+new Vector3(-6,0,2),40,0,true,true,2);}}
   snowmen+=Scatter(Many(winter+"snowman.prefab"),24,df,t.area,t.half+4,40,0,20,1.6f,2.3f,4,true);
   Scatter(Many(PalmovP+"Stones/Stones winter small",PalmovP+"Stones/stones group winter.prefab"),260,df,t.area,t.half+4,200,80,40,.6f,2.6f,3,true);
   Scatter(trunks,70,df,t.area,t.half+8,140,60,25,.8f,1.4f,5,true);
   Scatter(Many(SkydenP+"Fence03.prefab",SkydenP+"Fence05.prefab"),40,df,t.area,t.half+5,30,0,20,1.8f,2.4f,4,true);
   Scatter(Many(SkydenP+"Watch Tower .prefab"),1,df,t.area,t.half+30,60,0,12,16,20,20,true);
   int near=Scatter(firs,1100,df,t.area,t.half+7,170,55,34,6,15,4.5f,true,p=>Fbm(p.x*.01f+50,p.z*.01f+50,2)>.4f);
   int far=TerrainTrees(terrain,firs,9000,df,170,1200,36,7,16,p=>p.y>lakeLevel+1.5f||(p.x*p.x+p.z*p.z)>200*200);
   MapLighting(scene,new Color(1,.95f,.88f),1.3f,new Vector3(34,-60,0),new Color(.6f,.7f,.9f),new Color(.72f,.76f,.84f),new Color(.6f,.62f,.68f),new Color(.82f,.86f,.92f),.0016f,Sky("snow",new Color(.55f,.65f,.85f),new Color(.85f,.87f,.9f),1.15f,.9f,true));
   return FinishTerrainMap(t,": "+village+" cabins, "+snowmen+" snowmen, "+near+" firs by the road + "+far+" in the forest");
  }
 }
}
