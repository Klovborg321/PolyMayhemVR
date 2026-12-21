using System;using System.IO;using System.Linq;using System.Text;using UnityEditor;using UnityEngine;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Lets a script outside Unity ask the editor to build race maps: write a command into Library/MayhemVR.racemaps
 /// ("build beach", "build all", "measure", "capture") and the result appears in Library/MayhemVR.racemaps.log.
 /// </summary>
 [InitializeOnLoad]
 static class MayhemRaceMapsTools
 {
  static double next;
  static string Lib(string f)=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Library",f);
  static MayhemRaceMapsTools(){EditorApplication.update+=Poll;}
  static void Poll()
  {
   if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;
   if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
   var path=Lib("MayhemVR.racemaps");if(!File.Exists(path))return;
   var command=File.ReadAllText(path).Trim();File.Delete(path);string log;
   try{log=Run(command);}catch(Exception e){log="FAILED: "+e;}
   File.WriteAllText(Lib("MayhemVR.racemaps.log"),DateTime.Now.ToString("HH:mm:ss")+" "+command+"\n"+log);
  }
  static string Run(string command)
  {
   var parts=command.Split(' ');
   switch(parts[0])
   {
    case "review":return MayhemMapReview.Run(parts.Skip(1).ToArray());
    case "apachemap":return ApacheMapPreview.Run(parts.Length>1?parts[1]:"0",parts.Length>2?parts[2]:"now");
    case "apachecockpit":return ApacheCockpitPreview.Run(parts.Length>1?parts[1]:"now");
    case "measure":return Measure(parts.Skip(1).ToArray());
    case "probe":{var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(parts[1].Replace('|',' ')));var sb=new StringBuilder();foreach(var mf in go.GetComponentsInChildren<MeshFilter>())mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;Physics.SyncTransforms();foreach(float x in new[]{0f,3,6,7.5f,8.5f,9.5f})sb.AppendLine("x="+x+" y="+(Physics.Raycast(new Vector3(x,5,0),Vector3.down,out var hit,10)?hit.point.y.ToString("F3"):"miss"));UnityEngine.Object.DestroyImmediate(go);return sb.ToString();}
    case "terrain":{var map=MayhemRaceTrackBuilder.RaceMaps.First(m=>m.key==parts[1]);var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(map.Path,UnityEditor.SceneManagement.OpenSceneMode.Additive);var sb=new StringBuilder();
      foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true))){var d=t.terrainData;if(d==null){sb.AppendLine(t.name+" parent "+(t.transform.parent?t.transform.parent.name:"-")+" root "+t.transform.root.name+" at "+t.transform.position+" NO DATA");continue;}sb.AppendLine(t.name+" parent "+(t.transform.parent?t.transform.parent.name:"-")+" mat="+(t.materialTemplate?t.materialTemplate.name:"null")+" data="+(t.terrainData?t.terrainData.name:"null")+" layers="+string.Join(",",(d==null?new TerrainLayer[0]:d.terrainLayers).Select(l=>l?l.name+"("+(l.diffuseTexture?l.diffuseTexture.name:"no tex")+")":"null"))+" alphamaps="+d.alphamapResolution+" pos="+t.transform.position+" size="+d.size);
       if(d==null)continue;var a=d.GetAlphamaps(d.alphamapResolution/2,d.alphamapResolution/2,1,1);sb.AppendLine(" centre weights "+string.Join(",",Enumerable.Range(0,a.GetLength(2)).Select(k=>a[0,0,k].ToString("F2"))));}
      UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);return sb.ToString();}
    case "ground":{var map=MayhemRaceTrackBuilder.RaceMaps.First(m=>m.key==parts[1]);var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(map.Path,UnityEditor.SceneManagement.OpenSceneMode.Additive);var sb=new StringBuilder();
      var track=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemRaceTrack>(true)).First();var terrain=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true)).FirstOrDefault();
      int worst=0;float worstD=0;for(int i=0;i<track.Count;i++){var p=track.Point(i);float g=terrain?terrain.SampleHeight(p)+terrain.transform.position.y:0;if(g-p.y>worstD){worstD=g-p.y;worst=i;}}
      sb.AppendLine("worst terrain above road: "+worstD.ToString("F2")+" m at "+worst);
      foreach(int i in new[]{-12,-9,-6,-3,0,3,6,9,12,worst-2,worst,worst+2}){var p=track.Point(i);float g=terrain?terrain.SampleHeight(p)+terrain.transform.position.y:0;sb.AppendLine(i+": road "+p.y.ToString("F2")+" terrain "+g.ToString("F2"));}
      UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);return sb.ToString();}
    case "near":{var map=MayhemRaceTrackBuilder.RaceMaps.First(m=>m.key==parts[1]);int at=parts.Length>2?int.Parse(parts[2]):0;var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(map.Path,UnityEditor.SceneManagement.OpenSceneMode.Additive);var sb=new StringBuilder();
      var track=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemRaceTrack>(true)).First();var c=track.Point(at);
      foreach(var r in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>()).Where(r=>!(r.GetComponentInParent<Terrain>())&&r.bounds.SqrDistance(c)<30*30).Select(r=>PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject)??r.gameObject).Distinct().Take(40))
       sb.AppendLine(r.name+" parent "+(r.transform.parent?r.transform.parent.name:"-")+" at "+r.transform.position+" size "+r.GetComponentsInChildren<Renderer>().Aggregate(new Bounds(r.transform.position,Vector3.zero),(b,x)=>{b.Encapsulate(x.bounds);return b;}).size);
      UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);return "point "+c+" "+sb;}
    case "load":{var d=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/MayhemVR/Race/Maps/"+parts[1]+" terrain.asset");var all=AssetDatabase.LoadAllAssetsAtPath("Assets/MayhemVR/Race/Maps/"+parts[1]+" terrain.asset");
      return "data "+(d!=null)+" objects "+string.Join(",",all.Select(o=>o==null?"null":o.GetType().Name+"#"+(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string gg,out long id)?id.ToString():"?")+(AssetDatabase.IsMainAsset(o)?"(main)":"")))+(d!=null?" res "+d.heightmapResolution+" size "+d.size+" h(512,512) "+d.GetHeight(512,512)+" max "+d.GetHeights(0,0,d.heightmapResolution,d.heightmapResolution).Cast<float>().Max():"");}
    case "relink":{var map=MayhemRaceTrackBuilder.RaceMaps.First(m=>m.key==parts[1]);var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(map.Path,UnityEditor.SceneManagement.OpenSceneMode.Additive);var sb=new StringBuilder();
      var data=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/MayhemVR/Race/Maps/"+map.key+" terrain.asset");
      foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true))){sb.Append("before "+(t.terrainData?t.terrainData.name:"null")+"; ");t.terrainData=data;var c=t.GetComponent<TerrainCollider>();if(c)c.terrainData=data;sb.Append("after "+(t.terrainData?t.terrainData.name+" h "+t.SampleHeight(Vector3.zero):"null")+"; ");}
      UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);return sb.ToString();}
    case "cockpit":CockpitBoth=parts.Length>4&&parts[4]=="both";CockpitSide=parts.Length>4&&parts[4]=="side";CockpitCabin=parts.Length>4&&parts[4]=="cabin";CockpitReal=parts.Length>4&&parts[4]=="real";return Cockpit(int.Parse(parts[1]),float.Parse(parts[2],System.Globalization.CultureInfo.InvariantCulture),float.Parse(parts[3],System.Globalization.CultureInfo.InvariantCulture));
    case "necroscan":return NecroScan();
    case "chunks":return Chunks();
    case "buildfixes":return BuildFixes();
    case "fixcolliders":return FixColliders(parts.Length>1?parts[1]:"11,12,13,14,15,16,17");
    case "carmats":{var sb=new StringBuilder();var lit=Shader.Find("Universal Render Pipeline/Lit");foreach(var g in AssetDatabase.FindAssets("t:Material",new[]{"Assets/Race Car Package"})){var path=AssetDatabase.GUIDToAssetPath(g);var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m.shader==lit){sb.AppendLine(path+" already URP");continue;}var col=m.HasProperty("_Color")?m.GetColor("_Color"):Color.white;var tex=m.HasProperty("_MainTex")?m.GetTexture("_MainTex"):null;var em=m.HasProperty("_EmissionColor")?m.GetColor("_EmissionColor"):Color.black;bool emits=m.IsKeywordEnabled("_EMISSION");float gloss=m.HasProperty("_Glossiness")?m.GetFloat("_Glossiness"):0;
      m.shader=lit;m.SetColor("_BaseColor",col);if(tex!=null)m.SetTexture("_BaseMap",tex);m.SetFloat("_Smoothness",Mathf.Max(.25f,gloss));m.SetFloat("_Metallic",0);if(emits){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",em*.35f);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;}m.enableInstancing=true;EditorUtility.SetDirty(m);sb.AppendLine(path+" -> URP Lit "+col);}AssetDatabase.SaveAssets();return sb.ToString();}
    case "packsizes":{var sb=new StringBuilder();foreach(var g in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/EmaceArt/NecroPOLY Dark Corners/Prefabs/Assets"})){var pf=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));var rs=pf.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);sb.AppendLine(pf.name+" "+b.min.ToString("F1")+"-"+b.max.ToString("F1")+" col"+pf.GetComponentsInChildren<Collider>(true).Length+" light"+pf.GetComponentsInChildren<Light>(true).Length+" mat "+rs[0].sharedMaterial?.name);}return sb.ToString();}
    case "necro":return MayhemDarkCornersBuilder.Build();
    case "views":return Views(parts[1],parts.Length>2?int.Parse(parts[2]):0);
    case "sheet":return Sheet(parts[1],parts.Skip(2).ToArray());
    case "build":return MayhemRaceTrackBuilder.BuildMaps(parts.Length>1?parts[1]:"all");
    case "capture":return MayhemRaceTrackBuilder.CaptureMapPictures(parts.Length>1?parts[1]:"all");
    default:return "unknown command";
   }
  }
  /// <summary>
  /// Race maps: props near the road had colliders far bigger than what you see (a box round a whole tree crown, a
  /// prefab's fat capsule). Swap them for colliders that follow the visible mesh, and give terrain trees near the
  /// road a trunk-sized capsule instead of the prototype's own collider.
  /// </summary>
  static string FixColliders(string list)
  {
   var sb=new StringBuilder();
   foreach(var num in list.Split(','))
   {
    string path="Assets/Scenes/Stage_"+num.Trim().PadLeft(2,'0')+".unity";if(!System.IO.File.Exists(path)){sb.AppendLine(path+" missing");continue;}
    var open=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);bool wasOpen=open.IsValid()&&open.isLoaded;
    var scene=wasOpen?open:UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path,UnityEditor.SceneManagement.OpenSceneMode.Additive);
    try
    {
     var track=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemVR.MayhemRaceTrack>(true)).FirstOrDefault();if(track==null||!track.Valid){sb.AppendLine(path+": no track");continue;}
     float reach=track.roadWidth*.5f+45;
     float Dist(Vector3 p){float best=float.MaxValue;for(int i=0;i<track.Count;i+=2){var d=track.points[i]-p;d.y=0;best=Mathf.Min(best,d.sqrMagnitude);}return Mathf.Sqrt(best);}
     int props=0,removed=0,added=0;
     var roots=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).Select(t=>t.gameObject).ToList();
     foreach(var go in roots)
     {
      var cols=go.GetComponentsInChildren<Collider>(true);if(cols.Length==0)continue;
      var rs=go.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
      if(Dist(b.center)-Mathf.Max(b.extents.x,b.extents.z)>reach)continue;
      // Already exact?
      if(cols.All(c=>c is MeshCollider mc&&!mc.convex))continue;
      props++;
      foreach(var c in cols){UnityEngine.Object.DestroyImmediate(c);removed++;}
      var skip=new System.Collections.Generic.HashSet<Renderer>();foreach(var lod in go.GetComponentsInChildren<LODGroup>()){var lods=lod.GetLODs();for(int l=1;l<lods.Length;l++)foreach(var r in lods[l].renderers)if(r!=null)skip.Add(r);}
      foreach(var mf in go.GetComponentsInChildren<MeshFilter>()){var r=mf.GetComponent<Renderer>();if(mf.sharedMesh==null||r==null||skip.Contains(r))continue;mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;added++;}
     }
     // Terrain trees: no prototype colliders; a trunk capsule for each tree near the road.
     int trees=0;
     foreach(var terrain in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>(true)))
     {
      var data=terrain.terrainData;if(data==null||data.treeInstanceCount==0)continue;var tc=terrain.GetComponent<TerrainCollider>();
      // Tree prototypes with their own colliders: point them at a copy without colliders.
      var swapped=data.treePrototypes;bool changed=false;
      for(int k=0;k<swapped.Length;k++)
      {
       var pf=swapped[k].prefab;if(pf==null||pf.GetComponentsInChildren<Collider>(true).Length==0)continue;
       System.IO.Directory.CreateDirectory("Assets/MayhemVR/Race/TreesNoCollider");string copyPath="Assets/MayhemVR/Race/TreesNoCollider/"+pf.name+".prefab";
       var copy=AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
       if(copy==null){var tmp=(GameObject)PrefabUtility.InstantiatePrefab(pf);PrefabUtility.UnpackPrefabInstance(tmp,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);foreach(var c in tmp.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);copy=PrefabUtility.SaveAsPrefabAsset(tmp,copyPath);UnityEngine.Object.DestroyImmediate(tmp);}
       swapped[k].prefab=copy;changed=true;sb.Append("[tree "+pf.name+" collider removed] ");
      }
      if(changed){data.treePrototypes=swapped;data.RefreshPrototypes();EditorUtility.SetDirty(data);if(tc!=null){tc.terrainData=null;tc.terrainData=data;}}
      var old=terrain.transform.Find("Tree trunks");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
      var holder=new GameObject("Tree trunks").transform;holder.SetParent(terrain.transform,false);
      var protos=data.treePrototypes;var trunk=new float[protos.Length];var tall=new float[protos.Length];
      for(int k=0;k<protos.Length;k++)
      {
       trunk[k]=.3f;tall[k]=4;var pf=protos[k].prefab;if(pf==null)continue;var mf=pf.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.sharedMesh!=null);if(mf==null)continue;var mesh=mf.sharedMesh;
       var mb=mesh.bounds;tall[k]=mb.size.y*mf.transform.lossyScale.y;
       if(mesh.isReadable){var v=mesh.vertices;float cut=mb.min.y+mb.size.y*.12f;float r=0;int count=0;foreach(var p in v)if(p.y<=cut){r=Mathf.Max(r,new Vector2(p.x-mb.center.x,p.z-mb.center.z).magnitude);count++;}if(count>0)trunk[k]=Mathf.Clamp(r*mf.transform.lossyScale.x*.8f,.15f,1.2f);}
       else trunk[k]=Mathf.Clamp(Mathf.Min(mb.size.x,mb.size.z)*mf.transform.lossyScale.x*.08f,.15f,.6f);
      }
      var size=data.size;var o=terrain.transform.position;float nearest=float.MaxValue;foreach(var inst in data.treeInstances)nearest=Mathf.Min(nearest,Dist(o+Vector3.Scale(inst.position,size)));sb.Append("{"+terrain.name+" trees "+data.treeInstanceCount+" nearest "+nearest.ToString("F0")+"} ");
      foreach(var inst in data.treeInstances)
      {
       var p=o+Vector3.Scale(inst.position,size);if(Dist(p)>reach+40)continue;int k=inst.prototypeIndex;
       var cap=new GameObject("Trunk").AddComponent<CapsuleCollider>();cap.transform.SetParent(holder,false);cap.transform.position=p;cap.radius=trunk[k]*inst.widthScale;cap.height=Mathf.Max(3,tall[k]*inst.heightScale*.5f);cap.center=Vector3.up*cap.height*.5f;cap.gameObject.isStatic=true;trees++;
      }
     }
     UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
     sb.AppendLine(path+": props "+props+" (removed "+removed+", mesh colliders "+added+"), tree trunks "+trees);
    }
    finally{if(!wasOpen)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);}
   }
   return sb.ToString();
  }
  /// <summary>
  /// Build warnings: terrain tree prototypes without an LOD group want the old Nature/Soft Occlusion shader (which URP
  /// does not have). A one-level LOD group makes Unity treat them as mesh trees, and culls them when tiny. Also turns
  /// on Android symbol tables so crash reports have readable stack traces.
  /// </summary>
  static string BuildFixes()
  {
   var sb=new StringBuilder();var done=new System.Collections.Generic.Dictionary<GameObject,GameObject>();
   GameObject WithLod(GameObject pf)
   {
    if(pf==null||pf.GetComponentInChildren<LODGroup>(true)!=null)return pf;if(done.TryGetValue(pf,out var got))return got;
    var path=AssetDatabase.GetAssetPath(pf);bool ours=path.StartsWith("Assets/MayhemVR/");GameObject result;
    if(ours){var root=PrefabUtility.LoadPrefabContents(path);AddLod(root);PrefabUtility.SaveAsPrefabAsset(root,path);PrefabUtility.UnloadPrefabContents(root);result=AssetDatabase.LoadAssetAtPath<GameObject>(path);}
    else{System.IO.Directory.CreateDirectory("Assets/MayhemVR/Race/TreesLod");var copyPath="Assets/MayhemVR/Race/TreesLod/"+pf.name+".prefab";result=AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
     if(result==null){var tmp=(GameObject)PrefabUtility.InstantiatePrefab(pf);PrefabUtility.UnpackPrefabInstance(tmp,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);AddLod(tmp);result=PrefabUtility.SaveAsPrefabAsset(tmp,copyPath);UnityEngine.Object.DestroyImmediate(tmp);}}
    done[pf]=result;sb.Append("[lod "+pf.name+"] ");return result;
   }
   void AddLod(GameObject root){var g=root.AddComponent<LODGroup>();g.SetLODs(new[]{new LOD(.005f,root.GetComponentsInChildren<Renderer>(true))});g.RecalculateBounds();}
   foreach(var guid in AssetDatabase.FindAssets("t:TerrainData"))
   {
    var data=AssetDatabase.LoadAssetAtPath<TerrainData>(AssetDatabase.GUIDToAssetPath(guid));if(data==null||data.treePrototypes.Length==0)continue;
    var protos=data.treePrototypes;bool changed=false;for(int k=0;k<protos.Length;k++){var np=WithLod(protos[k].prefab);if(np!=protos[k].prefab){protos[k].prefab=np;changed=true;}}
    if(changed){data.treePrototypes=protos;data.RefreshPrototypes();EditorUtility.SetDirty(data);sb.Append(data.name+" updated; ");}
   }
   AssetDatabase.SaveAssets();
#if UNITY_ANDROID
   try{UnityEditor.Android.UserBuildSettings.DebugSymbols.level=Unity.Android.Types.DebugSymbolLevel.SymbolTable;sb.Append("android symbols: symbol table; ");}catch(System.Exception e){sb.Append("symbols: "+e.Message);}
#endif
   return sb.ToString();
  }
  static string Chunks()
  {
   var sb=new StringBuilder();
   foreach(var n in new[]{"Cementry_Merged_PRE","EA_Bld_Tomb_Niche_Clean_Class_A_01c_PRE","EA_DarkCorner_01a_Comp_PRE"})
   {
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/EmaceArt/NecroPOLY Dark Corners/Prefabs/NecroPOLY Chunks/"+n+".prefab");if(prefab==null){sb.AppendLine(n+" missing");continue;}
    var rs=prefab.GetComponentsInChildren<Renderer>(true);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
    sb.AppendLine(n+": children "+prefab.transform.childCount+" renderers "+rs.Length+" lights "+prefab.GetComponentsInChildren<Light>(true).Length+" colliders "+prefab.GetComponentsInChildren<Collider>(true).Length+" bounds "+b.min.ToString("F1")+" - "+b.max.ToString("F1"));
    var counts=new System.Collections.Generic.Dictionary<string,int>();var ext=new System.Collections.Generic.Dictionary<string,Bounds>();
    foreach(Transform c in prefab.transform){var src=PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject);var k=src?src.name:c.name;counts[k]=counts.TryGetValue(k,out var x)?x+1:1;var cr=c.GetComponentsInChildren<Renderer>(true);if(cr.Length>0){var cb=cr[0].bounds;foreach(var r in cr)cb.Encapsulate(r.bounds);if(ext.TryGetValue(k,out var e)){e.Encapsulate(cb);ext[k]=e;}else ext[k]=cb;}}
    foreach(var kv in counts.OrderByDescending(kv=>kv.Value))sb.AppendLine("   "+kv.Key+" x"+kv.Value+(ext.TryGetValue(kv.Key,out var bb)?" "+bb.min.ToString("F0")+"-"+bb.max.ToString("F0")+" size "+bb.size.ToString("F1"):""));
   }
   return sb.ToString();
  }
  static string NecroScan()
  {
   var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/EmaceArt/NecroPOLY Dark Corners/Scenes/Necropoly free demo.unity",UnityEditor.SceneManagement.OpenSceneMode.Additive);var sb=new StringBuilder();
   try
   {
    Bounds B(GameObject g){var rs=g.GetComponentsInChildren<Renderer>();if(rs.Length==0)return new Bounds(g.transform.position,Vector3.zero);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
    foreach(var r in scene.GetRootGameObjects()){var b=B(r);sb.AppendLine(r.name+" ch"+r.transform.childCount+" rend"+r.GetComponentsInChildren<Renderer>().Length+" pos"+r.transform.position.ToString("F1")+" scale"+r.transform.localScale.ToString("F1")+" bounds "+b.min.ToString("F0")+"-"+b.max.ToString("F0")+(r.GetComponentsInChildren<Light>().Length>0?" lights"+r.GetComponentsInChildren<Light>().Length:""));
     if(r.transform.childCount<40)foreach(Transform c in r.transform){var cb=B(c.gameObject);var src=PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject);sb.AppendLine("   "+c.name+" ["+(src?src.name:"-")+"] ch"+c.childCount+" "+cb.min.ToString("F0")+"-"+cb.max.ToString("F0"));}}
    var counts=new System.Collections.Generic.Dictionary<string,int>();
    foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true))){if(!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))continue;var src=PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);var k=src?src.name:"?";counts[k]=counts.TryGetValue(k,out var c)?c+1:1;}
    sb.AppendLine("PREFABS: "+string.Join(", ",counts.OrderByDescending(kv=>kv.Value).Select(kv=>kv.Key+"x"+kv.Value)));
    sb.AppendLine("render "+RenderSettings.skybox+" fog "+RenderSettings.fog+" "+RenderSettings.fogColor+" amb "+RenderSettings.ambientMode);
   }
   finally{UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);}
   return sb.ToString();
  }
  /// <summary>Driver's-eye picture of a pack car (same placement as the race driver) on a grey floor: Library/cockpit.png.</summary>
  static bool CockpitBoth,CockpitSide,CockpitCabin,CockpitReal;
  static string Cockpit(int index,float seatY,float seatZ)
  {
   var sb=new StringBuilder();var made=new System.Collections.Generic.List<GameObject>();
   try
   {
    var names=new[]{"Car","Car_1","Car_2","Car_3"};var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Race Car Package/Prefab/"+names[index%4]+".prefab");
    var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);made.Add(floor);floor.transform.position=Vector3.down*.42f;floor.transform.localScale=Vector3.one*10;
    var car=new GameObject("car").transform;made.Add(car.gameObject);var holder=new GameObject("Car model").transform;holder.SetParent(car,false);
    var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab);model.transform.SetParent(holder,false);model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.Euler(0,180,0);
    bool any=false;var bounds=new Bounds();foreach(var r in model.GetComponentsInChildren<Renderer>()){var b=r.bounds;if(!any){bounds=b;any=true;}else bounds.Encapsulate(b);}
    float scale=Mathf.Clamp(4.9f/Mathf.Max(.5f,bounds.size.z),.2f,5f);if(Mathf.Abs(scale-1)<.25f)scale=1;model.transform.localScale*=scale;bounds=new Bounds(bounds.center*scale,bounds.size*scale);
    model.transform.localPosition=new Vector3(-bounds.center.x,-.42f-bounds.min.y,-bounds.center.z);
    foreach(var mf in model.GetComponentsInChildren<MeshFilter>()){var mr=mf.GetComponent<MeshRenderer>();var mesh=mf.sharedMesh;var vs=mesh.vertices;var ns=mesh.normals;for(int sm=0;sm<mesh.subMeshCount;sm++){var ids=mesh.GetTriangles(sm);var b=new Bounds(car.InverseTransformPoint(mf.transform.TransformPoint(vs[ids[0]])),Vector3.zero);int up=0,down=0;for(int t=0;t<ids.Length;t+=3){var w0=mf.transform.TransformPoint(vs[ids[t]]);var w1=mf.transform.TransformPoint(vs[ids[t+1]]);var w2=mf.transform.TransformPoint(vs[ids[t+2]]);var c=(w0+w1+w2)/3;b.Encapsulate(car.InverseTransformPoint(w0));var n=Vector3.Cross(w1-w0,w2-w0);if(c.z>1.1f&&c.z<2.3f&&Mathf.Abs(c.x)<.4f&&c.y>.4f){if(n.y>0)up++;else down++;}}sb.Append("SUB "+mf.name+"#"+sm+" "+(sm<mr.sharedMaterials.Length?mr.sharedMaterials[sm].name:"?")+" tris "+ids.Length/3+" bounds "+b.min.ToString("F2")+"-"+b.max.ToString("F2")+" bonnetTris up/down "+up+"/"+down+"; ");}}
    {var from=new Vector3(0,seatY,seatZ);foreach(var target in new[]{new Vector3(0,.8f,1.6f),new Vector3(.3f,.75f,2f),new Vector3(0,.7f,2.2f)}){var dir=(target-from).normalized;sb.Append("RAY to "+target.ToString("F1")+": ");
     foreach(var mf in model.GetComponentsInChildren<MeshFilter>()){if(mf.name.ToLowerInvariant().StartsWith("wheel"))continue;var mesh=mf.sharedMesh;var vs=mesh.vertices;var ids=mesh.triangles;
      for(int t=0;t<ids.Length;t+=3){var a0=mf.transform.TransformPoint(vs[ids[t]]);var a1=mf.transform.TransformPoint(vs[ids[t+1]]);var a2=mf.transform.TransformPoint(vs[ids[t+2]]);var e1=a1-a0;var e2=a2-a0;var pv=Vector3.Cross(dir,e2);float det=Vector3.Dot(e1,pv);if(Mathf.Abs(det)<1e-9f)continue;float inv=1/det;var tv=from-a0;float u=Vector3.Dot(tv,pv)*inv;if(u<0||u>1)continue;var qv=Vector3.Cross(tv,e1);float v=Vector3.Dot(dir,qv)*inv;if(v<0||u+v>1)continue;float d=Vector3.Dot(e2,qv)*inv;if(d<=0)continue;var n=Vector3.Cross(e1,e2);var hit=from+dir*d;
       sb.Append("d"+d.ToString("F2")+" y"+hit.y.ToString("F2")+" z"+hit.z.ToString("F2")+(Vector3.Dot(n,dir)<0?" FRONT":" back")+" | ");}}
     sb.Append("; ");}}
    if(CockpitBoth)foreach(var r in model.GetComponentsInChildren<Renderer>()){var ms=r.sharedMaterials;for(int m=0;m<ms.Length;m++){ms[m]=new Material(ms[m]);ms[m].SetFloat("_Cull",0);sb.Append("[cull "+ms[m].name+" "+ms[m].shader.name+"] ");}r.sharedMaterials=ms;}
    sb.Append("size "+bounds.size+" scale "+scale+"; ");
    {var top=new float[14];var low=new float[14];var wide=new float[14];for(int i=0;i<14;i++){top[i]=-9;low[i]=9;}
     foreach(var mf in model.GetComponentsInChildren<MeshFilter>()){if(mf.name.ToLowerInvariant().StartsWith("wheel"))continue;foreach(var v in mf.sharedMesh.vertices){var w=car.InverseTransformPoint(mf.transform.TransformPoint(v));int k=Mathf.Clamp((int)((w.z+2.8f)/.4f),0,13);if(Mathf.Abs(w.x)<.3f){top[k]=Mathf.Max(top[k],w.y);low[k]=Mathf.Min(low[k],w.y);}wide[k]=Mathf.Max(wide[k],Mathf.Abs(w.x));}}
     sb.Append("PROFILE z:top/low(centre)/halfwidth ");for(int i=0;i<14;i++)sb.Append((i*.4f-2.8f).ToString("F1")+":"+top[i].ToString("F2")+"/"+low[i].ToString("F2")+"/"+wide[i].ToString("F2")+" ");sb.Append("; ");}
    foreach(var r in model.GetComponentsInChildren<Renderer>())sb.Append(r.name+" "+r.bounds.min.ToString("F2")+"-"+r.bounds.max.ToString("F2")+"; ");
    var cam=new GameObject("cam").AddComponent<Camera>();made.Add(cam.gameObject);var sun=new GameObject("sun").AddComponent<Light>();made.Add(sun.gameObject);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(50,30,0);cam.fieldOfView=90;cam.nearClipPlane=.05f;cam.transform.SetPositionAndRotation(new Vector3(CockpitReal?-.4f:0,seatY,seatZ),Quaternion.Euler(seatZ<-3?Mathf.Atan2(seatY,-seatZ)*Mathf.Rad2Deg:10,0,0));
    if(CockpitSide){cam.orthographic=true;cam.orthographicSize=1.6f;cam.transform.SetPositionAndRotation(new Vector3(-6,.5f,0),Quaternion.Euler(0,90,0));
     foreach(var y in new[]{.62f,.98f,1.15f}){var m=GameObject.CreatePrimitive(PrimitiveType.Sphere);made.Add(m);m.transform.position=new Vector3(-1.5f,y,-.4f);m.transform.localScale=Vector3.one*.08f;}
     for(int g=-3;g<=3;g++){var m=GameObject.CreatePrimitive(PrimitiveType.Cube);made.Add(m);m.transform.position=new Vector3(-1.5f,-.42f,g);m.transform.localScale=new Vector3(.02f,.1f,.02f);}}
    if(CockpitCabin){void Box(Vector3 p,Vector3 sz,float rx,float g){var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.transform.SetParent(holder,false);b.transform.localPosition=p;b.transform.localScale=sz;b.transform.localRotation=Quaternion.Euler(rx,0,0);var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=new Color(g,g,g+.02f);b.GetComponent<Renderer>().sharedMaterial=m;}
     Box(new Vector3(0,.79f,.72f),new Vector3(1.95f,.18f,.9f),0,.08f);Box(new Vector3(0,.89f,.55f),new Vector3(1.7f,.03f,.5f),0,.17f);Box(new Vector3(0,1.19f,-.45f),new Vector3(1.8f,.03f,.9f),0,.17f);
     Box(new Vector3(0,.02f,-.25f),new Vector3(1.95f,.04f,2.5f),0,.08f);Box(new Vector3(0,.36f,1.12f),new Vector3(1.95f,.72f,.06f),0,.08f);
     foreach(int side in new[]{-1,1}){Box(new Vector3(side*.97f,.46f,-.2f),new Vector3(.06f,.56f,2.2f),0,.17f);Box(new Vector3(side*.93f,.73f,-.2f),new Vector3(.12f,.04f,2.2f),0,.08f);Box(new Vector3(side*.86f,1.04f,.45f),new Vector3(.05f,.05f,.98f),20,.08f);}}
    if(CockpitReal)
    {
     // The game's own cockpit: a driver component on a stand-in car, with a track that has the pack cars.
     var rig=new GameObject("driver rig");made.Add(rig);var trackGo=new GameObject("track");made.Add(trackGo);var tr=trackGo.AddComponent<MayhemVR.MayhemRaceTrack>();tr.carPrefabs=new[]{prefab};
     var drv=rig.AddComponent<MayhemVR.MayhemRaceDriver>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;var type=typeof(MayhemVR.MayhemRaceDriver);
     type.GetField("car",flags).SetValue(drv,car);type.GetField("track",flags).SetValue(drv,tr);
     type.GetMethod("BuildCabin",flags).Invoke(drv,new object[]{holder,new Color(.15f,.25f,.8f)});type.GetMethod("BuildWheel",flags).Invoke(drv,null);type.GetMethod("BuildMirror",flags).Invoke(drv,null);var mc=(Camera)type.GetField("mirrorCam",flags).GetValue(drv);mc.Render();
     foreach(var rr in model.GetComponentsInChildren<Renderer>())rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
     sb.Append("[real cabin] ");foreach(var rr in car.GetComponentsInChildren<Renderer>()){if(rr.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)continue;var bb=rr.bounds;if(bb.size.magnitude>1.2f)sb.Append("{"+rr.name+" "+bb.min.ToString("F2")+"-"+bb.max.ToString("F2")+"} ");}
    }
    // Lift the test rig well above whatever scene is open, so its road and terrain don't cover the car.
    var lift=Vector3.up*400;car.position+=lift;floor.transform.position+=lift;cam.transform.position+=lift;
    var rt=new RenderTexture(1280,720,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();RenderTexture.active=null;
    System.IO.File.WriteAllBytes("Library/cockpit.png",tex.EncodeToPNG());cam.targetTexture=null;rt.Release();
   }
   finally{foreach(var g in made)if(g!=null)UnityEngine.Object.DestroyImmediate(g);}
   return sb.ToString();
  }
  /// <summary>Top-down pictures of prefabs in a contact sheet (+Z up in the picture), for checking how tiles join.</summary>
  static string Sheet(string file,string[] folders)
  {
   var paths=folders.SelectMany(f=>AssetDatabase.FindAssets("t:Prefab",new[]{f.Replace('|',' ')}).Select(AssetDatabase.GUIDToAssetPath)).ToList();
   const int cell=256;int cols=6,rows=(paths.Count+cols-1)/cols;var sheet=new Texture2D(cols*cell,rows*cell,TextureFormat.RGB24,false);
   var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();var sb=new StringBuilder();
   var camGo=new GameObject("cam");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo,scene);var cam=camGo.AddComponent<Camera>();cam.scene=scene;cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.2f,.1f,.25f);
   var lightGo=new GameObject("light");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightGo,scene);var light=lightGo.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;lightGo.transform.rotation=Quaternion.Euler(60,30,0);
   var rt=new RenderTexture(cell,cell,24);cam.targetTexture=rt;var tex=new Texture2D(cell,cell,TextureFormat.RGB24,false);
   for(int i=0;i<paths.Count;i++)
   {
    var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]),scene);
    var rs=go.GetComponentsInChildren<Renderer>();if(rs.Length==0){UnityEngine.Object.DestroyImmediate(go);continue;}
    var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);float half=Mathf.Max(b.extents.x,b.extents.z,1)*1.05f;
    cam.orthographicSize=half;cam.transform.SetPositionAndRotation(new Vector3(0,b.max.y+20,0),Quaternion.Euler(90,0,0));cam.farClipPlane=b.size.y+60;
    if(file.StartsWith("front")){cam.orthographicSize=Mathf.Max(b.extents.x,b.extents.y)*1.05f;cam.transform.SetPositionAndRotation(new Vector3(b.center.x,b.center.y,b.min.z-30),Quaternion.identity);cam.farClipPlane=b.size.z+80;}
    cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,cell,cell),0,0);tex.Apply();RenderTexture.active=null;
    sheet.SetPixels((i%cols)*cell,(rows-1-i/cols)*cell,cell,cell,tex.GetPixels());
    sb.AppendLine(i+": "+Path.GetFileNameWithoutExtension(paths[i])+" (view half-size "+half.ToString("F1")+")");UnityEngine.Object.DestroyImmediate(go);
   }
   sheet.Apply();File.WriteAllBytes(Lib(file+".png"),sheet.EncodeToPNG());UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);rt.Release();
   return sb.ToString();
  }
  /// <summary>Driver's-eye shots round a race map plus a high view, in one picture (Library/views_KEY.png).</summary>
  static string Views(string key,int offset)
  {
   var map=MayhemRaceTrackBuilder.RaceMaps.FirstOrDefault(m=>m.key==key);string path=map!=null?map.Path:"Assets/Scenes/Stage_11.unity";
   using var hide=new MayhemRaceTrackBuilder.OnlyScene();
   var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path,UnityEditor.SceneManagement.OpenSceneMode.Additive);var previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
   try
   {
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);DynamicGI.UpdateEnvironment();if(offset<0)foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>())){t.drawInstanced=false;t.basemapDistance=5000;}
    var track=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MayhemRaceTrack>(true)).First();
    const int w=640,h=360;int cols=3,rows=3;var sheet=new Texture2D(w*cols,h*rows,TextureFormat.RGB24,false);
    var go=new GameObject("View camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);var cam=go.AddComponent<Camera>();cam.scene=scene;cam.fieldOfView=75;cam.nearClipPlane=.2f;cam.farClipPlane=3000;cam.clearFlags=CameraClearFlags.Skybox;
    var rt=new RenderTexture(w,h,24);cam.targetTexture=rt;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
    for(int k=0;k<rows*cols;k++)
    {
     if(k==rows*cols-1){var b=new Bounds(track.Point(0),Vector3.zero);for(int i=0;i<track.Count;i++)b.Encapsulate(track.Point(i));cam.fieldOfView=60;go.transform.position=b.center+new Vector3(0,Mathf.Max(b.size.x,b.size.z)*.75f,-Mathf.Max(b.size.x,b.size.z)*.55f);go.transform.LookAt(b.center);}
     else{int i=track.Wrap(Mathf.Max(0,offset)+k*track.Count/(rows*cols-1));go.transform.position=track.Point(i)+Vector3.up*3.2f-track.Forward(i)*9;go.transform.rotation=Quaternion.LookRotation(track.Point(i+5)+Vector3.up*1.5f-go.transform.position);}
     var request=new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=rt};
     if(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam,request))UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,request);else cam.Render();
     RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();RenderTexture.active=null;sheet.SetPixels((k%cols)*w,(rows-1-k/cols)*h,w,h,tex.GetPixels());
    }
    sheet.Apply();File.WriteAllBytes(Lib("views_"+key+".png"),sheet.EncodeToJPG(85));UnityEngine.Object.DestroyImmediate(go);rt.Release();
    return "saved views_"+key+".png ambient "+RenderSettings.ambientMode+" "+RenderSettings.ambientSkyColor+" "+RenderSettings.ambientEquatorColor+" fog "+RenderSettings.fogColor+" "+RenderSettings.fogDensity+" sun "+(RenderSettings.sun?RenderSettings.sun.color+" "+RenderSettings.sun.intensity+" "+RenderSettings.sun.transform.eulerAngles:"none")+" sky "+(RenderSettings.skybox?RenderSettings.skybox.name:"none")+" terrains "+string.Join(",",scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>()).Select(t=>t.name+":"+t.materialTemplate.name+":"+t.drawInstanced));
   }
   finally{if(previous.IsValid())UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);}
  }
  static string Measure(string[] folders)
  {
   var sb=new StringBuilder();
   foreach(var folder in folders)
   foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{folder.Replace('|',' ')}))
   {
    var p=AssetDatabase.GUIDToAssetPath(guid);var go=AssetDatabase.LoadAssetAtPath<GameObject>(p);if(go==null)continue;
    var rs=go.GetComponentsInChildren<Renderer>();if(rs.Length==0){sb.AppendLine(p+" no renderers");continue;}
    var inst=(GameObject)PrefabUtility.InstantiatePrefab(go);inst.transform.position=Vector3.zero;inst.transform.rotation=Quaternion.identity;
    var b=inst.GetComponentsInChildren<Renderer>()[0].bounds;foreach(var r in inst.GetComponentsInChildren<Renderer>())b.Encapsulate(r.bounds);
    int cols=inst.GetComponentsInChildren<Collider>().Length;UnityEngine.Object.DestroyImmediate(inst);
    sb.AppendLine(Path.GetFileNameWithoutExtension(p)+"  size "+b.size.ToString("F1")+"  centre "+b.center.ToString("F1")+"  colliders "+cols);
   }
   return sb.ToString();
  }
 }
}
