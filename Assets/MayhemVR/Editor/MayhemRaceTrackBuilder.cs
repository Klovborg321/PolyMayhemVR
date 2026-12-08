using System;using System.Collections.Generic;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Finishes Stage_11 "Canyon Rally": follows the trail through the canyon terrain, grades a 13 m road along it
 /// (smooth climbs, flat across), paints the terrain (grass, layered canyon rock on the cliffs, gravel shoulders,
 /// dirt road bed, dry patches), lays a dirt road mesh on top, adds the start/finish gantry, chevron signs on the
 /// sharp bends, trees, rocks and bushes away from the road, the race track component and the stage settings,
 /// and registers the scene. Safe to run again: it rebuilds everything under "Canyon Rally - generated".
 /// The trail centre line was traced from the terrain's own valley floor, in terrain coordinates (0-1 x 100000).
 /// </summary>
 public static partial class MayhemRaceTrackBuilder
 {
  public const string ScenePath="Assets/Scenes/Stage_11.unity",Folder="Assets/MayhemVR/Race/",RootName="Canyon Rally - generated";
  const float RoadWidth=13;
  const string Trail="83011,23975 83224,24536 83440,25096 83657,25656 83871,26217 84082,26779 84291,27342 84501,27905 84716,28465 84943,29021 85182,29572 85435,30117 85701,30655 85977,31188 86260,31718 86547,32245 86835,32772 87126,33297 87419,33821 87718,34342 88024,34858 88339,35370 88662,35875 88993,36377 89326,36876 89656,37378 89965,37892 90258,38417 90518,38958 90732,39518 90857,40106 90921,40702 90905,41302 90804,41894 90614,42462 90337,42994 89982,43477 89561,43904 89084,44266 88558,44553 87994,44753 87405,44859 86806,44870 86211,44796 85629,44654 85058,44468 84504,44239 83967,43970 83434,43693 82898,43423 82354,43169 81802,42934 81241,42721 80673,42526 80100,42345 79526,42170 78953,41992 78382,41804 77818,41600 77260,41378 76710,41137 76167,40882 75628,40618 75090,40351 74551,40085 74010,39825 73465,39573 72918,39327 72368,39085 71819,38842 71272,38595 70728,38340 70188,38078 69652,37808 69118,37532 68585,37257 68051,36983 67513,36715 66972,36456 66427,36204 65879,35959 65328,35720 64776,35485 64221,35253 63666,35026 63107,34808 62542,34602 61971,34418 61391,34264 60803,34147 60207,34074 59608,34044 59008,34057 58410,34111 57818,34207 57235,34347 56665,34536 56115,34774 55589,35062 55088,35393 54613,35759 54161,36154 53727,36569 53311,37001 52910,37448 52525,37909 52157,38383 51805,38870 51472,39369 51157,39880 50863,40403 50591,40938 50341,41484 50114,42040 49906,42603 49713,43172 49530,43743 49351,44316 49173,44890 48994,45463 48816,46036 48641,46611 48476,47188 48330,47770 48212,48359 48132,48954 48098,49552 48116,50152 48184,50748 48297,51337 48446,51919 48620,52493 48808,53064 49000,53632 49192,54201 49380,54772 49567,55342 49757,55911 49957,56478 50173,57038 50413,57588 50682,58125 50980,58645 51308,59148 51664,59631 52044,60096 52443,60545 52857,60979 53282,61403 53718,61816 54162,62221 54614,62615 55076,62999 55548,63369 56030,63728 56520,64075 57015,64415 57514,64749 58016,65078 58522,65401 59034,65714 59555,66012 60088,66289 60633,66541 61189,66767 61754,66969 62326,67151 62903,67318 63483,67470 64068,67608 64656,67726 65249,67822 65845,67891 66444,67935 67044,67956 67644,67961 68245,67958 68845,67954 69445,67953 70046,67960 70646,67973 71246,67990 71846,68011 72446,68031 73046,68051 73646,68073 74246,68099 74846,68132 75444,68175 76042,68228 76640,68288 77237,68352 77834,68419 78430,68488 79026,68562 79621,68642 80214,68734 80805,68842 81391,68971 81972,69121 82546,69298 83111,69501 83667,69727 84214,69974 84752,70239 85285,70517 85811,70806 86333,71103 86849,71409 87360,71724 87864,72050 88360,72389 88847,72740 89326,73103 89795,73477 90254,73863 90700,74265 91126,74689 91519,75142 91865,75631 92148,76160 92357,76721 92491,77305 92553,77901 92549,78501 92488,79097 92372,79686 92200,80260 91969,80814 91675,81336 91319,81818 90905,82252 90446,82637 89952,82977 89433,83279 88898,83551 88352,83800 87797,84030 87236,84243 86669,84440 86096,84619 85518,84780 84934,84919 84345,85034 83751,85125 83154,85190 82555,85230 81955,85245 81355,85239 80755,85216 80156,85179 79557,85133 78959,85081 78361,85028 77762,84982 77163,84948 76563,84938 75963,84958 75365,85013 74772,85104 74185,85228 73604,85379 73030,85555 72464,85754 71906,85977 71360,86225 70827,86501 70305,86798 69793,87111 69285,87432 68780,87756 68277,88083 67778,88417 67289,88766 66817,89137 66369,89536 65947,89963 65548,90412 65162,90872 64776,91331 64373,91776 63943,92194 63478,92573 62981,92909 62457,93202 61914,93457 61358,93683 60794,93890 60225,94081 59652,94258 59073,94419 58490,94559 57901,94675 57307,94763 56709,94818 56109,94840 55509,94829 54911,94783 54316,94703 53727,94589 53144,94445 52568,94277 51997,94090 51431,93890 50866,93686 50302,93482 49737,93280 49170,93080 48604,92882 48037,92682 47472,92480 46907,92276 46341,92077 45770,91891 45191,91733 44602,91618 44005,91562 43406,91579 42814,91671 42236,91832 41678,92050 41138,92313 40616,92608 40109,92929 39614,93269 39127,93621 38644,93978 38158,94330 37663,94670 37152,94985 36622,95266 36072,95506 35505,95701 34924,95849 34332,95949 33734,96001 33134,96008 32535,95975 31938,95911 31343,95829 30749,95746 30153,95676 29554,95630 28954,95611 28358,95550 27778,95402 27208,95211 26659,94970 26150,94654 25712,94247 25397,93739 25227,93166 25182,92569 25246,91973 25372,91386 25545,90811 25768,90255 26017,89708 26246,89154 26429,88582 26568,87999 26643,87404 26652,86804 26611,86206 26526,85612 26406,85024 26258,84442 26091,83865 25909,83293 25714,82725 25507,82162 25285,81604 25043,81055 24777,80517 24485,79992 24168,79482 23829,78987 23468,78507 23090,78041 22697,77587 22290,77146 21871,76716 21440,76298 21000,75889 20553,75489 20101,75093 19650,74698 19200,74300 18755,73896 18317,73486 17886,73068 17462,72643 17048,72208 16645,71763 16256,71306 15884,70835 15532,70349 15201,69848 14894,69332 14611,68802 14352,68261 14119,67708 13913,67144 13740,66570 13604,65985 13515,65392 13481,64793 13512,64194 13615,63604 13793,63032 14048,62490 14375,61988 14763,61531 15199,61119 15667,60743 16152,60390 16643,60044 17130,59693 17604,59325 18062,58936 18502,58528 18933,58110 19366,57695 19815,57296 20289,56928 20794,56605 21327,56330 21882,56102 22452,55913 23031,55753 23614,55612 24199,55477 24784,55342 25367,55197 25944,55033 26513,54840 27067,54612 27603,54342 28117,54031 28606,53683 29076,53310 29535,52923 29995,52537 30468,52168 30935,51791 31374,51381 31757,50921 32041,50394 32176,49812 32178,49213 32078,48622 31928,48040 31750,47467 31519,46913 31257,46373 30966,45848 30648,45339 30310,44843 29962,44354 29607,43870 29248,43388 28884,42911 28511,42440 28124,41981 27721,41536 27302,41107 26870,40689 26431,40280 25989,39873 25550,39463 25117,39048 24690,38625 24270,38196 23854,37764 23437,37332 23018,36902 22594,36477 22165,36056 21731,35641 21293,35231 20851,34825 20405,34423 19954,34026 19499,33635 19037,33252 18570,32874 18102,32497 17640,32114 17194,31713 16777,31281 16404,30811 16088,30301 15835,29757 15641,29189 15498,28606 15396,28015 15330,27418 15299,26819 15323,26219 15387,25622 15506,25034 15695,24465 15963,23928 16312,23440 16731,23011 17206,22645 17721,22337 18257,22067 18813,21839 19379,21639 19949,21452 20521,21268 21091,21079 21656,20876 22215,20656 22764,20413 23303,20149 23832,19866 24354,19568 24870,19262 25386,18954 25905,18652 26431,18364 26968,18096 27518,17853 28078,17638 28648,17448 29224,17280 29804,17124 30385,16972 30965,16816 31541,16650 32114,16469 32681,16273 33244,16064 33803,15844 34360,15620 34919,15401 35485,15200 36059,15025 36645,14892 37240,14815 37840,14808 38436,14882 39016,15034 39576,15252 40117,15512 40648,15792 41181,16067 41727,16317 42291,16525 42871,16678 43465,16767 44065,16790 44663,16747 45254,16637 45828,16462 46379,16224 46900,15927 47389,15577 47845,15188 48273,14766 48680,14325 49077,13874 49472,13422 49879,12981 50305,12557 50755,12160 51229,11792 51724,11453 52232,11132 52745,10820 53257,10506 53761,10180 54254,9837 54737,9481 55215,9117 55696,8758 56189,8415 56701,8102 57237,7831 57795,7610 58372,7442 58960,7325 59556,7250 60155,7208 60755,7186 61355,7173 61956,7159 62556,7140 63156,7117 63756,7095 64356,7086 64956,7099 65555,7144 66150,7227 66737,7352 67315,7514 67885,7704 68449,7910 69010,8122 69572,8334 70133,8547 70693,8765 71248,8994 71796,9239 72335,9504 72864,9788 73385,10086 73900,10395 74410,10712 74914,11038 75411,11375 75899,11724 76374,12091 76836,12475 77280,12879 77706,13303 78111,13746 78496,14206 78859,14684 79199,15179 79517,15688 79815,16210 80096,16740 80363,17278 80617,17822 80864,18369 81102,18921 81333,19475 81557,20032 81773,20592 81983,21155 82188,21719 82391,22284 82595,22849 82801,23412";
  [MenuItem("Mayhem VR/Race/Build Canyon Rally Track (Open Scene)")]
  static void BuildOpen()
  {
   var scene=SceneManager.GetActiveScene();
   if(scene.path!=ScenePath){Debug.LogWarning("Open "+ScenePath+" first.");return;}
   Debug.Log("CANYON RALLY\n"+Build(scene));EditorSceneManager.MarkSceneDirty(scene);
  }
  /// <summary>Builds the track in Stage_11 whether it is open or not, and saves the scene.</summary>
  public static string BuildStage()
  {
   if(!File.Exists(ScenePath))return ScenePath+" not found";
   var scene=SceneManager.GetSceneByPath(ScenePath);bool opened=false;
   if(!scene.IsValid()||!scene.isLoaded){scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);opened=true;}
   try{var log=Build(scene);EditorSceneManager.SaveScene(scene);return log;}
   finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
  }
  static Vector2[] TrailUv()=>Trail.Split(' ').Select(s=>{var a=s.Split(',');return new Vector2(int.Parse(a[0])/100000f,int.Parse(a[1])/100000f);}).ToArray();
  static float Smooth01(float v){v=Mathf.Clamp01(v);return v*v*(3-2*v);}
  /// <summary>Remakes the canyon textures and terrain layers in place (same assets, so the terrain keeps them) with a matte finish.</summary>
  [MenuItem("Mayhem VR/Race/Refresh Canyon Rally Textures")]
  public static string RefreshLook()
  {
   Directory.CreateDirectory(Folder+"Art");Layers();
   foreach(var name in new[]{"Dirt road","Start line","Gantry banner","Grid paint","Bend sign right","Bend sign left","Sign post"}){var m=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Art/"+name+".mat");if(m!=null){m.SetFloat("_Smoothness",.06f);m.SetFloat("_Metallic",0);m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");EditorUtility.SetDirty(m);}}
   AssetDatabase.SaveAssets();return "canyon textures and terrain layers remade with a matte finish";
  }
  public static string Build(Scene scene)
  {
   var terrain=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true)).FirstOrDefault();
   if(terrain==null||terrain.terrainData==null)return "no terrain in "+scene.path;
   var previous=SceneManager.GetActiveScene();SceneManager.SetActiveScene(scene);
   try
   {
    Directory.CreateDirectory(Folder+"Art");AssetDatabase.Refresh();
    var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;
    var uv=TrailUv();int n=uv.Length;var flat=new Vector2[n];
    for(int i=0;i<n;i++)flat[i]=new Vector2(origin.x+uv[i].x*size.x,origin.z+uv[i].y*size.z);
    // Road height: the ground along the trail, averaged over about 80 m so climbs and dips are gentle.
    var profile=new float[n];for(int i=0;i<n;i++)profile[i]=terrain.SampleHeight(new Vector3(flat[i].x,0,flat[i].y))+origin.y;
    for(int pass=0;pass<3;pass++){var next=new float[n];for(int i=0;i<n;i++){float sum=0;for(int k=-7;k<=7;k++)sum+=profile[((i+k)%n+n)%n];next[i]=sum/15;}profile=next;}
    var segments=new Segments(flat,40);
    Grade(terrain,segments,profile);
    var layers=Layers();Paint(terrain,segments,layers);
    terrain.materialTemplate=TerrainMaterial();terrain.drawInstanced=true;terrain.heightmapPixelError=6;terrain.basemapDistance=250;terrain.drawTreesAndFoliage=true;terrain.treeDistance=600;terrain.treeBillboardDistance=2000;/* your painted trees stay; their materials have no billboard shader, so always draw them as meshes */terrain.shadowCastingMode=ShadowCastingMode.On;terrain.gameObject.isStatic=true;
    var collider=terrain.GetComponent<TerrainCollider>();if(collider!=null)collider.terrainData=data;
    EditorUtility.SetDirty(data);EditorUtility.SetDirty(terrain);Physics.SyncTransforms();
    var points=new Vector3[n];for(int i=0;i<n;i++)points[i]=new Vector3(flat[i].x,terrain.SampleHeight(new Vector3(flat[i].x,0,flat[i].y))+origin.y,flat[i].y);
    foreach(var r in scene.GetRootGameObjects())if(r.name==RootName)UnityEngine.Object.DestroyImmediate(r);
    var root=new GameObject(RootName);SceneManager.MoveGameObjectToScene(root,scene);
    var track=root.AddComponent<MayhemRaceTrack>();track.points=points;track.roadWidth=RoadWidth;track.laps=3;track.modelFacesBack=true;
    track.carPrefabs=new[]{"Car","Car_1","Car_2","Car_3"}.Select(c=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Race Car Package/Prefab/"+c+".prefab")).Where(c=>c!=null).ToArray();
    track.boostMaterial=BoostMaterial();
    float length=0;for(int i=0;i<n;i++)length+=Vector3.Distance(points[i],points[(i+1)%n]);
    Road(root.transform,terrain,track);
    StartGantry(root.transform,terrain,track);
    int signs=BendSigns(root.transform,terrain,track);
    var reserved=new List<Vector4>();int trackside=MayhemRaceTrackside.Decorate(root.transform,terrain,track,reserved);
    int props=Scenery(root.transform,terrain,track,segments,reserved);
    Stage(scene,root.transform,terrain,track);
    Lighting(scene);
    Register();
    AssetDatabase.SaveAssets();
    return scene.path+": track "+n+" points, "+length.ToString("0")+" m per lap; road graded and painted; "+track.carPrefabs.Length+" car models; "+signs+" bend signs; "+trackside+" trackside props; "+props+" trees, rocks and bushes.";
   }
   finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
  }
  // ------------------------------------------------------------------ centre line lookups
  sealed class Segments
  {
   readonly Vector2[] p;readonly float cell;readonly Dictionary<long,List<int>> map=new Dictionary<long,List<int>>();
   static long Key(int x,int z)=>((long)x<<32)^(uint)z;
   public Segments(Vector2[] points,float cell)
   {
    p=points;this.cell=cell;
    for(int i=0;i<p.Length;i++)
    {
     var a=p[i];var b=p[(i+1)%p.Length];
     int x0=Mathf.FloorToInt(Mathf.Min(a.x,b.x)/cell),x1=Mathf.FloorToInt(Mathf.Max(a.x,b.x)/cell),z0=Mathf.FloorToInt(Mathf.Min(a.y,b.y)/cell),z1=Mathf.FloorToInt(Mathf.Max(a.y,b.y)/cell);
     for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){if(!map.TryGetValue(Key(x,z),out var list))map[Key(x,z)]=list=new List<int>();list.Add(i);}
    }
   }
   float To(Vector2 q,int i,out float t){var a=p[i];var d=p[(i+1)%p.Length]-a;t=d.sqrMagnitude>.0001f?Mathf.Clamp01(Vector2.Dot(q-a,d)/d.sqrMagnitude):0;return Vector2.Distance(q,a+d*t);}
   /// <summary>Distance to the centre line; exact up to one cell (40 m), otherwise at least that.</summary>
   public float Near(Vector2 q,out int segment,out float t)
   {
    float best=cell*1.5f;segment=-1;t=0;int cx=Mathf.FloorToInt(q.x/cell),cz=Mathf.FloorToInt(q.y/cell);
    for(int z=cz-1;z<=cz+1;z++)for(int x=cx-1;x<=cx+1;x++)if(map.TryGetValue(Key(x,z),out var list))foreach(int i in list){float d=To(q,i,out float s);if(d<best){best=d;segment=i;t=s;}}
    return best;
   }
   public float Far(Vector2 q){float d=Near(q,out int s,out _);if(s>=0&&d<cell)return d;float best=float.MaxValue;for(int i=0;i<p.Length;i++)best=Mathf.Min(best,To(q,i,out _));return best;}
  }
  // ------------------------------------------------------------------ terrain
  /// <summary>How far past the road edge the ground is eased back to its own shape (narrow on stacked switchbacks).</summary>
  static float GradeShoulder=11;
  static void Grade(Terrain terrain,Segments segments,float[] profile)
  {
   var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;int res=data.heightmapResolution,n=profile.Length;
   var h=data.GetHeights(0,0,res,res);float inner=RoadWidth*.5f+2.5f,outer=inner+GradeShoulder;
   for(int z=0;z<res;z++)for(int x=0;x<res;x++)
   {
    var q=new Vector2(origin.x+x/(float)(res-1)*size.x,origin.z+z/(float)(res-1)*size.z);
    float d=segments.Near(q,out int i,out float t);if(i<0||d>=outer)continue;
    float target=(Mathf.Lerp(profile[i],profile[(i+1)%n],t)-origin.y)/size.y;
    h[z,x]=Mathf.Lerp(h[z,x],target,1-Smooth01((d-inner)/(outer-inner)));
   }
   data.SetHeights(0,0,h);
  }
  static float Fbm(float x,float z,int octaves){float sum=0,amp=.5f,total=0,f=1;for(int o=0;o<octaves;o++){sum+=amp*Mathf.PerlinNoise(x*f+o*17.3f,z*f-o*9.1f);total+=amp;amp*=.5f;f*=2;}return sum/total;}
  // Layers: 0 grass, 1 canyon rock, 2 gravel, 3 dirt.
  static void Paint(Terrain terrain,Segments segments,TerrainLayer[] layers)
  {
   var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;
   data.terrainLayers=layers;data.alphamapResolution=1024;data.baseMapResolution=1024;int res=data.alphamapResolution;
   var a=new float[res,res,4];float half=RoadWidth*.5f;
   for(int z=0;z<res;z++)for(int x=0;x<res;x++)
   {
    float nx=x/(float)(res-1),nz=z/(float)(res-1);var q=new Vector2(origin.x+nx*size.x,origin.z+nz*size.z);
    float steep=data.GetSteepness(nx,nz),d=segments.Near(q,out _,out _);
    float big=Fbm(q.x*.012f,q.y*.012f,4),fine=Mathf.PerlinNoise(q.x*.13f+300,q.y*.13f-200);
    float rock=Smooth01((steep-26-(big-.5f)*14)/11);
    float dirt=1-Smooth01((d-half+.6f-(fine-.5f)*1.2f)/1.8f);
    float gravel=(1-Smooth01((d-half-2.2f-fine*3)/3.5f))*(1-dirt);
    float dry=Smooth01((big-.6f)/.1f)*.65f;
    float scree=Smooth01((steep-17)/9)*.55f;
    float rest=1-rock;float wDirt=rest*Mathf.Max(dirt,dry*(1-gravel)*(1-scree));float rest2=rest-wDirt;float wGravel=rest2*Mathf.Max(gravel,scree*(.6f+.4f*fine));
    a[z,x,0]=rest2-wGravel;a[z,x,1]=rock;a[z,x,2]=wGravel;a[z,x,3]=wDirt;
   }
   data.SetAlphamaps(0,0,a);
  }
  static Material TerrainMaterial()
  {
   var path="Assets/MayhemVR/Terrains/Art/Countryside Terrain.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(mat==null){path=Folder+"Art/Canyon Terrain.mat";mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));AssetDatabase.CreateAsset(mat,path);}}
   mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;
  }
  // ------------------------------------------------------------------ procedural textures (tileable)
  static int Mod(int a,int m)=>(a%m+m)%m;
  static float Hash(int x,int y,int seed){unchecked{uint h=(uint)(x*374761393+y*668265263+seed*1442695041);h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&0xffff)/65535f;}}
  static float Value(float x,float y,int period,int seed)
  {
   int x0=Mathf.FloorToInt(x),y0=Mathf.FloorToInt(y);float fx=x-x0,fy=y-y0;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
   int a=Mod(x0,period),b=Mod(x0+1,period),c=Mod(y0,period),d=Mod(y0+1,period);
   return Mathf.Lerp(Mathf.Lerp(Hash(a,c,seed),Hash(b,c,seed),fx),Mathf.Lerp(Hash(a,d,seed),Hash(b,d,seed),fx),fy);
  }
  static float TileFbm(float u,float v,int freq,int octaves,int seed){float sum=0,amp=.5f,total=0;for(int o=0;o<octaves;o++){sum+=amp*Value(u*freq,v*freq,freq,seed+o*31);total+=amp;amp*=.5f;freq*=2;}return sum/total;}
  /// <summary>Tileable cells: distance to the nearest cell centre, the gap to the second nearest, and the cell's id.</summary>
  static void Cells(float u,float v,int count,int seed,out float nearest,out float edge,out float id)
  {
   float x=u*count,y=v*count;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);nearest=9;float second=9;id=0;
   for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
   {
    int cx=ix+dx,cy=iy+dy,wx=Mod(cx,count),wy=Mod(cy,count);float px=cx+.15f+.7f*Hash(wx,wy,seed),py=cy+.15f+.7f*Hash(wx,wy,seed+7);
    float d=Mathf.Sqrt((px-x)*(px-x)+(py-y)*(py-y));
    if(d<nearest){second=nearest;nearest=d;id=Hash(wx,wy,seed+3);}else if(d<second)second=d;
   }
   edge=second-nearest;
  }
  const int TexSize=512;
  static Texture2D Png(string name,Color[] pixels,bool normal)
  {
   string path=Folder+"Art/"+name+".png";var tex=new Texture2D(TexSize,TexSize,TextureFormat.RGBA32,false);tex.SetPixels(pixels);tex.Apply();
   File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
   var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;importer.sRGBTexture=!normal;importer.wrapMode=TextureWrapMode.Repeat;importer.mipmapEnabled=true;importer.anisoLevel=4;importer.maxTextureSize=TexSize;importer.SaveAndReimport();
   return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
  }
  static Color[] NormalsFrom(float[] h,float strength)
  {
   var o=new Color[TexSize*TexSize];
   for(int y=0;y<TexSize;y++)for(int x=0;x<TexSize;x++)
   {
    float dx=h[y*TexSize+Mod(x+1,TexSize)]-h[y*TexSize+Mod(x-1,TexSize)],dy=h[Mod(y+1,TexSize)*TexSize+x]-h[Mod(y-1,TexSize)*TexSize+x];
    var nrm=new Vector3(-dx*strength,-dy*strength,1).normalized;o[y*TexSize+x]=new Color(nrm.x*.5f+.5f,nrm.y*.5f+.5f,nrm.z*.5f+.5f,1);
   }
   return o;
  }
  static void Make(string name,Func<float,float,(Color colour,float height)> f,float bump,out Texture2D diffuse,out Texture2D normal)
  {
   var colours=new Color[TexSize*TexSize];var heights=new float[TexSize*TexSize];
   for(int y=0;y<TexSize;y++)for(int x=0;x<TexSize;x++){var r=f(x/(float)TexSize,y/(float)TexSize);r.colour.a=.05f;colours[y*TexSize+x]=r.colour;heights[y*TexSize+x]=r.height;}
   diffuse=Png(name,colours,false);normal=bump>0?Png(name+" normal",NormalsFrom(heights,bump),true):null;
  }
  static TerrainLayer Layer(string name,Texture2D diffuse,Texture2D normal,float tile)
  {
   string path=Folder+"Art/"+name+".terrainlayer";var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);if(layer==null){layer=new TerrainLayer();AssetDatabase.CreateAsset(layer,path);}
   layer.diffuseTexture=diffuse;layer.normalMapTexture=normal;layer.normalScale=1;layer.tileSize=new Vector2(tile,tile);layer.metallic=0;
   // Matte: a constant, near-zero smoothness. (The default reads smoothness from the texture alpha, which is 1 = plastic.)
   layer.smoothnessSource=TerrainLayerSmoothnessSource.ConstantMultipliedByDiffuseAlpha;layer.smoothness=.04f;layer.specular=Color.black;EditorUtility.SetDirty(layer);return layer;
  }
  static TerrainLayer[] Layers()
  {
   Make("Canyon grass",(u,v)=>{
     float base_=TileFbm(u,v,6,5,11),dry=TileFbm(u,v,3,3,23),blade=Hash(Mathf.FloorToInt(u*TexSize),Mathf.FloorToInt(v*TexSize),5);
     var c=Color.Lerp(new Color(.19f,.31f,.10f),new Color(.40f,.52f,.19f),base_);c=Color.Lerp(c,new Color(.56f,.53f,.27f),Smooth01((dry-.55f)/.2f)*.55f);
     c*=.88f+.24f*blade;return (c,base_*.5f+blade*.5f);},1.5f,out var grassD,out var grassN);
   Make("Canyon rock",(u,v)=>{
     float warp=TileFbm(u,v,4,4,41),strata=Mathf.Sin((v*7+warp*1.3f)*Mathf.PI*2)*.5f+.5f,grain=TileFbm(u,v,24,3,43);
     Cells(u,v,9,47,out float near,out float edge,out float id);float crack=1-Smooth01(edge/.06f);
     var c=Color.Lerp(new Color(.55f,.36f,.25f),new Color(.74f,.57f,.41f),strata);c=Color.Lerp(c,new Color(.47f,.31f,.24f),Smooth01((warp-.55f)/.2f)*.5f);
     c*=(.86f+.24f*grain)*(1-crack*.45f)*(.92f+.16f*id);return (c,strata*.35f+grain*.35f+(1-crack)*.5f-near*.15f);},6,out var rockD,out var rockN);
   Make("Canyon gravel",(u,v)=>{
     Cells(u,v,26,61,out float near,out float edge,out float id);float grain=TileFbm(u,v,32,2,67);float stone=Smooth01((edge-.04f)/.12f);
     var pebble=Color.Lerp(new Color(.46f,.42f,.37f),new Color(.66f,.60f,.52f),id);var c=Color.Lerp(new Color(.38f,.29f,.21f),pebble,stone);c*=.9f+.2f*grain;
     return (c,stone*(1-near*.6f)+grain*.15f);},5,out var gravelD,out var gravelN);
   Make("Canyon dirt",(u,v)=>{
     float base_=TileFbm(u,v,5,5,71),grain=TileFbm(u,v,40,2,73);Cells(u,v,40,79,out float near,out _,out float id);float pebble=1-Smooth01((near-.12f)/.08f);
     var c=Color.Lerp(new Color(.40f,.29f,.19f),new Color(.55f,.41f,.27f),base_);c=Color.Lerp(c,new Color(.62f,.56f,.48f),pebble*.6f*id);c*=.92f+.16f*grain;
     return (c,base_*.4f+grain*.3f+pebble*.4f);},2.5f,out var dirtD,out var dirtN);
   return new[]{Layer("Canyon grass",grassD,grassN,9),Layer("Canyon rock",rockD,rockN,16),Layer("Canyon gravel",gravelD,gravelN,4),Layer("Canyon dirt",dirtD,dirtN,6)};
  }
  // ------------------------------------------------------------------ materials
  static Material Lit(string name,Color colour,Texture2D tex=null,float smooth=.06f)
  {
   var path=Folder+"Art/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   m.SetColor("_BaseColor",colour);m.color=colour;if(tex!=null){m.SetTexture("_BaseMap",tex);m.mainTexture=tex;}m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
  }
  static Texture2D Pattern(string name,int w,int h,Func<int,int,Color> f,bool point)
  {
   string path=Folder+"Art/"+name+".png";var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);for(int y=0;y<h;y++)for(int x=0;x<w;x++)tex.SetPixel(x,y,f(x,y));tex.Apply();
   File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
   var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=point?FilterMode.Point:FilterMode.Bilinear;importer.mipmapEnabled=true;importer.SaveAndReimport();
   return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
  }
  static Material BoostMaterial()
  {
   var tex=Pattern("Boost chevrons",128,256,(x,y)=>{
     float u=x/128f,v=y/256f,s=Mathf.Repeat(v*2+Mathf.Abs(u-.5f)*1.3f,1);bool chevron=s<.28f,rim=u<.05f||u>.95f;
     return chevron?new Color(.85f,1,1,.95f):rim?new Color(.3f,.95f,1,.9f):new Color(.1f,.75f,1,.38f);},false);
   var path=Folder+"Art/Boost pad.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(m,path);}
   m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);m.SetFloat("_Cull",0);
   m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent;
   m.SetTexture("_BaseMap",tex);m.mainTexture=tex;m.SetTextureScale("_BaseMap",new Vector2(1,2));m.SetColor("_BaseColor",new Color(1,1,1,.85f));m.color=new Color(1,1,1,.85f);
   EditorUtility.SetDirty(m);return m;
  }
  static Material RoadMaterial()
  {
   var path=Folder+"Art/Dirt road.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EasyRoads3D/textures/roads/dirtRoad_A.tga");var bump=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EasyRoads3D/textures/roads/dirtRoad_N.tga");
   if(albedo!=null){m.SetTexture("_BaseMap",albedo);m.mainTexture=albedo;}
   if(bump!=null){m.SetTexture("_BumpMap",bump);m.EnableKeyword("_NORMALMAP");}
   m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.35f);m.EnableKeyword("_ALPHATEST_ON");m.renderQueue=(int)RenderQueue.AlphaTest;m.SetOverrideTag("RenderType","TransparentCutout");
   m.SetColor("_BaseColor",new Color(.95f,.9f,.85f));m.SetFloat("_Smoothness",.03f);m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
  }
  // ------------------------------------------------------------------ road
  static Vector3 OnGround(Terrain terrain,Vector3 p,float lift)=>new Vector3(p.x,terrain.SampleHeight(p)+terrain.transform.position.y+lift,p.z);
  static void Road(Transform root,Terrain terrain,MayhemRaceTrack track)
  {
   string asset=Folder+"Canyon Rally road.asset";AssetDatabase.DeleteAsset(asset);
   var holder=new GameObject("Dirt road").transform;holder.SetParent(root,false);var material=RoadMaterial();
   int n=track.Count,sub=3,across=7,rowsTotal=n*sub,chunkRows=40*sub;float width=RoadWidth+3;Mesh first=null;
   // One cross-section every 2 m round the whole loop; v counts road widths along it so the texture keeps its shape.
   var centres=new Vector3[rowsTotal];var rights=new Vector3[rowsTotal];var vs=new float[rowsTotal+1];
   for(int r=0;r<rowsTotal;r++){int i=r/sub;float f=(r%sub)/(float)sub;centres[r]=Vector3.Lerp(track.Point(i),track.Point(i+1),f);rights[r]=Vector3.Slerp(track.Right(i),track.Right(i+1),f).normalized;}
   for(int r=1;r<=rowsTotal;r++)vs[r]=vs[r-1]+Vector3.Distance(centres[r-1],centres[r%rowsTotal])/width;
   // Whole number of texture repeats per lap, so the seam at the start line matches.
   float fit=Mathf.Max(1,Mathf.Round(vs[rowsTotal]))/vs[rowsTotal];
   for(int start=0;start<rowsTotal;start+=chunkRows)
   {
    int end=Mathf.Min(rowsTotal,start+chunkRows);var verts=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();
    for(int r=start;r<=end;r++){int w=r%rowsTotal;for(int k=0;k<across;k++){float x=k/(float)(across-1);verts.Add(OnGround(terrain,centres[w]+rights[w]*(x-.5f)*width,.05f));uvs.Add(new Vector2(x,vs[r]*fit));}}
    int rows=end-start+1;
    for(int r=1;r<rows;r++)for(int k=1;k<across;k++){int a=(r-1)*across+k-1,b=a+1,c=r*across+k-1,d=c+1;tris.AddRange(new[]{a,c,b,b,c,d});}
    var mesh=new Mesh{name="Road "+(start/sub)};mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
    // Make sure the road faces up whichever way the loop runs.
    if(mesh.normals[across/2].y<0){for(int t=0;t<tris.Count;t+=3){int tmp=tris[t+1];tris[t+1]=tris[t+2];tris[t+2]=tmp;}mesh.SetTriangles(tris,0);mesh.RecalculateNormals();}
    mesh.RecalculateTangents();mesh.RecalculateBounds();
    if(first==null){AssetDatabase.CreateAsset(mesh,asset);first=mesh;}else AssetDatabase.AddObjectToAsset(mesh,first);
    var go=new GameObject(mesh.name);go.layer=2;go.transform.SetParent(holder,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=material;mr.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;
   }
  }
  static GameObject Box(Transform parent,string name,Vector3 position,Quaternion rotation,Vector3 scale,Material material,bool solid)
  {
   var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation(position,rotation);go.transform.localScale=scale;
   go.GetComponent<Renderer>().sharedMaterial=material;if(!solid)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.isStatic=true;return go;
  }
  static GameObject Flat(Transform parent,string name,Vector3 position,Vector3 normal,Vector3 forward,Vector2 size,Material material)
  {
   var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.layer=2;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.transform.SetParent(parent,false);
   go.transform.SetPositionAndRotation(position+normal*.08f,Quaternion.LookRotation(-normal,forward));go.transform.localScale=new Vector3(size.x,size.y,1);
   var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;return go;
  }
  static void StartGantry(Transform root,Terrain terrain,MayhemRaceTrack track)
  {
   var holder=new GameObject("Start and finish").transform;holder.SetParent(root,false);
   var checker=Pattern("Checker",8,8,(x,y)=>((x/2+y/2)%2==0)?Color.white:new Color(.08f,.08f,.08f),true);
   var line=Lit("Start line",Color.white,checker,.1f);line.SetTextureScale("_BaseMap",new Vector2(RoadWidth/3.2f,.5f));
   var banner=Lit("Gantry banner",Color.white,checker,.2f);banner.SetTextureScale("_BaseMap",new Vector2(5,.6f));
   var steel=Lit("Gantry steel",new Color(.18f,.19f,.21f),null,.25f);var red=Lit("Gantry red",new Color(.78f,.12f,.08f),null,.3f);
   var forward=track.Forward(0);var right=track.Right(0);var centre=OnGround(terrain,track.Point(0),0);var rotation=Quaternion.LookRotation(forward);
   Flat(holder,"Start line",centre,Vector3.up,forward,new Vector2(RoadWidth,1.6f),line);
   float span=RoadWidth*.5f+2.2f;
   foreach(int side in new[]{-1,1})
   {
    var foot=OnGround(terrain,centre+right*side*span,0);
    Box(holder,"Gantry leg",foot+Vector3.up*4.2f,rotation,new Vector3(.8f,8.4f,.8f),steel,true);
    Box(holder,"Gantry leg stripe",foot+Vector3.up*1.2f,rotation,new Vector3(.86f,1.2f,.86f),red,false);
    Box(holder,"Gantry foot",foot+Vector3.up*.3f,rotation,new Vector3(1.6f,.6f,1.6f),steel,true);
   }
   float top=Mathf.Max(OnGround(terrain,centre+right*span,0).y,OnGround(terrain,centre-right*span,0).y)+7.4f;var mid=new Vector3(centre.x,top,centre.z);
   Box(holder,"Gantry banner",mid,rotation,new Vector3(span*2+.8f,1.7f,.4f),banner,false);
   Box(holder,"Gantry beam",mid+Vector3.up*1.1f,rotation,new Vector3(span*2+.8f,.4f,.6f),red,false);
   // Grid boxes so everyone can see where the cars line up.
   var paint=Lit("Grid paint",new Color(.95f,.95f,.92f),null,.1f);
   for(int slot=0;slot<MayhemRace.MaxCars;slot++)
   {
    var p=track.GridPosition(slot,out float yaw);var f=Quaternion.Euler(0,yaw,0)*Vector3.forward;var r=new Vector3(f.z,0,-f.x);var g=OnGround(terrain,p,0);
    Flat(holder,"Grid slot "+(slot+1)+" front",g+f*3.1f,Vector3.up,f,new Vector2(3,.3f),paint);
    Flat(holder,"Grid slot "+(slot+1)+" side L",g+f*1.6f-r*1.5f,Vector3.up,f,new Vector2(.3f,3),paint);
    Flat(holder,"Grid slot "+(slot+1)+" side R",g+f*1.6f+r*1.5f,Vector3.up,f,new Vector2(.3f,3),paint);
   }
  }
  static int BendSigns(Transform root,Terrain terrain,MayhemRaceTrack track)
  {
   var holder=new GameObject("Bend signs").transform;holder.SetParent(root,false);
   var chevron=Pattern("Bend chevron",64,32,(x,y)=>{float s=Mathf.Repeat(x/32f+Mathf.Abs(y/32f-.5f)*.9f,1);return s<.4f?Color.white:new Color(.85f,.1f,.06f);},false);
   var rightSign=Lit("Bend sign right",Color.white,chevron,.25f);var leftSign=Lit("Bend sign left",Color.white,chevron,.25f);
   leftSign.SetTextureScale("_BaseMap",new Vector2(-1,1));leftSign.SetTextureOffset("_BaseMap",new Vector2(1,0));
   var post=Lit("Sign post",new Color(.25f,.25f,.27f),null,.3f);int count=0,last=-99;
   for(int i=0;i<track.Count;i++)
   {
    var a=track.Forward(i-3);var b=track.Forward(i+3);float bend=Vector3.SignedAngle(a,b,Vector3.up);
    if(Mathf.Abs(bend)<24||i-last<3)continue;last=i;int outside=bend>0?-1:1; // turning right: the outside is on the left
    // A quad shows its face to whoever looks along its forward, so pointing it down the road shows it to the drivers.
    var foot=OnGround(terrain,track.Lateral(i,outside*(RoadWidth*.5f+2.6f)),0);var face=Quaternion.LookRotation(track.Forward(i));
    var sign=GameObject.CreatePrimitive(PrimitiveType.Quad);sign.name="Bend sign";sign.layer=2;UnityEngine.Object.DestroyImmediate(sign.GetComponent<Collider>());sign.transform.SetParent(holder,false);
    sign.transform.SetPositionAndRotation(foot+Vector3.up*1.35f-track.Forward(i)*.05f,face);sign.transform.localScale=new Vector3(1.8f,.9f,1);sign.GetComponent<Renderer>().sharedMaterial=bend>0?rightSign:leftSign;sign.isStatic=true;
    Box(holder,"Bend sign back",foot+Vector3.up*1.35f,face,new Vector3(1.8f,.9f,.06f),post,false).layer=2;
    Box(holder,"Bend sign post",foot+Vector3.up*.45f,face,new Vector3(.12f,.9f,.12f),post,false).layer=2;count++;
   }
   return count;
  }
  // ------------------------------------------------------------------ scenery
  static List<GameObject> Prefabs(params string[] paths)
  {
   var list=new List<GameObject>();
   foreach(var path in paths)
   {
    if(path.EndsWith(".prefab")){var go=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(go!=null)list.Add(go);continue;}
    if(!AssetDatabase.IsValidFolder(path))continue;
    foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{path})){var go=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));if(go!=null)list.Add(go);}
   }
   return list;
  }
  static int Scenery(Transform root,Terrain terrain,MayhemRaceTrack track,Segments segments,List<Vector4> reserved)
  {
   const string Palmov="Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/";
   var trees=Prefabs("Assets/Countryside/Pine_Tree.prefab","Assets/Countryside/Oak_Tree.prefab",Palmov+"Trees/Fir trees",Palmov+"Trees/Dry trees",Palmov+"Trees/tree.prefab",Palmov+"Trees/tree 2.prefab");
   var rocks=Prefabs("Assets/Countryside/Field_Boulder_Cluster.prefab",Palmov+"Stones/Stones large brown",Palmov+"Stones/stone medium.prefab",Palmov+"Stones/Stones flat brown",Palmov+"Stones/Desert stones");
   var bushes=Prefabs(Palmov+"Plants/bush plant.prefab",Palmov+"Plants/shrub.prefab",Palmov+"Plants/Autumn shrubs",Palmov+"Plants/Grass yellow",Palmov+"Plants/Grass brown",Palmov+"Plants/Cacti");
   var holder=new GameObject("Scenery").transform;holder.SetParent(root,false);
   var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;var random=new System.Random(1111);var placed=new List<Vector3>();int count=0;float half=RoadWidth*.5f;
   void Scatter(List<GameObject> kinds,int want,float minRoad,float maxRoad,float maxSlope,float minHeight,float maxHeight,float spacing,bool solid,bool grove)
   {
    if(kinds.Count==0)return;int got=0;
    for(int attempt=0;attempt<want*40&&got<want;attempt++)
    {
     float nx=.01f+(float)random.NextDouble()*.98f,nz=.01f+(float)random.NextDouble()*.98f;var q=new Vector2(origin.x+nx*size.x,origin.z+nz*size.z);
     if(data.GetSteepness(nx,nz)>maxSlope)continue;
     float d=segments.Far(q);if(d<minRoad||d>maxRoad)continue;
     if(random.NextDouble()>Mathf.Exp(-(d-minRoad)/70))continue; // denser near the road, where you see it
     if(grove&&Fbm(q.x*.01f+50,q.y*.01f+50,2)<.48f)continue;
     var p=new Vector3(q.x,0,q.y);p.y=terrain.SampleHeight(p)+origin.y;
     if(placed.Any(o=>(o-p).sqrMagnitude<spacing*spacing))continue;
     if(reserved.Any(r=>new Vector2(r.x-p.x,r.z-p.z).sqrMagnitude<(r.w+spacing*.5f)*(r.w+spacing*.5f)))continue;
     var prefab=kinds[random.Next(kinds.Count)];var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,holder.gameObject.scene);go.transform.SetParent(holder,true);
     go.transform.SetPositionAndRotation(p,Quaternion.Euler(0,random.Next(360),0));go.transform.localScale=Vector3.one;
     var renderers=go.GetComponentsInChildren<Renderer>();if(renderers.Length==0){UnityEngine.Object.DestroyImmediate(go);continue;}
     var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
     float height=Mathf.Lerp(minHeight,maxHeight,(float)random.NextDouble());float scale=b.size.y>.01f?height/b.size.y:1;
     go.transform.localScale=Vector3.one*scale;
     float sink=(b.min.y-p.y)*scale;go.transform.position=p-Vector3.up*(sink+height*(solid&&maxHeight<6?.15f:.03f));
     if(!solid)foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
     foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.isStatic=true;
     placed.Add(p);got++;count++;
    }
   }
   Scatter(trees,240,half+11,150,30,7,13,7,true,true);
   Scatter(rocks,170,half+8,150,42,1.2f,4.5f,5,true,false);
   Scatter(bushes,260,half+5,90,32,.7f,1.6f,2.5f,false,false);
   return count;
  }
  // ------------------------------------------------------------------ stage, lighting, registration
  static void Stage(Scene scene,Transform root,Terrain terrain,MayhemRaceTrack track)
  {
   var stage=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   if(stage==null){var go=new GameObject("Mayhem Stage - Canyon Rally");SceneManager.MoveGameObjectToScene(go,scene);stage=go.AddComponent<MayhemStage>();}
   Transform Marker(string name,Vector3 position,float yaw){var t=new GameObject(name).transform;t.SetParent(root,false);t.position=position;t.rotation=Quaternion.Euler(0,yaw,0);return t;}
   var a=track.GridPosition(0,out float yawA);var b=track.GridPosition(1,out float yawB);
   stage.stageName="Canyon Rally";stage.groundedMovement=true;
   stage.availableMissions=new[]{MayhemMission.Race,MayhemMission.FastestLap,MayhemMission.Elimination,MayhemMission.BattleRace,MayhemMission.TeamRace,MayhemMission.CheckpointRush};stage.mission=MayhemMission.Random;
   stage.playerSpawn=Marker("Race grid - slot 1",OnGround(terrain,a,.05f),yawA);stage.pvpSpawnA=stage.playerSpawn;stage.pvpSpawnB=Marker("Race grid - slot 2",OnGround(terrain,b,.05f),yawB);
   stage.battleCenter=Marker("Start line centre",OnGround(terrain,track.Point(0),.8f),track.Yaw(0));
   EditorUtility.SetDirty(stage);
  }
  static void Lighting(Scene scene)
  {
   var sun=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true)).FirstOrDefault(l=>l.type==LightType.Directional);
   if(sun==null){var go=new GameObject("Daylight");SceneManager.MoveGameObjectToScene(go,scene);sun=go.AddComponent<Light>();sun.type=LightType.Directional;}
   sun.intensity=1.25f;sun.color=new Color(1,.95f,.86f);sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(42,-38,0);EditorUtility.SetDirty(sun);
   RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.66f,.74f,.84f);RenderSettings.ambientEquatorColor=new Color(.64f,.60f,.52f);RenderSettings.ambientGroundColor=new Color(.36f,.30f,.24f);
   RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.80f,.80f,.76f);RenderSettings.fogDensity=.0016f;
  }
  static void Register()
  {
   var list=Resources.Load<MayhemStageList>("MayhemStages");
   if(list!=null&&!list.scenes.Contains(ScenePath)){list.scenes.Add(ScenePath);EditorUtility.SetDirty(list);}
   if(!EditorBuildSettings.scenes.Any(s=>s.path==ScenePath))EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(ScenePath,true)}).ToArray();
  }
 }
}
