using System;using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Neon Skyway: a glowing ribbon road high above a neon city at night. A figure of eight that flies over itself,
 /// with big swoops up and down, banked bends, two jump crests, walls along both edges, neon hoops over the road,
 /// pylons down to a grid floor, and hundreds of lit towers and signs. Built as combined meshes so it stays light.
 /// </summary>
 public static partial class MayhemRaceTrackBuilder
 {
  const float NeonWidth=16;
  static readonly Color[] Neon={new Color(1,.12f,.7f),new Color(0,.95f,1),new Color(1,.9f,.1f),new Color(.45f,1,.2f),new Color(.62f,.3f,1),new Color(1,.45f,.05f)};
  // ------------------------------------------------------------------ combined geometry
  sealed class Batch{public readonly List<Vector3> v=new List<Vector3>();public readonly List<Vector2> uv=new List<Vector2>();public readonly List<int> t=new List<int>();}
  static readonly Dictionary<Material,Batch> batches=new Dictionary<Material,Batch>();
  static Batch B(Material m){if(!batches.TryGetValue(m,out var b))batches[m]=b=new Batch();return b;}
  /// <summary>A box with UVs in metres / <paramref name="tile"/>, so window textures keep their size on any tower.</summary>
  static void AddBox(Material m,Vector3 centre,Quaternion rotation,Vector3 size,float tile=1,bool bottom=false)
  {
   var b=B(m);var h=size*.5f;
   void Face(Vector3 n,Vector3 a,Vector3 c,float wa,float wc)
   {
    int i=b.v.Count;var o=n*Vector3.Dot(n,h)-a*Vector3.Dot(a,h)-c*Vector3.Dot(c,h);
    var p0=o;var p1=o+a*wa;var p2=o+a*wa+c*wc;var p3=o+c*wc;
    foreach(var p in new[]{p0,p1,p2,p3})b.v.Add(centre+rotation*p);
    b.uv.Add(Vector2.zero);b.uv.Add(new Vector2(wa/tile,0));b.uv.Add(new Vector2(wa/tile,wc/tile));b.uv.Add(new Vector2(0,wc/tile));
    b.t.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
   }
   Face(Vector3.forward,Vector3.right,Vector3.up,size.x,size.y);Face(Vector3.back,Vector3.left,Vector3.up,size.x,size.y);
   Face(Vector3.right,Vector3.back,Vector3.up,size.z,size.y);Face(Vector3.left,Vector3.forward,Vector3.up,size.z,size.y);
   Face(Vector3.up,Vector3.right,Vector3.back,size.x,size.z);if(bottom)Face(Vector3.down,Vector3.right,Vector3.forward,size.x,size.z);
  }
  static void AddQuad(Material m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){var B_=B(m);int i=B_.v.Count;B_.v.Add(a);B_.v.Add(b);B_.v.Add(c);B_.v.Add(d);B_.uv.Add(Vector2.zero);B_.uv.Add(Vector2.right);B_.uv.Add(Vector2.one);B_.uv.Add(Vector2.up);B_.t.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});}
  /// <summary>A smooth square tube along an elliptical arc (radii rx sideways, ry up, lifted by <paramref name="lift"/>), in the plane of right/up.</summary>
  static void AddArc(Material m,Vector3 centre,Vector3 right,Vector3 up,float rx,float ry,float lift,float thick,float from,float to,int segments=28)
  {
   var fwd=Vector3.Cross(right,up).normalized;float h=thick*.5f;
   Vector3[] Ring(float a){var p=centre+right*(-Mathf.Cos(a)*rx)+up*(lift+Mathf.Sin(a)*ry);var outward=(right*(-Mathf.Cos(a))*ry+up*Mathf.Sin(a)*rx).normalized;return new[]{p+outward*h+fwd*h,p+outward*h-fwd*h,p-outward*h-fwd*h,p-outward*h+fwd*h};}
   var prev=Ring(from);
   for(int s=1;s<=segments;s++){var next=Ring(Mathf.Lerp(from,to,s/(float)segments));for(int k=0;k<4;k++){int k2=(k+1)%4;AddQuad(m,prev[k],prev[k2],next[k2],next[k]);AddQuad(m,prev[k],next[k],next[k2],prev[k2]);}prev=next;}
  }
  static int FlushBatches(Transform parent,string name)
  {
   int objects=0;
   foreach(var pair in batches)
   {
    var b=pair.Value;int quads=b.t.Count/6;
    for(int start=0;start<quads;start+=15000)
    {
     int end=Mathf.Min(quads,start+15000);var mesh=new Mesh{name=name+" "+pair.Key.name+" "+objects,indexFormat=IndexFormat.UInt32};
     var verts=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();
     for(int q=start;q<end;q++){int baseV=verts.Count;for(int k=0;k<4;k++){verts.Add(b.v[q*4+k]);uvs.Add(b.uv[q*4+k]);}tris.AddRange(new[]{baseV,baseV+2,baseV+1,baseV,baseV+3,baseV+2});}
     mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
     var go=new GameObject(mesh.name);go.layer=2;go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=pair.Key;r.shadowCastingMode=ShadowCastingMode.Off;go.isStatic=true;objects++;
    }
   }
   batches.Clear();return objects;
  }
  static Material Glow(int k){var c=Neon[Mod(k,Neon.Length)];return DoubleSided(Unlit("Neon "+Mod(k,Neon.Length),c));}
  static Material Emissive(string name,Texture2D tex,Color baseColour,float emission,float smooth=.5f)
  {
   var m=Lit(name,baseColour,tex,smooth);m.SetTexture("_EmissionMap",tex);m.SetColor("_EmissionColor",Color.white*emission);m.EnableKeyword("_EMISSION");m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;EditorUtility.SetDirty(m);return m;
  }
  // ------------------------------------------------------------------ the sky road
  static Vector3[] NeonCentreLine(out float[] bank,out string note)
  {
   float k=1;Vector3[] pts=null;bank=null;note="";
   for(int attempt=0;attempt<12;attempt++,k*=.85f)
   {
    var dense=new List<Vector3>();
    for(int i=0;i<5000;i++)
    {
     float t=i/5000f*Mathf.PI*2;
     float x=650*Mathf.Sin(t)+85*k*Mathf.Sin(3*t+.4f)+40*k*Mathf.Sin(7*t+1.7f);
     float z=430*Mathf.Sin(2*t)+110*k*Mathf.Sin(5*t+1.1f)+35*k*Mathf.Cos(9*t);
     float y=80+30*Mathf.Cos(t)+14*Mathf.Sin(4*t)+6*Mathf.Sin(9*t+1);
     dense.Add(new Vector3(x,y,z));
    }
    // Even 6 m spacing along the ground plan, heights carried along.
    int n0=dense.Count;float total=0;for(int i=0;i<n0;i++){var a=dense[i];var b=dense[(i+1)%n0];total+=new Vector2(b.x-a.x,b.z-a.z).magnitude;}
    int count=Mathf.RoundToInt(total/6);float step=total/count;pts=new Vector3[count];int seg=0;float segStart=0;float SegLen(int s){var a=dense[s];var b=dense[(s+1)%n0];return new Vector2(b.x-a.x,b.z-a.z).magnitude;}float len=SegLen(0);
    for(int j=0;j<count;j++){float s=j*step;while(segStart+len<s&&seg<n0-1){segStart+=len;seg++;len=SegLen(seg);}pts[j]=Vector3.Lerp(dense[seg],dense[(seg+1)%n0],len>0?(s-segStart)/len:0);float f=j/(float)count*Mathf.PI*2;pts[j].y=80+30*Mathf.Cos(f)+14*Mathf.Sin(4*f)+4*Mathf.Sin(9*f+1);} // heights by distance along the road, so no ramp is steeper than about 18%
    int n=pts.Length;float minR=MinBendRadius(pts.Select(p=>new Vector2(p.x,p.z)).ToArray());bool clear=true;
    for(int i=0;i<n&&clear;i+=2)for(int j=i+20;j<n;j+=2){if(n-(j-i)<20)continue;var a=pts[i];var b=pts[j];float dx=a.x-b.x,dz=a.z-b.z;if(dx*dx+dz*dz<34*34&&Mathf.Abs(a.y-b.y)<16){clear=false;break;}}
    if(minR>=40&&clear){note="min bend radius "+minR.ToString("0")+" m";break;}
    note="kept attempt "+attempt+" (radius "+minR.ToString("0")+", clear "+clear+")";
   }
   int count2=pts.Length;
   // Two jump crests on the straightest bits, then a gentle smooth.
   float Bend(int i){var a=pts[Mod(i-3,count2)]-pts[Mod(i-5,count2)];var b=pts[Mod(i+5,count2)]-pts[Mod(i+3,count2)];a.y=b.y=0;return Vector3.Angle(a,b);}
   foreach(float at in new[]{.3f,.8f}){int c=Mathf.RoundToInt(at*count2),best=c;float least=999;for(int k2=-25;k2<=25;k2++){float bb=Bend(c+k2);if(bb<least){least=bb;best=c+k2;}}for(int k2=-8;k2<=8;k2++){int i=Mod(best+k2,count2);pts[i].y+=4.5f*Mathf.Exp(-(k2*k2)/(2*3.2f*3.2f));}}
   bank=new float[count2];
   for(int i=0;i<count2;i++){var a=pts[Mod(i,count2)]-pts[Mod(i-4,count2)];var b=pts[Mod(i+4,count2)]-pts[i];a.y=b.y=0;bank[i]=-Mathf.Clamp(Vector3.SignedAngle(a,b,Vector3.up)*.55f,-16,16);}
   for(int pass=0;pass<4;pass++){var q=new float[count2];for(int i=0;i<count2;i++)q[i]=(bank[Mod(i-2,count2)]+bank[Mod(i-1,count2)]*2+bank[i]*2+bank[Mod(i+1,count2)]*2+bank[Mod(i+2,count2)])/8;bank=q;}
   return pts;
  }
  /// <summary>A strip along the track with a cross-section <paramref name="profile"/> in (sideways, up) metres in the banked frame.</summary>
  static Mesh Strip(string name,Vector3[] c,Vector3[] r,Vector3[] u,float[] v,int from,int to,Vector2[] profile,bool upFacing)
  {
   var verts=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();int across=profile.Length;var pu=new float[across];for(int k=1;k<across;k++)pu[k]=pu[k-1]+(profile[k]-profile[k-1]).magnitude;float total=Mathf.Max(.01f,pu[across-1]);
   int rows=c.Length;
   for(int row=from;row<=to;row++){int w=Mod(row,rows);for(int k=0;k<across;k++){verts.Add(c[w]+r[w]*profile[k].x+u[w]*profile[k].y);uvs.Add(new Vector2(pu[k]/total,v[row]));}}
   int count=to-from+1;for(int row=1;row<count;row++)for(int k=1;k<across;k++){int a=(row-1)*across+k-1,b=a+1,cc=row*across+k-1,d=cc+1;tris.AddRange(new[]{a,cc,b,b,cc,d});}
   var mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
   if(upFacing&&mesh.normals[across/2].y<0){for(int t=0;t<tris.Count;t+=3){int x=tris[t+1];tris[t+1]=tris[t+2];tris[t+2]=x;}mesh.SetTriangles(tris,0);mesh.RecalculateNormals();}
   mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
  }
  static GameObject MeshObject(Transform parent,Mesh mesh,Material m,bool collide,int layer)
  {
   var go=new GameObject(mesh.name);go.layer=layer;go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
   if(collide)go.AddComponent<MeshCollider>().sharedMesh=mesh;go.isStatic=true;return go;
  }
  static Material DoubleSided(Material m){m.SetFloat("_Cull",0);m.doubleSidedGI=true;EditorUtility.SetDirty(m);return m;}
  static string BuildNeon(Scene scene,RaceMap m)
  {
   batches.Clear();
   var pts=NeonCentreLine(out var bank,out var shapeNote);int n=pts.Length;
   var root=new GameObject(m.title+" - generated");SceneManager.MoveGameObjectToScene(root,scene);var track=MakeTrack(root,pts,NeonWidth);track.resetBelow=10;
   // Frames: banked right and up per row, 3 m apart.
   const int sub=2;int rows=n*sub;var c=new Vector3[rows];var r=new Vector3[rows];var u=new Vector3[rows];var v=new float[rows+1];
   for(int row=0;row<rows;row++)
   {
    int i=row/sub;float f=(row%sub)/(float)sub;c[row]=Vector3.Lerp(track.Point(i),track.Point(i+1),f);
    var fwd=(track.Point(i+1)-track.Point(i)).normalized;float b=Mathf.Lerp(bank[i],bank[Mod(i+1,n)],f)*Mathf.Deg2Rad;var flatRight=Vector3.Slerp(track.Right(i),track.Right(i+1),f).normalized;
    r[row]=(flatRight*Mathf.Cos(b)+Vector3.up*Mathf.Sin(b)).normalized;u[row]=Vector3.Cross(fwd,r[row]).normalized;if(u[row].y<0)u[row]=-u[row];
   }
   for(int row=1;row<=rows;row++)v[row]=v[row-1]+Vector3.Distance(c[row-1],c[row%rows])/NeonWidth;
   // Road deck: glowing lane lines on dark glass, walls with neon tops, a dark underside.
   var roadTex=Pattern("Neon road",128,128,(x,y)=>{bool edge=x<5||x>122;bool lane=(Mathf.Abs(x-43)<2||Mathf.Abs(x-85)<2)&&(y/16)%2==0;bool grid=x%32==0||y%32==0;return edge?new Color(1,.15f,.75f):lane?new Color(0,.95f,1):grid?new Color(.16f,.08f,.3f):new Color(.06f,.04f,.12f);},true);
   var roadMat=Emissive("Neon road",roadTex,new Color(.3f,.3f,.35f),1.6f,.6f);
   var wallMat=DoubleSided(Lit("Neon wall",new Color(.1f,.08f,.16f),null,.7f));var under=DoubleSided(Lit("Neon underside",new Color(.06f,.05f,.09f),null,.4f));
   var stripeTex=Pattern("Neon candy",4,64,(x,y)=>Neon[(y/16)%4],true);var stripe=DoubleSided(Unlit("Neon candy stripe",Color.white));stripe.SetTexture("_BaseMap",stripeTex);stripe.mainTexture=stripeTex;
   float hw=NeonWidth*.5f;var deck=new GameObject("Sky road").transform;deck.SetParent(root.transform,false);
   for(int start=0;start<rows;start+=80)
   {
    int end=Mathf.Min(rows,start+80);
    MeshObject(deck,Strip("Deck "+start,c,r,u,v,start,end,new[]{new Vector2(-hw,0),new Vector2(-hw*.66f,0),new Vector2(-hw*.33f,0),new Vector2(0,0),new Vector2(hw*.33f,0),new Vector2(hw*.66f,0),new Vector2(hw,0)},true),roadMat,true,0);
    MeshObject(deck,Strip("Walls L "+start,c,r,u,v,start,end,new[]{new Vector2(-hw,0),new Vector2(-hw,1.2f),new Vector2(-hw-.5f,1.2f),new Vector2(-hw-.5f,-1.6f)},false),wallMat,true,0);
    MeshObject(deck,Strip("Walls R "+start,c,r,u,v,start,end,new[]{new Vector2(hw+.5f,-1.6f),new Vector2(hw+.5f,1.2f),new Vector2(hw,1.2f),new Vector2(hw,0)},false),wallMat,true,0);
    MeshObject(deck,Strip("Underside "+start,c,r,u,v,start,end,new[]{new Vector2(-hw-.5f,-1.6f),new Vector2(hw+.5f,-1.6f)},false),under,false,2);
    MeshObject(deck,Strip("Neon L "+start,c,r,u,v,start,end,new[]{new Vector2(-hw+.02f,1.24f),new Vector2(-hw-.52f,1.24f)},false),stripe,false,2);
    MeshObject(deck,Strip("Neon R "+start,c,r,u,v,start,end,new[]{new Vector2(hw+.52f,1.24f),new Vector2(hw-.02f,1.24f)},false),stripe,false,2);
    MeshObject(deck,Strip("Glow skirt "+start,c,r,u,v,start,end,new[]{new Vector2(-hw-.55f,-1.1f),new Vector2(-hw-.55f,-1.5f)},false),Glow(1),false,2);
    MeshObject(deck,Strip("Glow skirt R "+start,c,r,u,v,start,end,new[]{new Vector2(hw+.55f,-1.5f),new Vector2(hw+.55f,-1.1f)},false),Glow(0),false,2);
   }
   Physics.SyncTransforms();
   // Pylons down to the floor (never through a lower stretch), with neon rings.
   var pylon=Lit("Neon pylon",new Color(.12f,.1f,.18f),null,.6f);int pylons=0;
   for(int i=0;i<n;i+=9)
   {
    var top=track.Point(i);bool blocked=false;for(int j=0;j<n;j+=2){if(Mathf.Abs(track.Delta(i,j))<12)continue;var p=track.Point(j);if(p.y<top.y&&new Vector2(p.x-top.x,p.z-top.z).sqrMagnitude<20*20){blocked=true;break;}}
    if(blocked)continue;float h=top.y-1.6f;var rot=Quaternion.Euler(0,track.Yaw(i),0);
    AddBox(pylon,new Vector3(top.x,h*.5f,top.z),rot,new Vector3(3,h,3),6);AddBox(pylon,new Vector3(top.x,h-.8f,top.z),rot,new Vector3(NeonWidth*.7f,1.6f,3.4f),6);
    for(float y=12;y<h-6;y+=18)AddBox(Glow(pylons+(int)(y/18)),new Vector3(top.x,y,top.z),rot,new Vector3(3.4f,.5f,3.4f));pylons++;
   }
   // Neon hoops over the road, colours cycling.
   int hoops=0;
   for(int i=11;i<n-6;i+=22)
   {
    int row=i*sub;var mat=Glow(hoops);float rad=hw+1.4f;
    AddArc(mat,c[row],r[row],u[row],rad,rad*.8f,1.2f,.8f,0,Mathf.PI);
    hoops++;
   }
   // Chevron boards on the outside wall of sharp bends.
   var chevronTex=Pattern("Neon chevron",64,32,(x,y)=>{float s=Mathf.Repeat(x/32f+Mathf.Abs(y/32f-.5f)*.9f,1);return s<.4f?new Color(1,.95f,.3f):new Color(.9f,.05f,.55f);},false);
   var chevRight=Unlit("Neon chevron right",Color.white);chevRight.SetTexture("_BaseMap",chevronTex);chevRight.mainTexture=chevronTex;var chevLeft=Unlit("Neon chevron left",Color.white);chevLeft.SetTexture("_BaseMap",chevronTex);chevLeft.mainTexture=chevronTex;chevLeft.SetTextureScale("_BaseMap",new Vector2(-1,1));chevLeft.SetTextureOffset("_BaseMap",new Vector2(1,0));
   var signs=new GameObject("Bend boards").transform;signs.SetParent(root.transform,false);int boards=0,lastBoard=-99;
   for(int i=0;i<n;i++)
   {
    float b2=Vector3.SignedAngle(track.Forward(i-3),track.Forward(i+3),Vector3.up);if(Mathf.Abs(b2)<20||i-lastBoard<4)continue;lastBoard=i;int outside=b2>0?-1:1;int row=i*sub;
    var p=c[row]+r[row]*outside*(hw+.25f)+u[row]*2.4f;var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name="Bend board";q.layer=2;UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());q.transform.SetParent(signs,false);
    q.transform.SetPositionAndRotation(p,Quaternion.LookRotation(track.Forward(i),u[row]));q.transform.localScale=new Vector3(2.6f,1.3f,1);q.GetComponent<Renderer>().sharedMaterial=b2>0?chevRight:chevLeft;q.isStatic=true;boards++;
   }
   // Start: a big chequered arch, the line and the grid painted on the deck.
   var checker=Pattern("Checker",8,8,(x,y)=>((x/2+y/2)%2==0)?Color.white:new Color(.08f,.08f,.08f),true);var line=Lit("Start line",Color.white,checker,.1f);line.SetTextureScale("_BaseMap",new Vector2(NeonWidth/3.2f,.5f));
   var startGroup=new GameObject("Start and finish").transform;startGroup.SetParent(root.transform,false);
   Flat(startGroup,"Start line",track.Point(0)+u[0]*.02f,u[0],track.Forward(0),new Vector2(NeonWidth,1.6f),line);
   AddArc(Glow(0),c[0],r[0],u[0],hw+2.5f,hw+2.5f,1.2f,1.6f,0,Mathf.PI);AddArc(Glow(2),c[0]-track.Forward(0)*1.7f,r[0],u[0],hw+2.5f,hw+2.5f,1.2f,.8f,0,Mathf.PI);
   var paint=Unlit("Neon grid paint",new Color(.9f,.9f,1));
   for(int slot=0;slot<MayhemRace.MaxCars;slot++){var p=track.GridPosition(slot,out float yaw);int i=track.Wrap(-3-slot/2*2);var up=u[i*sub];var f=Quaternion.Euler(0,yaw,0)*Vector3.forward;var rr=Vector3.Cross(up,f).normalized;var g=p+up*.03f;
    Flat(startGroup,"Grid "+(slot+1),g+f*3.1f,up,f,new Vector2(3,.3f),paint);Flat(startGroup,"Grid side",g+f*1.6f-rr*1.5f,up,f,new Vector2(.3f,3),paint);Flat(startGroup,"Grid side",g+f*1.6f+rr*1.5f,up,f,new Vector2(.3f,3),paint);}
   // Floor: a glowing grid far below.
   var gridTex=Pattern("Neon floor",64,64,(x,y)=>x<2||y<2?new Color(.6f,.1f,.9f):(x==32||y==32)?new Color(.08f,.3f,.45f):new Color(.02f,.01f,.05f),false);
   var floor=Unlit("Neon floor",Color.white);floor.SetTexture("_BaseMap",gridTex);floor.mainTexture=gridTex;floor.SetTextureScale("_BaseMap",new Vector2(160,160));
   var floorGo=Sheet(root.transform,"Floor",new Vector3(0,0,0),new Vector2(8000,8000),floor);floorGo.layer=0;floorGo.AddComponent<BoxCollider>().size=new Vector3(1,1,.02f);
   // The city: towers of lit windows with neon roof lines, spires and signs, lower blocks under the road.
   var rng=new System.Random(1501);float Rand(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
   var windowMats=new Material[3];
   for(int k=0;k<3;k++){int kk=k;var tex=Pattern("Neon windows "+k,64,64,(x,y)=>{int wx=x/8,wy=y/8;bool inWindow=x%8>1&&x%8<7&&y%8>1&&y%8<6;float h=Hash(wx,wy,77+kk*13);if(!inWindow)return new Color(.05f,.04f,.08f);return h>.55f?Color.Lerp(new[]{new Color(1,.85f,.5f),new Color(.4f,.9f,1),new Color(1,.4f,.85f)}[kk],Color.white,h-.55f):new Color(.1f,.09f,.15f);},true);windowMats[k]=Emissive("Neon windows "+k,tex,new Color(.5f,.5f,.6f),1.4f,.6f);}
   var flatPts=pts.Select(p=>new Vector2(p.x,p.z)).ToArray();var exact=new Segments(flatPts,40);var df=new DistanceField(flatPts,new Vector2(-1700,-1700),3400,10);
   float DeckAbove(float x,float z){float lowest=float.MaxValue;for(int i=0;i<n;i+=2){var p=pts[i];if(new Vector2(p.x-x,p.z-z).sqrMagnitude<60*60)lowest=Mathf.Min(lowest,p.y);}return lowest;}
   // Exact distance near the road (the coarse field let towers and signs poke onto the deck); the night-light buildings
   // come out ~170 m across, so they stand well clear.
   int towers=0;
   for(int attempt=0;attempt<6000&&towers<520;attempt++)
   {
    float x=Rand(-1700,1700),z=Rand(-1500,1500);float d=df.At(x,z);if(d<300)d=exact.Far(new Vector2(x,z));float w=Rand(16,46),dep=Rand(16,46);float clear=new Vector2(w,dep).magnitude*.5f+hw+8;
    float h=d<220?Rand(25,150):Rand(60,340);
    if(d<clear){float deckY=DeckAbove(x,z);if(deckY>9999)continue;h=Mathf.Min(h,deckY-14);if(h<12)continue;}
    else if(d<clear+30)h=Mathf.Min(h,Rand(20,90));
    if(R(rng)<Mathf.Exp(-d/900)*.2f)continue;
    float yaw=Rand(0,90);var rot=Quaternion.Euler(0,yaw,0);var centre=new Vector3(x,h*.5f,z);AddBox(windowMats[rng.Next(3)],centre,rot,new Vector3(w,h,dep),24);
    var glow=Glow(rng.Next(6));var top=new Vector3(x,h,z);
    AddBox(glow,top+rot*new Vector3(0,.3f,dep*.5f),rot,new Vector3(w+.6f,.6f,.6f));AddBox(glow,top+rot*new Vector3(0,.3f,-dep*.5f),rot,new Vector3(w+.6f,.6f,.6f));
    AddBox(glow,top+rot*new Vector3(w*.5f,.3f,0),rot,new Vector3(.6f,.6f,dep+.6f));AddBox(glow,top+rot*new Vector3(-w*.5f,.3f,0),rot,new Vector3(.6f,.6f,dep+.6f));
    if(rng.NextDouble()<.45f)foreach(var corner in new[]{new Vector3(w,0,dep),new Vector3(-w,0,dep),new Vector3(w,0,-dep),new Vector3(-w,0,-dep)})AddBox(glow,new Vector3(x,h*.5f,z)+rot*(corner*.5f),rot,new Vector3(.5f,h,.5f));
    if(h>120&&rng.NextDouble()<.5f){float sh=Rand(15,45);AddBox(pylon,top+Vector3.up*sh*.5f,rot,new Vector3(1.2f,sh,1.2f));AddBox(Glow(rng.Next(6)),top+Vector3.up*(sh+1),rot,new Vector3(2.4f,2.4f,2.4f));}
    if(d<400&&rng.NextDouble()<.5f){float sw=Mathf.Min(w*.8f,30),sh2=Rand(6,14);var face=rot*Vector3.forward;var to=new Vector3(-x,0,-z);if(Vector3.Dot(face,to)<0)face=-face;var signAt=new Vector3(x,0,z)+face*(dep*.5f+.4f);if(exact.Far(new Vector2(signAt.x,signAt.z))<sw*.5f+hw+8)face=-face;signAt=new Vector3(x,0,z)+face*(dep*.5f+.4f);if(exact.Far(new Vector2(signAt.x,signAt.z))>=sw*.5f+hw+8)AddBox(Glow(rng.Next(6)),new Vector3(x,Mathf.Min(h-sh2,Rand(20,h)),z)+face*(dep*.5f+.4f),Quaternion.LookRotation(face),new Vector3(sw,sh2,.4f));}
    towers++;
   }
   // Floating neon rings and diamonds in the sky.
   for(int k=0;k<14;k++)
   {
    var centre=new Vector3(Rand(-1400,1400),Rand(180,320),Rand(-1200,1200));float rad=Rand(30,70);if(exact.Far(new Vector2(centre.x,centre.z))<rad+60){k--;continue;}var mat=Glow(k);var tilt=Quaternion.Euler(Rand(-30,30),Rand(0,180),Rand(60,90));
    for(int s=0;s<28;s++){float a=s/28f*Mathf.PI*2;var p=centre+tilt*new Vector3(Mathf.Cos(a)*rad,0,Mathf.Sin(a)*rad);AddBox(mat,p,tilt*Quaternion.Euler(0,-a*Mathf.Rad2Deg,0),new Vector3(2.5f,2.5f,rad*Mathf.PI*2/28+.5f));}
   }
   int meshes=FlushBatches(root.transform,"Neon");
   // A few of your own night-light buildings and billboards near the road.
   var props=new GameObject("Neon props").transform;props.SetParent(root.transform,false);BeginProps(props,p=>0,p=>0,1503);
   var night=Many(HappyP+"Buildings/Eco_Building_Grid_NightLight.prefab",HappyP+"Buildings/Eco_Building_Terrace_NightLight.prefab",HappyP+"Buildings/Regular_Building_TwistedTower_Large_NightLight.prefab");
   var bill=Many(HappyP+"Billboards/Billboard_4x1_03.prefab",HappyP+"Billboards/Billboard_4x1_04.prefab",HappyP+"Billboards/Billboard_2x1_05.prefab");int own=0;
   for(int k=0;k<200&&own<26;k++){int i=rng.Next(n);int side=rng.Next(2)*2-1;var p=track.Lateral(i,side*Rand(150,230));p.y=0;if(exact.Far(new Vector2(p.x,p.z))<140||!Free(p,60))continue;var face=-track.Right(i)*side;if(Put(Pick(night),p,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,Rand(90,150),true,true,30,0,0)!=null)own++;}
   for(int k=0;k<200&&own<40;k++){int i=rng.Next(n);int side=rng.Next(2)*2-1;var p=track.Lateral(i,side*Rand(30,45));if(exact.Far(new Vector2(p.x,p.z))<hw+24||!Free(p,10))continue;var face=-track.Right(i)*side;var go=Put(Pick(bill),new Vector3(p.x,0,p.z),Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,26,false,false,10,0,track.Point(i).y-14);if(go!=null){own++;var b=WorldBounds(go);AddBox(pylon,new Vector3(p.x,(b.min.y)*.5f,p.z),Quaternion.identity,new Vector3(1.5f,b.min.y,1.5f));}}
   meshes+=FlushBatches(root.transform,"Neon poles");
   MapStage(scene,root.transform,track,m.title,p=>{var hit=Physics.Raycast(p+Vector3.up*6,Vector3.down,out var h2,20,~(1<<2))?h2.point:p;return hit;});
   MapLighting(scene,new Color(.75f,.55f,1),.35f,new Vector3(55,-20,0),new Color(.22f,.12f,.38f),new Color(.3f,.1f,.32f),new Color(.05f,.02f,.1f),new Color(.16f,.04f,.26f),.0007f,Sky("neon",new Color(.35f,.05f,.45f),new Color(.04f,.01f,.08f),.35f,1.6f,false));
   RenderSettings.sun.shadows=LightShadows.None;
   float maxGrade=0;int steepAt=0;for(int i=0;i<n;i++){var a=pts[i];var b=pts[(i+1)%n];float g=Mathf.Abs(b.y-a.y)/Mathf.Max(.1f,new Vector2(b.x-a.x,b.z-a.z).magnitude);if(g>maxGrade){maxGrade=g;steepAt=i;}}
   return n+" points, "+Length(track).ToString("0")+" m per lap, "+shapeNote+", steepest "+(maxGrade*100).ToString("0")+"% at point "+steepAt+" of "+n+" (gap "+new Vector2(pts[(steepAt+1)%n].x-pts[steepAt].x,pts[(steepAt+1)%n].z-pts[steepAt].z).magnitude.ToString("0.0")+" m), height "+pts.Min(p=>p.y).ToString("0")+"-"+pts.Max(p=>p.y).ToString("0")+" m; "+pylons+" pylons, "+hoops+" hoops, "+boards+" bend boards, "+towers+" towers, "+own+" of your neon buildings/billboards, "+meshes+" combined meshes";
  }
  static float R(System.Random r)=>(float)r.NextDouble();
 }
}
