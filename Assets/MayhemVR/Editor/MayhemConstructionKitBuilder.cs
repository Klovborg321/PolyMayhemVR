using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor {public static class MayhemConstructionKitBuilder {
 public const string Kit="Assets/ConstructionKit/";const string Art=Kit+"Art/";
 static Material teal,orange,steel,dark,white,concrete,timber,rubber,glass,red,blue,yellow,green,purple,grey;
 // Container paints: the names are used in the prefab names (Container_Long_Red and so on).
 static (string name,Material paint)[] Paints=>new[]{("Teal",teal),("Orange",orange),("Red",red),("Blue",blue),("Yellow",yellow),("Green",green),("Purple",purple),("Grey",grey),("White",white)};
 public static readonly string[] PaintNames={"Teal","Orange","Red","Blue","Yellow","Green","Purple","Grey","White"};
 const int GraffitiCount=6;static readonly Material[] graffiti=new Material[GraffitiCount];
 static Material Graffiti(int index){if(graffiti[index]==null)graffiti[index]=MakeGraffiti(index);return graffiti[index];}
 // A spray-paint tag drawn into a texture: chunky outlined strokes in two colours with drips, transparent around it.
 static Material MakeGraffiti(int index)
 {
  string png=Art+"Graffiti "+index+".png";const int w=512,h=256;var random=new System.Random(4711+index*97);
  Color[] vivid={new Color(.95f,.2f,.55f),new Color(.2f,.85f,.95f),new Color(1,.85f,.15f),new Color(.45f,.95f,.25f),new Color(.6f,.35f,1f),new Color(1,.45f,.1f),new Color(.95f,.95f,.95f)};
  Color a=vivid[random.Next(vivid.Length)],b=vivid[random.Next(vivid.Length)];if(a==b)b=Color.white;
  var segments=new List<(Vector2 p,Vector2 q)>();int letters=3+random.Next(3);float cell=(w-60f)/letters;
  for(int l=0;l<letters;l++){float x0=30+l*cell,y0=50,y1=h-50;var last=new Vector2(x0+(float)random.NextDouble()*cell*.3f,y0+(float)random.NextDouble()*(y1-y0));int strokes=2+random.Next(3);for(int s=0;s<strokes;s++){var next=new Vector2(x0+(float)random.NextDouble()*cell*.85f,y0+(float)random.NextDouble()*(y1-y0));segments.Add((last,next));last=next;}}
  var drips=new List<Vector3>();int dripCount=5+random.Next(5);for(int i=0;i<dripCount;i++){var seg=segments[random.Next(segments.Count)];var p=Vector2.Lerp(seg.p,seg.q,(float)random.NextDouble());drips.Add(new Vector3(p.x,p.y,20+(float)random.NextDouble()*45));}
  var pixels=new Color[w*h];const float thick=17,outline=6;
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)
  {
   var pt=new Vector2(x,y);float d=float.MaxValue;foreach(var s in segments){var e=s.q-s.p;float t=e.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(pt-s.p,e)/e.sqrMagnitude):0;d=Mathf.Min(d,Vector2.Distance(pt,s.p+e*t));}
   foreach(var drip in drips)if(Mathf.Abs(x-drip.x)<3.5f&&y<drip.y&&y>drip.y-drip.z)d=Mathf.Min(d,thick-3);
   Color c=Color.clear;if(d<thick){c=Color.Lerp(b,a,y/(float)h);if(d<thick*.35f&&(x/9+y/9)%5==0)c=Color.Lerp(c,Color.white,.5f);}else if(d<thick+outline)c=new Color(.05f,.05f,.07f,1);
   pixels[y*w+x]=c;
  }
  var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);texture.SetPixels(pixels);texture.Apply();File.WriteAllBytes(png,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
  AssetDatabase.ImportAsset(png,ImportAssetOptions.ForceUpdate);var importer=(TextureImporter)AssetImporter.GetAtPath(png);importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Clamp;importer.mipmapEnabled=true;importer.SaveAndReimport();
  var path=Art+"Graffiti "+index+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
  var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(png);m.SetTexture("_BaseMap",tex);m.mainTexture=tex;m.SetColor("_BaseColor",Color.white);m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.5f);m.EnableKeyword("_ALPHATEST_ON");m.SetOverrideTag("RenderType","TransparentCutout");m.renderQueue=(int)RenderQueue.AlphaTest;m.SetFloat("_Smoothness",.1f);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
 }
 // Forts of stacked containers in mixed colours, with window openings to shoot through and ladders up to the roofs.
 static void CourtyardFort(Transform r,Material left,Material right,Material back,Material top,int tag)
 {
  Container(Group(r,"West container",new Vector3(-6,0,0)),12,left,true,tag,false);
  Container(Group(r,"East container",new Vector3(6,0,0)),12,right,true,(tag+1)%GraffitiCount,false);
  var rear=Group(r,"Rear container",new Vector3(0,0,7.6f));rear.localRotation=Quaternion.Euler(0,90,0);Container(rear,12,back,false,(tag+2)%GraffitiCount,false);
  Container(Group(r,"Lookout container",new Vector3(-6,3.3f,-2.5f)),6,top,true,-1,false);
  Ladder(r,new Vector3(-3.75f,.05f,2),new Vector3(-5.1f,3.35f,2));Ladder(r,new Vector3(3.75f,.05f,0),new Vector3(5.1f,3.35f,0));
  Group(r,"Interior clear",new Vector3(0,.05f,0));
 }
 static void TowerFort(Transform r,Material lower,Material middle,Material top,int tag)
 {
  Container(r,12,lower,true,tag,false);
  Container(Group(r,"Middle container",new Vector3(0,3.3f,3)),12,middle,true,(tag+1)%GraffitiCount,false);
  Container(Group(r,"Top lookout",new Vector3(0,6.6f,4.5f)),6,top,true,-1,false);
  Ladder(r,new Vector3(2.05f,.05f,-4.5f),new Vector3(1f,3.35f,-4.5f));Ladder(r,new Vector3(1f,3.35f,-3.35f),new Vector3(1f,6.65f,-2.2f));
 }static Mesh cylinder,cone,rock;
  static Transform Group(Transform parent,string name,Vector3 position=default){var t=new GameObject(name).transform;if(parent!=null)t.SetParent(parent,false);t.localPosition=position;return t;}
  static Material Mat(string name,Color colour){var path=Art+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.name=name;m.color=colour;m.SetColor("_BaseColor",colour);m.SetFloat("_Smoothness",.15f);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;}
  static Mesh SaveMesh(Mesh mesh,string name){mesh.name=name;mesh.RecalculateNormals();mesh.RecalculateBounds();var path=Art+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;}
  static Mesh RoundMesh(bool pointed){var v=new List<Vector3>();var tris=new List<int>();for(int i=0;i<12;i++){float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;var p=new Vector3(Mathf.Cos(a)*.5f,-.5f,Mathf.Sin(a)*.5f);var q=new Vector3(Mathf.Cos(b)*.5f,-.5f,Mathf.Sin(b)*.5f);var u=pointed?Vector3.up*.5f:p+Vector3.up;var w=pointed?u:q+Vector3.up;int n=v.Count;v.AddRange(new[]{p,u,q,q,u,w,Vector3.down*.5f,p,q,Vector3.up*.5f,w,u});tris.AddRange(Enumerable.Range(n,12));}var mesh=new Mesh();mesh.SetVertices(v);mesh.SetTriangles(tris,0);return SaveMesh(mesh,pointed?"Unit cone 12":"Unit cylinder 12");}
  static Mesh RockMesh(){float a=(1+Mathf.Sqrt(5))/2;var points=new[]{new Vector3(-1,a,0),new Vector3(1,a,0),new Vector3(-1,-a,0),new Vector3(1,-a,0),new Vector3(0,-1,a),new Vector3(0,1,a),new Vector3(0,-1,-a),new Vector3(0,1,-a),new Vector3(a,0,-1),new Vector3(a,0,1),new Vector3(-a,0,-1),new Vector3(-a,0,1)};var ids=new[]{0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};var mesh=new Mesh();mesh.vertices=ids.Select(i=>points[i].normalized*.5f).ToArray();mesh.triangles=Enumerable.Range(0,ids.Length).ToArray();return SaveMesh(mesh,"Unit faceted stone");}
  static GameObject Box(Transform root,string name,Vector3 pos,Vector3 size,Material mat,bool solid=true,bool detail=false){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=(detail?"D_":"")+name;go.transform.SetParent(root,false);go.transform.localPosition=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.isStatic=true;return go;}
  static GameObject MeshShape(Transform root,string name,Mesh mesh,Vector3 pos,Vector3 size,Material mat,bool solid=true,bool detail=false){var go=new GameObject((detail?"D_":"")+name);go.transform.SetParent(root,false);go.transform.localPosition=pos;go.transform.localScale=size;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;if(solid){var c=go.AddComponent<MeshCollider>();c.sharedMesh=mesh;c.convex=true;}go.isStatic=true;return go;}
  static GameObject Tube(Transform r,string n,Vector3 p,Vector3 s,Material m,bool solid=true,bool detail=false)=>MeshShape(r,n,cylinder,p,s,m,solid,detail);
  static GameObject Rock(Transform r,string n,Vector3 p,Vector3 s,Material m,bool solid=true,bool detail=false)=>MeshShape(r,n,rock,p,s,m,solid,detail);
  static void Beam(Transform r,string n,Vector3 a,Vector3 b,float width,Material m,bool solid=false,bool detail=false){var go=Box(r,n,(a+b)*.5f,new Vector3(width,width,(b-a).magnitude),m,solid,detail);go.transform.localRotation=Quaternion.LookRotation(b-a);}
  static MayhemLadder Ladder(Transform root,Vector3 bottom,Vector3 top)
  {
   var holder=Group(root,"Working ladder");var component=holder.gameObject.AddComponent<MayhemLadder>();component.bottom=Group(holder,"Ladder bottom - walk here",bottom);component.top=Group(holder,"Ladder top - safe landing",top);component.climbSpeed=2.7f;
   Vector3 forward=top-bottom;forward.y=0;forward.Normalize();if(forward.sqrMagnitude<.1f)forward=Vector3.forward;var right=Vector3.Cross(Vector3.up,forward);
   for(int side=-1;side<=1;side+=2)Beam(holder,"Ladder side rail",bottom+right*side*.44f, new Vector3(bottom.x,top.y+.9f,bottom.z)+right*side*.44f,.075f,steel);
   int count=Mathf.CeilToInt((top.y-bottom.y)/.3f);for(int i=0;i<count;i++)Beam(holder,"Ladder rung",bottom+Vector3.up*(.2f+i*.3f)-right*.44f,bottom+Vector3.up*(.2f+i*.3f)+right*.44f,.065f,timber);
   Box(root,"Ladder approach mat",bottom+Vector3.down*.035f,new Vector3(1.3f,.05f,1.3f),dark,false,true);return component;
  }
  public static void Combine(Transform root,string name)
  {
   var filters=root.GetComponentsInChildren<MeshFilter>();var levels=new List<Renderer>[2]{new List<Renderer>(),new List<Renderer>()};
   for(int level=0;level<2;level++)foreach(var material in filters.Select(f=>f.GetComponent<Renderer>().sharedMaterial).Distinct()){
    var pieces=filters.Where(f=>f.GetComponent<Renderer>().sharedMaterial==material&&(level==0||!f.name.StartsWith("D_"))).Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=root.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray();if(pieces.Length==0)continue;
    var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pieces,true,true);mesh=SaveMesh(mesh,name+" LOD"+level+" "+material.name);var go=new GameObject("LOD"+level+" "+material.name);go.layer=2;go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.On;go.isStatic=true;levels[level].Add(renderer);
   }
   foreach(var f in filters){var go=f.gameObject;UnityEngine.Object.DestroyImmediate(go.GetComponent<Renderer>());UnityEngine.Object.DestroyImmediate(f);if(go.GetComponent<Collider>()==null)UnityEngine.Object.DestroyImmediate(go);else{go.name="Collision - "+go.name;go.layer=0;}}
   var lod=root.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.14f,levels[0].ToArray()),new LOD(.008f,levels[1].ToArray())});lod.RecalculateBounds();lod.fadeMode=LODFadeMode.None;
  }

 // Window openings (1.6 m wide, 1.05-2.15 m high) every 3.2 m along the side walls, when asked for.
 static List<float> WindowCentres(float length,bool windows){var list=new List<float>();if(windows)for(float z=-length/2+2.2f;z<=length/2-2.2f+.01f;z+=3.2f)list.Add(z);return list;}
 static void Container(Transform r,float length,Material paint,bool windows=false,int graffiti=-1,bool doors=true){
  Box(r,"Raised steel floor",new Vector3(0,-.08f,0),new Vector3(3.2f,.16f,length),steel);
  Box(r,"Steel roof",new Vector3(0,3.15f,0),new Vector3(3.2f,.18f,length),paint);
  var openings=WindowCentres(length,windows);const float half=.8f,sill=1.05f,head=2.15f;
  foreach(int side in new[]{-1,1}){
   if(openings.Count==0)Box(r,"Corrugated side wall",new Vector3(side*1.55f,1.56f,0),new Vector3(.16f,3.12f,length),paint);
   else
   {
    Box(r,"Side wall below windows",new Vector3(side*1.55f,sill/2,0),new Vector3(.16f,sill,length),paint);
    Box(r,"Side wall above windows",new Vector3(side*1.55f,(head+3.12f)/2,0),new Vector3(.16f,3.12f-head,length),paint);
    float from=-length/2;foreach(float c in openings.Concat(new[]{length/2+half})){float to=c-half;if(to-from>.01f)Box(r,"Side wall between windows",new Vector3(side*1.55f,(sill+head)/2,(from+to)/2),new Vector3(.16f,head-sill,to-from),paint);from=c+half;}
    foreach(float c in openings){Box(r,"Window frame",new Vector3(side*1.6f,sill,c),new Vector3(.2f,.08f,half*2+.1f),white,false,true);Box(r,"Window frame",new Vector3(side*1.6f,head,c),new Vector3(.2f,.08f,half*2+.1f),white,false,true);foreach(int e in new[]{-1,1})Box(r,"Window frame",new Vector3(side*1.6f,(sill+head)/2,c+e*half),new Vector3(.2f,head-sill,.08f),white,false,true);}
   }
   for(float z=-length/2+.25f;z<length/2;z+=.55f){if(openings.Any(c=>Mathf.Abs(z-c)<half+.08f))continue;Box(r,"Corrugation rib",new Vector3(side*1.655f,1.56f,z),new Vector3(.07f,2.88f,.09f),paint,false,true);}
   foreach(int end in new[]{-1,1}){Box(r,"Corner casting",new Vector3(side*1.55f,1.58f,end*(length/2-.08f)),new Vector3(.26f,3.3f,.23f),steel,false);if(doors){Box(r,"Open door",new Vector3(side*1.95f,1.55f,end*(length/2+.7f)),new Vector3(.15f,3,1.5f),paint);Box(r,"Door locking bar",new Vector3(side*2.045f,1.55f,end*(length/2+.7f)),new Vector3(.07f,2.7f,.06f),steel,false,true);}}
   if(graffiti>=0){int tag=(graffiti+(side>0?0:3))%GraffitiCount;float width=Mathf.Min(length*.55f,5.5f),z=0;var decal=GameObject.CreatePrimitive(PrimitiveType.Quad);decal.name="D_Graffiti";UnityEngine.Object.DestroyImmediate(decal.GetComponent<Collider>());decal.transform.SetParent(r,false);float height=openings.Count==0?1.6f:.9f;decal.transform.localPosition=new Vector3(side*1.71f,openings.Count==0?1.55f:.55f,z);decal.transform.localRotation=Quaternion.LookRotation(new Vector3(-side,0,0));decal.transform.localScale=new Vector3(width,height,1);decal.GetComponent<Renderer>().sharedMaterial=Graffiti(tag);decal.isStatic=true;}
  }
  foreach(int end in new[]{-1,1}){Box(r,"Entrance header",new Vector3(0,3.08f,end*(length/2-.05f)),new Vector3(3.2f,.2f,.22f),white,false);Group(r,end<0?"Entrance front":"Entrance rear",new Vector3(0,.05f,end*(length/2+2)));}
  Group(r,"Interior clear",new Vector3(0,.05f,0));
 }
 static void Stack(Transform r)=>Stack(r,teal,orange,-1);
 static void Stack(Transform r,Material lower,Material top,int graffiti){Container(r,12,lower,false,graffiti);var upper=Group(r,"Upper enterable container",new Vector3(0,3.3f,0));Container(upper,12,top,graffiti>=0,-1);Ladder(r,new Vector3(1.05f,.05f,-6.35f),new Vector3(1.05f,3.35f,-5.1f)); /* against the end of the lower container, beside its entrance, up into the upper one */}
 static Mesh PipeMesh(){
  var vertices=new List<Vector3>();var indices=new List<int>();
  Action<Vector3,Vector3,Vector3,Vector3> quad=(a,b,c,d)=>{int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});};
  for(int i=0;i<20;i++){float a=i*Mathf.PI/10,b=(i+1)*Mathf.PI/10;Vector3 oa=new Vector3(Mathf.Cos(a)*2.35f,Mathf.Sin(a)*2.35f+1.95f,0),ob=new Vector3(Mathf.Cos(b)*2.35f,Mathf.Sin(b)*2.35f+1.95f,0),ia=new Vector3(Mathf.Cos(a)*2,Mathf.Sin(a)*2+1.95f,0),ib=new Vector3(Mathf.Cos(b)*2,Mathf.Sin(b)*2+1.95f,0);var front=Vector3.back*3.3f;var back=Vector3.forward*3.3f;quad(oa+front,oa+back,ob+back,ob+front);quad(ia+front,ib+front,ib+back,ia+back);quad(oa+front,ob+front,ib+front,ia+front);quad(oa+back,ia+back,ib+back,ob+back);}
  var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);return SaveMesh(mesh,"Hollow concrete pipe");
 }
 static void Pipe(Transform r){var mesh=PipeMesh();var go=MeshShape(r,"Hollow concrete pipe",mesh,Vector3.zero,Vector3.one,concrete,false);/* Solid wall: a ring of 24 overlapping convex boxes, closed at both ends. A concave mesh collider let players slip into the wall thickness and stick there. */for(int i=0;i<24;i++){float angle=(i+.5f)*Mathf.PI*2/24;var segment=new GameObject("Collision - pipe wall "+i);segment.transform.SetParent(r,false);segment.transform.localPosition=new Vector3(Mathf.Cos(angle)*2.175f,Mathf.Sin(angle)*2.175f+1.95f,0);segment.transform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);segment.AddComponent<BoxCollider>().size=new Vector3(.4f,2*2.35f*Mathf.Sin(Mathf.PI/24)+.12f,6.6f);segment.isStatic=true;}Box(r,"Walkable pipe floor",new Vector3(0,.25f,0),new Vector3(2.2f,.1f,6.6f),concrete); /* flat floor so players do not get stuck on the curved inside */Group(r,"Entrance front",new Vector3(0,.05f,-4.5f));Group(r,"Entrance rear",new Vector3(0,.05f,4.5f));Group(r,"Interior clear",new Vector3(0,.05f,0));}
 static void Scaffold(Transform r){
  Box(r,"Raised working deck",new Vector3(0,3-.12f,0),new Vector3(7,.24f,5),timber);
  foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){Box(r,"Scaffold upright",new Vector3(x*3.3f,2.1f,z*2.3f),new Vector3(.14f,4.2f,.14f),steel);Box(r,"Foot plate",new Vector3(x*3.3f,.04f,z*2.3f),new Vector3(.6f,.08f,.6f),steel);}
  foreach(int side in new[]{-1,1}){Beam(r,"Side cross brace",new Vector3(side*3.3f,.3f,-2.3f),new Vector3(side*3.3f,2.8f,2.3f),.09f,steel);Box(r,"Side rail",new Vector3(side*3.3f,3.7f,0),new Vector3(.1f,.12f,4.8f),orange);Box(r,"Rail cover panel",new Vector3(side*3.3f,3.4f,0),new Vector3(.1f,.65f,3.2f),teal);}
  Box(r,"Back rail",new Vector3(0,3.75f,2.3f),new Vector3(6.7f,.12f,.1f),orange);Box(r,"Front rail left",new Vector3(-2,3.75f,-2.3f),new Vector3(2.7f,.12f,.1f),orange);Box(r,"Front rail right",new Vector3(2,3.75f,-2.3f),new Vector3(2.7f,.12f,.1f),orange);
  Ladder(r,new Vector3(0,.05f,-2.85f),new Vector3(0,3.05f,-1.3f)); /* against the deck edge */Box(r,"Deck tool chest cover",new Vector3(-2,3.65f,.7f),new Vector3(1.6f,1.3f,1.6f),teal);
 }
 static void Crane(Transform r){
  Box(r,"Concrete foundation",new Vector3(0,.6f,0),new Vector3(5,1.2f,5),concrete);
  foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})Box(r,"Mast corner",new Vector3(x*.85f,9.5f,z*.85f),new Vector3(.25f,18,.25f),orange);
  for(int h=1;h<19;h+=2)foreach(int side in new[]{-1,1}){Beam(r,"Mast diagonal",new Vector3(-.85f,h,side*.85f),new Vector3(.85f,h+2,side*.85f),.13f,orange,false,true);Beam(r,"Mast side diagonal",new Vector3(side*.85f,h,-.85f),new Vector3(side*.85f,h+2,.85f),.13f,orange,false,true);}
  Box(r,"Turntable",new Vector3(0,18.3f,0),new Vector3(3,1,3),steel);Box(r,"Ladder landing",new Vector3(0,18.74f,-2.1f),new Vector3(1.6f,.12f,1.5f),steel);Ladder(r,new Vector3(0,.05f,-2.8f),new Vector3(0,18.86f,-1.1f));Box(r,"Crane cab",new Vector3(1.4f,18.4f,.3f),new Vector3(1.6f,1.7f,2.1f),teal,false);Box(r,"Cab window",new Vector3(1.4f,18.55f,-.79f),new Vector3(1.4f,1,.04f),glass,false);
  foreach(float z in new[]{-.65f,.65f})Beam(r,"Jib lower beam",new Vector3(-8,19,z),new Vector3(23,19,z),.18f,orange,false);Beam(r,"Jib upper beam",new Vector3(-8,20.5f,0),new Vector3(23,20.5f,0),.18f,orange,false);
  for(int x=-8;x<23;x+=2)foreach(int side in new[]{-1,1}){Beam(r,"Jib lattice",new Vector3(x,19,side*.65f),new Vector3(x+1,20.5f,0),.09f,orange,false,true);Beam(r,"Jib lattice",new Vector3(x+1,20.5f,0),new Vector3(x+2,19,side*.65f),.09f,orange,false,true);}
  Box(r,"Counterweight",new Vector3(-7,18.1f,0),new Vector3(2.7f,2,3),concrete,false);Beam(r,"Hoist cable",new Vector3(16,19,0),new Vector3(16,6.8f,0),.045f,steel,false);Tube(r,"Lifting hook",new Vector3(16,6.5f,0),new Vector3(.45f,.65f,.45f),orange,false);
 }
 static void Excavator(Transform r){
  foreach(int side in new[]{-1,1}){Box(r,"Rubber track",new Vector3(side*1.5f,.5f,0),new Vector3(.8f,1,4.6f),rubber);for(int z=-2;z<=2;z++) {var wheel=Tube(r,"Track wheel",new Vector3(side*1.95f,.5f,z),new Vector3(.65f,.15f,.65f),steel,false,true);wheel.transform.localRotation=Quaternion.Euler(0,0,90);}}
  Box(r,"Rotating body",new Vector3(0,1.65f,.2f),new Vector3(3.2f,1.3f,3.4f),orange);Box(r,"Cab",new Vector3(-.8f,2.7f,.2f),new Vector3(1.5f,1.5f,1.9f),teal);Box(r,"Windscreen",new Vector3(-.8f,2.8f,-.78f),new Vector3(1.2f,.95f,.05f),glass,false);Box(r,"Engine vents",new Vector3(.85f,2.35f,1),new Vector3(1.25f,.2f,1.2f),dark,false);
  Beam(r,"Boom",new Vector3(.8f,2,-1),new Vector3(.8f,5.2f,-4),.55f,orange,true);Beam(r,"Dipper arm",new Vector3(.8f,5.2f,-4),new Vector3(.8f,1.5f,-6.5f),.4f,orange,true);Beam(r,"Hydraulic ram",new Vector3(.8f,2.2f,-1.1f),new Vector3(.8f,4.6f,-3.3f),.18f,steel,false);Box(r,"Bucket",new Vector3(.8f,.65f,-6.5f),new Vector3(2,1.3f,1.4f),dark);for(int i=0;i<4;i++)Box(r,"Bucket tooth",new Vector3(.1f+i*.45f,.17f,-7.3f),new Vector3(.18f,.18f,.65f),steel,false,true);
 }
 static void Office(Transform r){Container(r,9,white);Ladder(r,new Vector3(2.05f,.05f,2.6f),new Vector3(1f,3.35f,2.6f));Box(r,"Interior desk",new Vector3(.9f,.65f,1),new Vector3(1,1.3f,2.8f),teal);foreach(int side in new[]{-1,1}){Box(r,"Blue window surround",new Vector3(side*1.67f,1.8f,-.8f),new Vector3(.08f,1.45f,3.5f),teal,false);Box(r,"Window glazing",new Vector3(side*1.72f,1.8f,-.8f),new Vector3(.04f,1.15f,3.1f),glass,false);}Box(r,"Office awning",new Vector3(0,3.25f,-5.4f),new Vector3(4,.18f,2.3f),teal,false);}
 static void Barrier(Transform r,bool tall){float h=tall?2.7f:1.35f;Box(r,"Concrete foot",new Vector3(0,.18f,0),new Vector3(4,.36f,1.4f),concrete);Box(r,"Concrete barrier",new Vector3(0,h/2,0),new Vector3(4,h,.65f),concrete);foreach(int side in new[]{-1,1})for(int i=-1;i<=1;i++){var stripe=Box(r,"High visibility stripe",new Vector3(i*1.1f,h-.35f,side*.335f),new Vector3(.45f,.4f,.025f),orange,false,true);stripe.transform.localRotation=Quaternion.Euler(0,0,-25);}}
 static void Reel(Transform r){var body=Tube(r,"Coiled cable",new Vector3(0,1.5f,0),new Vector3(2.5f,2.4f,2.5f),dark);body.transform.localRotation=Quaternion.Euler(0,0,90);foreach(int side in new[]{-1,1}){var end=Tube(r,"Reel timber end",new Vector3(side*1.3f,1.5f,0),new Vector3(3,.2f,3),timber);end.transform.localRotation=Quaternion.Euler(0,0,90);}}
 static void Pallets(Transform r){for(int y=0;y<2;y++)for(int x=0;x<2;x++){Box(r,"Pallet base",new Vector3(x*1.9f-.95f,y*1.1f+.12f,0),new Vector3(1.8f,.24f,1.8f),timber);Box(r,"Wrapped brick stack",new Vector3(x*1.9f-.95f,y*1.1f+.7f,0),new Vector3(1.6f,.9f,1.6f),orange);for(int i=-1;i<=1;i+=2)Box(r,"Packing strap",new Vector3(x*1.9f-.95f+i*.5f,y*1.1f+.7f,-.81f),new Vector3(.055f,.9f,.02f),white,false,true);}}
 static void Hoarding(Transform r){Box(r,"Site hoarding panel",new Vector3(0,1.6f,0),new Vector3(8,3.2f,.2f),teal);foreach(int side in new[]{-1,1}){Box(r,"Hoarding post",new Vector3(side*3.9f,1.7f,.2f),new Vector3(.2f,3.4f,.2f),steel);Box(r,"Hoarding stabiliser",new Vector3(side*3.9f,.15f,.9f),new Vector3(.5f,.3f,2),concrete);}Box(r,"Safety stripe",new Vector3(0,2.9f,-.12f),new Vector3(8,.15f,.03f),white,false,true);}
 static void Skip(Transform r){Box(r,"Skip floor",new Vector3(0,.1f,0),new Vector3(3,.2f,5),steel);foreach(int side in new[]{-1,1})Box(r,"Skip side",new Vector3(side*1.45f,1.1f,0),new Vector3(.2f,2,5),orange);Box(r,"Skip end",new Vector3(0,1.1f,2.4f),new Vector3(3,2,.2f),orange);Group(r,"Interior clear",new Vector3(0,.25f,0));}
 [MenuItem("Mayhem VR/Assets/Create Construction Prefab Kit")]
 public static void Build(){Directory.CreateDirectory(Art);AssetDatabase.Refresh();teal=Mat("Site teal",new Color(.12f,.48f,.5f));orange=Mat("Safety orange",new Color(.93f,.48f,.12f));steel=Mat("Galvanised steel",new Color(.48f,.56f,.6f));dark=Mat("Charcoal",new Color(.14f,.19f,.22f));white=Mat("Warm white",new Color(.87f,.88f,.81f));concrete=Mat("Concrete",new Color(.62f,.63f,.59f));timber=Mat("Plywood",new Color(.64f,.43f,.24f));rubber=Mat("Rubber",new Color(.075f,.09f,.1f));glass=Mat("Cab glass",new Color(.17f,.36f,.42f));red=Mat("Container red",new Color(.66f,.15f,.12f));blue=Mat("Container blue",new Color(.13f,.29f,.62f));yellow=Mat("Container yellow",new Color(.92f,.74f,.13f));green=Mat("Container green",new Color(.2f,.45f,.22f));purple=Mat("Container purple",new Color(.42f,.23f,.52f));grey=Mat("Container grey",new Color(.42f,.45f,.47f));for(int i=0;i<GraffitiCount;i++)graffiti[i]=null;cylinder=RoundMesh(false);cone=RoundMesh(true);rock=RockMesh();
  var jobs=new List<(string,Action<Transform>)>{("Container_Long_Through",r=>Container(r,12,teal)),("Container_Short_Through",r=>Container(r,6,orange)),("Container_Stack_2_Climbable",Stack),("Concrete_Pipe_Enterable",Pipe),("Scaffold_Tower_Ladder",Scaffold),("Tower_Crane",Crane),("Excavator",Excavator),("Site_Office_Enterable",Office),("Jersey_Barrier",r=>Barrier(r,false)),("Concrete_Panel_Cover",r=>Barrier(r,true)),("Cable_Reel_Large",Reel),("Brick_Pallets_Stack",Pallets),("Site_Hoarding",Hoarding),("Skip_Dumpster_Open",Skip)};
  var paints=Paints;
  for(int i=0;i<paints.Length;i++){var paint=paints[i];int tag=i%GraffitiCount,index=i;bool tagged=i%3!=2;
   jobs.Add(("Container_Long_"+paint.name,r=>Container(r,12,paint.paint,false,tagged?tag:-1)));
   jobs.Add(("Container_Short_"+paint.name,r=>Container(r,6,paint.paint,false,tagged?(tag+2)%GraffitiCount:-1)));
   jobs.Add(("Container_Long_Window_"+paint.name,r=>Container(r,12,paint.paint,true,index%2==0?(tag+4)%GraffitiCount:-1)));}
  for(int i=0;i<4;i++){int a=(i*3+2)%paints.Length,b=(i*5+3)%paints.Length,n=i;jobs.Add(("Container_Stack_2_Climbable_Mixed_"+(i+1),r=>Stack(r,paints[a].paint,paints[b].paint,n%2==0?n:-1)));}
  jobs.Add(("Container_Fort_Courtyard_1",r=>CourtyardFort(r,red,blue,yellow,teal,0)));
  jobs.Add(("Container_Fort_Courtyard_2",r=>CourtyardFort(r,purple,green,orange,grey,3)));
  jobs.Add(("Container_Fort_Tower_1",r=>TowerFort(r,blue,yellow,red,1)));
  jobs.Add(("Container_Fort_Tower_2",r=>TowerFort(r,green,purple,orange,4)));
  var scene=EditorSceneManager.NewPreviewScene();try{foreach(var job in jobs){var go=new GameObject(job.Item1);SceneManager.MoveGameObjectToScene(go,scene);job.Item2(go.transform);Combine(go.transform,job.Item1);PrefabUtility.SaveAsPrefabAsset(go,Kit+job.Item1+".prefab");UnityEngine.Object.DestroyImmediate(go);}}finally{EditorSceneManager.ClosePreviewScene(scene);}AssetDatabase.SaveAssets();Debug.Log("CONSTRUCTION KIT: "+jobs.Count+" lightweight prefabs, combined shared materials and two LODs.");
 }
}}
