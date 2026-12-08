using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 public static class MayhemCountrysideKitBuilder
 {
  public const string Kit="Assets/MayhemVR/Prefabs/Countryside/";
  const string Art=Kit+"Art/";
  static Material red,timber,cream,blue,roof,steel,rust,stone,hay,green,dark,white,tyre,glass;
  static Mesh cylinder,cone,rock;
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
  static void WindowWall(Transform root,string name,float x,float z,float width,float height,float yaw,Material material,bool door=false)
  {
   var wall=Group(root,name,new Vector3(x,0,z));wall.localRotation=Quaternion.Euler(0,yaw,0);float opening=door?2.2f:2.6f,bottom=door?0:1.15f,top=door?3.1f:2.65f;
   Box(wall,"Wall left",new Vector3(-(width+opening)/4,height/2,0),new Vector3((width-opening)/2,height,.24f),material);Box(wall,"Wall right",new Vector3((width+opening)/4,height/2,0),new Vector3((width-opening)/2,height,.24f),material);
   Box(wall,"Lintel",new Vector3(0,(height+top)/2,0),new Vector3(opening,height-top,.24f),material);if(bottom>0)Box(wall,"Window sill wall",new Vector3(0,bottom/2,0),new Vector3(opening,bottom,.24f),material);
   for(int side=-1;side<=1;side+=2)Box(wall,"Opening trim",new Vector3(side*(opening/2+.065f),(bottom+top)/2,-.16f),new Vector3(.13f,top-bottom+.15f,.12f),white,false,true);
   Box(wall,"Opening header trim",new Vector3(0,top+.06f,-.16f),new Vector3(opening+.25f,.12f,.12f),white,false,true);if(!door)Box(wall,"Open window sill",new Vector3(0,bottom,-.22f),new Vector3(opening+.3f,.11f,.5f),timber,false,true);
  }
  static void GableRoof(Transform r,float width,float depth,float eave,float rise,Material colour)
  {
   float half=width/2+.6f;float length=Mathf.Sqrt(half*half+rise*rise);float angle=Mathf.Atan2(rise,half)*Mathf.Rad2Deg;
   for(int side=-1;side<=1;side+=2){var part=Box(r,"Roof slope",new Vector3(side*half/2,eave+rise/2,0),new Vector3(length,.18f,depth+1.2f),colour);part.transform.localRotation=Quaternion.Euler(0,0,-side*angle);for(int i=0;i<Mathf.FloorToInt(depth/.65f);i++)Beam(r,"Roof raised seam",new Vector3(side*half,eave+.13f,-depth/2+i*.65f),new Vector3(0,eave+rise+.13f,-depth/2+i*.65f),.055f,steel,false,true);}
   Box(r,"Ridge cap",new Vector3(0,eave+rise+.12f,0),new Vector3(.25f,.15f,depth+1.3f),steel,false,true);
  }
  static void GableEnd(Transform r,float width,float depth,float eave,float rise,Material material)
  {
   var mesh=new Mesh{name="Gable temporary"};mesh.vertices=new[]{new Vector3(-width/2,eave,-.12f),new Vector3(0,eave+rise,-.12f),new Vector3(width/2,eave,-.12f),new Vector3(-width/2,eave,.12f),new Vector3(0,eave+rise,.12f),new Vector3(width/2,eave,.12f)};mesh.triangles=new[]{0,1,2,3,5,4,0,3,4,0,4,1,1,4,5,1,5,2,2,5,3,2,3,0};mesh.RecalculateNormals();
   // Persist each triangular cap so prefab meshes never depend on temporary scene objects.
   string meshName="Gable "+width.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" "+eave.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" "+rise.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);mesh=SaveMesh(mesh,meshName);
   foreach(int side in new[]{-1,1}){MeshShape(r,"Gable wall",mesh,new Vector3(0,0,side*depth/2),Vector3.one,material,true);Beam(r,"Gable verge",new Vector3(-width/2,eave,side*(depth/2+.18f)),new Vector3(0,eave+rise,side*(depth/2+.18f)),.15f,white,false,true);Beam(r,"Gable verge",new Vector3(width/2,eave,side*(depth/2+.18f)),new Vector3(0,eave+rise,side*(depth/2+.18f)),.15f,white,false,true);}
  }
  static MayhemLadder Ladder(Transform root,Vector3 bottom,Vector3 top)
  {
   var holder=Group(root,"Working ladder");var component=holder.gameObject.AddComponent<MayhemLadder>();component.bottom=Group(holder,"Ladder bottom - walk here",bottom);component.top=Group(holder,"Ladder top - safe landing",top);component.climbSpeed=2.7f;
   Vector3 forward=top-bottom;forward.y=0;forward.Normalize();if(forward.sqrMagnitude<.1f)forward=Vector3.forward;var right=Vector3.Cross(Vector3.up,forward);
   for(int side=-1;side<=1;side+=2)Beam(holder,"Ladder side rail",bottom+right*side*.44f, new Vector3(bottom.x,top.y+.9f,bottom.z)+right*side*.44f,.075f,steel);
   int count=Mathf.CeilToInt((top.y-bottom.y)/.3f);for(int i=0;i<count;i++)Beam(holder,"Ladder rung",bottom+Vector3.up*(.2f+i*.3f)-right*.44f,bottom+Vector3.up*(.2f+i*.3f)+right*.44f,.065f,timber);
   Box(root,"Ladder approach mat",bottom+Vector3.down*.035f,new Vector3(1.3f,.05f,1.3f),dark,false,true);return component;
  }
  static void Rail(Transform r,float y,float x1,float x2,float z)
  {for(float x=x1;x<=x2+.01f;x+=1.4f)Box(r,"Loft railing post",new Vector3(x,y+.55f,z),new Vector3(.12f,1.1f,.12f),timber);Beam(r,"Loft handrail",new Vector3(x1,y+1.1f,z),new Vector3(x2,y+1.1f,z),.12f,timber,true);Beam(r,"Loft lower rail",new Vector3(x1,y+.5f,z),new Vector3(x2,y+.5f,z),.10f,timber,true);}
  static void Loft(Transform r,float width,float depth,float height)
  {
   float front=1.5f,back=depth/2-.2f;Box(r,"Upper floor",new Vector3(0,height-.13f,(front+back)/2),new Vector3(width-.4f,.26f,back-front),timber);
   float x=-width/2+2;Ladder(r,new Vector3(x,.05f,front-1.1f),new Vector3(x,height+.05f,front+1.1f));Rail(r,height,-width/2+.35f,x-.85f,front);Rail(r,height,x+.85f,width/2-.35f,front);
   for(int side=-1;side<=1;side+=2)Box(r,"Loft supporting post",new Vector3(side*(width/2-.6f),height/2,(front+back)/2),new Vector3(.25f,height,.25f),timber);
   Group(r,"Upper floor cover point",new Vector3(width/2-2,height+.05f,back-1.8f));Box(r,"Loft feed chest",new Vector3(width/2-1.6f,height+.6f,back-1.1f),new Vector3(1.6f,1.2f,1.4f),timber);for(int i=0;i<3;i++)Box(r,"Loft hay bale",new Vector3(.6f+i*.9f,height+.5f,back-1),new Vector3(.85f,1,1.6f),hay);
  }
  static void Barn(Transform r,bool weathered)
  {
   float w=weathered?14:12,d=weathered?20:18,h=7;Material wall=weathered?timber:red;Box(r,"Ground floor",new Vector3(0,-.12f,0),new Vector3(w,.24f,d),stone);
   for(int side=-1;side<=1;side+=2){Box(r,"Barn side wall",new Vector3(side*w/2,h/2,0),new Vector3(.24f,h,d),wall);Box(r,"Door-side wall",new Vector3(side*(w+4.8f)/4,h/2,-d/2),new Vector3((w-4.8f)/2,h,.24f),wall);Box(r,"Rear door-side wall",new Vector3(side*(w+3)/4,h/2,d/2),new Vector3((w-3)/2,h,.24f),wall);}
   Box(r,"Front doorway header",new Vector3(0,6.15f,-d/2),new Vector3(4.8f,1.7f,.24f),wall);Box(r,"Rear doorway header",new Vector3(0,5.25f,d/2),new Vector3(3,3.5f,.24f),wall);
   GableRoof(r,w,d,h,2.4f,roof);GableEnd(r,w,d,h,2.4f,wall);
   for(int side=-1;side<=1;side+=2){for(float z=-d/2;z<=d/2;z+=.7f)Box(r,"Barn vertical board",new Vector3(side*(w/2+.15f),h/2,z),new Vector3(.07f,h,.055f),weathered?cream:timber,false,true);for(float z=-d/2;z<=d/2;z+=4)Box(r,"Barn corner framing",new Vector3(side*(w/2+.18f),h/2,z),new Vector3(.22f,h+.1f,.22f),white,false,true);for(int end=-1;end<=1;end+=2)Box(r,"Barn door jamb",new Vector3(side*(end<0?2.48f:1.58f),end<0?2.65f:1.75f,end*(d/2+.16f)),new Vector3(.16f,end<0?5.4f:3.6f,.2f),white,false,true);
    var door=Group(r,"Open sliding barn door",new Vector3(side*3.8f,0,-d/2-.24f));Box(door,"Door panel",new Vector3(0,2.4f,0),new Vector3(2.4f,4.8f,.14f),wall);Beam(door,"Door cross brace",new Vector3(-1.1f,.15f,-.12f),new Vector3(1.1f,4.65f,-.12f),.14f,white,false,true);Beam(door,"Door cross brace",new Vector3(1.1f,.15f,-.12f),new Vector3(-1.1f,4.65f,-.12f),.14f,white,false,true);
   }
   Beam(r,"Sliding door track",new Vector3(-5,5.4f,-d/2-.3f),new Vector3(5,5.4f,-d/2-.3f),.13f,steel,false,true);Loft(r,w,d,4.1f);Group(r,"Entrance front",new Vector3(0,.05f,-d/2-1.5f));Group(r,"Entrance rear",new Vector3(0,.05f,d/2+1.5f));Group(r,"Interior clear",new Vector3(0,.05f,-2));
   Box(r,"Barn weather vane post",new Vector3(0,10,0),new Vector3(.08f,1,.08f),steel,false,true);Beam(r,"Weather vane arrow",new Vector3(-.6f,10.4f,0),new Vector3(.6f,10.4f,0),.07f,steel,false,true);
  }
  static void House(Transform r,bool shop)
  {
   float w=shop?10:9,d=shop?12:10,h=3.8f;var wall=shop?blue:cream;Box(r,"Ground floor",new Vector3(0,-.10f,0),new Vector3(w,.2f,d),stone);
   WindowWall(r,"Front entrance",0,-d/2,w,h,0,wall,true);WindowWall(r,"Rear entrance",0,d/2,w,h,180,wall,true);WindowWall(r,"West open window",-w/2,0,d,h,90,wall);WindowWall(r,"East open window",w/2,0,d,h,-90,wall);
   GableRoof(r,w,d,h,1.9f,roof);GableEnd(r,w,d,h,1.9f,wall);
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Box(r,"Corner masonry",new Vector3(x*w/2,1.8f,z*d/2),new Vector3(.4f,3.6f,.4f),stone,false,true);
   Box(r,"Kitchen counter cover",new Vector3(w/2-1.1f,.65f,d/2-2),new Vector3(1.2f,1.3f,3.4f),timber);Box(r,"Interior partition left",new Vector3(-2,1.8f,1),new Vector3(3,3.6f,.2f),wall);Box(r,"Interior partition right",new Vector3(3.2f,1.8f,1),new Vector3(1.7f,3.6f,.2f),wall);
   Box(r,"Chimney",new Vector3(w/2-1.5f,5.25f,2),new Vector3(.75f,2.4f,.8f),rust);Box(r,"Chimney cap",new Vector3(w/2-1.5f,6.48f,2),new Vector3(.95f,.16f,1),stone,false,true);
   var porch=Box(r,"Porch roof",new Vector3(0,3.35f,-d/2-1.2f),new Vector3(5,.16f,2.7f),roof);porch.transform.localRotation=Quaternion.Euler(6,0,0);for(int side=-1;side<=1;side+=2)Box(r,"Porch post",new Vector3(side*2.2f,1.6f,-d/2-2.2f),new Vector3(.18f,3.2f,.18f),timber);
   Group(r,"Entrance front",new Vector3(0,.05f,-d/2-3));Group(r,"Entrance rear",new Vector3(0,.05f,d/2+1));Group(r,"Interior clear",new Vector3(0,.05f,-2));
  }
  static void Shed(Transform r,bool workshop,bool loft)
  {
   float w=loft?16:12,d=loft?20:14,h=loft?7:4.7f;Box(r,"Ground floor",new Vector3(0,-.12f,0),new Vector3(w,.24f,d),stone);
   for(int side=-1;side<=1;side+=2){Box(r,"Side wall",new Vector3(side*w/2,h/2,0),new Vector3(.22f,h,d),workshop?blue:timber);for(float z=-d/2;z<=d/2;z+=3)Box(r,"Shed steel rib",new Vector3(side*(w/2+.15f),h/2,z),new Vector3(.16f,h,.16f),steel,false,true);}
   if(workshop||loft){for(int side=-1;side<=1;side+=2){Box(r,"Front bay wall",new Vector3(side*(w+5.4f)/4,h/2,-d/2),new Vector3((w-5.4f)/2,h,.24f),workshop?blue:timber);Box(r,"Rear bay wall",new Vector3(side*(w+4)/4,h/2,d/2),new Vector3((w-4)/2,h,.24f),workshop?blue:timber);}Box(r,"Front bay lintel",new Vector3(0,h-.3f,-d/2),new Vector3(5.4f,.6f,.24f),steel);Box(r,"Rear bay lintel",new Vector3(0,h-.4f,d/2),new Vector3(4,.8f,.24f),steel);}
   else Box(r,"Shed back wall",new Vector3(0,h/2,d/2),new Vector3(w,h,.24f),timber);
   GableRoof(r,w,d,h,1.7f,roof);GableEnd(r,w,d,h,1.7f,workshop?blue:timber);
   Box(r,"Tool bench cover",new Vector3(w/2-1.2f,.7f,1),new Vector3(1.5f,1.4f,4),steel);for(int i=0;i<3;i++)Box(r,"Tool cupboard",new Vector3(-w/2+1,1.15f,-2+i*2),new Vector3(1.3f,2.3f,1.6f),blue);
   if(loft)Loft(r,w,d,4.3f);Group(r,"Entrance front",new Vector3(0,.05f,-d/2-1.5f));if(workshop||loft)Group(r,"Entrance rear",new Vector3(0,.05f,d/2+1.5f));Group(r,"Interior clear",new Vector3(0,.05f,-2));
  }
  static void Windmill(Transform r)
  {
   Box(r,"Ground floor",new Vector3(0,-.12f,0),new Vector3(7,.24f,7),stone);WindowWall(r,"Windmill entrance",0,-3.5f,7,6.8f,0,cream,true);WindowWall(r,"Windmill rear window",0,3.5f,7,6.8f,180,cream);for(int side=-1;side<=1;side+=2)Box(r,"Windmill side",new Vector3(side*3.5f,3.4f,0),new Vector3(.25f,6.8f,7),cream);GableRoof(r,7,7,6.8f,2.1f,roof);GableEnd(r,7,7,6.8f,2.1f,cream);Loft(r,7,7,3.6f);
   Tube(r,"Windmill axle",new Vector3(0,6.9f,-4),new Vector3(.5f,.6f,.5f),steel,false).transform.localRotation=Quaternion.Euler(90,0,0);
   for(int i=0;i<4;i++){var blade=Group(r,"Windmill fixed sail",new Vector3(0,6.9f,-4.4f));blade.localRotation=Quaternion.Euler(0,0,35+i*90);Box(blade,"Sail spar",new Vector3(0,2.1f,0),new Vector3(.18f,4.5f,.16f),timber,false);for(int slat=0;slat<6;slat++)Box(blade,"Sail lattice",new Vector3(.4f,1.1f+slat*.55f,0),new Vector3(1.1f,.25f,.12f),white,false,true);}
   Group(r,"Entrance front",new Vector3(0,.05f,-5));Group(r,"Interior clear",new Vector3(0,.05f,0));
  }
  static void Tower(Transform r,bool water)
  {
   if(water){for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){Box(r,"Water tower leg",new Vector3(x*2.3f,3.2f,z*2.3f),new Vector3(.3f,6.4f,.3f),timber);Beam(r,"Tower diagonal brace",new Vector3(x*2.3f,.2f,z*2.3f),new Vector3(-x*2.3f,5.9f,z*2.3f),.16f,timber);}
    Box(r,"Tower platform",new Vector3(0,6.27f,0),new Vector3(6,.26f,6),timber);Tube(r,"Water tank",new Vector3(0,8.35f,0),new Vector3(4.6f,3.8f,4.6f),blue);MeshShape(r,"Tank conical roof",cone,new Vector3(0,10.8f,0),new Vector3(5.2f,1.2f,5.2f),roof);for(int band=0;band<3;band++)Tube(r,"Tank iron band",new Vector3(0,6.65f+band*1.6f,0),new Vector3(4.68f,.13f,4.68f),steel,false,true);
    Ladder(r,new Vector3(0,.05f,-4),new Vector3(0,6.45f,-2.7f));Rail(r,6.4f,-3,-.8f,-3);Rail(r,6.4f,.8f,3,-3);for(int side=-1;side<=1;side+=2){var rail=Group(r,"Tower side safety rail");rail.localRotation=Quaternion.Euler(0,90,0);Rail(rail,6.4f,-3,3,side*3);}Rail(r,6.4f,-3,3,3);Tube(r,"Tower water pipe",new Vector3(2.55f,3.3f,2),new Vector3(.18f,6.6f,.18f),steel,false,true);
   }else{Tube(r,"Grain silo",new Vector3(0,4.6f,0),new Vector3(6.6f,9.2f,6.6f),cream);MeshShape(r,"Silo roof",cone,new Vector3(0,10,0),new Vector3(7.1f,1.6f,7.1f),roof);for(int band=0;band<12;band++)Tube(r,"Silo rolled steel seam",new Vector3(0,.4f+band*.76f,0),new Vector3(6.65f,.06f,6.65f),steel,false,true);
    Box(r,"Silo inspection platform",new Vector3(0,7.88f,-4),new Vector3(3.8f,.24f,2.8f),steel);Ladder(r,new Vector3(0,.05f,-6.2f),new Vector3(0,8.05f,-4.7f));Rail(r,8,-1.9f,-.85f,-5.4f);Rail(r,8,.85f,1.9f,-5.4f);for(int side=-1;side<=1;side+=2)Box(r,"Silo platform brace",new Vector3(side*1.5f,6.5f,-3.2f),new Vector3(.17f,3,.17f),steel);Tube(r,"Grain outlet",new Vector3(2,.8f,-2.6f),new Vector3(.6f,1.6f,.6f),steel,false,true);
   }
  }
  static void Wheels(Transform r,float width,float length,float radius)
  {foreach(int side in new[]{-1,1})foreach(int end in new[]{-1,1}){var p=new Vector3(side*width/2,radius,end*length/2);Tube(r,"Farm tyre",p,new Vector3(radius*2,.55f,radius*2),tyre).transform.localRotation=Quaternion.Euler(0,0,90);Tube(r,"Wheel hub",p+Vector3.right*side*.29f,new Vector3(radius,.08f,radius),cream,false,true).transform.localRotation=Quaternion.Euler(0,0,90);}}
  static void Machinery(Transform r,int kind)
  {
   if(kind==2){Box(r,"Trailer bed",new Vector3(0,1.1f,0),new Vector3(3.2f,.35f,6.3f),steel);for(int side=-1;side<=1;side+=2)Box(r,"Trailer tall side",new Vector3(side*1.6f,2.2f,0),new Vector3(.18f,2.2f,6.3f),timber);Box(r,"Trailer end board",new Vector3(0,2.2f,3.1f),new Vector3(3.2f,2.2f,.2f),timber);Wheels(r,3.2f,3,.65f);Beam(r,"Trailer tow bar",new Vector3(-1,1,-3.1f),new Vector3(0,.8f,-5),.18f,steel);Beam(r,"Trailer tow bar",new Vector3(1,1,-3.1f),new Vector3(0,.8f,-5),.18f,steel);return;}
   bool combine=kind==1;float w=combine?3.8f:2.5f,d=combine?6:4.5f;Box(r,"Farm vehicle chassis",new Vector3(0,1.2f,0),new Vector3(w,.75f,d),green);Wheels(r,w,d*.65f,combine?1:.85f);Box(r,"Engine hood",new Vector3(0,1.9f,-d*.25f),new Vector3(w*.8f,1.1f,d*.45f),green);Box(r,"Cab lower cover",new Vector3(0,2.1f,d*.23f),new Vector3(w*.7f,1.1f,2),green);for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Box(r,"Cab pillar",new Vector3(x*w*.35f,3.2f,d*.23f+z*.9f),new Vector3(.15f,1.4f,.15f),steel);Box(r,"Cab roof",new Vector3(0,3.9f,d*.23f),new Vector3(w*.9f,.2f,2.3f),green);Box(r,"Cab windscreen",new Vector3(0,3.2f,d*.23f-.92f),new Vector3(w*.66f,1.1f,.12f),glass);Tube(r,"Exhaust",new Vector3(w*.28f,2.6f,-d*.3f),new Vector3(.16f,2,.16f),steel,false,true);
   for(int side=-1;side<=1;side+=2){Box(r,"Wheel arch",new Vector3(side*w/2,1.9f,d*.28f),new Vector3(.7f,.16f,1.9f),green,false);Rock(r,"Front lamp",new Vector3(side*w*.25f,1.9f,-d/2-.05f),new Vector3(.28f,.28f,.12f),white,false,true);}
   if(combine){Tube(r,"Harvester cutting reel",new Vector3(0,.85f,-4.3f),new Vector3(1.2f,6.8f,1.2f),rust).transform.localRotation=Quaternion.Euler(0,0,90);Box(r,"Harvester cutter bar",new Vector3(0,.4f,-4.5f),new Vector3(7,.18f,1.3f),steel);for(int i=0;i<16;i++)Box(r,"Reel teeth",new Vector3(-3.2f+i*.43f,.65f,-4.7f),new Vector3(.06f,.7f,.08f),steel,false,true);Box(r,"Grain storage tank",new Vector3(0,2.65f,1.5f),new Vector3(3.5f,2,2.5f),green);var arm=Tube(r,"Unloading auger",new Vector3(3.2f,3.5f,1),new Vector3(.4f,4,.4f),green,false);arm.transform.localRotation=Quaternion.Euler(0,0,70);}
  }
  static void Cover(Transform r,int type)
  {
   switch(type){
    case 0:for(int level=0;level<3;level++)for(int x=0;x<3-level;x++){var p=new Vector3((x-(2-level)*.5f)*1.8f,.5f+level,0);Box(r,"Stacked square hay bale",p,new Vector3(1.75f,1,2),hay);for(int band=-1;band<=1;band+=2)Box(r,"Hay binding",p+Vector3.right*band*.5f,new Vector3(.06f,1.03f,2.03f),timber,false,true);}break;
    case 1:for(int x=-1;x<=1;x+=2){Tube(r,"Large round hay bale",new Vector3(x*1.25f,1.15f,0),new Vector3(2.3f,2.1f,2.3f),hay).transform.localRotation=Quaternion.Euler(90,0,0);for(int end=-1;end<=1;end+=2)Tube(r,"Bale spiral end",new Vector3(x*1.25f,1.15f,end*1.06f),new Vector3(1.65f,.04f,1.65f),cream,false,true).transform.localRotation=Quaternion.Euler(90,0,0);}break;
    case 2:for(int level=0;level<3;level++)for(int x=0;x<4-level;x++){var p=new Vector3((x-(3-level)*.5f)*.65f,.32f+level*.58f,0);Tube(r,"Stacked timber log",p,new Vector3(.64f,5,.64f),timber).transform.localRotation=Quaternion.Euler(90,0,0);foreach(int end in new[]{-1,1})Tube(r,"Cut log end",p+Vector3.forward*end*2.51f,new Vector3(.52f,.025f,.52f),cream,false,true).transform.localRotation=Quaternion.Euler(90,0,0);}break;
    case 3:for(int level=0;level<2;level++)for(int x=0;x<3-level;x++){var p=new Vector3(x*1.3f-1.3f,.6f+level*1.2f,0);Box(r,"Supply crate",p,new Vector3(1.2f,1.2f,1.3f),timber);for(int side=-1;side<=1;side+=2)Beam(r,"Crate diagonal bracing",p+new Vector3(-.53f,-.53f,side*.67f),p+new Vector3(.53f,.53f,side*.67f),.09f,cream,false,true);}break;
    case 4:for(int level=0;level<4;level++)for(int x=0;x<4-level;x++)Rock(r,"Stacked feed sack",new Vector3((x-(3-level)*.5f)*.85f,.25f+level*.48f,0),new Vector3(1.1f,.65f,1.7f),cream);break;
    case 5:case 6:for(int arm=0;arm<(type==6?2:1);arm++){var span=Group(r,"Stone wall span");span.localRotation=Quaternion.Euler(0,arm*90,0);if(arm==1)span.localPosition=new Vector3(-3,0,3);for(int row=0;row<(type==6?6:4);row++)for(int x=0;x<7;x++)Box(span,"Dry stone block",new Vector3((x-3)*.84f+(row%2)*.2f,.18f+row*.36f,0),new Vector3(.8f,.34f,.78f),stone);}break;
    case 7:case 8:for(int side=-1;side<=1;side+=2)Box(r,"Farm fence post",new Vector3(side*3,1.1f,0),new Vector3(.23f,2.2f,.23f),timber);for(int rail=0;rail<3;rail++)Box(r,"Fence cross rail",new Vector3(0,.45f+rail*.6f,0),new Vector3(6,.16f,.14f),timber);if(type==8){Beam(r,"Gate diagonal brace",new Vector3(-2.8f,.3f,0),new Vector3(2.8f,1.8f,0),.12f,steel);Box(r,"Gate latch",new Vector3(2.85f,1.2f,-.15f),new Vector3(.4f,.08f,.1f),steel,false,true);}break;
    case 9:Box(r,"Dense hedge collision",new Vector3(0,1.2f,0),new Vector3(7.6f,2.4f,1.5f),green);for(int i=0;i<7;i++)Rock(r,"Faceted hedge foliage",new Vector3(-3.4f+i*1.1f,1.4f+(i%2)*.15f,0),new Vector3(2.4f,2.7f,2),green,false);break;
    case 10:for(int i=0;i<5;i++){var go=Rock(r,"Field boulder",new Vector3((i%3-1)*1.8f,(i==0?1.4f:.85f),i/3*1.2f),new Vector3(i==0?3.7f:2.9f,i==0?3.5f:2.3f,2.8f),stone);go.transform.localRotation=Quaternion.Euler(i*11,i*63,0);}break;
    case 11:for(int i=0;i<8;i++){var b=Box(r,"Timber cover palisade",new Vector3((i-3.5f)*.42f,1.15f,0),new Vector3(.4f,2.3f+(i%3)*.12f,.4f),timber);b.transform.localRotation=Quaternion.Euler(0,0,(i%3-1)*3);}for(int rail=0;rail<2;rail++)Box(r,"Barricade brace",new Vector3(0,.55f+rail*1.15f,.25f),new Vector3(3.7f,.2f,.2f),steel,false,true);break;
   }
  }
  static void Landscape(Transform r,int kind)
  {
   if(kind<2){Tube(r,"Tree trunk",new Vector3(0,2.5f,0),new Vector3(.9f,5,.9f),timber);if(kind==0){for(int i=0;i<5;i++)Rock(r,"Oak canopy",new Vector3(Mathf.Sin(i*2.4f)*1.7f,5.8f+i%2,Mathf.Cos(i*2.4f)*1.5f),new Vector3(5,4,4.5f),green,false);for(int side=-1;side<=1;side+=2)Beam(r,"Tree branch",new Vector3(0,3.4f,0),new Vector3(side*1.8f,5,0),.3f,timber);}else for(int i=0;i<4;i++)MeshShape(r,"Pine canopy",cone,new Vector3(0,4+i*1.4f,0),new Vector3(5-i*.8f,3.5f,5-i*.8f),green,false);return;}
   if(kind==2){for(int i=0;i<12;i++){float a=i*Mathf.PI/6;var stoneBlock=Box(r,"Well stone ring",new Vector3(Mathf.Sin(a)*1.1f,.55f,Mathf.Cos(a)*1.1f),new Vector3(.65f,1.1f,.42f),stone);stoneBlock.transform.localRotation=Quaternion.Euler(0,i*30,0);}for(int side=-1;side<=1;side+=2)Box(r,"Well roof post",new Vector3(side*1.6f,1.7f,0),new Vector3(.16f,3.4f,.16f),timber);GableRoof(r,3.5f,2.5f,3.5f,.8f,roof);Tube(r,"Well spindle",new Vector3(0,2.3f,0),new Vector3(.16f,3.3f,.16f),timber,false).transform.localRotation=Quaternion.Euler(0,0,90);return;}
   Box(r,"Trough base",new Vector3(0,.15f,0),new Vector3(5,.3f,1.4f),stone);for(int side=-1;side<=1;side+=2){Box(r,"Trough long side",new Vector3(0,.65f,side*.65f),new Vector3(5,1,.18f),steel);Box(r,"Trough end",new Vector3(side*2.4f,.65f,0),new Vector3(.2f,1,1.4f),steel);}Box(r,"Trough water",new Vector3(0,.75f,0),new Vector3(4.6f,.04f,1.1f),glass,false);
  }
  static void Fuel(Transform r){Tube(r,"Horizontal farm fuel tank",new Vector3(0,1.9f,0),new Vector3(2.5f,6,2.5f),rust).transform.localRotation=Quaternion.Euler(90,0,0);for(int side=-1;side<=1;side+=2)Box(r,"Tank saddle support",new Vector3(0,.6f,side*1.9f),new Vector3(2.4f,1.2f,.6f),steel);Tube(r,"Tank filler cap",new Vector3(0,3.3f,.7f),new Vector3(.45f,.35f,.45f),steel,false,true);Box(r,"Fuel pump cabinet",new Vector3(2,1,1.7f),new Vector3(.7f,2,.7f),cream);Beam(r,"Fuel hose",new Vector3(2.3f,1.7f,1.7f),new Vector3(2.6f,.3f,.7f),.08f,tyre,false,true);}
  static void Combine(Transform root,string name)
  {
   var filters=root.GetComponentsInChildren<MeshFilter>();var levels=new List<Renderer>[2]{new List<Renderer>(),new List<Renderer>()};
   for(int level=0;level<2;level++)foreach(var material in filters.Select(f=>f.GetComponent<Renderer>().sharedMaterial).Distinct()){
    var pieces=filters.Where(f=>f.GetComponent<Renderer>().sharedMaterial==material&&(level==0||!f.name.StartsWith("D_"))).Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=root.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray();if(pieces.Length==0)continue;
    var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pieces,true,true);mesh=SaveMesh(mesh,name+" LOD"+level+" "+material.name);var go=new GameObject("LOD"+level+" "+material.name);go.layer=2;go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.On;go.isStatic=true;levels[level].Add(renderer);
   }
   foreach(var f in filters){var go=f.gameObject;UnityEngine.Object.DestroyImmediate(go.GetComponent<Renderer>());UnityEngine.Object.DestroyImmediate(f);if(go.GetComponent<Collider>()==null)UnityEngine.Object.DestroyImmediate(go);else{go.name="Collision - "+go.name;go.layer=0;}}
   var lod=root.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.14f,levels[0].ToArray()),new LOD(.008f,levels[1].ToArray())});lod.RecalculateBounds();lod.fadeMode=LODFadeMode.None;
  }
  [MenuItem("Mayhem VR/Assets/Create Countryside Prefab Kit")]
  public static void Build()
  {
   Directory.CreateDirectory(Art);AssetDatabase.Refresh();red=Mat("Barn red",new Color(.55f,.13f,.095f));timber=Mat("Farm timber",new Color(.32f,.22f,.13f));cream=Mat("Warm cream",new Color(.74f,.64f,.43f));blue=Mat("Farm blue",new Color(.22f,.39f,.46f));roof=Mat("Slate roof",new Color(.13f,.18f,.22f));steel=Mat("Farm steel",new Color(.4f,.44f,.43f));rust=Mat("Oxide red",new Color(.43f,.23f,.13f));stone=Mat("Countryside stone",new Color(.46f,.48f,.41f));hay=Mat("Harvest gold",new Color(.76f,.55f,.19f));green=Mat("Farm green",new Color(.24f,.36f,.15f));dark=Mat("Dark rubber",new Color(.045f,.055f,.05f));white=Mat("Painted ivory",new Color(.86f,.83f,.68f));tyre=dark;glass=Mat("Blue glass",new Color(.17f,.36f,.4f));cylinder=RoundMesh(false);cone=RoundMesh(true);rock=RockMesh();
   var jobs=new List<(string,Action<Transform>)>{("Barn_Red_Loft",r=>Barn(r,false)),("Barn_Timber_Loft",r=>Barn(r,true)),("Farmhouse_Enterable",r=>House(r,false)),("Farm_Store_Enterable",r=>House(r,true)),("Workshop_DriveThrough",r=>Shed(r,true,false)),("Machine_Shed_Enterable",r=>Shed(r,false,false)),("Granary_Mezzanine",r=>Shed(r,false,true)),("Windmill_Loft",Windmill),("Water_Tower_Ladder",r=>Tower(r,true)),("Grain_Silo_Ladder",r=>Tower(r,false)),("Fuel_Tank",Fuel),("Tractor",r=>Machinery(r,0)),("Combine_Harvester",r=>Machinery(r,1)),("Farm_Trailer",r=>Machinery(r,2))};
   var covers=new[]{"Hay_Bales_High_Stack","Hay_Bales_Round_Pair","Timber_Log_Pile","Supply_Crates_Stack","Feed_Sacks_Stack","Stone_Wall_Low","Stone_Wall_High_Corner","Timber_Fence","Farm_Gate_Closed","Hedgerow_Dense","Field_Boulder_Cluster","Timber_Barricade"};for(int i=0;i<covers.Length;i++){int index=i;jobs.Add((covers[i],r=>Cover(r,index)));}
   var landscape=new[]{"Oak_Tree","Pine_Tree","Stone_Well","Water_Trough"};for(int i=0;i<landscape.Length;i++){int index=i;jobs.Add((landscape[i],r=>Landscape(r,index)));}jobs.Add(("Ladder_4m",r=>Ladder(r,new Vector3(0,.05f,0),new Vector3(0,4.05f,1.3f))));
   var preview=EditorSceneManager.NewPreviewScene();try{foreach(var job in jobs){var root=new GameObject(job.Item1);SceneManager.MoveGameObjectToScene(root,preview);try{job.Item2(root.transform);Combine(root.transform,job.Item1);PrefabUtility.SaveAsPrefabAsset(root,Kit+job.Item1+".prefab");}finally{UnityEngine.Object.DestroyImmediate(root);}}}finally{EditorSceneManager.ClosePreviewScene(preview);}
   AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("Countryside kit created: "+jobs.Count+" reusable prefabs at "+Kit);
  }
 }
}
