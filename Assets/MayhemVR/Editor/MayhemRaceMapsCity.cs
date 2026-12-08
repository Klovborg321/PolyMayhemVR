using System;using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Downtown: a street race through a dense city on a 12 x 12 block grid laid with the SimplePoly road tiles (the start
 /// boulevard uses the Cartoon City four-lane road, the plazas its paving). The lap follows 46 blocks of streets with
 /// 14 corners; every side street that meets it is closed with concrete barriers, fences and a wall you cannot pass,
 /// with cars queueing behind. Skyscrapers downtown, shops in midtown, houses and industry on the outskirts, all from
 /// the project's packs, with roof props, street lights, signals, benches, trees, parked cars, grandstands and plazas.
 /// </summary>
 public static partial class MayhemRaceTrackBuilder
 {
  const float Pitch=80,CityRoad=14;const int CityMin=-1,CityMax=10;
  static Vector3 CityNode(int i,int j)=>new Vector3(i*Pitch-360,0,j*Pitch-360);
  static readonly (int x,int z)[] CityRoute={(0,0),(6,0),(6,3),(9,3),(9,8),(7,8),(7,5),(4,5),(4,9),(0,9),(0,6),(2,6),(2,3),(0,3)};
  static readonly Dictionary<GameObject,Bounds> sizeCache=new Dictionary<GameObject,Bounds>();
  /// <summary>Bounds of a prefab at the origin, unrotated, scale 1 (cached).</summary>
  static Bounds NaturalBounds(GameObject prefab)
  {
   if(sizeCache.TryGetValue(prefab,out var b))return b;var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,propHolder.gameObject.scene);go.transform.position=Vector3.zero;go.transform.rotation=Quaternion.identity;
   b=go.GetComponentsInChildren<Renderer>().Length>0?WorldBounds(go):new Bounds(Vector3.zero,Vector3.one);UnityEngine.Object.DestroyImmediate(go);return sizeCache[prefab]=b;
  }
  static GameObject Tile(Transform parent,GameObject prefab,Vector3 at,float yaw,float scale=1)
  {
   if(prefab==null)return null;var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent.gameObject.scene);go.transform.SetParent(parent,true);
   go.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));go.transform.localScale=Vector3.one*scale;
   foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);foreach(var t in go.GetComponentsInChildren<Transform>()){t.gameObject.layer=2;t.gameObject.isStatic=true;}return go;
  }
  /// <summary>A building at <paramref name="centre"/> (footprint centre), front (+Z in the prefab) turned to <paramref name="yaw"/>,
  /// standing on <paramref name="floor"/>, with a box collider and, on flat roofs, roof props found by casting onto the roof.</summary>
  static GameObject Building(GameObject prefab,Vector3 centre,float yaw,float scale,float floor,bool roofProps,GameObject[] roofKinds)
  {
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,propHolder.gameObject.scene);go.transform.SetParent(propHolder,true);go.transform.SetPositionAndRotation(centre,Quaternion.Euler(0,yaw,0));go.transform.localScale=Vector3.one*scale;
   var b=WorldBounds(go);go.transform.position+=new Vector3(centre.x-b.center.x,floor-b.min.y,centre.z-b.center.z);b=WorldBounds(go);
   if(roofProps&&roofKinds.Length>0&&b.size.y>9)
   {
    var temp=new List<Collider>();foreach(var mf in go.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh!=null){var mc=mf.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mf.sharedMesh;temp.Add(mc);}
    Physics.SyncTransforms();int want=1+rnd.Next(3);
    for(int k=0;k<want*4&&want>0;k++)
    {
     var p=new Vector3(Rng(b.min.x+2,b.max.x-2),b.max.y+5,Rng(b.min.z+2,b.max.z-2));
     if(!Physics.Raycast(p,Vector3.down,out var hit,b.size.y*.4f+5)||hit.normal.y<.95f||temp.All(t=>t!=hit.collider))continue;
     var kind=k==0&&b.size.y>60?roofKinds[0]:roofKinds[1+rnd.Next(roofKinds.Length-1)];var prop=Put(kind,hit.point,Rng(0,360),0,true,false,0,0,hit.point.y);if(prop!=null)prop.transform.SetParent(go.transform,true);want--;
    }
    foreach(var c in temp)UnityEngine.Object.DestroyImmediate(c);
   }
   if(go.GetComponentInChildren<Collider>()==null){var box=go.AddComponent<BoxCollider>();var inv=go.transform.worldToLocalMatrix;var lc=inv.MultiplyPoint3x4(b.center);var ls=Quaternion.Inverse(go.transform.rotation)*b.size;box.center=lc;box.size=new Vector3(Mathf.Abs(ls.x),Mathf.Abs(ls.y),Mathf.Abs(ls.z))/scale;}
   foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.isStatic=true;propCount++;return go;
  }
  static float YawOf(Vector3 dir)=>Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
  static string BuildCity(Scene scene,RaceMap m)
  {
   sizeCache.Clear();
   // ---- the lap: the route's corners rounded (radius 9 m, inside the junction tiles), 6 m points, start on the boulevard
   const float Round=9;var dense=new List<Vector2>();int rc=CityRoute.Length;
   Vector2 N2(int k){var p=CityNode(CityRoute[Mod(k,rc)].x,CityRoute[Mod(k,rc)].z);return new Vector2(p.x,p.z);}
   for(int k=0;k<rc;k++)
   {
    var a=N2(k-1);var p=N2(k);var b=N2(k+1);var s=p+(a-p).normalized*Round;var e=p+(b-p).normalized*Round;
    for(int q=0;q<10;q++){float t=q/10f;dense.Add((1-t)*(1-t)*s+2*(1-t)*t*p+t*t*e);}
    var nextS=b+(p-b).normalized*Round;float len=(nextS-e).magnitude;int steps=Mathf.Max(1,Mathf.RoundToInt(len/2));for(int q=0;q<steps;q++)dense.Add(Vector2.Lerp(e,nextS,q/(float)steps));
   }
   var flat=Resample(dense,6);var startAt=new Vector2(CityNode(0,0).x+320,CityNode(0,0).z);int first=0;float bestD=float.MaxValue;for(int i=0;i<flat.Length;i++){float d=(flat[i]-startAt).sqrMagnitude;if(d<bestD){bestD=d;first=i;}}
   flat=flat.Skip(first).Concat(flat.Take(first)).ToArray();
   var root=new GameObject(m.title+" - generated");SceneManager.MoveGameObjectToScene(root,scene);var track=MakeTrack(root,flat.Select(q=>new Vector3(q.x,0,q.y)).ToArray(),CityRoad);
   var df=new DistanceField(flat,new Vector2(-1200,-1200),2400,8);
   // ---- ground: a flat city on a hidden floor collider, green hills all round
   float lo=CityNode(CityMin,0).x-12,hi=CityNode(CityMax,0).x+12;
   var terrain=NewTerrain(scene,m.key,2400,200,-2,(x,z)=>{float out_=Mathf.Max(Mathf.Max(lo-x,x-hi),Mathf.Max(lo-z,z-hi));return out_<0?-.4f:-.4f+Smooth01(out_/220)*(Fbm(x*.004f,z*.004f,4)*150+Ridged(x*.002f,z*.002f,4)*120);});
   PaintMap(terrain,df,ThemeLayers("city"),(x,z,steep,h,d)=>{float rock=Smooth01((steep-30)/10);float dirt=Smooth01((Fbm(x*.02f,z*.02f,2)-.6f)/.1f)*.6f;return new Vector4((1-rock)*(1-dirt),rock,dirt*(1-rock),h<0?1:0);});
   var floor=new GameObject("City floor (collider)");floor.transform.SetParent(root.transform,false);var fc=floor.AddComponent<BoxCollider>();fc.center=new Vector3(0,-.5f,0);fc.size=new Vector3(hi-lo+30,1,hi-lo+30);floor.isStatic=true;
   var holder=new GameObject("City").transform;holder.SetParent(root.transform,false);BeginProps(holder,p=>0,p=>0,1601);
   var streets=new GameObject("Streets").transform;streets.SetParent(root.transform,false);
   // ---- which streets the lap uses
   var lap=new HashSet<(int,int,int,int)>();
   for(int k=0;k<rc;k++){var a=CityRoute[k];var b=CityRoute[(k+1)%rc];int dx=Math.Sign(b.x-a.x),dz=Math.Sign(b.z-a.z);for(int x=a.x,z=a.z;x!=b.x||z!=b.z;x+=dx,z+=dz){lap.Add((x,z,x+dx,z+dz));lap.Add((x+dx,z+dz,x,z));}}
   bool Street(int x,int z,int dx,int dz)=>x+dx>=CityMin&&x+dx<=CityMax&&z+dz>=CityMin&&z+dz<=CityMax;
   bool OnLap(int x,int z,int dx,int dz)=>lap.Contains((x,z,x+dx,z+dz));
   bool NodeOnLap(int x,int z)=>OnLap(x,z,1,0)||OnLap(x,z,-1,0)||OnLap(x,z,0,1)||OnLap(x,z,0,-1);
   var dirs=new[]{(1,0),(-1,0),(0,1),(0,-1)};
   // ---- road tiles
   var R=SimpleP+"Roads/";var lane1=Asset(R+"Road Lane_01.prefab");var lane2=Asset(R+"Road Lane_02.prefab");var lane3=Asset(R+"Road Lane_03.prefab");
   var cross1=Asset(R+"Road Intersection_01.prefab");var cross2=Asset(R+"Road Intersection_02.prefab");var tee1=Asset(R+"Road T_Intersection_01.prefab");var tee2=Asset(R+"Road T_Intersection_02.prefab");var corner1=Asset(R+"Road Corner_01.prefab");var corner2=Asset(R+"Road Corner_02.prefab");
   var boulevard=Asset(HappyP+"Roads/road_001.prefab");int tiles=0;
   Vector3 Rot(Vector3 v,float yaw)=>Quaternion.Euler(0,yaw,0)*v;
   for(int x=CityMin;x<=CityMax;x++)for(int z=CityMin;z<=CityMax;z++)
   {
    var open=dirs.Where(d=>Street(x,z,d.Item1,d.Item2)).Select(d=>new Vector3(d.Item1,0,d.Item2)).ToList();var at=CityNode(x,z);bool alt=((x+z)&1)==0;
    if(open.Count==4){Tile(streets,alt?cross1:cross2,at,0);tiles++;}
    else if(open.Count==3){var closed=dirs.Select(d=>new Vector3(d.Item1,0,d.Item2)).First(d=>!open.Contains(d));foreach(float yaw in new[]{0f,90,180,270})if(Vector3.Distance(Rot(Vector3.back,yaw),closed)<.1f){Tile(streets,alt?tee1:tee2,at,yaw);tiles++;break;}}
    else foreach(float yaw in new[]{0f,90,180,270}){if(open.All(o=>Vector3.Distance(Rot(Vector3.forward,yaw),o)<.1f||Vector3.Distance(Rot(Vector3.left,yaw),o)<.1f)){Tile(streets,alt?corner1:corner2,at,yaw);tiles++;break;}}
    foreach(var (dx,dz) in new[]{(1,0),(0,1)})
    {
     if(!Street(x,z,dx,dz))continue;var dir=new Vector3(dx,0,dz);float yaw=dx!=0?90:0;bool start=dz==0&&z==0&&x>=0&&x<6;
     for(int k=1;k<=3;k++){var p=at+dir*(Tile_()*k);if(start){Tile(streets,boulevard,p,yaw,20/15f);tiles++;continue;}float h=Hash(x*7+k,z*13+dx,5);Tile(streets,k==2&&h<.35f?lane3:h>.75f?lane2:lane1,p,yaw+(h>.5f?180:0));tiles++;}
    }
   }
   // ---- building blocks
   string B=SimpleP+"Buildings/";
   var towers=Many(B+"Building Sky_big_color01.prefab",B+"Building Sky_big_color02.prefab",B+"Building Sky_big_color03.prefab",B+"Building Sky_small_color01.prefab",B+"Building Sky_small_color02.prefab",B+"Building Sky_small_color03.prefab",B+"Building_Residential_color01.prefab",B+"Building_Residential_color02.prefab",B+"Building_Residential_color03.prefab",
                   PalmovP+"Houses/Buildings/building.prefab",PalmovP+"Houses/Buildings/building 2.prefab",PalmovP+"Houses/Buildings/building 3.prefab",PalmovP+"Houses/Buildings/building 4.prefab",HappyP+"Buildings/Eco_Building_Grid.prefab",HappyP+"Buildings/Eco_Building_Slope.prefab",HappyP+"Buildings/Eco_Building_Terrace.prefab",HappyP+"Buildings/Regular_Building_TwistedTower_Large.prefab",HappyP+"Buildings/Eco_Building_Grid_NightLight.prefab",HappyP+"Buildings/Regular_Building_TwistedTower_Large_NightLight.prefab",HappyP+"Buildings/Eco_Building_Terrace_NightLight.prefab");
   var shopsAll=Many(B+"Building_Bakery.prefab",B+"Building_Bar.prefab",B+"Building_Books Shop.prefab",B+"Building_Chicken Shop.prefab",B+"Building_Clothing.prefab",B+"Building_Coffee Shop.prefab",B+"Building_Drug Store.prefab",B+"Building_Fast Food.prefab",B+"Building_Fruits  Shop.prefab",B+"Building_Gift Shop.prefab",B+"Building_Music Store.prefab",B+"Building_Pizza.prefab",B+"Building_Restaurant.prefab",B+"Building_Shoes Shop.prefab",B+"Building_Super Market.prefab",B+"Building_Auto Service.prefab",
                     B+"Building_Residential_color01.prefab",B+"Building_Residential_color02.prefab",B+"Building_Residential_color03.prefab",B+"Building Sky_small_color01.prefab",B+"Building Sky_small_color03.prefab");
   var houses=Many(B+"Building_House_01_color01.prefab",B+"Building_House_01_color02.prefab",B+"Building_House_01_color03.prefab",B+"Building_House_02_color01.prefab",B+"Building_House_02_color02.prefab",B+"Building_House_02_color03.prefab",B+"Building_House_03_color01.prefab",B+"Building_House_03_color02.prefab",B+"Building_House_03_color03.prefab",B+"Building_House_04_color01.prefab",B+"Building_House_04_color02.prefab",B+"Building_House_04_color03.prefab",
                   SkydenP+"House 1 .prefab",SkydenP+"House 2 .prefab",SkydenP+"House 3 .prefab",SkydenP+"House 4 .prefab",SkydenP+"House 5 .prefab",B+"Building_Gas Station.prefab");
   var industry=Many(B+"Building_Factory.prefab",SkydenP+"Warehouse01.prefab",PalmovP+"Houses/railway station.prefab",B+"Building_Auto Service.prefab",PalmovP+"Environment/water tank.prefab");
   var roof=Many(SimpleP+"Props/Props_Roof Helipad.prefab",SimpleP+"Props/Props_Roof Antenna.prefab",SimpleP+"Props/Props_Roof Solar Panel.prefab",SimpleP+"Props/Props_Roof prop air.prefab",SimpleP+"Props/Props_Roof_prop.prefab");
   var trees=Many(SimpleP+"Natures/Natures_Big Tree.prefab",SimpleP+"Natures/Natures_Cube Tree.prefab",SimpleP+"Natures/Natures_Fir Tree.prefab");
   var parked=Prefabs(SimpleP+"Vehicles/Vehicle with Static Wheels",HappyP+"Cars").Where(c=>NaturalBounds(c).size.magnitude>3&&NaturalBounds(c).size.magnitude<14).ToArray();
   bool FlatRoof(GameObject p)=>p.name.Contains("Sky")||p.name.Contains("Residential")||p.name.StartsWith("building")||p.name.Contains("Factory")||p.name.Contains("Super")||p.name.Contains("Auto")||p.name.Contains("Grid");
   var plaza=Asset(HappyP+"Sidewalks/Set_B_Tiles_09.prefab");var pad=Asset(R+"Road Concrete Tile.prefab");
   int buildings=0,plazas=0,stands=0;var outward=new[]{Vector3.back,Vector3.right,Vector3.forward,Vector3.left};
   for(int bx=CityMin;bx<CityMax;bx++)for(int bz=CityMin;bz<CityMax;bz++)
   {
    var centre=CityNode(bx,bz)+new Vector3(40,0,40);float ring=Mathf.Max(Mathf.Abs(centre.x),Mathf.Abs(centre.z));
    bool standBlock=bz==CityMin&&bx>=0&&bx<6;bool plazaBlock=(bx==3&&bz==2)||(bx==7&&bz==6)||(bx==1&&bz==7);bool stadium=bx==CityMax-1&&bz==CityMin;
    if(plazaBlock){for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)Tile(streets,plaza,centre+new Vector3(i*20,.2f,j*20),90*rnd.Next(4),20/15f);plazas++;
     Put(Asset(HappyP+"Props/Fountain_03.prefab"),centre,0,8,false,true,5,0,.2f);
     for(int k=0;k<10;k++){float a=k/10f*Mathf.PI*2;var p=centre+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Rng(14,24);var kind=k%3==0?Pick(trees):k%3==1?Asset(SimpleP+"Props/Props_Bench_1.prefab"):Asset(HappyP+"Props/Spotlight_02.prefab");Put(kind,p,YawOf(centre-p),k%3==0?Rng(6,9):0,true,k%3==0,1,0,.2f);}
     continue;}
    Tile(streets,pad,centre+Vector3.up*.2f,0,3);
    if(standBlock){var stand=Asset(PalmovP+"Environment/Sports environment/soccer grandstand 2.prefab");for(int k=-1;k<=1;k++){Put(stand,centre+new Vector3(k*20,0,14),180,19,false,true,0,0,.2f);stands++;}
     for(int k=-2;k<=2;k++)Put(Asset(PalmovP+"Environment/Sports environment/stadium lighting.prefab"),centre+new Vector3(k*14,0,27),180,13,true,false,0,0,.2f);continue;}
    if(stadium){Building(Asset(B+"Building_Stadium.prefab"),centre,0,1.25f,.2f,false,roof);buildings++;continue;}
    GameObject[] kinds;float sMin,sMax;
    if(ring<200){kinds=towers;sMin=1.25f;sMax=2.1f;}else if(ring<330){kinds=shopsAll;sMin=1;sMax=1.35f;}else{kinds=Hash(bx,bz,9)<.2f?industry:houses;sMin=1;sMax=1.15f;}
    var occ=new bool[60,60];
    for(int side=0;side<4;side++)
    {
     var o=outward[side];var t=new Vector3(o.z,0,-o.x);float yaw=YawOf(o);float cursor=-29;int fails=0;
     while(cursor<27&&fails<12)
     {
      var prefab=Pick(kinds);var nb=NaturalBounds(prefab);float s=Rng(sMin,sMax);if(prefab.name.Contains("House ")&&prefab.name.Length<10)s*=1.8f;if(prefab.name.StartsWith("Eco")||prefab.name.StartsWith("Regular"))s=Mathf.Min(s,1.15f);
      float along=nb.size.x*s,depth=nb.size.z*s;if(depth>28){s*=28/depth;along=nb.size.x*s;depth=28;}
      if(along>58-(cursor+29)){fails++;continue;}
      float a0=cursor,a1=cursor+along,d0=29-depth,d1=29;bool free=true;
      // block-local rectangle in occupancy cells
      Vector3 L(float a,float d)=>t*a+o*d;var c1=L(a0,d0);var c2=L(a1,d1);int x0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(c1.x,c2.x))+30,0,59),x1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(c1.x,c2.x))+29,0,59),z0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(c1.z,c2.z))+30,0,59),z1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(c1.z,c2.z))+29,0,59);
      for(int gx=x0;gx<=x1&&free;gx++)for(int gz=z0;gz<=z1;gz++)if(occ[gx,gz]){free=false;break;}
      if(!free){cursor+=2;fails++;continue;}
      for(int gx=x0;gx<=x1;gx++)for(int gz=z0;gz<=z1;gz++)occ[gx,gz]=true;
      Building(prefab,centre+L((a0+a1)*.5f,(d0+d1)*.5f),yaw,s,.2f,FlatRoof(prefab),roof);buildings++;cursor=a1+Rng(.5f,3);fails=0;
     }
    }
    // the middle of the block: trees and parked cars where there is room
    for(int k=0;k<10;k++){int gx=rnd.Next(8,52),gz=rnd.Next(8,52);bool free=true;for(int i=-3;i<=3&&free;i++)for(int j=-3;j<=3;j++)if(occ[Mathf.Clamp(gx+i,0,59),Mathf.Clamp(gz+j,0,59)]){free=false;break;}if(!free)continue;for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++)occ[Mathf.Clamp(gx+i,0,59),Mathf.Clamp(gz+j,0,59)]=true;
     var p=centre+new Vector3(gx-30,0,gz-30);if(R01()<.55f)Put(Pick(trees),p,Rng(0,360),Rng(5,9),true,true,0,0,.2f);else if(parked.Length>0)Put(Pick(parked),p,90*rnd.Next(4),0,true,true,0,0,.2f);}
   }
   // ---- street life on the lap, barriers on every side street that meets it
   var P=SimpleP+"Props/";var lamp=Asset(P+"Props_Street Light.prefab");var furniture=Many(P+"Props_Bench_1.prefab",P+"Props_Bench_2.prefab",P+"Props_Dustbin.prefab",P+"Props_Hydrant.prefab",SimpleP+"Natures/Natures_Pot Bush_big.prefab",SimpleP+"Natures/Natures_Pot Bush_small.prefab",HappyP+"Props/Trash_Can_04.prefab",HappyP+"Props/Trash_Can_06.prefab",HappyP+"Props/Trash_02.prefab",P+"Props_Coffee shop chair.prefab");
   var signals=Many(P+"Props_Traffic Signal_big.prefab",HappyP+"Props/traffic_light_002.prefab");var jersey=Asset(KitP+"Jersey_Barrier.prefab");var fence=Asset(P+"Props_Traffic Control Barrier Fence.prefab");var cone=Asset(P+"Props_Traffic cone.prefab");
   var boards=Many(P+"Props_BillBoard_large.prefab",HappyP+"Billboards/Billboard_2x1_03.prefab",HappyP+"Billboards/Billboard_2x1_05.prefab");
   int closures=0,furnitureCount=0,jams=0;var walls=new GameObject("Closed side streets").transform;walls.SetParent(root.transform,false);
   for(int x=CityMin;x<=CityMax;x++)for(int z=CityMin;z<=CityMax;z++)
   {
    var at=CityNode(x,z);
    foreach(var (dx,dz) in dirs)
    {
     if(!Street(x,z,dx,dz))continue;var dir=new Vector3(dx,0,dz);var side=new Vector3(dz,0,-dx);bool lapHere=OnLap(x,z,dx,dz);
     if(lapHere)
     {
      // this half-street is on the lap: lamps, furniture and the odd bus stop on both pavements
      for(float s=16;s<=40;s+=12)foreach(int k in new[]{-1,1})
      {
       var p=at+dir*s+side*k*8.6f;if(((int)s/12+k+x+z)%2==0)Put(lamp,p,YawOf(-side*k)-90,0,true,false,0,0,.2f);
       else if(R01()<.8f){Put(Pick(furniture),p+side*k*.4f,YawOf(-side*k),0,true,false,0,0,.2f);furnitureCount++;}
      }
      if(Hash(x,z,dx+3*dz+11)<.12f){var p=at+dir*30+side*8.8f;Put(Asset(P+"Props_Bus Stop.prefab"),p,YawOf(-side),0,true,false,0,0,.2f);}
      continue;
     }
     if(!NodeOnLap(x,z))continue;
     // a side street meeting the lap: concrete barriers, a fence, cones and an invisible wall right at the junction edge
     var line=at+dir*11.2f;closures++;
     for(int k=-3;k<=3;k++){var p=line+side*k*2.3f;var j=jersey!=null?Put(jersey,p,YawOf(side),2.3f,false,true,0,0,0):null;if(j==null)Box(walls,"Barrier",p+Vector3.up*.5f,Quaternion.LookRotation(dir),new Vector3(2.2f,1,.6f),Lit("Barrier",new Color(.85f,.85f,.82f),null,.2f),true);}
     for(int k=-2;k<=2;k++)Put(fence,line+dir*2.2f+side*k*3.6f,YawOf(dir),0,true,false,0,0,0);
     for(int k=-1;k<=1;k+=2)Put(cone,line-dir*1.4f+side*k*5,0,0,true,false,0,0,0);
     var wall=new GameObject("No entry wall");wall.transform.SetParent(walls,false);wall.transform.SetPositionAndRotation(line+Vector3.up*1.5f,Quaternion.LookRotation(dir));wall.AddComponent<BoxCollider>().size=new Vector3(20,3,.8f);wall.isStatic=true;
     // cars queueing behind it
     if(parked.Length>0)for(int q=0;q<4;q++){if(R01()<.35f)continue;var p=line+dir*(8+q*6.5f)+side*(q%2==0?-3.2f:3.2f);Put(Pick(parked),p,YawOf(-dir)+Rng(-4,4),0,true,true,0,0,0);jams++;}
    }
    // signals on the corners of junctions on the lap
    if(NodeOnLap(x,z)&&((x+z)&1)==0)foreach(var c in new[]{new Vector3(9.2f,0,9.2f),new Vector3(-9.2f,0,-9.2f)})Put(Pick(signals),at+c,YawOf(-c),0,true,false,0,0,.2f);
   }
   // parked cars along the quiet streets
   int parkedCount=0;
   if(parked.Length>0)for(int x=CityMin;x<=CityMax;x++)for(int z=CityMin;z<=CityMax;z++)foreach(var (dx,dz) in new[]{(1,0),(0,1)})
   {
    if(!Street(x,z,dx,dz)||OnLap(x,z,dx,dz))continue;var at=CityNode(x,z);var dir=new Vector3(dx,0,dz);var side=new Vector3(dz,0,-dx);
    for(float s=20;s<=60;s+=8)foreach(int k in new[]{-1,1}){if(R01()>.4f)continue;Put(Pick(parked),at+dir*s+side*k*5.4f,YawOf(dir*(k>0?1:-1)),0,true,true,0,0,0);parkedCount++;}
   }
   // billboards on the corners of lap junctions, facing the cars coming in
   int billboards=0;for(int k=0;k<rc;k++){var p=CityNode(CityRoute[k].x,CityRoute[k].z);var a=CityNode(CityRoute[Mod(k-1,rc)].x,CityRoute[Mod(k-1,rc)].z);var b=CityNode(CityRoute[(k+1)%rc].x,CityRoute[(k+1)%rc].z);var inner=((a-p).normalized+(b-p).normalized);var spot=p-inner.normalized*16;
    if(Put(Pick(boards),spot,YawOf(a-p),0,true,false,0,0,.2f)!=null)billboards++;}
   // ---- start: line, gantry, grid
   var checker=Pattern("Checker",8,8,(x,y)=>((x/2+y/2)%2==0)?Color.white:new Color(.08f,.08f,.08f),true);var lineMat=Lit("Start line",Color.white,checker,.1f);lineMat.SetTextureScale("_BaseMap",new Vector2(RoadWidth/3.2f,.5f));
   var startG=new GameObject("Start and finish").transform;startG.SetParent(root.transform,false);var f0=track.Forward(0);var r0=track.Right(0);var rot0=Quaternion.LookRotation(f0);
   Flat(startG,"Start line",track.Point(0)+Vector3.up*.03f,Vector3.up,f0,new Vector2(20,1.6f),lineMat);
   var steel=Lit("Gantry steel",new Color(.18f,.19f,.21f),null,.25f);var red=Lit("Gantry red",new Color(.78f,.12f,.08f),null,.3f);var banner=Lit("Gantry banner",Color.white,checker,.2f);
   foreach(int s in new[]{-1,1})Box(startG,"Gantry leg",track.Point(0)+r0*s*11.5f+Vector3.up*4.6f,rot0,new Vector3(.8f,9.2f,.8f),steel,true);
   Box(startG,"Gantry banner",track.Point(0)+Vector3.up*8.4f,rot0,new Vector3(24,1.8f,.4f),banner,false).layer=2;Box(startG,"Gantry beam",track.Point(0)+Vector3.up*9.6f,rot0,new Vector3(24,.5f,.6f),red,false).layer=2;
   var paintMat=Lit("Grid paint",new Color(.95f,.95f,.92f),null,.1f);
   for(int slot=0;slot<MayhemRace.MaxCars;slot++){var p=track.GridPosition(slot,out float yaw);var f=Quaternion.Euler(0,yaw,0)*Vector3.forward;var r=new Vector3(f.z,0,-f.x);var g=p+Vector3.up*.03f;
    Flat(startG,"Grid "+(slot+1),g+f*3.1f,Vector3.up,f,new Vector2(3,.3f),paintMat);Flat(startG,"Grid side",g+f*1.6f-r*1.5f,Vector3.up,f,new Vector2(.3f,3),paintMat);Flat(startG,"Grid side",g+f*1.6f+r*1.5f,Vector3.up,f,new Vector2(.3f,3),paintMat);}
   // hills and woods outside the city
   var outHolder=new GameObject("Outskirts").transform;outHolder.SetParent(root.transform,false);var tdata=terrain.terrainData;var to=terrain.transform.position;
   BeginProps(outHolder,p=>terrain.SampleHeight(p)+to.y,p=>tdata.GetSteepness(Mathf.Clamp01((p.x-to.x)/tdata.size.x),Mathf.Clamp01((p.z-to.z)/tdata.size.z)),1602);
   Take(Vector3.zero,(hi-lo)*.5f*1.42f+10);
   int woods=TerrainTrees(terrain,Many(PalmovP+"Trees/Fir trees",PalmovP+"Trees/tree.prefab",PalmovP+"Trees/tree 2.prefab",PalmovP+"Trees/Autumn trees"),2500,df,0,5000,34,8,15,p=>Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z))>hi+30);
   MapStage(scene,root.transform,track,m.title,p=>new Vector3(p.x,0,p.z));
   MapLighting(scene,new Color(1,.93f,.82f),1.3f,new Vector3(46,-55,0),new Color(.58f,.68f,.85f),new Color(.66f,.66f,.66f),new Color(.4f,.38f,.35f),new Color(.78f,.8f,.84f),.0010f,Sky("city",new Color(.45f,.55f,.8f),new Color(.4f,.4f,.4f),1.25f,.9f,true));
   return track.Count+" points, "+Length(track).ToString("0")+" m per lap, "+tiles+" road tiles, "+buildings+" buildings, "+plazas+" plazas, "+stands+" grandstands, "+closures+" closed side streets ("+jams+" cars queueing), "+parkedCount+" parked cars, "+furnitureCount+" street furniture, "+billboards+" billboards, "+woods+" trees outside, "+propCount+" outskirts props";
  }
  static float Tile_()=>20;
 }
}
