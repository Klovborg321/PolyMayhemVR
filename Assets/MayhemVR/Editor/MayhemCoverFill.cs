using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Crowds the terrain stages (06-10) so that from any spot a player can stand on, the nearest cover big enough to
 /// hide behind is at most 10 m away. A 2 m grid over the play area is checked against every collider at least
 /// 1.2 m tall and 1.2 m wide (walls, hedges, hay, crates, containers, houses). Extra houses from the stage's own
 /// theme go in first, then theme cover is added near the worst uncovered spot until every spot is covered.
 /// Walking lanes, spawns, flag/hiding spots and a walkable gap round every piece stay clear. The new props are
 /// settled on the ground (houses level on flat pads, the rest tilted with the slope) and the grid is checked again.
 /// Safe to run again: it only adds what is still missing, under "Extra cover - generated (10 m rule)".
 /// </summary>
 public static class MayhemCoverFill
 {
  const string Group="Extra cover - generated (10 m rule)";
  const float MaxGap=10,Half=148,Cell=2,CoverHeight=1.2f,CoverWidth=1.2f,LaneClear=2.5f,SpawnClear=9,HideClear=3,Walkway=1.4f;
  static readonly string[] Paint=MayhemConstructionKitBuilder.PaintNames;
  // Houses and cover for each stage, in the stage's own theme (kind 0-4 = Stage_06-10).
  static string[] Houses(int kind)=>kind==3
   ?new[]{"Site_Office_Enterable","Machine_Shed_Enterable","Container_Fort_Courtyard_1","Container_Fort_Tower_1","Container_Fort_Courtyard_2","Container_Fort_Tower_2","Site_Office_Enterable"}
   :kind==2?new[]{"Farmhouse_Enterable","Windmill_Loft","Barn_Timber_Loft","Farm_Store_Enterable","Granary_Mezzanine","Machine_Shed_Enterable"}
   :kind==4?new[]{"Farmhouse_Enterable","Barn_Timber_Loft","Workshop_DriveThrough","Machine_Shed_Enterable","Farm_Store_Enterable"}
   :kind==1?new[]{"Farmhouse_Enterable","Barn_Timber_Loft","Granary_Mezzanine","Workshop_DriveThrough","Farm_Store_Enterable","Machine_Shed_Enterable"}
   :new[]{"Farmhouse_Enterable","Barn_Red_Loft","Machine_Shed_Enterable","Workshop_DriveThrough","Farm_Store_Enterable","Granary_Mezzanine"};
  static string Cover(int kind,System.Random r)
  {
   if(kind==3)
   {
    int pick=r.Next(10);string paint=Paint[r.Next(Paint.Length)];
    return pick<2?"Container_Long_"+paint:pick<4?"Container_Short_"+paint:pick==4?"Container_Long_Window_"+paint:new[]{"Concrete_Panel_Cover","Cable_Reel_Large","Brick_Pallets_Stack","Site_Hoarding","Concrete_Pipe_Enterable"}[r.Next(5)];
   }
   var list=new[]{"Hedgerow_Dense","Hay_Bales_High_Stack","Stone_Wall_High_Corner","Timber_Log_Pile","Field_Boulder_Cluster","Supply_Crates_Stack"};
   return list[r.Next(list.Length)];
  }
  [MenuItem("Mayhem VR/Stages/Crowd With Cover - 10 m Rule (Open Scene)")]
  static void OpenScene(){var scene=SceneManager.GetActiveScene();Debug.Log("COVER FILL\n"+scene.path+": "+Fill(scene));EditorSceneManager.MarkSceneDirty(scene);}
  [MenuItem("Mayhem VR/Stages/Check Cover - 10 m Rule (Open Scene)")]
  static void CheckOpen(){var scene=SceneManager.GetActiveScene();var c=Context(scene);if(c==null){Debug.Log("Not a terrain stage.");return;}Debug.Log("COVER CHECK "+scene.path+": "+Check(c,out _));}
  /// <summary>Fills every terrain stage in Assets/Scenes that is not open; one report line per stage.</summary>
  public static List<string> FillClosedStages()
  {
   var lines=new List<string>();var open=new HashSet<string>();for(int i=0;i<SceneManager.sceneCount;i++)open.Add(SceneManager.GetSceneAt(i).path);
   foreach(var path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p))
   {
    if(open.Contains(path)){if(Context(SceneManager.GetSceneByPath(path))!=null)lines.Add(path+": open in the editor, skipped (use Mayhem VR > Stages > Crowd With Cover - 10 m Rule (Open Scene), then save)");continue;}
    var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
    try{if(Context(scene)!=null){lines.Add(path+": "+Fill(scene));EditorSceneManager.SaveScene(scene);}}
    finally{EditorSceneManager.CloseScene(scene,true);}
   }
   AssetDatabase.SaveAssets();return lines;
  }
  sealed class Ctx
  {
   public Scene Scene;public MayhemTerrainLayout Layout;public MayhemStage Stage;public Terrain Terrain;public int Kind;
   public List<Vector2> Lanes=new List<Vector2>(),Spawns=new List<Vector2>(),Hides=new List<Vector2>();
   public int N;public bool[,] CoverCell; // 1 m cover raster over -Half..Half
  }
  static Ctx Context(Scene scene)
  {
   if(!scene.IsValid()||!scene.isLoaded)return null;
   var layout=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemTerrainLayout>(false)).FirstOrDefault(l=>l.terrain!=null);if(layout==null)return null;
   var c=new Ctx{Scene=scene,Layout=layout,Terrain=layout.terrain,Stage=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(false)).FirstOrDefault()};
   string name=layout.layoutName??"";c.Kind=name.Contains("Construction")?3:name.Contains("Ravine")?1:name.Contains("Highland")?2:name.Contains("Forest")?4:0;
   if(layout.walkingRoutes!=null)foreach(var route in layout.walkingRoutes)if(route?.points!=null)for(int i=1;i<route.points.Length;i++)
   {var a=route.points[i-1];var b=route.points[i];if(a==null||b==null)continue;var pa=new Vector2(a.position.x,a.position.z);var pb=new Vector2(b.position.x,b.position.z);int steps=Mathf.CeilToInt(Vector2.Distance(pa,pb));for(int s=0;s<=steps;s++)c.Lanes.Add(Vector2.Lerp(pa,pb,s/(float)Mathf.Max(1,steps)));}
   foreach(var t in new[]{layout.spawnBlue,layout.spawnRed,c.Stage?.playerSpawn,c.Stage?.pvpSpawnA,c.Stage?.pvpSpawnB})if(t!=null)c.Spawns.Add(new Vector2(t.position.x,t.position.z));
   if(c.Stage?.hidingSpots!=null)foreach(var t in c.Stage.hidingSpots)if(t!=null)c.Hides.Add(new Vector2(t.position.x,t.position.z));
   return c;
  }
  static float Ground(Ctx c,float x,float z)=>c.Terrain.SampleHeight(new Vector3(x,0,z))+c.Terrain.transform.position.y;
  static bool Mine(Ctx c,Collider col)=>col!=null&&col.gameObject.scene==c.Scene&&!(col is TerrainCollider)&&!col.isTrigger&&col.enabled&&col.gameObject.activeInHierarchy;
  static bool IsCover(Ctx c,Collider col)
  {
   if(!Mine(c,col))return false;var b=col.bounds;
   return b.max.y-Ground(c,b.center.x,b.center.z)>=CoverHeight&&Mathf.Max(b.size.x,b.size.z)>=CoverWidth&&b.min.y-Ground(c,b.center.x,b.center.z)<1.0f;
  }
  // Marks the 1 m raster cells a cover collider stands on.
  static void Mark(Ctx c,Collider col)
  {
   var b=col.bounds;bool exact=!(col is MeshCollider mesh)||mesh.convex;
   int x0=Mathf.Max(0,Mathf.FloorToInt(b.min.x+Half)),x1=Mathf.Min(c.N-1,Mathf.CeilToInt(b.max.x+Half)),z0=Mathf.Max(0,Mathf.FloorToInt(b.min.z+Half)),z1=Mathf.Min(c.N-1,Mathf.CeilToInt(b.max.z+Half));
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
   {
    if(c.CoverCell[z,x])continue;var p=new Vector3(x-Half,Mathf.Clamp(Ground(c,x-Half,z-Half)+1,b.min.y,b.max.y),z-Half);
    if(!exact||(col.ClosestPoint(p)-p).sqrMagnitude<.6f)c.CoverCell[z,x]=true;
   }
  }
  static void BuildRaster(Ctx c)
  {
   c.N=Mathf.CeilToInt(Half*2)+1;c.CoverCell=new bool[c.N,c.N];Physics.SyncTransforms();
   foreach(var root in c.Scene.GetRootGameObjects())foreach(var col in root.GetComponentsInChildren<Collider>(false))if(IsCover(c,col))Mark(c,col);
  }
  // Distance from a point to the nearest cover cell, searched up to MaxGap + 1.5 m.
  static float Nearest(Ctx c,Vector2 p)
  {
   int cx=Mathf.RoundToInt(p.x+Half),cz=Mathf.RoundToInt(p.y+Half),r=Mathf.CeilToInt(MaxGap+1.5f);float best=float.MaxValue;
   for(int z=Mathf.Max(0,cz-r);z<=Mathf.Min(c.N-1,cz+r);z++)for(int x=Mathf.Max(0,cx-r);x<=Mathf.Min(c.N-1,cx+r);x++)
    if(c.CoverCell[z,x]){float d=(new Vector2(x-Half,z-Half)-p).sqrMagnitude;if(d<best)best=d;}
   return best==float.MaxValue?float.MaxValue:Mathf.Max(0,Mathf.Sqrt(best)-.5f);
  }
  // A spot a player can stand: on walkable terrain and not inside anything.
  static bool Standable(Ctx c,Vector2 p)
  {
   float nx=(p.x-c.Terrain.transform.position.x)/c.Terrain.terrainData.size.x,nz=(p.y-c.Terrain.transform.position.z)/c.Terrain.terrainData.size.z;
   if(nx<0||nz<0||nx>1||nz>1||c.Terrain.terrainData.GetSteepness(nx,nz)>48)return false;
   float g=Ground(c,p.x,p.y);
   foreach(var col in Physics.OverlapCapsule(new Vector3(p.x,g+.45f,p.y),new Vector3(p.x,g+1.5f,p.y),.3f,~0,QueryTriggerInteraction.Ignore))if(Mine(c,col))return false;
   return true;
  }
  static List<Vector2> Spots(Ctx c){var list=new List<Vector2>();for(float z=-Half+1;z<=Half-1;z+=Cell)for(float x=-Half+1;x<=Half-1;x+=Cell){var p=new Vector2(x,z);if(Standable(c,p))list.Add(p);}return list;}
  static string Check(Ctx c,out List<Vector2> uncovered)
  {
   BuildRaster(c);var spots=Spots(c);uncovered=new List<Vector2>();float worst=0;
   foreach(var p in spots){float d=Nearest(c,p);if(d>MaxGap)uncovered.Add(p);worst=Mathf.Max(worst,Mathf.Min(d,99));}
   return spots.Count+" standing spots on a 2 m grid, "+uncovered.Count+" more than 10 m from cover"+(uncovered.Count==0?" (verified: cover within 10 m everywhere)":" (worst "+(worst>=99?"over 11.5":worst.ToString("0.0"))+" m)");
  }
  static GameObject Prefab(string name)
  {
   foreach(var folder in new[]{"Assets/Countryside/","Assets/ConstructionKit/"}){var go=AssetDatabase.LoadAssetAtPath<GameObject>(folder+name+".prefab");if(go!=null)return go;}
   return null;
  }
  // Places a prefab and keeps it only if it leaves the lanes, spawns, hiding spots and a walkable gap clear.
  static GameObject TryPlace(Ctx c,Transform parent,string name,Vector2 p,float yaw,bool house,float edge=6)
  {
   var prefab=Prefab(name);if(prefab==null)return null;
   if(Mathf.Abs(p.x)>Half-edge||Mathf.Abs(p.y)>Half-edge)return null;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,c.Scene);go.transform.SetParent(parent,true);go.transform.SetPositionAndRotation(new Vector3(p.x,Ground(c,p.x,p.y)+.02f,p.y),Quaternion.Euler(0,yaw,0));
   Physics.SyncTransforms();
   var own=go.GetComponentsInChildren<Collider>(false).Where(col=>!col.isTrigger).ToArray();
   bool ok=own.Length>0;Bounds b=default;
   if(ok){b=own[0].bounds;foreach(var col in own)b.Encapsulate(col.bounds);}
   if(ok)
   {
    var min=new Vector2(b.min.x,b.min.z);var max=new Vector2(b.max.x,b.max.z);
    bool Near(Vector2 q,float m)=>q.x>min.x-m&&q.x<max.x+m&&q.y>min.y-m&&q.y<max.y+m;
    if(c.Lanes.Any(q=>Near(q,LaneClear+(house?2:0)))||c.Spawns.Any(q=>Near(q,SpawnClear+(house?4:0)))||c.Hides.Any(q=>Near(q,HideClear)))ok=false;
   }
   if(ok)
   {
    // The ground under it must not be too steep (houses get a flat pad later, cover tilts).
    float lo=float.MaxValue,hi=float.MinValue;for(int i=0;i<=4;i++)for(int j=0;j<=4;j++){float h=Ground(c,Mathf.Lerp(b.min.x,b.max.x,i/4f),Mathf.Lerp(b.min.z,b.max.z,j/4f));lo=Mathf.Min(lo,h);hi=Mathf.Max(hi,h);}
    if(hi-lo>(house?3.5f:Mathf.Max(1.5f,Mathf.Max(b.size.x,b.size.z)*.35f)))ok=false;
   }
   if(ok)
   {
    var centre=new Vector3(b.center.x,Mathf.Max(b.center.y,Ground(c,b.center.x,b.center.z)+1.5f),b.center.z);
    foreach(var col in Physics.OverlapBox(centre,new Vector3(b.extents.x+Walkway+(house?1.5f:0),Mathf.Max(b.extents.y,1.5f)+.5f,b.extents.z+Walkway+(house?1.5f:0)),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
     if(Mine(c,col)&&!col.transform.IsChildOf(go.transform)){ok=false;break;}
   }
   if(!ok){Object.DestroyImmediate(go);Physics.SyncTransforms();return null;}
   foreach(var col in own)if(IsCover(c,col))Mark(c,col);
   return go;
  }
  public static string Fill(Scene scene)
  {
   var c=Context(scene);if(c==null)return "not a terrain stage";
   string before=Check(c,out var uncovered);
   var holder=scene.GetRootGameObjects().FirstOrDefault(r=>r.name==Group);
   if(holder==null){holder=new GameObject(Group);SceneManager.MoveGameObjectToScene(holder,scene);}
   // A second run (the folder already has pieces) adds no houses, but tries harder: closer to the map edge, more
   // and wider candidate spots and more rounds, to close the gaps the first run left.
   bool again=holder.transform.childCount>0;float edge=again?2.5f:6;int tries=again?60:24,maxRounds=again?150:60;float reach=again?9:5.5f;
   var random=new System.Random(4242+c.Kind*97+holder.transform.childCount);
   // More houses first: spread out (25 m apart from other houses placed here), on ground that is not too steep.
   int houses=0;var houseSpots=new List<Vector2>();var names=Houses(c.Kind);
   for(int attempt=0;!again&&attempt<1500&&houses<14;attempt++)
   {
    var p=new Vector2((float)random.NextDouble()*(Half*2-30)-(Half-15),(float)random.NextDouble()*(Half*2-30)-(Half-15));
    if(houseSpots.Any(s=>Vector2.Distance(s,p)<25))continue;
    if(TryPlace(c,holder.transform,names[houses%names.Length],p,random.Next(4)*90,true)!=null){houseSpots.Add(p);houses++;}
   }
   // Then cover near the worst uncovered spot until every standing spot has cover within 10 m.
   int added=0,rounds=0;var spots=Spots(c);var given=new HashSet<Vector2>();
   while(rounds++<maxRounds)
   {
    var open=spots.Where(p=>!given.Contains(p)).Select(p=>(p,d:Nearest(c,p))).Where(x=>x.d>MaxGap).OrderByDescending(x=>x.d).ToList();
    if(open.Count==0)break;int placedThisRound=0;
    foreach(var (p,_) in open)
    {
     if(Nearest(c,p)<=MaxGap)continue;bool done=false;
     for(int t=0;t<tries&&!done;t++)
     {
      float angle=(float)random.NextDouble()*Mathf.PI*2,radius=t<4?(float)random.NextDouble()*2:2+(float)random.NextDouble()*reach;
      var q=p+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
      if(TryPlace(c,holder.transform,Cover(c.Kind,random),q,(float)random.NextDouble()*360,false,edge)!=null){added++;placedThisRound++;done=true;}
     }
     if(!done)given.Add(p); // nothing fits near it (a lane crossing, a spawn yard): reported below
    }
    if(placedThisRound==0)break;
   }
   // Forest stage: a few trees among the new cover for looks (trees are not counted as cover).
   if(c.Kind==4&&!again)for(int i=0;i<60;i++){var p=new Vector2((float)random.NextDouble()*(Half*2-20)-(Half-10),(float)random.NextDouble()*(Half*2-20)-(Half-10));TryPlace(c,holder.transform,random.Next(2)==0?"Oak_Tree":"Pine_Tree",p,random.Next(360),false);}
   string settle=MayhemPropGrounding.Settle(scene,false);
   string after=Check(c,out var still);
   return "before: "+before+"; added "+houses+" houses and "+added+" cover pieces; "+settle+" AFTER: "+after
    +(still.Count>0?" Uncovered spots (lane crossings or spawn yards where nothing may stand): "+string.Join(" ",still.Take(15).Select(p=>"("+p.x.ToString("0")+","+p.y.ToString("0")+")")):"");
  }
 }
}
