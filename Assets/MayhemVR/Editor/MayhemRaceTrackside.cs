using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Race-day props along Canyon Rally, from the project's own packs: grandstands with barriers and floodlights at
 /// the start and on two long straights, start lights, street lights and flags down the start straight, tents behind
 /// the stands, concrete barriers and barrels on the outside of sharp bends, cones on the inside, speed signs before
 /// the bends and billboards on the straights. Everything stands beside the road (never on it), sits on the ground,
 /// and is listed in <c>reserved</c> so the trees and rocks keep clear of it.
 /// </summary>
 public static class MayhemRaceTrackside
 {
  const string Palmov="Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/",Simple="Assets/SimplePoly City - Low Poly Assets/Prefab/Props/",Happy="Assets/ithappy/Cartoon_City_Free/Prefabs/";
  static Terrain terrain;static Transform holder;static List<Vector4> reserved;static int count;
  static float Ground(Vector3 p)=>terrain.SampleHeight(p)+terrain.transform.position.y;
  static float Steep(Vector3 p){var d=terrain.terrainData;var o=terrain.transform.position;return d.GetSteepness((p.x-o.x)/d.size.x,(p.z-o.z)/d.size.z);}
  static bool Free(Vector3 p,float radius)=>!reserved.Any(r=>(new Vector2(r.x-p.x,r.z-p.z)).sqrMagnitude<(r.w+radius)*(r.w+radius));
  static Bounds RendererBounds(GameObject go){var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
  /// <summary>Places a prefab sized by height (or by its longest side), standing on the ground at p.</summary>
  static GameObject Put(string path,Vector3 p,Quaternion rotation,float size,bool byHeight,bool solid,float radius,float sink=.05f)
  {
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab==null)return null;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,holder.gameObject.scene);go.transform.SetParent(holder,true);go.transform.SetPositionAndRotation(p,rotation);go.transform.localScale=Vector3.one;
   if(go.GetComponentsInChildren<Renderer>().Length==0){Object.DestroyImmediate(go);return null;}
   if(size>0){var b=RendererBounds(go);float now=byHeight?b.size.y:Mathf.Max(b.size.x,b.size.z);if(now>.01f)go.transform.localScale=Vector3.one*(size/now);}
   // Stand it on the lowest ground under its footprint so no corner floats.
   var bounds=RendererBounds(go);float ground=float.MaxValue;for(int i=0;i<=2;i++)for(int j=0;j<=2;j++)ground=Mathf.Min(ground,Ground(new Vector3(Mathf.Lerp(bounds.min.x,bounds.max.x,i/2f),0,Mathf.Lerp(bounds.min.z,bounds.max.z,j/2f))));
   go.transform.position+=Vector3.up*(ground-sink-bounds.min.y);
   if(!solid)foreach(var c in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
   foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.isStatic=true;
   reserved.Add(new Vector4(p.x,p.y,p.z,radius));count++;return go;
  }
  // Grandstands step up towards the back: find which way the low (front) side faces in the prefab.
  static bool LowSideIsPlusZ(string path)
  {
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab==null)return true;float front=0,back=0;int nf=0,nb=0;
   foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>()){var mesh=mf.sharedMesh;if(mesh==null)continue;var m=prefab.transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;foreach(var v in mesh.vertices){var p=m.MultiplyPoint3x4(v);if(p.z>0){front+=p.y;nf++;}else{back+=p.y;nb++;}}}
   return nf==0||nb==0||front/nf<=back/nb;
  }
  static Quaternion Facing(Vector3 dir)=>Quaternion.LookRotation(new Vector3(dir.x,0,dir.z).normalized);
  static int SideWithFlatGround(MayhemRaceTrack track,int i,float offset){float a=Steep(track.Lateral(i,offset))+Steep(track.Lateral(i+3,offset)),b=Steep(track.Lateral(i,-offset))+Steep(track.Lateral(i+3,-offset));return a<=b?1:-1;}
  static Material flagMaterial(int k){var colours=new[]{new Color(.9f,.15f,.12f),new Color(.98f,.8f,.15f),new Color(.15f,.45f,.95f),new Color(.95f,.95f,.95f)};var path=MayhemRaceTrackBuilder.Folder+"Art/Flag "+k+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.SetColor("_BaseColor",colours[k%4]);m.color=colours[k%4];m.SetFloat("_Smoothness",.05f);m.SetFloat("_Cull",0);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;}
  static void Flag(Vector3 foot,Quaternion facing,int k)
  {
   var pole=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pole.name="Flag pole";Object.DestroyImmediate(pole.GetComponent<Collider>());pole.transform.SetParent(holder,false);pole.transform.position=foot+Vector3.up*2.5f;pole.transform.localScale=new Vector3(.08f,2.5f,.08f);pole.GetComponent<Renderer>().sharedMaterial=flagMaterial(3);pole.isStatic=true;
   var cloth=GameObject.CreatePrimitive(PrimitiveType.Quad);cloth.name="Flag";Object.DestroyImmediate(cloth.GetComponent<Collider>());cloth.transform.SetParent(holder,false);cloth.transform.SetPositionAndRotation(foot+Vector3.up*4.35f+facing*Vector3.right*.75f,facing);cloth.transform.localScale=new Vector3(1.5f,.9f,1);cloth.GetComponent<Renderer>().sharedMaterial=flagMaterial(k);cloth.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.TwoSided;cloth.isStatic=true;count++;
  }
  // A stand with a barrier line in front and floodlights at both ends, facing the road at index i.
  static void Stand(MayhemRaceTrack track,int i,string stand)
  {
   float half=track.roadWidth*.5f;int side=SideWithFlatGround(track,i,half+15);var toRoad=-track.Right(i)*side;bool lowPlusZ=LowSideIsPlusZ(stand);
   var at=track.Lateral(i,side*(half+15));if(Free(at,12))Put(stand,at,Facing(lowPlusZ?toRoad:-toRoad),24,false,true,13,.3f);
   for(int k=-4;k<=4;k++){var p=track.Lateral(i+k,side*(half+4.2f));if(Free(p,1.5f))Put("Assets/ConstructionKit/Jersey_Barrier.prefab",p,Facing(track.Right(i+k)),0,false,true,2.2f,.02f);}
   foreach(int k in new[]{-5,5}){var p=track.Lateral(i+k,side*(half+9));if(Free(p,2))Put(Palmov+"Environment/Sports environment/stadium lighting.prefab",p,Facing(toRoad),15,true,true,2,.1f);}
   var tents=new[]{"camping tent red","camping tent blue","camping tent yellow"};for(int k=0;k<3;k++){var p=track.Lateral(i-6+k*6,side*(half+34));if(Free(p,4)&&Steep(p)<18)Put(Palmov+"Environment/Camping environment/"+tents[k]+".prefab",p,Facing(toRoad),4.5f,false,true,4,.1f);}
  }
  public static int Decorate(Transform root,Terrain ground,MayhemRaceTrack track,List<Vector4> keepClear)
  {
   terrain=ground;reserved=keepClear;count=0;holder=new GameObject("Trackside props").transform;holder.SetParent(root,false);
   float half=track.roadWidth*.5f;int n=track.Count;
   // The road itself and the start straight stay clear.
   for(int i=0;i<n;i+=2)reserved.Add(new Vector4(track.Point(i).x,0,track.Point(i).z,half+1.5f));
   // Start: the main grandstand beside the grid, start lights, street lights and flags down the straight.
   Stand(track,-6,Palmov+"Environment/Sports environment/soccer grandstand.prefab");
   foreach(int side in new[]{-1,1}){var p=track.Lateral(2,side*(half+1.8f));Put(Happy+"Props/traffic_light_001.prefab",p,Facing(-track.Forward(2)),4.6f,true,false,1);}
   for(int i=-24;i<=24;i+=6){if(Mathf.Abs(i)<4)continue;foreach(int side in new[]{-1,1}){var p=track.Lateral(i,side*(half+3.6f));if(Free(p,1)&&Steep(p)<30)Put(Simple+"Props_Street Light.prefab",p,Facing(-track.Right(i)*side),7,true,true,1);}}
   for(int i=-14;i<=14;i+=4){int side=-SideWithFlatGround(track,-6,half+15);var p=track.Lateral(i,side*(half+5.5f));if(Free(p,.8f)&&Steep(p)<30)Flag(new Vector3(p.x,Ground(p)-.05f,p.z),Facing(track.Forward(i)),i/4+4);}
   // Two more stands on long straights a third and two thirds round the lap.
   Stand(track,track.Straightest(track.IndexAt(.34f),10),Palmov+"Environment/Sports environment/soccer grandstand 2.prefab");
   Stand(track,track.Straightest(track.IndexAt(.68f),10),Palmov+"Environment/Sports environment/soccer grandstand.prefab");
   // Sharp bends: barriers and barrels on the outside, cones on the inside, a speed sign before the bend.
   var bends=new List<(int start,int end,int sign)>();int open=-1,dir=0;
   for(int i=0;i<=n;i++){float bend=i<n?Vector3.SignedAngle(track.Forward(i-3),track.Forward(i+3),Vector3.up):0;bool sharp=Mathf.Abs(bend)>30;if(sharp&&open<0){open=i;dir=bend>0?1:-1;}else if(!sharp&&open>=0){bends.Add((open,i-1,dir));open=-1;}}
   int barriers=0;
   foreach(var (start,end,turn) in bends)
   {
    int outside=-turn,apex=(start+end)/2;
    for(float f=start-3;f<=end+3;f+=.67f){int i=Mathf.FloorToInt(f);var p=Vector3.Lerp(track.Lateral(i,outside*(half+4.4f)),track.Lateral(i+1,outside*(half+4.4f)),f-i);if(Steep(p)<35&&Free(p,1.2f)&&Put("Assets/ConstructionKit/Jersey_Barrier.prefab",p,Facing(track.Right(i)),0,false,true,1.4f,.02f)!=null)barriers++;}
    for(int k=0;k<3;k++){var p=track.Lateral(apex+k-1,outside*(half+7))+track.Forward(apex)*(k*.6f);if(Free(p,.7f)&&Steep(p)<35)Put(Palmov+"Environment/Barrels/"+(k%2==0?"barrel":"barrel 2")+".prefab",p,Quaternion.Euler(0,k*40,0),1.1f,true,true,.7f);}
    for(int k=-1;k<=1;k++){var p=track.Lateral(apex+k,-outside*(half+1.2f));Put(Simple+"Props_Traffic cone.prefab",p,Quaternion.Euler(0,k*30,0),.75f,true,false,.4f);}
    var s=track.Lateral(start-7,(half+3.2f));if(Free(s,1)&&Steep(s)<35)Put(Simple+"Props_Traffic Sign_speed limit.prefab",s,Facing(-track.Forward(start-7)),2.8f,true,false,1);
   }
   // Billboards on eight straights, set back and turned to the road.
   var boards=new[]{Happy+"Billboards/Billboard_4x1_03.prefab",Happy+"Billboards/Billboard_4x1_04.prefab",Simple+"Props_BillBoard_large.prefab",Happy+"Billboards/Billboard_2x1_05.prefab"};
   float[] at={.08f,.2f,.29f,.45f,.56f,.63f,.8f,.92f};
   for(int k=0;k<at.Length;k++){int i=track.Straightest(track.IndexAt(at[k]),8);int side=k%2==0?1:-1;var p=track.Lateral(i,side*(half+12));if(Steep(p)>25){side=-side;p=track.Lateral(i,side*(half+12));}if(Steep(p)<25&&Free(p,4))Put(boards[k%boards.Length],p,Facing(-track.Right(i)*side),9,false,true,5);}
   return count;
  }
 }
}
