using System.Collections.Generic;using System.Linq;using System.Text;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Stage_18 "Dark Corners": Jan's NecroPOLY Dark Corner diorama made four times bigger (twice as wide and deep) as a
 /// paintball / flag / deathmatch map. The diorama keeps its layout; around it a graveyard ring filled from the same pack
 /// (cemetery blocks, dead trees, lanterns, pumpkins, ruins, hillocks), and a new fence of ruined walls at the outer edge.
 /// </summary>
 public static class MayhemDarkCornersBuilder
 {
  public const string ScenePath="Assets/Scenes/Stage_18.unity";
  const string Pack="Assets/EmaceArt/NecroPOLY Dark Corners/Prefabs/";
  internal const float Scale=2;
  static System.Random rnd;
  static GameObject P(string relative)=>AssetDatabase.LoadAssetAtPath<GameObject>(Pack+relative+".prefab");
  [MenuItem("Mayhem VR/Build Dark Corners Map (Stage 18)")]static void Menu()=>Debug.Log(Build());
  public static string Build()
  {
   rnd=new System.Random(1801);var log=new StringBuilder();
   Scene scene;bool untitled=SceneManager.GetActiveScene().path=="";
   if(untitled&&!System.IO.File.Exists(ScenePath))AssetDatabase.CopyAsset("Assets/EmaceArt/NecroPOLY Dark Corners/Scenes/New Scene.unity",ScenePath); // Unity refuses a new scene next to an untitled one
   if(System.IO.File.Exists(ScenePath)&&untitled){scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);foreach(var r in scene.GetRootGameObjects())Object.DestroyImmediate(r);}
   else{var open=SceneManager.GetSceneByPath(ScenePath);if(open.IsValid()&&open.isLoaded&&SceneManager.sceneCount>1)EditorSceneManager.CloseScene(open,true);scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);}
   var previous=SceneManager.GetActiveScene();
   try
   {
    SceneManager.SetActiveScene(scene);
    var root=new GameObject("Dark Corners").transform;
    Build(root,log);
    EditorSceneManager.SaveScene(scene,ScenePath);MayhemRaceTrackBuilder.RegisterScene(ScenePath);AssetDatabase.SaveAssets();
   }
   finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
   return log.ToString();
  }
  // Map edges. The diorama (about 100 x 107 m, plateau 12 m up, open slope to the south) sits in the middle; the walled
  // map around it is about 210 x 228 m, four times the diorama's area.
  const float West=-140,East=140,South=-158,North=138,GroundY=1.8f;
  // Gravestone field: rows of headstones and crosses in the far south, nothing else in it.
  static readonly Rect GraveField=new Rect(-44,-152,88,36);
  static readonly List<(Vector2 c,float r)> taken=new List<(Vector2,float)>();
  static bool Free(Vector2 p,float r){if(p.x>-56&&p.x<50&&p.y>-60&&p.y<57)return false;if(p.x>GraveField.xMin-r&&p.x<GraveField.xMax+r&&p.y>GraveField.yMin-r&&p.y<GraveField.yMax+r)return false;if(p.x<West+5||p.x>East-5||p.y<South+5||p.y>North-5)return false;foreach(var t in taken)if((t.c-p).magnitude<t.r+r)return false;return true;}
  static float R(float a,float b)=>a+(float)rnd.NextDouble()*(b-a);
  static GameObject Put(string prefab,Transform parent,Vector3 pos,float yaw,float scale=1)
  {
   var src=P(prefab);if(src==null){Debug.LogWarning("Dark Corners: missing "+prefab);return null;}
   var g=(GameObject)PrefabUtility.InstantiatePrefab(src,parent);g.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));g.transform.localScale=Vector3.one*scale;return g;
  }
  static void Build(Transform root,StringBuilder log)
  {
   taken.Clear();
   var comp=Put("NecroPOLY Chunks/EA_DarkCorner_01a_Comp_PRE",root,Vector3.zero,0);
   // One big ground sheet from the pack, centred under the map.
   var sheet=Put("Assets/Ground/necroPOLY_Ground_01a_PRE",root,new Vector3(171,GroundY-.2f,270),0);
   if(sheet!=null)
   {
    var gb=Bounds(sheet);float sx=Mathf.Max(20,gb.size.x),sz=Mathf.Max(20,gb.size.z);int tiles=0;
    for(float ox=-3*sx;ox<=3*sx;ox+=sx)for(float oz=-3*sz;oz<=3*sz;oz+=sz)
    {
     if(ox==0&&oz==0)continue;var c=new Vector2(gb.center.x+ox,gb.center.z+oz);
     if(c.x+sx/2<West-20||c.x-sx/2>East+20||c.y+sz/2<South-20||c.y-sz/2>North+20)continue;
     Put("Assets/Ground/necroPOLY_Ground_01a_PRE",root,new Vector3(171+ox,GroundY-.2f,270+oz),0);tiles++;
    }
    log.Append("ground "+gb.size.x.ToString("F0")+"x"+gb.size.z.ToString("F0")+" +"+tiles+" tiles; ");
   }
   // Every ground mesh gets a collider, and a flat safety floor sits just under the ground so nobody falls through a seam.
   foreach(var mf in root.GetComponentsInChildren<MeshFilter>())if(mf.GetComponent<Collider>()==null&&mf.sharedMesh!=null&&!mf.name.Contains("LOD1")&&!mf.name.Contains("LOD2")&&(mf.transform.IsChildOf(comp.transform)?mf.GetComponentInParent<Collider>()==null&&comp.GetComponentsInChildren<Collider>().Length==0:true))mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
   var safety=new GameObject("Safety floor").AddComponent<BoxCollider>();safety.transform.SetParent(root,false);safety.transform.position=new Vector3((West+East)/2,GroundY-1.4f,(South+North)/2);safety.size=new Vector3(East-West+20,2,North-South+20);
   var yard=new GameObject("Graveyard ring").transform;yard.SetParent(root,false);
   // Three walled cemetery blocks: two in the big south yard, one behind the plateau.
   foreach(var (pos,yaw) in new[]{(new Vector2(-64,-90),0f),(new Vector2(64,-90),180f),(new Vector2(0,82),90f)}){Put("NecroPOLY Chunks/Cementry_Merged_PRE",yard,new Vector3(pos.x,GroundY-.05f,pos.y),yaw);taken.Add((pos,27));}
   // Team bases west and east, cobbled paths from each base round to the south yard and the north block.
   var spawnA=new Vector2(-90,-8);var spawnB=new Vector2(90,-8);taken.Add((spawnA,11));taken.Add((spawnB,11));
   var paths=new[]{new[]{spawnA,new Vector2(-80,-62),new Vector2(-30,-68),new Vector2(0,-72)},new[]{spawnB,new Vector2(80,-62),new Vector2(30,-68),new Vector2(0,-72)},
                   new[]{spawnA,new Vector2(-78,62),new Vector2(-30,70)},new[]{spawnB,new Vector2(78,62),new Vector2(30,70)},new[]{new Vector2(0,-72),new Vector2(0,-114)}};
   var road=new GameObject("Cobbled paths").transform;road.SetParent(yard,false);
   foreach(var path in paths)for(int i=0;i+1<path.Length;i++){var d=path[i+1]-path[i];float len=d.magnitude;float yaw=Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg;for(float t=0;t<len;t+=6.5f){var q=path[i]+d.normalized*t;Put("Assets/Ground/EA01_Env_Road_Cobble_Moss_06b_PRE",road,new Vector3(q.x,GroundY-.12f,q.y),yaw+(rnd.Next(2)*180));taken.Add((q,3.2f));}}
   // Lanterns along the paths, every few tiles.
   var lamps=new GameObject("Lanterns").transform;lamps.SetParent(yard,false);string[] lanterns={"Assets/Props/EA_Exterior_Lantern_Solid_01a_PRE","Assets/Props/EA_Exterior_Lantern_Solid_01b_PRE","Assets/Props/EA_Exterior_Lantern_Solid_01c_PRE"};
   int lampCount=0;foreach(var path in paths)for(int i=0;i+1<path.Length;i++){var d=path[i+1]-path[i];var side=new Vector2(d.y,-d.x).normalized;for(float t=10;t<d.magnitude-4;t+=26){var q=path[i]+d.normalized*t+side*(lampCount%2==0?5:-5);if(!Free(q,1.5f))continue;Put(lanterns[lampCount%3],lamps,new Vector3(q.x,GroundY,q.y),R(0,360));taken.Add((q,2));lampCount++;}}
   // Dead trees, ruined walls (cover), roots, hillocks, pumpkins, grass and mud patches.
   Scatter(yard,"Trees",new[]{"Assets/Nature/Trees/EA03_Environment_Nature_Tree_1b_PRE","Assets/Nature/Trees/EA_Environment_Nature_Tree_3a_PRE","Assets/Nature/Trees/EA_Environment_Nature_Tree_3c_PRE","Assets/Nature/Trees/EA_Environment_Nature_Tree_4a_PRE","Assets/Nature/Trees/EA_Nature_Tree_12d_PRE"},22,6);
   var cover=new GameObject("Ruined walls - cover").transform;cover.SetParent(yard,false);int walls=0;
   for(int tries=0;tries<1500&&walls<84;tries++){var q=new Vector2(R(West,East),R(South,North));if(!Free(q,4.5f))continue;float yaw=R(0,360);int n=1+rnd.Next(3);var dir=new Vector2(Mathf.Sin(yaw*Mathf.Deg2Rad),Mathf.Cos(yaw*Mathf.Deg2Rad));bool ok=true;for(int j=0;j<n;j++)ok&=Free(q+new Vector2(dir.y,-dir.x)*6*j,4);if(!ok)continue;for(int j=0;j<n;j++){var w=q+new Vector2(dir.y,-dir.x)*6*j;Put("Assets/Ruins/EA_Arch_Wall04_Ruin_01b_PRE",cover,new Vector3(w.x,GroundY-.05f,w.y),yaw+(j%2)*180);taken.Add((w,4));}walls+=n;}
   Scatter(yard,"Kerbs and roots",new[]{"Assets/Roads/EA_Exterior_Kerb_Dirt_01d_PRE","Assets/Nature/EA_Environment_Nature_Root_2c_PRE","Assets/Nature/EA_Nature_Tree_Root_1b_PRE","Assets/Nature/EA_Swamp_Root_04d_PRE"},18,4);
   Scatter(yard,"Hillocks and mud",new[]{"Assets/Ground/EA03_Environment_Hillock_01c_PRE","Assets/Ground/EA03_Environment_Mud_02_PRE","Assets/Ground/EA03_Environment_Mud_04_PRE","Assets/Ground/EA_Swamp_Dirt_Root_04a_PRE","Assets/Roads/EA_Swamp_Stones_04c_PRE","Assets/Nature/EA_Swamp_Stones_02a_PRE"},40,4.5f);
   Scatter(yard,"Pumpkins and candles",new[]{"Assets/Halloween/EA_Pumpkin_01a_PRE","Assets/Halloween/EA_Pumpkin_01b_PRE","Assets/Halloween/EA_Pumpkin_01c_PRE","Assets/Halloween/EA_Pumpkin_Candle_02a_PRE","Assets/Halloween/EA_Pumpkin_Candle_02b_PRE","Assets/Halloween/EA_Candle_01c_PRE"},26,1.6f);
   Scatter(yard,"Grass",new[]{"Assets/Nature/EA_Swamp_Grass_01f_PRE","Assets/Nature/EA_Swamp_Grass_02e_PRE","Assets/Nature/EA_Swamp_Grass_04a_PRE","Assets/Nature/EA_Swamp_Grass_04c_PRE","Assets/Nature/EA_Swamp_Leaf_01b_PRE","Assets/Nature/EA_Swamp_LeafFruits_01a_PRE","Assets/Ground/EA_Swamp_Grass_Hill_Dead_01c_PRE","Assets/Ground/EA_Swamp_Grass_Hill_Dead_01d_PRE"},110,1.4f,false);
   BuildGraveField(root,log);
   // The new fence: a ring of ruined walls with a lantern at every corner and every 42 m, plus an invisible wall.
   var fence=new GameObject("Outer fence").transform;fence.SetParent(root,false);
   var corners=new[]{new Vector2(West,South),new Vector2(East,South),new Vector2(East,North),new Vector2(West,North)};int fenceLamps=0;
   for(int c=0;c<4;c++){var a0=corners[c];var a1=corners[(c+1)%4];var d=a1-a0;float len=d.magnitude;float yaw=Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg-90;
    for(float t=3;t<len;t+=5.8f){var q=a0+d.normalized*t;Put("Assets/Ruins/EA_Arch_Wall04_Ruin_01b_PRE",fence,new Vector3(q.x,GroundY-.05f,q.y),yaw+((int)(t/5.8f)%2)*180).transform.localScale=new Vector3(1,1.6f,1);}
    for(float t=0;t<len-10;t+=42){var q=a0+d.normalized*t+(Vector2.zero-a0).normalized*3.5f*(t==0?1:0)+new Vector2(-d.y,d.x).normalized*(t==0?0:2.5f);Put(lanterns[fenceLamps%3],fence,new Vector3(q.x,GroundY,q.y),R(0,360));fenceLamps++;}
    var wall=new GameObject("Boundary wall").AddComponent<BoxCollider>();wall.transform.SetParent(fence,false);var mid=(a0+a1)/2+new Vector2(-d.y,d.x).normalized*-1.5f;wall.transform.SetPositionAndRotation(new Vector3(mid.x,GroundY+15,mid.y),Quaternion.Euler(0,yaw+90,0));wall.size=new Vector3(2,30,len+6);}
   SettleOnGround(root,yard,log);
   // Lights: the pack puts two or three point lights in every lantern and pumpkin. Keep one light in each added lantern
   // and in every third pumpkin, all without shadows, so the Quest copes.
   int kept=0,dropped=0;
   foreach(var g in yard.GetComponentsInChildren<Transform>().Concat(fence.GetComponentsInChildren<Transform>()).Where(t=>PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).Select(t=>t.gameObject).ToList())
   {var ls=g.GetComponentsInChildren<Light>(true);if(ls.Length==0)continue;bool lantern=g.name.Contains("Lantern");bool keep=lantern||(kept+dropped)%3==0;for(int i=0;i<ls.Length;i++){if(keep&&i==0){ls[i].shadows=LightShadows.None;kept++;}else{Object.DestroyImmediate(ls[i]);dropped++;}}}
   foreach(var l in comp.GetComponentsInChildren<Light>(true))l.shadows=LightShadows.None;
   log.Append("lanterns "+lampCount+"+"+fenceLamps+", walls "+walls+", lights kept "+kept+" dropped "+dropped+", diorama lights "+comp.GetComponentsInChildren<Light>(true).Length+"; ");
   // Night: the pack's dark blue sky, a dim moon and blue-grey fog.
   var sky=AssetDatabase.LoadAssetAtPath<Material>("Assets/EmaceArt/NecroPOLY Dark Corners/Sky/Sunless_BlueSky_01.mat");if(sky!=null)RenderSettings.skybox=sky;
   RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.42f,.46f,.6f);RenderSettings.ambientEquatorColor=new Color(.3f,.31f,.38f);RenderSettings.ambientGroundColor=new Color(.16f,.15f,.16f);
   RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.24f,.27f,.34f);RenderSettings.fogDensity=.0045f;
   var moon=new GameObject("Moonlight").AddComponent<Light>();moon.type=LightType.Directional;moon.color=new Color(.72f,.78f,1f);moon.intensity=.75f;moon.shadows=LightShadows.Soft;moon.transform.rotation=Quaternion.Euler(48,-130,0);
   // Mayhem stage: teams start west and east, flag fight around the plateau.
   var stage=new GameObject("Mayhem Stage - Dark Corners").AddComponent<MayhemStage>();stage.stageName="Dark Corners";stage.groundedMovement=true;
   stage.availableMissions=new[]{MayhemMission.HiddenFlag,MayhemMission.Deathmatch};stage.playAreaCenter=new Vector3((West+East)/2,GroundY,(South+North)/2);stage.playAreaSize=new Vector2(East-West-8,North-South-8);stage.mission=MayhemMission.Random;
   Transform Marker(string name,Vector3 pos,float yaw){var t=new GameObject(name).transform;t.SetParent(stage.transform,false);t.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));return t;}
   stage.pvpSpawnA=Marker("PvP Spawn A - Blue (west)",new Vector3(spawnA.x,GroundY+.05f,spawnA.y),90);stage.pvpSpawnB=Marker("PvP Spawn B - Red (east)",new Vector3(spawnB.x,GroundY+.05f,spawnB.y),270);stage.playerSpawn=stage.pvpSpawnA;
   Physics.SyncTransforms();var top=Physics.Raycast(new Vector3(0,200,-20),Vector3.down,out var hit,400)?hit.point:new Vector3(0,12,-20);stage.battleCenter=Marker("Battle centre - plateau",top+Vector3.up*.8f,0);
   log.Append("plateau centre "+top.ToString("F1")+"; ");
   bool fog=RenderSettings.fog;RenderSettings.fog=false;Shot(new Vector3(0,150,-200),new Vector3(0,0,-20),"Library/necro_ov.png");Shot(new Vector3(-200,120,0),new Vector3(0,0,0),"Library/necro_ov2.png");RenderSettings.fog=fog;
   foreach(var (n,c,t) in new[]{("graves",new Vector3(-20,GroundY+7f,-108),new Vector3(0,0,-140)),("above",new Vector3(0,330,-21),new Vector3(0,0,-20)),("west",new Vector3(-40,GroundY+12f,-62),new Vector3(-64,2,-90)),("blue",new Vector3(spawnA.x,GroundY+1.7f,spawnA.y),new Vector3(0,8,-8)),("south",new Vector3(0,GroundY+1.7f,-112),new Vector3(0,10,0)),("top",top+Vector3.up*1.7f+Vector3.back*25,new Vector3(0,6,-110))})Shot(c,t,"Library/necro_"+n+".png");
  }
  static Material GraveMat(string name,Color c)
  {
   string path="Assets/MayhemVR/Materials/Dark Corners "+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.12f);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
  }
  static GameObject Block(Transform parent,string name,PrimitiveType type,Vector3 local,Vector3 scale,Material m,Quaternion rot)
  {var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=local;g.transform.localRotation=rot;g.transform.localScale=scale;g.GetComponent<Renderer>().sharedMaterial=m;g.isStatic=true;return g;}
  /// Low-poly headstones, crosses and a few slabs in tidy, slightly crooked rows, with an aisle down the middle.
  static void BuildGraveField(Transform root,StringBuilder log)
  {
   var field=new GameObject("Gravestone field").transform;field.SetParent(root,false);
   var stone=GraveMat("Gravestone",new Color(.46f,.48f,.52f));var dark=GraveMat("Gravestone dark",new Color(.3f,.31f,.35f));var moss=GraveMat("Grave moss",new Color(.24f,.3f,.2f));
   int count=0;
   for(float z=GraveField.yMin+3;z<GraveField.yMax-2;z+=4.2f)
    for(float x=GraveField.xMin+3;x<GraveField.xMax-2;x+=3.1f)
    {
     if(Mathf.Abs(x)<3.2f)continue; // aisle
     if(rnd.NextDouble()<.12)continue;
     var g=new GameObject("Grave").transform;g.SetParent(field,false);g.position=new Vector3(x+R(-.4f,.4f),GroundY-.02f,z+R(-.3f,.3f));
     g.rotation=Quaternion.Euler(R(-6,6),R(-8,8)+(rnd.NextDouble()<.5?0:180),R(-5,5));var m=rnd.NextDouble()<.3?dark:stone;float h=R(.9f,1.4f);
     int kind=rnd.Next(4);
     if(kind==0){Block(g,"Headstone",PrimitiveType.Cube,new Vector3(0,h*.45f,0),new Vector3(.75f,h*.9f,.16f),m,Quaternion.identity);Block(g,"Rounded top",PrimitiveType.Cylinder,new Vector3(0,h*.9f,0),new Vector3(.75f,.08f,.75f),m,Quaternion.Euler(90,0,0));}
     else if(kind==1){Block(g,"Cross post",PrimitiveType.Cube,new Vector3(0,h*.6f,0),new Vector3(.16f,h*1.2f,.16f),m,Quaternion.identity);Block(g,"Cross arm",PrimitiveType.Cube,new Vector3(0,h*.9f,0),new Vector3(.62f,.15f,.15f),m,Quaternion.identity);}
     else if(kind==2){Block(g,"Slab headstone",PrimitiveType.Cube,new Vector3(0,h*.35f,0),new Vector3(.9f,h*.7f,.2f),m,Quaternion.identity);Block(g,"Slab cap",PrimitiveType.Cube,new Vector3(0,h*.72f,0),new Vector3(1f,.1f,.28f),dark,Quaternion.identity);}
     else{Block(g,"Leaning stone",PrimitiveType.Cube,new Vector3(0,h*.4f,0),new Vector3(.65f,h*.8f,.15f),m,Quaternion.Euler(R(8,16),0,0));}
     Block(g,"Grave mound",PrimitiveType.Cube,new Vector3(0,.06f,-1.05f),new Vector3(.9f,.14f,1.7f),moss,Quaternion.identity);
     count++;
    }
   // Low iron-grey kerb around the field so it reads as one place; gaps at the aisle ends.
   var kerb=GraveMat("Grave kerb",new Color(.36f,.37f,.4f));
   float yk=GroundY+.15f;Block(field,"Kerb west",PrimitiveType.Cube,new Vector3(GraveField.xMin,yk,GraveField.center.y),new Vector3(.3f,.5f,GraveField.height),kerb,Quaternion.identity);
   Block(field,"Kerb east",PrimitiveType.Cube,new Vector3(GraveField.xMax,yk,GraveField.center.y),new Vector3(.3f,.5f,GraveField.height),kerb,Quaternion.identity);
   foreach(float zz in new[]{GraveField.yMin,GraveField.yMax})foreach(int side in new[]{-1,1}){float half=(GraveField.width/2-3.5f);Block(field,"Kerb",PrimitiveType.Cube,new Vector3(side*(3.5f+half/2),yk,zz),new Vector3(half,.5f,.3f),kerb,Quaternion.identity);}
   log.Append("graves "+count+"; ");
  }
  /// Props sit on the real ground (sheet and diorama), measured where their footprint is lowest, so nothing floats on a
  /// small rock or a dip in the ground sheet.
  static void SettleOnGround(Transform root,Transform yard,StringBuilder log)
  {
   var props=yard.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).ToList();
   var field=root.Find("Gravestone field");if(field!=null)props.AddRange(field.Cast<Transform>().Where(t=>t.name=="Grave"));
   // Only the ground counts: switch every prop collider off while measuring.
   var off=yard.GetComponentsInChildren<Collider>().Concat(field!=null?field.GetComponentsInChildren<Collider>():new Collider[0]).Where(c=>c.enabled).ToList();foreach(var c in off)c.enabled=false;
   var safety=root.Find("Safety floor")?.GetComponent<Collider>();if(safety!=null)safety.enabled=false;
   Physics.SyncTransforms();int moved=0;
   foreach(var t in props)
   {
    var rs=t.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
    float ex=Mathf.Min(b.extents.x*.6f,3),ez=Mathf.Min(b.extents.z*.6f,3);float lowest=float.MaxValue;
    foreach(var o in new[]{Vector2.zero,new Vector2(ex,ez),new Vector2(-ex,ez),new Vector2(ex,-ez),new Vector2(-ex,-ez)})
     if(Physics.Raycast(new Vector3(t.position.x+o.x,GroundY+25,t.position.z+o.y),Vector3.down,out var hit,60))lowest=Mathf.Min(lowest,hit.point.y);
    if(lowest==float.MaxValue)continue;float offset=t.position.y-GroundY;var p=t.position;float y=lowest+Mathf.Min(offset,0);if(Mathf.Abs(y-p.y)>.02f){p.y=y;t.position=p;moved++;}
   }
   foreach(var c in off)c.enabled=true;if(safety!=null)safety.enabled=true;
   log.Append("settled "+moved+"/"+props.Count+"; ");
  }
  static void Scatter(Transform parent,string group,string[] prefabs,int count,float radius,bool block=true)
  {
   var holder=new GameObject(group).transform;holder.SetParent(parent,false);int placed=0;
   for(int tries=0;tries<count*30&&placed<count;tries++){var q=new Vector2(R(West,East),R(South,North));if(!Free(q,radius))continue;Put(prefabs[rnd.Next(prefabs.Length)],holder,new Vector3(q.x,GroundY-.03f,q.y),R(0,360),R(.85f,1.15f));if(block)taken.Add((q,radius));else taken.Add((q,radius*.5f));placed++;}
  }
  static void Shot(Vector3 from,Vector3 at,string file)
  {
   var cam=new GameObject("shot").AddComponent<Camera>();cam.transform.position=from;cam.transform.LookAt(at);cam.fieldOfView=50;cam.farClipPlane=3000;cam.clearFlags=CameraClearFlags.Skybox;
   var lightGo=new GameObject("sun");if(Object.FindObjectsByType<Light>().All(x=>x.type!=LightType.Directional)){var l=lightGo.AddComponent<Light>();l.type=LightType.Directional;l.intensity=1.2f;}lightGo.transform.rotation=Quaternion.Euler(50,30,0);
   var rt=new RenderTexture(1280,720,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();RenderTexture.active=null;
   System.IO.File.WriteAllBytes(file,tex.EncodeToPNG());Object.DestroyImmediate(tex);cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(lightGo);
  }
  static Bounds Bounds(GameObject g){var rs=g.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
 }
}
