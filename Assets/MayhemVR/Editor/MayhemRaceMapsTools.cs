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
    case "cockpit":return Cockpit(int.Parse(parts[1]),float.Parse(parts[2],System.Globalization.CultureInfo.InvariantCulture),float.Parse(parts[3],System.Globalization.CultureInfo.InvariantCulture));
    case "necroscan":return NecroScan();
    case "chunks":return Chunks();
    case "packsizes":{var sb=new StringBuilder();foreach(var g in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/EmaceArt/NecroPOLY Dark Corners/Prefabs/Assets"})){var pf=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));var rs=pf.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);sb.AppendLine(pf.name+" "+b.min.ToString("F1")+"-"+b.max.ToString("F1")+" col"+pf.GetComponentsInChildren<Collider>(true).Length+" light"+pf.GetComponentsInChildren<Light>(true).Length+" mat "+rs[0].sharedMaterial?.name);}return sb.ToString();}
    case "necro":return MayhemDarkCornersBuilder.Build();
    case "views":return Views(parts[1],parts.Length>2?int.Parse(parts[2]):0);
    case "sheet":return Sheet(parts[1],parts.Skip(2).ToArray());
    case "build":return MayhemRaceTrackBuilder.BuildMaps(parts.Length>1?parts[1]:"all");
    case "capture":return MayhemRaceTrackBuilder.CaptureMapPictures(parts.Length>1?parts[1]:"all");
    default:return "unknown command";
   }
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
    sb.Append("size "+bounds.size+" scale "+scale+"; ");
    foreach(var r in model.GetComponentsInChildren<Renderer>())sb.Append(r.name+" "+r.bounds.min.ToString("F2")+"-"+r.bounds.max.ToString("F2")+"; ");
    var cam=new GameObject("cam").AddComponent<Camera>();made.Add(cam.gameObject);var sun=new GameObject("sun").AddComponent<Light>();made.Add(sun.gameObject);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(50,30,0);cam.fieldOfView=90;cam.nearClipPlane=.05f;cam.transform.SetPositionAndRotation(new Vector3(0,seatY,seatZ),Quaternion.Euler(10,0,0));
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
