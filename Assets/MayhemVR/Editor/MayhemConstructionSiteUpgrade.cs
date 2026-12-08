using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Construction Site upgrade: repaints the plain teal/orange containers with the colour, window and graffiti
 /// variants of the construction kit, and adds container forts on free ground away from the walking lanes, the
 /// convoy road and the spawns. Safe to run again: repainting only touches the original plain containers, and the
 /// forts are added once (they live under "Container forts - generated").
 /// </summary>
 public static class MayhemConstructionSiteUpgrade
 {
  const string FortGroup="Container forts - generated";
  static readonly string[] Forts={"Container_Fort_Courtyard_1","Container_Fort_Tower_1","Container_Fort_Courtyard_2","Container_Fort_Tower_2"};
  [MenuItem("Mayhem VR/Stages/Construction Site: Paint Containers And Add Forts (Open Scene)")]
  static void OpenScene(){var scene=SceneManager.GetActiveScene();Debug.Log(Upgrade(scene));EditorSceneManager.MarkSceneDirty(scene);}
  static MayhemTerrainLayout Layout(Scene scene)=>scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemTerrainLayout>(false)).FirstOrDefault(l=>(l.layoutName??"").Contains("Construction"));
  /// <summary>Upgrades every construction-site stage in Assets/Scenes that is not open, then settles its props.</summary>
  public static List<string> UpgradeClosedSites(bool settle=true)
  {
   var lines=new List<string>();var open=new HashSet<string>();for(int i=0;i<SceneManager.sceneCount;i++)open.Add(SceneManager.GetSceneAt(i).path);
   foreach(var path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p))
   {
    if(open.Contains(path)){var loaded=SceneManager.GetSceneByPath(path);if(Layout(loaded)!=null)lines.Add(path+": open in the editor, skipped (use Mayhem VR > Stages > Construction Site: Paint Containers And Add Forts)");continue;}
    var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
    try{if(Layout(scene)!=null){lines.Add(path+": "+Upgrade(scene)+(settle?"; "+MayhemPropGrounding.Settle(scene,false):""));EditorSceneManager.SaveScene(scene);}}
    finally{EditorSceneManager.CloseScene(scene,true);}
   }
   AssetDatabase.SaveAssets();return lines;
  }
  public static string Upgrade(Scene scene)
  {
   var layout=Layout(scene);if(layout==null)return "not a construction site";
   var random=new System.Random(909);int repainted=0;var names=MayhemConstructionKitBuilder.PaintNames;
   var instances=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).ToList();
   foreach(var t in instances)
   {
    if(t==null)continue;var source=PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);if(source==null)continue;
    string paint=names[random.Next(names.Length)],replacement=null;
    if(source.name=="Container_Long_Through")replacement=random.NextDouble()<.35?"Container_Long_Window_"+paint:"Container_Long_"+paint;
    else if(source.name=="Container_Short_Through")replacement="Container_Short_"+paint;
    else if(source.name=="Container_Stack_2_Climbable")replacement="Container_Stack_2_Climbable_Mixed_"+(1+random.Next(4));
    if(replacement==null)continue;var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(MayhemConstructionKitBuilder.Kit+replacement+".prefab");if(prefab==null)continue;
    var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);go.transform.SetParent(t.parent,false);go.transform.SetLocalPositionAndRotation(t.localPosition,t.localRotation);go.transform.localScale=t.localScale;go.transform.SetSiblingIndex(t.GetSiblingIndex());go.name=replacement;
    Object.DestroyImmediate(t.gameObject);repainted++;
   }
   int placed=0;
   if(!scene.GetRootGameObjects().Any(r=>r.name==FortGroup))
   {
    var holder=new GameObject(FortGroup);SceneManager.MoveGameObjectToScene(holder,scene);Physics.SyncTransforms();var spots=new List<Vector2>();
    for(int attempt=0;attempt<4000&&placed<Forts.Length;attempt++)
    {
     var p=new Vector2((float)random.NextDouble()*150-75,(float)random.NextDouble()*160-80);
     if(!Clear(layout,p)||spots.Any(s=>Vector2.Distance(s,p)<30))continue;
     float ground=layout.terrain.SampleHeight(new Vector3(p.x,0,p.y))+layout.terrain.transform.position.y;
     bool blocked=false;foreach(var c in Physics.OverlapBox(new Vector3(p.x,ground+4.6f,p.y),new Vector3(12,4.2f,12),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))if(c.gameObject.scene==scene&&!(c is TerrainCollider)){blocked=true;break;}
     if(blocked)continue;
     var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(MayhemConstructionKitBuilder.Kit+Forts[placed]+".prefab");if(prefab==null)break;
     var fort=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);fort.transform.SetParent(holder.transform,false);fort.transform.SetPositionAndRotation(new Vector3(p.x,ground+.02f,p.y),Quaternion.Euler(0,random.Next(4)*90,0));
     spots.Add(p);placed++;Physics.SyncTransforms();
    }
   }
   return repainted+" containers repainted, "+placed+" forts added";
  }
  static float Distance(Vector2 p,Transform[] path)
  {
   float best=float.MaxValue;if(path==null)return best;
   for(int i=1;i<path.Length;i++){if(path[i-1]==null||path[i]==null)continue;var a=new Vector2(path[i-1].position.x,path[i-1].position.z);var b=new Vector2(path[i].position.x,path[i].position.z);var d=b-a;float t=d.sqrMagnitude>.001f?Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude):0;best=Mathf.Min(best,Vector2.Distance(p,a+d*t));}
   return best;
  }
  // Away from the convoy road, the walking lanes and both spawn yards.
  static bool Clear(MayhemTerrainLayout l,Vector2 p)
  {
   if(Distance(p,l.convoyRoute)<16)return false;
   if(l.walkingRoutes!=null)foreach(var route in l.walkingRoutes)if(route!=null&&Distance(p,route.points)<12)return false;
   foreach(var spawn in new[]{l.spawnBlue,l.spawnRed})if(spawn!=null&&Vector2.Distance(p,new Vector2(spawn.position.x,spawn.position.z))<32)return false;
   return true;
  }
 }
}
