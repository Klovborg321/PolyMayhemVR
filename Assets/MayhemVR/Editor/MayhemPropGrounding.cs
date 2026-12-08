using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Settles scenery props so no part of their bottom floats: the ground is sampled under every corner, edge and
 /// the middle of each prop's real footprint (the lowest slice of its mesh, turned with the prop), and the prop is
 /// lowered until its base is at or just below the LOWEST ground under it. Sinking in is preferred to floating.
 /// On Unity Terrain, wide props on sloping ground (buildings, walls, fences, hedges, hay stacks) first get a flat
 /// pad cut and filled under their whole footprint, so they sink as little as possible. Stages without a Terrain
 /// use the large ground colliders under the prop instead. Props are only ever lowered, never raised; props
 /// standing on other objects or raised well above the ground on purpose are left alone. Every settled prop is
 /// checked again at the end and the report says how many still have any corner above the ground (should be 0).
 /// </summary>
 public static class MayhemPropGrounding
 {
  const float PadSide=3,PadSlope=.25f,MaxLift=6,MaxFootprint=80,GroundColliderSize=20,Sink=.04f;
  [MenuItem("Mayhem VR/Terrains/Settle Props On Ground (Open Scene)")]
  static void OpenScene(){var scene=SceneManager.GetActiveScene();Debug.Log("PROP GROUNDING\n"+scene.path+": "+Settle(scene));EditorSceneManager.MarkSceneDirty(scene);}
  [MenuItem("Mayhem VR/Terrains/Settle Props On Ground (All Stages)")]
  static void AllStages()
  {
   if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;string original=SceneManager.GetActiveScene().path;var lines=new List<string>();
   foreach(var path in StagePaths()){var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);lines.Add(path+": "+Settle(scene));EditorSceneManager.SaveScene(scene);}
   AssetDatabase.SaveAssets();if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original,OpenSceneMode.Single);
   Debug.Log("PROP GROUNDING\n"+string.Join("\n",lines));
  }
  static IEnumerable<string> StagePaths()=>AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>!p.Contains("lobby")).OrderBy(p=>p);
  /// <summary>
  /// Settles every stage in Assets/Scenes that is not open right now: each is opened additively, settled, saved
  /// and closed, so the scene being edited is not touched. Returns one report line per stage.
  /// </summary>
  public static List<string> SettleClosedStages()
  {
   var lines=new List<string>();var open=new HashSet<string>();for(int i=0;i<SceneManager.sceneCount;i++)open.Add(SceneManager.GetSceneAt(i).path);
   foreach(var path in StagePaths())
   {
    if(open.Contains(path)){lines.Add(path+": open in the editor, skipped (use Mayhem VR > Terrains > Settle Props On Ground (Open Scene), then save)");continue;}
    var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);undo=false;
    try{lines.Add(path+": "+Settle(scene));EditorSceneManager.SaveScene(scene);}
    finally{undo=true;EditorSceneManager.CloseScene(scene,true);}
   }
   AssetDatabase.SaveAssets();return lines;
  }
  sealed class Surface{public Terrain Terrain;public float[,] Heights;public bool[,] Locked;public bool Recorded;}
  sealed class Prop
  {
   public Transform T;public Quaternion Yaw;public Vector3 Origin;public Vector2 Min,Max;public float Base,Height;public Vector2[] Samples;
   public float Side=>Mathf.Max(Max.x-Min.x,Max.y-Min.y);
   public Vector2 World(float u,float v){var p=Origin+Yaw*new Vector3(u,0,v);return new Vector2(p.x,p.z);}
  }
  struct Under{public float Low,High,Mean;public int Missing,OnOther,Count;}
  static bool undo=true;static Terrain[] terrains;static Scene current;
  public static string Settle(Scene scene,bool recordUndo){bool old=undo;undo=recordUndo;try{return Settle(scene);}finally{undo=old;}}
  public static string Settle(Scene scene)
  {
   meshVerts.Clear();current=scene;terrains=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(false)).Where(t=>t.terrainData!=null).ToArray();
   var surfaces=terrains.ToDictionary(t=>t,t=>{int n=t.terrainData.heightmapResolution;return new Surface{Terrain=t,Heights=t.terrainData.GetHeights(0,0,n,n),Locked=new bool[n,n]};});
   var found=new List<Transform>();foreach(var root in scene.GetRootGameObjects())Collect(root.transform,found);
   Physics.SyncTransforms();
   var props=new List<Prop>();int raised=0,resting=0,offGround=0,flat=0;
   foreach(var t in found)
   {
    var p=Measure(t);if(p==null||p.Side>MaxFootprint){continue;}
    var u=Ground(p);
    if(u.Missing*4>u.Count){offGround++;continue;}
    if(u.OnOther*4>=u.Count){resting++;continue;}
    if(p.Base-u.High>MaxLift){raised++;continue;}
    if(terrains.Length==0&&p.Height<.3f&&p.Side>4){flat++;continue;} // floor plates and road pieces on mesh stages
    props.Add(p);
   }
   // Pads for wide props on sloping terrain: flat ground under the whole footprint at the average height.
   int padded=0;
   foreach(var p in props.OrderByDescending(p=>p.Side))
   {
    if(p.Side<PadSide)continue;var u=Ground(p);if(u.Missing>0||u.High-u.Low<=PadSlope)continue;
    var terrain=TerrainAt(p.World(0,0));if(terrain==null||p.Samples.Any(s=>TerrainAt(s)!=terrain))continue;
    Flatten(surfaces[terrain],p,u.Mean);padded++;
   }
   // Every prop goes down until its base is at or just below the lowest ground under its footprint.
   int lowered=0,already=0;
   foreach(var p in props)
   {
    var u=Ground(p);if(u.Missing*4>u.Count)continue;
    float target=u.Low-Sink;if(p.Base<=target+.01f){already++;continue;}
    Move(p,target-p.Base);lowered++;
   }
   // Check: no settled prop may have any sampled corner or edge above the ground.
   var floating=new List<string>();
   foreach(var p in props){var u=Ground(p);if(u.Count-u.Missing>0&&p.Base>u.Low+.02f)floating.Add(p.T.name);}
   foreach(var surface in surfaces.Values)if(surface.Recorded)EditorUtility.SetDirty(surface.Terrain.terrainData);
   return props.Count+" props checked"+(terrains.Length>0?" on terrain":" on mesh ground")+": "+lowered+" lowered, "+already+" already on or below the ground, "+padded+" flat pads made; left alone: "+resting+" standing on other objects, "+raised+" raised on purpose, "+offGround+" off the ground, "+flat+" flat floor pieces. "
    +(floating.Count==0?"Verified: every checked prop's bottom is on or below the ground.":"STILL FLOATING ("+floating.Count+"): "+string.Join(", ",floating.Take(12)));
  }
  static void Move(Prop p,float dy)
  {
   if(Mathf.Abs(dy)<.005f)return;
   if(undo)Undo.RecordObject(p.T,"Settle props on ground");p.T.position+=Vector3.up*dy;PrefabUtility.RecordPrefabInstancePropertyModifications(p.T);
   p.Base+=dy;p.Origin+=Vector3.up*dy;Physics.SyncTransforms();
  }
  static void Collect(Transform t,List<Transform> props)
  {
   if(!t.gameObject.activeInHierarchy||t.GetComponent<Terrain>()!=null)return;
   bool container=t.GetComponentInChildren<Terrain>(false)!=null;
   if(!container&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&t.GetComponentInChildren<Renderer>(false)!=null){props.Add(t);return;}
   if(!container&&t.GetComponent<Renderer>()!=null&&t.GetComponent<MeshFilter>()!=null){props.Add(t);return;}
   foreach(Transform child in t)Collect(child,props);
  }
  // The real footprint: the lowest slice of the prop's mesh, in the prop's own turned frame (a tree's trunk, a wall's whole length).
  static readonly List<Vector3> verts=new List<Vector3>();static readonly Dictionary<Mesh,Vector3[]> meshVerts=new Dictionary<Mesh,Vector3[]>();
  static Prop Measure(Transform t)
  {
   verts.Clear();
   foreach(var renderer in t.GetComponentsInChildren<Renderer>(false))
   {
    if(!renderer.enabled||renderer is ParticleSystemRenderer||renderer is LineRenderer||renderer is TrailRenderer)continue;
    Mesh mesh=renderer is SkinnedMeshRenderer skinned?skinned.sharedMesh:renderer.GetComponent<MeshFilter>()?.sharedMesh;if(mesh==null)continue;
    var m=renderer.transform.localToWorldMatrix;if(!meshVerts.TryGetValue(mesh,out var v))meshVerts[mesh]=v=mesh.vertices;
    if(v==null||v.Length==0){var b=mesh.bounds;for(int i=0;i<8;i++)verts.Add(m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));}
    else foreach(var x in v)verts.Add(m.MultiplyPoint3x4(x));
   }
   if(verts.Count==0)return null;
   float min=float.MaxValue,max=float.MinValue;foreach(var v in verts){min=Mathf.Min(min,v.y);max=Mathf.Max(max,v.y);}
   float height=max-min,slice=min+Mathf.Clamp(height*.15f,.15f,.6f);
   var p=new Prop{T=t,Yaw=Quaternion.Euler(0,t.eulerAngles.y,0),Origin=new Vector3(t.position.x,0,t.position.z),Base=min,Height=height,Min=new Vector2(float.MaxValue,float.MaxValue),Max=new Vector2(float.MinValue,float.MinValue)};
   var inverse=Quaternion.Inverse(p.Yaw);
   foreach(var v in verts)if(v.y<=slice){var l=inverse*(v-p.Origin);p.Min=Vector2.Min(p.Min,new Vector2(l.x,l.z));p.Max=Vector2.Max(p.Max,new Vector2(l.x,l.z));}
   // Corners, edges and inside of the footprint: about one sample per metre, at least 5 along each side.
   int nu=Mathf.Clamp(Mathf.CeilToInt(p.Max.x-p.Min.x)+1,5,24),nv=Mathf.Clamp(Mathf.CeilToInt(p.Max.y-p.Min.y)+1,5,24);
   var samples=new List<Vector2>();float inset=.04f;
   for(int i=0;i<nu;i++)for(int j=0;j<nv;j++)
   {
    float u=Mathf.Lerp(p.Min.x+inset,p.Max.x-inset,i/(nu-1f)),w=Mathf.Lerp(p.Min.y+inset,p.Max.y-inset,j/(nv-1f));
    samples.Add(p.World(u,w));
   }
   p.Samples=samples.ToArray();return p;
  }
  static Terrain TerrainAt(Vector2 point)
  {
   foreach(var terrain in terrains){var o=terrain.transform.position;var size=terrain.terrainData.size;float x=point.x-o.x,z=point.y-o.z;if(x>=0&&z>=0&&x<=size.x&&z<=size.z)return terrain;}
   return null;
  }
  static bool IsGround(Collider c)=>c is TerrainCollider||Mathf.Max(c.bounds.size.x,c.bounds.size.z)>=GroundColliderSize;
  // Ground under every sample, and whether something other than the ground holds the prop up there.
  static Under Ground(Prop p)
  {
   var u=new Under{Low=float.MaxValue,High=float.MinValue,Count=p.Samples.Length};float sum=0;
   foreach(var s in p.Samples)
   {
    float ground=float.NaN;var terrain=TerrainAt(s);
    var hits=Physics.RaycastAll(new Vector3(s.x,p.Base+30,s.y),Vector3.down,90,~0,QueryTriggerInteraction.Ignore);
    if(terrain!=null)ground=terrain.SampleHeight(new Vector3(s.x,0,s.y))+terrain.transform.position.y;
    else{float best=float.MinValue;foreach(var h in hits)if(h.collider.gameObject.scene==current&&!h.collider.transform.IsChildOf(p.T)&&IsGround(h.collider)&&h.point.y<=p.Base+1&&h.point.y>best)best=h.point.y;if(best>float.MinValue)ground=best;}
    if(float.IsNaN(ground)){u.Missing++;continue;}
    foreach(var h in hits)if(h.collider.gameObject.scene==current&&!h.collider.transform.IsChildOf(p.T)&&(terrain!=null?!(h.collider is TerrainCollider):!IsGround(h.collider))&&h.point.y>ground+.3f&&h.point.y<=p.Base+.3f){u.OnOther++;break;}
    u.Low=Mathf.Min(u.Low,ground);u.High=Mathf.Max(u.High,ground);sum+=ground;
   }
   int n=u.Count-u.Missing;u.Mean=n>0?sum/n:0;if(n==0){u.Low=u.High=0;}
   return u;
  }
  static float Smooth(float value){value=Mathf.Clamp01(value);return value*value*(3-2*value);}
  // A flat pad at the given height under the turned footprint (with a margin of over one heightmap cell so the
  // edges are flat too), blending back to the original ground over a skirt. Cells already flattened for an
  // earlier pad keep their height; the final lowering pass takes care of any prop sharing them.
  static void Flatten(Surface surface,Prop p,float height)
  {
   var data=surface.Terrain.terrainData;int n=data.heightmapResolution;var size=data.size;var origin=surface.Terrain.transform.position;
   if(!surface.Recorded){if(undo)Undo.RegisterCompleteObjectUndo(data,"Settle props on ground");surface.Recorded=true;}
   float cell=size.x/(n-1),margin=cell*1.5f+.25f,skirt=Mathf.Clamp(p.Side*.5f,3,8),value=Mathf.Clamp01((height-origin.y)/size.y);
   var inverse=Quaternion.Inverse(p.Yaw);float reach=p.Side+margin+skirt;var c=p.World((p.Min.x+p.Max.x)*.5f,(p.Min.y+p.Max.y)*.5f);
   int x0=Mathf.Max(0,Mathf.FloorToInt((c.x-reach-origin.x)/cell)),x1=Mathf.Min(n-1,Mathf.CeilToInt((c.x+reach-origin.x)/cell));
   int z0=Mathf.Max(0,Mathf.FloorToInt((c.y-reach-origin.z)/cell)),z1=Mathf.Min(n-1,Mathf.CeilToInt((c.y+reach-origin.z)/cell));
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
   {
    var l=inverse*(new Vector3(origin.x+x*cell,0,origin.z+z*size.z/(n-1))-p.Origin);
    float dx=Mathf.Max(0,Mathf.Max(p.Min.x-margin-l.x,l.x-p.Max.x-margin)),dz=Mathf.Max(0,Mathf.Max(p.Min.y-margin-l.z,l.z-p.Max.y-margin)),d=Mathf.Sqrt(dx*dx+dz*dz);
    if(d>skirt||surface.Locked[z,x])continue;bool inside=d<=0;
    surface.Heights[z,x]=inside?value:Mathf.Lerp(value,surface.Heights[z,x],Smooth(d/skirt));if(inside)surface.Locked[z,x]=true;
   }
   data.SetHeights(0,0,surface.Heights);Physics.SyncTransforms();
  }
 }
}
