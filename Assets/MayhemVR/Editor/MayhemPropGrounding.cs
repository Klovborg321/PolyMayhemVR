using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Settles scenery props onto the terrain after it has been sculpted or graded. Props were placed at the terrain
 /// height under their centre, so on slopes part of them hangs in the air, and later grading left some floating.
 /// Large props (buildings, long walls) get a flat pad dug or filled under their footprint with a soft edge;
 /// small props drop to the lowest ground under them so no side floats. Props resting on other objects, or raised
 /// well above the ground on purpose, are left alone. Everything can be undone with Edit > Undo.
 /// </summary>
 public static class MayhemPropGrounding
 {
  const float PadSize=8,SlopedPadSize=3.5f,SlopeForPad=.35f,MaxLift=6,Skirt=6,MaxFootprint=60;
  [MenuItem("Mayhem VR/Terrains/Settle Props On Ground (Open Scene)")]
  static void OpenScene(){var scene=SceneManager.GetActiveScene();Debug.Log(Settle(scene));EditorSceneManager.MarkSceneDirty(scene);}
  [MenuItem("Mayhem VR/Terrains/Settle Props On Ground (All Terrain Stages)")]
  static void AllStages()
  {
   if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;string original=SceneManager.GetActiveScene().path;var lines=new List<string>();
   foreach(var path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p))
   {
    var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);if(Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Length==0)continue;
    lines.Add(path+": "+Settle(scene));EditorSceneManager.SaveScene(scene);
   }
   AssetDatabase.SaveAssets();if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original,OpenSceneMode.Single);
   Debug.Log("PROP GROUNDING\n"+(lines.Count==0?"No scene in Assets/Scenes has a terrain.":string.Join("\n",lines)));
  }
  /// <summary>
  /// Settles every terrain stage in Assets/Scenes that is not open right now: each is opened additively, settled,
  /// saved and closed, so the scene being edited is not touched. Returns one report line per stage.
  /// </summary>
  public static List<string> SettleClosedStages()
  {
   var lines=new List<string>();var open=new HashSet<string>();for(int i=0;i<SceneManager.sceneCount;i++)open.Add(SceneManager.GetSceneAt(i).path);
   foreach(var path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p))
   {
    if(open.Contains(path)){lines.Add(path+": open in the editor, skipped (use Settle Props On Ground (Open Scene))");continue;}
    var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);undo=false;
    try{if(scene.GetRootGameObjects().Any(r=>r.GetComponentInChildren<Terrain>(false)!=null)){lines.Add(path+": "+Settle(scene));EditorSceneManager.SaveScene(scene);}}
    finally{undo=true;EditorSceneManager.CloseScene(scene,true);}
   }
   AssetDatabase.SaveAssets();return lines;
  }
  sealed class Surface{public Terrain Terrain;public float[,] Heights;public bool[,] Locked;public bool Recorded;}
  static bool undo=true;
  public static string Settle(Scene scene,bool recordUndo){bool old=undo;undo=recordUndo;try{return Settle(scene);}finally{undo=old;}}
  public static string Settle(Scene scene)
  {
   var terrains=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(false)).Where(t=>t.terrainData!=null).ToArray();
   if(terrains.Length==0)return "no terrain, nothing to do";
   var surfaces=terrains.ToDictionary(t=>t,t=>{int n=t.terrainData.heightmapResolution;return new Surface{Terrain=t,Heights=t.terrainData.GetHeights(0,0,n,n),Locked=new bool[n,n]};});
   var props=new List<Transform>();foreach(var root in scene.GetRootGameObjects())Collect(root.transform,props);
   Physics.SyncTransforms();
   // Pads first (they reshape the ground), then the small props on the final ground.
   var measured=props.Select(t=>(t,bounds:RenderBounds(t))).Where(p=>p.bounds.size!=Vector3.zero&&Mathf.Max(p.bounds.size.x,p.bounds.size.z)<=MaxFootprint).ToList();
   int padded=0,dropped=0,skipped=0;
   foreach(bool pads in new[]{true,false})
    foreach(var (t,start) in measured)
    {
     var bounds=RenderBounds(t);var terrain=TerrainAt(terrains,bounds.center);if(terrain==null){if(pads)skipped++;continue;}
     Heights(terrain,bounds,out float low,out float high,out float centre);
     float footprint=Mathf.Max(bounds.size.x,bounds.size.z);bool pad=footprint>=PadSize||(footprint>=SlopedPadSize&&high-low>SlopeForPad);
     if(pad!=pads)continue;
     float pivot=t.position.y,bottom=Mathf.Abs(bounds.min.y-pivot)<.6f?pivot:bounds.min.y;
     if(bottom-high>MaxLift||bottom<low-bounds.size.y*.5f||RestsOnOther(t,bounds,bottom,centre,scene)){skipped++;continue;}
     float target;
     if(pad){target=centre;Flatten(surfaces[terrain],bounds,target);padded++;}
     else{target=low-.03f;dropped++;}
     float dy=target-bottom;if(Mathf.Abs(dy)<.02f)continue;
     if(undo)Undo.RecordObject(t,"Settle props on ground");t.position+=Vector3.up*dy;PrefabUtility.RecordPrefabInstancePropertyModifications(t);Physics.SyncTransforms();
    }
   foreach(var surface in surfaces.Values)if(surface.Recorded){EditorUtility.SetDirty(surface.Terrain.terrainData);}
   return padded+" props on flattened pads, "+dropped+" small props dropped to the ground, "+skipped+" left alone (resting on something, raised on purpose or off the terrain)";
  }
  static void Collect(Transform t,List<Transform> props)
  {
   if(!t.gameObject.activeInHierarchy||t.GetComponent<Terrain>()!=null)return;
   bool container=t.GetComponentInChildren<Terrain>(false)!=null;
   if(!container&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&t.GetComponentInChildren<Renderer>(false)!=null){props.Add(t);return;}
   if(!container&&t.GetComponent<Renderer>()!=null&&t.GetComponent<MeshFilter>()!=null){props.Add(t);return;}
   foreach(Transform child in t)Collect(child,props);
  }
  static Bounds RenderBounds(Transform t)
  {
   bool any=false;var bounds=new Bounds(t.position,Vector3.zero);
   foreach(var renderer in t.GetComponentsInChildren<Renderer>(false))
   {
    if(!renderer.enabled||renderer is ParticleSystemRenderer||renderer is LineRenderer||renderer is TrailRenderer)continue;
    if(!any){bounds=renderer.bounds;any=true;}else bounds.Encapsulate(renderer.bounds);
   }
   return bounds;
  }
  static Terrain TerrainAt(Terrain[] terrains,Vector3 point)
  {
   foreach(var terrain in terrains){var local=point-terrain.transform.position;var size=terrain.terrainData.size;if(local.x>=0&&local.z>=0&&local.x<=size.x&&local.z<=size.z)return terrain;}
   return null;
  }
  static float Ground(Terrain terrain,float x,float z)=>terrain.SampleHeight(new Vector3(x,0,z))+terrain.transform.position.y;
  static void Heights(Terrain terrain,Bounds bounds,out float low,out float high,out float centre)
  {
   low=float.MaxValue;high=float.MinValue;centre=Ground(terrain,bounds.center.x,bounds.center.z);
   for(int i=0;i<5;i++)for(int j=0;j<5;j++)
   {
    float x=Mathf.Lerp(bounds.min.x,bounds.max.x,.1f+.2f*i),z=Mathf.Lerp(bounds.min.z,bounds.max.z,.1f+.2f*j),h=Ground(terrain,x,z);
    low=Mathf.Min(low,h);high=Mathf.Max(high,h);
   }
  }
  // Something other than the terrain directly under the prop and at its base (a container, a platform): leave it.
  static bool RestsOnOther(Transform t,Bounds bounds,float bottom,float ground,Scene scene)
  {
   if(bottom-ground<.3f)return false;
   foreach(var hit in Physics.RaycastAll(new Vector3(bounds.center.x,bottom+.5f,bounds.center.z),Vector3.down,bottom-ground+.5f,~0,QueryTriggerInteraction.Ignore))
    if(hit.collider.gameObject.scene==scene&&!(hit.collider is TerrainCollider)&&!hit.collider.transform.IsChildOf(t)&&hit.point.y>ground+.3f)return true;
   return false;
  }
  static float Smooth(float value){value=Mathf.Clamp01(value);return value*value*(3-2*value);}
  // A flat pad at the given height under the footprint, blending back to the original ground over the skirt.
  // Cells already flattened for an earlier pad keep their height.
  static void Flatten(Surface surface,Bounds bounds,float height)
  {
   var data=surface.Terrain.terrainData;int n=data.heightmapResolution;var size=data.size;var origin=surface.Terrain.transform.position;
   if(!surface.Recorded){if(undo)Undo.RegisterCompleteObjectUndo(data,"Settle props on ground");surface.Recorded=true;}
   float value=Mathf.Clamp01((height-origin.y)/size.y),hx=bounds.extents.x+.5f,hz=bounds.extents.z+.5f;
   for(int z=0;z<n;z++)for(int x=0;x<n;x++)
   {
    float wx=origin.x+x*size.x/(n-1),wz=origin.z+z*size.z/(n-1);
    float dx=Mathf.Max(0,Mathf.Abs(wx-bounds.center.x)-hx),dz=Mathf.Max(0,Mathf.Abs(wz-bounds.center.z)-hz),d=Mathf.Sqrt(dx*dx+dz*dz);
    if(d>Skirt)continue;bool inside=d<=0;if(surface.Locked[z,x]&&!inside)continue;
    surface.Heights[z,x]=inside?value:Mathf.Lerp(value,surface.Heights[z,x],Smooth(d/Skirt));if(inside)surface.Locked[z,x]=true;
   }
   data.SetHeights(0,0,surface.Heights);Physics.SyncTransforms();
  }
 }
}
