using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Map review helper: player-height pictures of a stage (spawns, centre, four sides, a race track's road, plus a
 /// high overview) in one sheet, and a short report (renderers, materials, prefab kinds, bare 10 m cells, floating
 /// props). Run through the Library/MayhemVR.racemaps command file: "review 07 before" or "review all before".
 /// </summary>
 public static class MayhemMapReview
 {
  static string Lib(string f)=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Library",f);
  public static IEnumerable<string> Stages()=>EditorBuildSettings.scenes.Select(s=>s.path).Where(p=>p.StartsWith("Assets/Scenes/Stage_"));
  public static string Resolve(string key){var all=Stages().ToList();return all.FirstOrDefault(p=>Path.GetFileNameWithoutExtension(p).StartsWith("Stage_"+key))??all.FirstOrDefault(p=>p.Contains(key));}
  public static string Run(string[] args)
  {
   if(args.Length>0&&args[0]=="fix")return Fix(Resolve(args[1]),args.Length>2&&args[2]=="dry",args.Skip(3).ToArray());
   if(args.Length>0&&args[0]=="nudge")return With(Resolve(args[1]),true,scene=>{var sb=new StringBuilder();var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(x=>PrefabUtility.IsOutermostPrefabInstanceRoot(x.gameObject)).ToList();
    // entries "Name@x,z@dy": the placed prefab with that name nearest to x,z (within 4 m) moves up by dy
    foreach(var e in args.Skip(2)){var p=e.Split('@');var xz=p[1].Split(',');var at=new Vector2(float.Parse(xz[0],System.Globalization.CultureInfo.InvariantCulture),float.Parse(xz[1],System.Globalization.CultureInfo.InvariantCulture));
     var t=all.Where(x=>x.name.Trim()==p[0].Replace('_',' ').Trim()||x.name.Trim()==p[0].Trim()).OrderBy(x=>Vector2.Distance(new Vector2(x.position.x,x.position.z),at)).FirstOrDefault();
     if(t==null||Vector2.Distance(new Vector2(t.position.x,t.position.z),at)>4){sb.AppendLine("  not found "+e);continue;}
     t.position+=Vector3.up*float.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture);sb.AppendLine("  moved "+t.name+" to "+t.position.ToString("F2"));}
    return sb.ToString();});
   if(args.Length>0&&args[0]=="ground")return With(Resolve(args[1]),false,scene=>{var sb=new StringBuilder();foreach(var e in args.Skip(2)){var xz=e.Split(',');var at=new Vector3(float.Parse(xz[0]),500,float.Parse(xz[1]));
    if(Physics.Raycast(at,Vector3.down,out var h,1000,~0,QueryTriggerInteraction.Ignore)){var r=h.collider.GetComponent<Renderer>();sb.AppendLine(e+": "+h.collider.name+" y "+h.point.y.ToString("F2")+" mat "+(r!=null&&r.sharedMaterial!=null?r.sharedMaterial.name:"-"));}else sb.AppendLine(e+": nothing");}return sb.ToString();});
   if(args.Length>0&&args[0]=="dress")return Dress(Resolve(args[1]),args[2]=="dry",args[3],float.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),args.Skip(5).ToArray());
   if(args.Length>0&&args[0]=="cover")return With(Resolve(args[1]),false,scene=>Cover(scene));
   if(args.Length>0&&args[0]=="mounds")return With(Resolve(args[1]),true,scene=>{
    // Grave mounds lie flat on the ground (only the grave's turn, not its lean), sunk 2 cm, so neither end floats.
    var field=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t=>t.name=="Gravestone field");if(field==null)return "no field";
    var mine=new HashSet<Collider>(field.GetComponentsInChildren<Collider>());int n=0;float worst=0;
    foreach(var m in field.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Grave mound"))
    {
     var g=m.parent;m.rotation=Quaternion.Euler(0,g.eulerAngles.y,0);float low=float.MaxValue;var c=m.position;var half=new Vector3(m.lossyScale.x*.5f,0,m.lossyScale.z*.5f);
     foreach(var o in new[]{Vector3.zero,new Vector3(half.x,0,half.z),new Vector3(-half.x,0,half.z),new Vector3(half.x,0,-half.z),new Vector3(-half.x,0,-half.z)})
     {var w=c+m.rotation*o;float top=float.MinValue;foreach(var h in Physics.RaycastAll(w+Vector3.up*10,Vector3.down,30,~0,QueryTriggerInteraction.Ignore))if(!mine.Contains(h.collider))top=Mathf.Max(top,h.point.y);if(top>float.MinValue)low=Mathf.Min(low,top);}
     if(low==float.MaxValue)continue;float before=m.position.y-m.lossyScale.y*.5f;worst=Mathf.Max(worst,Mathf.Abs(before-low));
     m.position=new Vector3(c.x,low-.02f+m.lossyScale.y*.5f,c.z);n++;
    }
    return n+" mounds laid flat; the largest move was "+worst.ToString("F2")+" m";});
   if(args.Length>0&&args[0]=="fillcover")return FillCover(Resolve(args[1]),args[2]=="dry",float.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),args.Skip(4).ToArray());
   if(args.Length>0&&args[0]=="drop")return With(Resolve(args[1]),true,scene=>{var n=string.Join(" ",args.Skip(2));var g=scene.GetRootGameObjects().FirstOrDefault(r=>r.name==n);if(g==null)return "no "+n;int c=g.transform.childCount;UnityEngine.Object.DestroyImmediate(g);return "removed "+n+" ("+c+" props)";});
   if(args.Length>0&&args[0]=="prune")return With(Resolve(args[1]),args[2]=="go",scene=>{
    // Removes props of a generated group that stand on sloping or ledge ground (same test as fillcover's Flat).
    var n=string.Join(" ",args.Skip(3));var g=scene.GetRootGameObjects().FirstOrDefault(r=>r.name==n);if(g==null)return "no "+n;var sb=new StringBuilder();
    var kids=g.transform.Cast<Transform>().ToList();foreach(var t in kids){var own=new HashSet<Collider>(t.GetComponentsInChildren<Collider>());foreach(var c in own)c.enabled=false;}Physics.SyncTransforms();
    foreach(var t in kids){var p=t.position;bool bad=false;for(int k=0;k<8&&!bad;k++){var d=Quaternion.Euler(0,k*45,0)*Vector3.forward*3.5f;if(!Physics.Raycast(p+d+Vector3.up*30,Vector3.down,out var h,60,~0,QueryTriggerInteraction.Ignore)||Mathf.Abs(h.point.y-p.y)>.4f)bad=true;}
     if(bad){sb.AppendLine("  remove "+t.name+" @"+p.ToString("F0"));if(args[2]=="go")UnityEngine.Object.DestroyImmediate(t.gameObject);}}
    foreach(var t in g.transform.Cast<Transform>())foreach(var c in t.GetComponentsInChildren<Collider>())c.enabled=true;
    return sb.ToString();});
   if(args.Length>0&&args[0]=="lights"){var sbl=new StringBuilder();bool off=args.Length>2&&args[2]=="off";foreach(var lp in args[1]=="all"?Stages().ToList():new List<string>{Resolve(args[1])})sbl.AppendLine(With(lp,off,scene=>{
    // Point and spot lights; "off" turns shadows off on those that cast them (decorative lamps, candles, pumpkins).
    var ls=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Where(l=>l.type==LightType.Point||l.type==LightType.Spot).ToList();
    var shadow=ls.Where(l=>l.shadows!=LightShadows.None).ToList();
    var by=shadow.GroupBy(l=>{var r=PrefabUtility.GetOutermostPrefabInstanceRoot(l.gameObject);return r!=null?r.name.Trim():l.name;}).Select(g=>g.Key+" x"+g.Count());
    // Props added as cover (the "Extra cover - ..." groups) keep their glow but bring no extra real-time lights.
    int added=0;if(off)foreach(var l in ls.Where(l=>l.enabled&&l.transform.root.name.StartsWith("Extra cover"))){Undo.RecordObject(l,"light off");l.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(l);added++;}
    if(off)foreach(var l in shadow){Undo.RecordObject(l,"shadows off");l.shadows=LightShadows.None;PrefabUtility.RecordPrefabInstancePropertyModifications(l);}
    return Path.GetFileNameWithoutExtension(lp)+": point/spot "+ls.Count+" (enabled "+ls.Count(l=>l.isActiveAndEnabled)+"), casting shadows "+shadow.Count+(off&&shadow.Count>0?" -> turned off":"")+(added>0?"; lights switched off on "+added+" added cover props":"")+(shadow.Count>0?" ["+string.Join(", ",by)+"]":"");}));return sbl.ToString();}
   if(args.Length>0&&args[0]=="look")return Look(Resolve(args[1]),args.Skip(2).ToArray());
   string key=args.Length>0?args[0]:"all",tag=args.Length>1?args[1]:"now";var sb=new StringBuilder();
   var paths=key=="all"?Stages().ToList():new List<string>{Resolve(key)};
   foreach(var path in paths){if(path==null){sb.AppendLine("no stage "+key);continue;}try{sb.AppendLine(Review(path,tag));}catch(Exception e){sb.AppendLine(path+" FAILED "+e.Message);}}
   return sb.ToString();
  }
  static bool IsOpen(string path){for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).path==path)return true;return false;}
  /// <summary>Opens the stage additively (or uses it if already open), runs the action and closes it again.</summary>
  public static T With<T>(string path,bool save,Func<Scene,T> action)
  {
   bool open=IsOpen(path);var scene=open?SceneManager.GetSceneByPath(path):EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
   var previous=SceneManager.GetActiveScene();
   // Render as the Quest does (Android uses quality level 0, "Mobile": no point/spot light shadows), which also keeps
   // the PC asset's "too many additional punctual light shadows" warnings out of the Console.
   int quality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(0,false);
   try{using var hide=new MayhemRaceTrackBuilder.OnlyScene(path);SceneManager.SetActiveScene(scene);Physics.SyncTransforms();var r=action(scene);if(save){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}return r;}
   finally{QualitySettings.SetQualityLevel(quality,false);if(previous.IsValid()&&previous!=scene)SceneManager.SetActiveScene(previous);if(!open)EditorSceneManager.CloseScene(scene,true);}
  }
  static string Review(string path,string tag)=>With(path,false,scene=>
  {
   string name=Path.GetFileNameWithoutExtension(path);
   var roots=scene.GetRootGameObjects();var stage=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   var track=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemRaceTrack>(true)).FirstOrDefault();
   var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<Renderer>(false)).Where(r=>r.enabled&&!(r is ParticleSystemRenderer)).ToList();
   var area=PlayArea(stage,renderers);
   // ---- camera spots: (position, look-at)
   var spots=new List<(Vector3 eye,Vector3 at,string label)>();
   if(track!=null&&track.Valid)
   {
    for(int k=0;k<8;k++){int i=track.Wrap(k*track.Count/8);var p=track.Point(i);spots.Add((p+Vector3.up*1.6f-track.Forward(i)*4,track.Point(i+6)+Vector3.up*1.2f,"road "+k));}
   }
   else
   {
    void Add(Transform t,string label){if(t==null)return;var p=Ground(t.position);var f=Vector3.ProjectOnPlane(t.forward,Vector3.up);if(f.sqrMagnitude<.01f)f=(area.center-p).normalized;f.y=0;spots.Add((p+Vector3.up*1.7f,p+Vector3.up*1.5f+f.normalized*20,label));}
    Add(stage?.playerSpawn,"spawn");Add(stage?.pvpSpawnA,"blue");Add(stage?.pvpSpawnB,"red");
    var c=Ground(stage!=null&&stage.battleCenter!=null?stage.battleCenter.position:area.center);
    for(int k=0;spots.Count<8&&k<8;k++)
    {
     float a=k*Mathf.PI/4+.4f;var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
     var p=Ground(new Vector3(area.center.x+dir.x*area.extents.x*.55f,area.max.y+50,area.center.z+dir.z*area.extents.z*.55f));
     spots.Add((p+Vector3.up*1.7f,c+Vector3.up*1.5f,"side "+k));
    }
   }
   const int w=640,h=360,cols=3,rows=3;var sheet=new Texture2D(w*cols,h*rows,TextureFormat.RGB24,false);
   var go=new GameObject("Review camera");SceneManager.MoveGameObjectToScene(go,scene);var cam=go.AddComponent<Camera>();cam.scene=scene;cam.fieldOfView=80;cam.nearClipPlane=.1f;cam.farClipPlane=2500;
   var source=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).FirstOrDefault(x=>x!=cam);
   if(source!=null){cam.clearFlags=source.clearFlags;cam.backgroundColor=source.backgroundColor;}else cam.clearFlags=CameraClearFlags.Skybox;
   var rt=new RenderTexture(w,h,24);cam.targetTexture=rt;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);DynamicGI.UpdateEnvironment();
   for(int k=0;k<rows*cols;k++)
   {
    if(k<spots.Count&&k<rows*cols-1){cam.fieldOfView=80;go.transform.position=spots[k].eye;go.transform.rotation=Quaternion.LookRotation(spots[k].at-spots[k].eye);}
    else{cam.fieldOfView=55;float size=Mathf.Max(area.size.x,area.size.z);go.transform.position=area.center+new Vector3(0,size*.7f,-size*.85f);go.transform.rotation=Quaternion.LookRotation(area.center-go.transform.position);}
    var request=new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=rt};
    if(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam,request))UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,request);else cam.Render();
    RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();RenderTexture.active=null;sheet.SetPixels((k%cols)*w,(rows-1-k/cols)*h,w,h,tex.GetPixels());
   }
   sheet.Apply();File.WriteAllBytes(Lib("review_"+name+"_"+tag+".jpg"),sheet.EncodeToJPG(82));UnityEngine.Object.DestroyImmediate(go);rt.Release();
   // ---- report
   var materials=new HashSet<Material>();foreach(var r in renderers)foreach(var m in r.sharedMaterials)if(m!=null)materials.Add(m);
   var kinds=new Dictionary<string,int>();foreach(var r in roots.SelectMany(x=>x.GetComponentsInChildren<Transform>(false)))if(PrefabUtility.IsOutermostPrefabInstanceRoot(r.gameObject)){var s=PrefabUtility.GetCorrespondingObjectFromSource(r.gameObject);var n=s!=null?s.name:r.name;kinds[n]=kinds.TryGetValue(n,out int c)?c+1:1;}
   // Bare cells: 10 m squares in the play area with nothing taller than 0.6 m standing in them.
   int cells=0,bare=0;var bareList=new List<string>();
   var tall=renderers.Where(r=>r.bounds.size.y>.6f&&r.bounds.size.x<60&&r.bounds.size.z<60).Select(r=>r.bounds).ToList();
   for(float x=area.min.x+5;x<area.max.x;x+=10)for(float z=area.min.z+5;z<area.max.z;z+=10)
   {
    cells++;var cell=new Bounds(new Vector3(x,area.center.y,z),new Vector3(10,area.size.y+400,10));
    if(!tall.Any(b=>b.Intersects(cell))){bare++;if(bareList.Count<30)bareList.Add("("+x.ToString("F0")+","+z.ToString("F0")+")");}
   }
   // Grid (battle maps only): '#' cover, '.' open ground, '~' water/void, 'S' spawn; north is up.
   var grid=new StringBuilder();
   if(cells<=900)
   {
    var spawnPts=new List<Vector3>();if(stage!=null)foreach(var f in new[]{"playerSpawn","pvpSpawnA","pvpSpawnB"}){var fi=stage.GetType().GetField(f);if(fi?.GetValue(stage) is Transform st&&st!=null)spawnPts.Add(st.position);}
    for(float z=area.max.z-5;z>area.min.z;z-=10){grid.Append("   ");for(float x=area.min.x+5;x<area.max.x;x+=10)
    {
     var cell=new Bounds(new Vector3(x,area.center.y,z),new Vector3(10,area.size.y+400,10));char ch;
     if(spawnPts.Any(sp=>Mathf.Abs(sp.x-x)<5&&Mathf.Abs(sp.z-z)<5))ch='S';
     else if(tall.Any(b=>b.Intersects(cell)))ch='#';
     else ch=Physics.Raycast(new Vector3(x,area.max.y+300,z),Vector3.down,out var gh,1200,~0,QueryTriggerInteraction.Ignore)&&gh.collider.gameObject.scene==scene&&!gh.collider.name.ToLowerInvariant().Contains("water")?'.':'~';
     grid.Append(ch);
    }grid.AppendLine(" z="+z.ToString("F0"));}
    grid.AppendLine("   x from "+(area.min.x+5).ToString("F0")+" step 10");
   }
   int tris=0;foreach(var r in renderers){var mf=r.GetComponent<MeshFilter>();if(mf!=null&&mf.sharedMesh!=null)tris+=mf.sharedMesh.triangles.Length/3;}
   var issues=Issues(roots,area);
   return name+" ["+(stage!=null?stage.stageName:"?")+"] area "+area.size.x.ToString("F0")+"x"+area.size.z.ToString("F0")+" centre "+area.center.ToString("F0")+"; renderers "+renderers.Count+", materials "+materials.Count+", tris "+tris+"; prefab kinds "+kinds.Count+"; bare 10 m cells "+bare+"/"+cells+" "+string.Join(" ",bareList)+"\n  top prefabs: "+string.Join(", ",kinds.OrderByDescending(k=>k.Value).Take(25).Select(k=>k.Key+" x"+k.Value))+"\n  shots: "+string.Join(" | ",spots.Take(8).Select(s=>s.label+" "+s.eye.ToString("F0")))+"\n  floating ("+issues.floating.Count+"): "+string.Join("; ",issues.floating.Take(40))+"\n  buried/out of place ("+issues.buried.Count+"): "+string.Join("; ",issues.buried.Take(25))+(tag=="grid"?"\n"+grid:"");
  });
  /// <summary>
  /// Props (placed prefabs and loose meshes) whose bottom hangs in the air: rays go down from the middle and four
  /// inset corners of the bottom of their bounds. Floating = the middle and most corners are more than 15 cm above
  /// whatever is below; hanging = at least one corner more than 40 cm up while others touch. Also lists props buried
  /// almost entirely below the ground.
  /// </summary>
  public static (List<string> floating,List<string> buried) Issues(GameObject[] roots,Bounds area,List<(Transform t,float touch,float worst)> found=null)
  {
   var floating=new List<string>();var buried=new List<string>();var seen=new HashSet<Transform>();
   var props=new List<Transform>();
   // A "prop" is a placed prefab, or a small group of loose meshes built together by a script (a sign = post + board,
   // a gravestone = slab + cap + cross): the whole group must touch the ground, not each part.
   void Collect(Transform t,bool root)
   {
    if(!t.gameObject.activeInHierarchy||t.GetComponent<Terrain>()!=null||t.GetComponentInChildren<Terrain>()!=null&&t.GetComponent<Terrain>()==null&&false)return;
    if(t.GetComponentInChildren<Terrain>()!=null){foreach(Transform c in t)Collect(c,false);return;}
    if(PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)){if(t.GetComponentInChildren<Renderer>()!=null)props.Add(t);return;}
    var rs=t.GetComponentsInChildren<MeshRenderer>();if(rs.Length==0)return;
    bool hasPrefab=t.GetComponentsInChildren<Transform>().Any(x=>x!=t&&PrefabUtility.IsOutermostPrefabInstanceRoot(x.gameObject));
    if(!root&&!hasPrefab&&rs.Length<=24){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);if(b.size.x<25&&b.size.z<25){props.Add(t);return;}}
    if(t.childCount==0){if(t.GetComponent<MeshRenderer>()!=null)props.Add(t);return;}
    foreach(Transform c in t)Collect(c,false);
   }
   foreach(var r in roots)Collect(r.transform,true);
   foreach(var t in props)
   {
    var rs=t.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!(r is ParticleSystemRenderer)&&!(r is LineRenderer)).ToList();if(rs.Count==0)continue;
    var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
    if(b.size.x>60||b.size.z>60||b.size.y<.05f)continue;if(t.GetComponentInParent<Canvas>()!=null)continue;
    if(b.center.x<area.min.x-40||b.center.x>area.max.x+40||b.center.z<area.min.z-40||b.center.z>area.max.z+40)continue;
    var own=new HashSet<Collider>(t.GetComponentsInChildren<Collider>());
    // Gap under every (sub-sampled) mesh vertex down to whatever is below it (not the prop itself).
    // Ground below a vertex: the highest surface (not the prop) under a point 3 m above it, so a vertex buried in the
    // ground counts as touching (negative gap) instead of missing the terrain from underneath.
    float Gap(Vector3 v){int n=Physics.RaycastNonAlloc(v+Vector3.up*3,Vector3.down,hitBuffer,45,~0,QueryTriggerInteraction.Ignore);float best=99;for(int k=0;k<n;k++){var c=hitBuffer[k].collider;if(own.Contains(c)||c.gameObject.scene!=t.gameObject.scene)continue;float g=v.y-hitBuffer[k].point.y;if(g>-.6f&&g<best)best=g;}return best;}
    var verts=new List<Vector3>();
    // Only the low part of the prop can touch the ground: its lowest 15% (at least 30 cm). All of those vertices are
    // kept (a trunk's base is only a handful of vertices), then thinned to at most 400.
    float low=b.min.y+Mathf.Max(.3f,b.size.y*.15f);
    foreach(var mf in t.GetComponentsInChildren<MeshFilter>()){var r=mf.GetComponent<Renderer>();if(r==null||!r.enabled||mf.sharedMesh==null)continue;var m=mf.transform.localToWorldMatrix;foreach(var v in mf.sharedMesh.vertices){var w=m.MultiplyPoint3x4(v);if(w.y<=low)verts.Add(w);}}
    if(verts.Count==0)continue;if(verts.Count>400){int step=verts.Count/400+1;verts=verts.Where((v,k)=>k%step==0).ToList();}float touch=99;var quad=new float[4];for(int k=0;k<4;k++)quad[k]=99;
    foreach(var v in verts){if(v.y>low)continue;float g=Gap(v);if(g>=99)continue;touch=Mathf.Min(touch,g);int q=(v.x>b.center.x?1:0)+(v.z>b.center.z?2:0);quad[q]=Mathf.Min(quad[q],g);}
    string label=t.name+" @"+b.center.ToString("F0");
    if(touch>=99)continue;
    // Mounted on a wall or post (signs, billboards, lamps): something solid right beside it.
    bool Mounted(){foreach(var d in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back}){float reach=Mathf.Abs(Vector3.Dot(b.extents,d))+.5f;int n=Physics.RaycastNonAlloc(b.center,d,hitBuffer,reach,~0,QueryTriggerInteraction.Ignore);for(int k=0;k<n;k++)if(!own.Contains(hitBuffer[k].collider)&&hitBuffer[k].collider.GetComponent<TerrainCollider>()==null)return true;}return false;}
    if(touch>.12f){if(!Mounted()){floating.Add(label+" floats "+touch.ToString("F2")+"m");found?.Add((t,touch,touch));}}
    else
    {
     // A wide, low prop (wall, hedge, crates, logs) whose bottom has a whole side in the air.
     float side=Mathf.Max(b.size.x,b.size.z);
     if(side>=1.5f&&b.size.y<side*1.5f){float worst=quad.Where(x=>x<99).DefaultIfEmpty(0).Max();if(worst>.35f){floating.Add(label+" one side "+worst.ToString("F2")+"m up");found?.Add((t,touch,worst));}}
    }
    // Buried: the ground right above the middle of the bottom is higher than 85% of the prop's height.
    var downHits=Physics.RaycastAll(new Vector3(b.center.x,b.max.y+30,b.center.z),Vector3.down,60,~0,QueryTriggerInteraction.Ignore).Where(h=>!own.Contains(h.collider)&&h.collider.GetComponent<TerrainCollider>()!=null).OrderBy(h=>h.distance).ToList();
    if(downHits.Count>0&&downHits[0].point.y>b.min.y+b.size.y*.85f)buried.Add(label+" ground "+(downHits[0].point.y-b.min.y).ToString("F1")+"m over its bottom");
   }
   return (floating,buried);
  }
  /// <summary>"fix STAGE [dry|go] [skip words]": lowers whole placed prefabs that float (all of them) or have a side up
  /// (natural props only: trees, rocks, bushes) until no part of their bottom is above the ground. Sinking a little is
  /// fine, floating is not. Houses only go straight down (stay level). Roads, bridges and gates are left alone.</summary>
  static string Fix(string path,bool dry,string[] skip)=>With(path,!dry,scene=>
  {
   var roots=scene.GetRootGameObjects();var stage=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<Renderer>(false)).Where(r=>r.enabled).ToList();
   var found=new List<(Transform t,float touch,float worst)>();Issues(roots,PlayArea(stage,renderers),found);
   string[] natural={"tree","rock","stone","bush","shrub","boulder","fir","pine","palm","plant","log","mountain","cliff","leaf","grass","flower","stump"};
   string[] keep={"road ","boat","ship","bridge","gate","fence","wall","sign","billboard","banner","gantry","lantern","lamp","target","net","umbrella"};
   var sb=new StringBuilder();int moved=0;
   foreach(var (t,touch,worst) in found)
   {
    string n=t.name.ToLowerInvariant();
    if(!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)){sb.AppendLine("  skip (not a placed prefab) "+t.name);continue;}
    if(keep.Any(n.Contains)||skip.Any(w=>n.Contains(w.ToLowerInvariant()))){sb.AppendLine("  skip (kept) "+t.name);continue;}
    bool side=touch<=.12f;if(side&&!natural.Any(n.Contains)){sb.AppendLine("  skip (built thing, side up) "+t.name+" "+worst.ToString("F2"));continue;}
    float dy=(side?worst:touch)+.03f;if(dy>6){sb.AppendLine("  skip (too far, check by hand) "+t.name+" "+dy.ToString("F2"));continue;}
    sb.AppendLine("  lower "+t.name+" @"+t.position.ToString("F0")+" by "+dy.ToString("F2")+"m");
    if(!dry){t.position+=Vector3.down*dy;moved++;}
   }
   Physics.SyncTransforms();
   string after="";if(!dry){var f2=Issues(roots,PlayArea(stage,renderers)).floating;after=" | after: "+f2.Count+" flagged";}
   return Path.GetFileNameWithoutExtension(path)+(dry?" DRY RUN":"")+": "+found.Count+" flagged, "+moved+" lowered"+after+"\n"+sb;
  });
  /// <summary>"dress STAGE dry|go SURFACE SPACING Prefab*weight ...": scatters copies of prefabs already used in the stage
  /// over open ground whose material name contains SURFACE (e.g. grass), on a jittered SPACING grid, at least 4 m from
  /// anything standing and 9 m from spawns. Each kept prop goes under one "Extra cover - dressed" group.</summary>
  static string Dress(string path,bool dry,string surface,float spacing,string[] picks)=>With(path,!dry,scene=>
  {
   var roots=scene.GetRootGameObjects();var stage=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   var placed=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(x=>PrefabUtility.IsOutermostPrefabInstanceRoot(x.gameObject)).ToList();
   var sources=new List<(GameObject src,int w)>();var sb=new StringBuilder();
   foreach(var pk in picks){var q=pk.Split('*');var inst=placed.FirstOrDefault(x=>x.name.Trim()==q[0]);var src=inst!=null?PrefabUtility.GetCorrespondingObjectFromSource(inst.gameObject):null;if(src==null){var guid=AssetDatabase.FindAssets(q[0]+" t:Prefab").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(pp=>Path.GetFileNameWithoutExtension(pp)==q[0]);if(guid!=null)src=AssetDatabase.LoadAssetAtPath<GameObject>(guid);}if(src!=null&&dry){var rs=src.GetComponentsInChildren<Renderer>();if(rs.Length>0){var bb=rs[0].bounds;foreach(var r in rs)bb.Encapsulate(r.bounds);int tri=src.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh!=null).Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3);sb.AppendLine("  "+q[0]+" size "+bb.size.ToString("F1")+" renderers "+rs.Length+" tris "+tri);}}if(src==null){sb.AppendLine("  no prefab "+q[0]);continue;}sources.Add((src,q.Length>1?int.Parse(q[1]):1));}
   if(sources.Count==0)return sb.ToString();int total=sources.Sum(x=>x.w);
   var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<Renderer>(false)).Where(r=>r.enabled).ToList();
   var standing=renderers.Where(r=>r.bounds.size.y>.6f&&r.bounds.size.x<60&&r.bounds.size.z<60).Select(r=>r.bounds).ToList();
   var ground=renderers.Where(r=>r.sharedMaterial!=null&&r.sharedMaterial.name.ToLowerInvariant().Contains(surface.ToLowerInvariant())).Select(r=>r.bounds).ToList();
   if(ground.Count==0)return "no ground with "+surface;
   var all=ground[0];foreach(var g in ground)all.Encapsulate(g);
   // Never outside the play area (a ground sheet can reach past the walls).
   var pa=PlayArea(stage,renderers);if(stage!=null&&stage.playAreaSize==Vector2.zero&&path.Contains("Stage_18"))pa=new Bounds(new Vector3(0,0,-10),new Vector3(268,1000,284));
   pa.Expand(new Vector3(-8,0,-8));all.SetMinMax(Vector3.Max(all.min,new Vector3(pa.min.x,all.min.y,pa.min.z)),Vector3.Min(all.max,new Vector3(pa.max.x,all.max.y,pa.max.z)));
   var spawns=new List<Vector3>();if(stage!=null)foreach(var f in new[]{"playerSpawn","pvpSpawnA","pvpSpawnB"}){var fi=stage.GetType().GetField(f);if(fi?.GetValue(stage) is Transform st&&st!=null)spawns.Add(st.position);}
   var rnd=new System.Random(4242);var group=dry?null:new GameObject("Extra cover - dressed");if(group!=null)SceneManager.MoveGameObjectToScene(group,scene);
   int made=0,count=0;var kinds=new Dictionary<string,int>();
   for(float x=all.min.x+spacing*.5f;x<all.max.x;x+=spacing)for(float z=all.min.z+spacing*.5f;z<all.max.z;z+=spacing)
   {
    var p=new Vector3(x+(float)(rnd.NextDouble()-.5)*spacing*.6f,all.max.y+200,z+(float)(rnd.NextDouble()-.5)*spacing*.6f);
    if(!Physics.Raycast(p,Vector3.down,out var h,1000,~0,QueryTriggerInteraction.Ignore)||h.collider.gameObject.scene!=scene)continue;
    var hr=h.collider.GetComponent<Renderer>();if(hr==null||hr.sharedMaterial==null||!hr.sharedMaterial.name.ToLowerInvariant().Contains(surface.ToLowerInvariant()))continue;
    // stay 4 m inside the ground's edge (the edge is the invisible wall)
    bool inside=true;foreach(var d in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back}){if(!Physics.Raycast(h.point+d*4+Vector3.up*50,Vector3.down,100,~0,QueryTriggerInteraction.Ignore)){inside=false;break;}}if(!inside)continue;
    var foot=new Bounds(h.point,new Vector3(8,400,8));if(standing.Any(b=>b.Intersects(foot)))continue;
    if(spawns.Any(s=>Vector2.Distance(new Vector2(s.x,s.z),new Vector2(h.point.x,h.point.z))<9))continue;
    int roll=rnd.Next(total);var pick=sources[0].src;foreach(var sr in sources){if(roll<sr.w){pick=sr.src;break;}roll-=sr.w;}
    count++;kinds[pick.name]=kinds.TryGetValue(pick.name,out int c)?c+1:1;
    if(dry)continue;
    var go=(GameObject)PrefabUtility.InstantiatePrefab(pick,scene);go.transform.SetParent(group.transform,true);
    go.transform.SetPositionAndRotation(h.point+Vector3.down*.05f,Quaternion.Euler(0,rnd.Next(360),0));float sc=.9f+(float)rnd.NextDouble()*.25f;go.transform.localScale=pick.transform.localScale*sc;
    standing.Add(new Bounds(h.point,new Vector3(4,4,4)));made++;
   }
   return Path.GetFileNameWithoutExtension(path)+(dry?" DRY":"")+": "+count+" spots on "+surface+" ("+string.Join(", ",kinds.Select(k=>k.Key+" x"+k.Value))+"), placed "+made+"\n"+sb;
  });
  /// <summary>"cover STAGE": 5 m grid of real cover ('#' = something 1.2 m+ tall and 0.7 m+ wide standing on the ground
  /// within the cell, '.' = open ground, ' ' = no ground, 'S' spawn) plus the prefab kinds with their size.</summary>
  static string Cover(Scene scene)
  {
   var roots=scene.GetRootGameObjects();var stage=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<Renderer>(false)).Where(r=>r.enabled&&!(r is ParticleSystemRenderer)).ToList();
   var area=PlayArea(stage,renderers);var sb=new StringBuilder();
   float GroundAt(float x,float z){return Physics.Raycast(new Vector3(x,area.max.y+300,z),Vector3.down,out var h,1500,~0,QueryTriggerInteraction.Ignore)&&h.collider.gameObject.scene==scene?h.point.y:float.NaN;}
   var cover=new List<Bounds>();
   foreach(var r in renderers){var b=r.bounds;if(b.size.x>40||b.size.z>40||b.size.y<1.2f||Mathf.Max(b.size.x,b.size.z)<.7f)continue;cover.Add(b);}
   var spawnPts=new List<Vector3>();if(stage!=null)foreach(var f in new[]{"playerSpawn","pvpSpawnA","pvpSpawnB"}){var fi=stage.GetType().GetField(f);if(fi?.GetValue(stage) is Transform st&&st!=null)spawnPts.Add(st.position);}
   int open=0,cells=0;
   for(float z=area.max.z-2.5f;z>area.min.z;z-=5){for(float x=area.min.x+2.5f;x<area.max.x;x+=5)
   {
    float g=GroundAt(x,z);char ch;
    if(spawnPts.Any(sp=>Mathf.Abs(sp.x-x)<2.5f&&Mathf.Abs(sp.z-z)<2.5f))ch='S';
    else if(float.IsNaN(g))ch=' ';
    else{cells++;var cell=new Bounds(new Vector3(x,g+.6f,z),new Vector3(5,1.2f,5));ch=cover.Any(b=>b.Intersects(cell)&&b.min.y<g+.8f)?'#':'.';if(ch=='.')open++;}
    sb.Append(ch);
   }sb.AppendLine(" z="+z.ToString("F0"));}
   sb.Insert(0,"cover grid 5 m, x from "+(area.min.x+2.5f).ToString("F0")+": open "+open+"/"+cells+"\n");
   var kinds=new Dictionary<string,(int n,Vector3 size)>();
   foreach(var t in roots.SelectMany(x=>x.GetComponentsInChildren<Transform>(false)))if(PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)){var rs=t.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);var n=t.name.Trim();kinds[n]=kinds.TryGetValue(n,out var k)?(k.n+1,k.size):(1,b.size);}
   sb.AppendLine("kinds: "+string.Join("; ",kinds.OrderByDescending(k=>k.Value.n).Select(k=>k.Key+" x"+k.Value.n+" "+k.Value.size.ToString("F1"))));
   return sb.ToString();
  }
  /// <summary>"fillcover STAGE dry|go MAXGAP Prefab*w ...": until no open ground (5 m cells) is more than MAXGAP from
  /// 1.2 m+ cover, puts one prop on the open cell farthest from cover. Skips spawns (9 m), the gravestone field, the edge (6 m).</summary>
  static string FillCover(string path,bool dry,float maxGap,string[] picks)=>With(path,!dry,scene=>
  {
   var roots=scene.GetRootGameObjects();var stage=roots.SelectMany(r=>r.GetComponentsInChildren<MayhemStage>(true)).FirstOrDefault();
   var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<Renderer>(false)).Where(r=>r.enabled&&!(r is ParticleSystemRenderer)).ToList();
   var area=PlayArea(stage,renderers);var sb=new StringBuilder();var rnd=new System.Random(77);
   var sources=new List<(GameObject src,int w)>();
   foreach(var pk in picks){var q=pk.Split('*');var pp=AssetDatabase.FindAssets(q[0]+" t:Prefab").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x=>Path.GetFileNameWithoutExtension(x)==q[0]);var src=pp!=null?AssetDatabase.LoadAssetAtPath<GameObject>(pp):null;if(src==null){sb.AppendLine("  no prefab "+q[0]);continue;}sources.Add((src,q.Length>1?int.Parse(q[1]):1));}
   if(sources.Count==0)return sb.ToString();int total=sources.Sum(x=>x.w);
   var cover=renderers.Select(r=>r.bounds).Where(b=>!(b.size.x>40||b.size.z>40||b.size.y<1.2f||Mathf.Max(b.size.x,b.size.z)<.7f)).ToList();
   var noGo=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="Gravestone field").Select(t=>{var rs=t.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);b.Expand(new Vector3(4,0,4));return b;}).ToList();
   var spawns=new List<Vector3>();if(stage!=null)foreach(var f in new[]{"playerSpawn","pvpSpawnA","pvpSpawnB"}){var fi=stage.GetType().GetField(f);if(fi?.GetValue(stage) is Transform st&&st!=null)spawns.Add(st.position);}
   var cells=new List<(Vector3 p,bool covered)>();
   for(float z=area.max.z-2.5f;z>area.min.z;z-=5)for(float x=area.min.x+2.5f;x<area.max.x;x+=5)
   {
    if(!Physics.Raycast(new Vector3(x,area.max.y+300,z),Vector3.down,out var h,1500,~0,QueryTriggerInteraction.Ignore)||h.collider.gameObject.scene!=scene)continue;
    var g=h.point;var cell=new Bounds(g+Vector3.up*.6f,new Vector3(5,1.2f,5));cells.Add((g,cover.Any(b=>b.Intersects(cell)&&b.min.y<g.y+.8f)));
   }
   // Level ground 3.5 m around (no slopes, ledges or roots): every sample within 0.35 m of the centre.
   bool Flat(Vector3 g){for(int k=0;k<8;k++){var d=Quaternion.Euler(0,k*45,0)*Vector3.forward*3.5f;if(!Physics.Raycast(g+d+Vector3.up*30,Vector3.down,out var h,60,~0,QueryTriggerInteraction.Ignore)||Mathf.Abs(h.point.y-g.y)>.35f)return false;}return true;}
   bool Edge(Vector3 g){foreach(var d in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})if(!Physics.Raycast(g+d*6+Vector3.up*40,Vector3.down,80,~0,QueryTriggerInteraction.Ignore))return true;return false;}
   var covered=cells.Where(c=>c.covered).Select(c=>c.p).ToList();
   var open=cells.Where(c=>!c.covered&&!noGo.Any(b=>b.Contains(new Vector3(c.p.x,b.center.y,c.p.z)))).Select(c=>c.p).ToList();
   float Dist(Vector3 p){float d=float.MaxValue;foreach(var c in covered){float e=(c.x-p.x)*(c.x-p.x)+(c.z-p.z)*(c.z-p.z);if(e<d)d=e;}return Mathf.Sqrt(d);}
   var group=dry?null:new GameObject("Extra cover - gaps over "+maxGap+" m");if(group!=null)SceneManager.MoveGameObjectToScene(group,scene);
   int made=0;var kinds=new Dictionary<string,int>();var skipped=new HashSet<Vector3>();
   for(int guard=0;guard<400;guard++)
   {
    Vector3 best=default;float bd=maxGap;foreach(var p in open){if(skipped.Contains(p))continue;float d=Dist(p);if(d>bd){bd=d;best=p;}}
    if(bd<=maxGap)break;
    if(spawns.Any(s=>Vector2.Distance(new Vector2(s.x,s.z),new Vector2(best.x,best.z))<9)||Edge(best)||!Flat(best)){skipped.Add(best);continue;}
    int roll=rnd.Next(total);var pick=sources[0].src;foreach(var sr in sources){if(roll<sr.w){pick=sr.src;break;}roll-=sr.w;}
    kinds[pick.name]=kinds.TryGetValue(pick.name,out int c)?c+1:1;made++;
    if(!dry){var go=(GameObject)PrefabUtility.InstantiatePrefab(pick,scene);go.transform.SetParent(group.transform,true);go.transform.SetPositionAndRotation(best+Vector3.down*.05f,Quaternion.Euler(0,rnd.Next(360),0));}
    covered.Add(best);
   }
   int left=open.Count(p=>Dist(p)>maxGap);
   return Path.GetFileNameWithoutExtension(path)+(dry?" DRY":"")+": placed "+made+" ("+string.Join(", ",kinds.Select(k=>k.Key+" x"+k.Value))+"); open cells still over "+maxGap+" m from cover: "+left+" (spawn/edge spots)\n"+sb;
  });
  /// <summary>"look STAGE x,y,z x,y,z ... [dist]": up to 9 close-ups (each from 4 directions would be too many: one per point, from the south-west, eye 1.6 m over the ground) in Library/look.jpg.</summary>
  static string Look(string path,string[] points)=>With(path,false,scene=>
  {
   float dist=7;var targets=new List<Vector3>();foreach(var p in points){var c=p.Split(',');if(c.Length==3)targets.Add(new Vector3(float.Parse(c[0]),float.Parse(c[1]),float.Parse(c[2])));else dist=float.Parse(p);}
   const int w=640,h=360,cols=3,rows=3;var sheet=new Texture2D(w*cols,h*rows,TextureFormat.RGB24,false);
   var go=new GameObject("Look camera");SceneManager.MoveGameObjectToScene(go,scene);var cam=go.AddComponent<Camera>();cam.scene=scene;cam.fieldOfView=60;cam.nearClipPlane=.05f;cam.farClipPlane=1500;
   var rt=new RenderTexture(w,h,24);cam.targetTexture=rt;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
   for(int k=0;k<Mathf.Min(9,targets.Count);k++)
   {
    var at=Ground(targets[k]+Vector3.up*3)+Vector3.up*.4f;var from=Ground(at+new Vector3(-dist*.7f,3,-dist*.7f))+Vector3.up*1.2f;go.transform.position=from;go.transform.rotation=Quaternion.LookRotation(at-from);
    var request=new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=rt};
    if(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam,request))UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,request);else cam.Render();
    RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();RenderTexture.active=null;sheet.SetPixels((k%cols)*w,(rows-1-k/cols)*h,w,h,tex.GetPixels());
   }
   sheet.Apply();var file="look_"+Path.GetFileNameWithoutExtension(path)+".jpg";File.WriteAllBytes(Lib(file),sheet.EncodeToJPG(85));UnityEngine.Object.DestroyImmediate(go);rt.Release();return "saved "+file;
  });
  static readonly RaycastHit[] hitBuffer=new RaycastHit[32];
  public static Bounds PlayArea(MayhemStage stage,List<Renderer> renderers)
  {
   if(stage!=null&&stage.playAreaSize.sqrMagnitude>1)return new Bounds(stage.playAreaCenter,new Vector3(stage.playAreaSize.x,40,stage.playAreaSize.y));
   var terrain=Terrain.activeTerrains.FirstOrDefault(t=>t.gameObject.scene==SceneManager.GetActiveScene());
   if(terrain!=null){var s=terrain.terrainData.size;var o=terrain.transform.position;return new Bounds(o+s*.5f,new Vector3(s.x*.8f,s.y,s.z*.8f));}
   var b=new Bounds();bool any=false;foreach(var r in renderers){if(r.bounds.size.x>400)continue;if(!any){b=r.bounds;any=true;}else b.Encapsulate(r.bounds);}
   b.Expand(new Vector3(-b.size.x*.2f,0,-b.size.z*.2f));return b;
  }
  public static Vector3 Ground(Vector3 p)
  {
   var top=new Vector3(p.x,p.y+60,p.z);
   var hits=Physics.RaycastAll(top,Vector3.down,600,~0,QueryTriggerInteraction.Ignore).Where(hit=>hit.collider.gameObject.scene==SceneManager.GetActiveScene()).OrderBy(hit=>hit.distance).ToList();
   return hits.Count>0?hits[0].point:new Vector3(p.x,p.y,p.z);
  }
 }
}
