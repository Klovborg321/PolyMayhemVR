using System;using System.Collections.Generic;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Summit Switchbacks: a real mountain road. From the valley village the lap climbs the south face in five legs joined
 /// by four tight hairpins, winds over a snowy pass at the summit, drops down the north face through four more
 /// hairpins, then runs fast round the foot of the mountain back to the start. Every drop-off has a guard rail so the
 /// face cannot be used as a short cut. Heights are designed as climbs and descents of about 9 %, and the ground is
 /// shaped from the road: between the switchback legs it is the mountain face, away from the road a big massif and a
 /// ring of high peaks.
 /// </summary>
 public static partial class MayhemRaceTrackBuilder
 {
  struct Way{public float x,z,r,grade;public bool slack;public Way(float x,float z,float r,float grade,bool slack=false){this.x=x;this.z=z;this.r=r;this.grade=grade;this.slack=slack;}}
  /// <summary>The lap as corners (radius, and the grade of the road leaving the corner). Slack stretches take up whatever height is left to close the loop.</summary>
  static readonly Way[] SummitWays=
  {
   new Way(-450,-680,40,0),new Way(-250,-680,40,.07f),new Way(-250,-540,30,.115f),
   // south face: six legs, five hairpins, climbing
   new Way(90,-540,30,.115f),new Way(90,-480,30,.115f),new Way(-90,-480,30,.115f),new Way(-90,-420,30,.115f),new Way(90,-420,30,.115f),new Way(90,-360,30,.115f),new Way(-90,-360,30,.115f),new Way(-90,-300,30,.115f),new Way(90,-300,30,.115f),new Way(90,-240,30,.115f),
   // up to the pass and over the summit
   new Way(190,-240,40,.10f),new Way(210,-110,50,.08f),new Way(110,10,50,.04f),new Way(0,50,60,-.02f),new Way(-130,90,40,-.06f),new Way(-190,180,30,-.115f),
   // north face: six legs, five hairpins, descending
   new Way(90,180,30,-.115f),new Way(90,240,30,-.115f),new Way(-90,240,30,-.115f),new Way(-90,300,30,-.115f),new Way(90,300,30,-.115f),new Way(90,360,30,-.115f),new Way(-90,360,30,-.115f),new Way(-90,420,30,-.115f),new Way(90,420,30,-.115f),new Way(90,480,30,-.07f),
   // fast valley road round the foot of the mountain back to the village
   new Way(450,480,70,0,true),new Way(500,160,80,0,true),new Way(430,-150,80,0,true),new Way(490,-440,80,0,true),new Way(440,-780,60,0,true),new Way(-560,-780,50,0,true),new Way(-560,-680,40,0),
  };
  /// <summary>The designed lap: 6 m points with heights, starting on the village straight.</summary>
  static Vector3[] SummitRoad(out string note)
  {
   int n=SummitWays.Length;var pts=new List<Vector2>();var grades=new List<float>();var slack=new List<bool>();
   Vector2 P(int k){var w=SummitWays[Mod(k,n)];return new Vector2(w.x,w.z);}
   for(int k=0;k<n;k++)
   {
    var w=SummitWays[k];var a=P(k-1);var p=P(k);var b=P(k+1);var s=p+(a-p).normalized*w.r;var e=p+(b-p).normalized*w.r;float gIn=SummitWays[Mod(k-1,n)].grade,gOut=w.grade;
    for(int q=0;q<16;q++){float t=q/16f;pts.Add((1-t)*(1-t)*s+2*(1-t)*t*p+t*t*e);grades.Add(Mathf.Lerp(gIn,gOut,t));slack.Add(false);}
    var nextS=b+(p-b).normalized*SummitWays[Mod(k+1,n)].r;float len=(nextS-e).magnitude;int steps=Mathf.Max(1,Mathf.RoundToInt(len/2));
    for(int q=0;q<steps;q++){pts.Add(Vector2.Lerp(e,nextS,q/(float)steps));grades.Add(gOut);slack.Add(w.slack);}
   }
   // integrate heights; spread the closing difference over the slack stretches
   int m=pts.Count;var h=new float[m+1];float slackLen=0;
   for(int i=0;i<m;i++){float d=(pts[(i+1)%m]-pts[i]).magnitude;h[i+1]=h[i]+grades[i]*d;if(slack[i])slackLen+=d;}
   float fix=-h[m]/Mathf.Max(1,slackLen);for(int i=0;i<m;i++){float d=(pts[(i+1)%m]-pts[i]).magnitude;h[i+1]=h[i]+(grades[i]+(slack[i]?fix:0))*d;}
   // resample to 6 m with heights
   var cum=new float[m+1];for(int i=0;i<m;i++)cum[i+1]=cum[i]+(pts[(i+1)%m]-pts[i]).magnitude;float total=cum[m];int count=Mathf.RoundToInt(total/6);var o=new Vector3[count];int seg=0;
   for(int j=0;j<count;j++){float sj=j*total/count;while(seg<m-1&&cum[seg+1]<sj)seg++;float f=(sj-cum[seg])/Mathf.Max(.001f,cum[seg+1]-cum[seg]);var q=Vector2.Lerp(pts[seg],pts[(seg+1)%m],f);o[j]=new Vector3(q.x,Mathf.Lerp(h[seg],h[seg+1],f),q.y);}
   // start on the village straight, 70 m past its first corner
   int first=0;float best=float.MaxValue;for(int j=0;j<count;j++){float d=(new Vector2(o[j].x,o[j].z)-new Vector2(-380,-680)).sqrMagnitude;if(d<best){best=d;first=j;}}
   o=o.Skip(first).Concat(o.Take(first)).ToArray();float low=o.Min(p=>p.y);for(int j=0;j<count;j++)o[j].y+=20-low;
   note="slack grade "+(fix*100).ToString("0.0")+"%, climb "+(o.Max(p=>p.y)-o.Min(p=>p.y)).ToString("0")+" m";
   return o;
  }
  static string BuildSummit(Scene scene,RaceMap m)
  {
   var road=SummitRoad(out string shapeNote);var flat=road.Select(p=>new Vector2(p.x,p.z)).ToArray();int n=road.Length;
   // spatial hash of the designed road for shaping the ground round it
   const float cell=40;var hash=new Dictionary<long,List<int>>();long Key(int x,int z)=>((long)x<<32)^(uint)z;
   for(int i=0;i<n;i++){var k=Key(Mathf.FloorToInt(road[i].x/cell),Mathf.FloorToInt(road[i].z/cell));if(!hash.TryGetValue(k,out var l))hash[k]=l=new List<int>();l.Add(i);}
   float top=road.Max(p=>p.y);
   float Massif(float x,float z)
   {
    float main=(top+90)*Mathf.Exp(-((x/320)*(x/320)+((z+20)/330)*((z+20)/330)));
    float r=Mathf.Sqrt(x*x/1.1f+z*z);float ring=Ridged(x*.0016f,z*.0016f,5)*430*Smooth01((r-700)/350);
    float foot=(Fbm(x*.004f,z*.004f,4)-.4f)*45;
    return Mathf.Max(8,main+ring+foot);
   }
   Func<float,float,float> Shape(DistanceField df)=>(x,z)=>
   {
    int cx=Mathf.FloorToInt(x/cell),cz=Mathf.FloorToInt(z/cell);float sum=0,weight=0,nearest=float.MaxValue;
    for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)if(hash.TryGetValue(Key(cx+dx,cz+dz),out var list))foreach(int i in list){float ex=road[i].x-x,ez=road[i].z-z,d2=ex*ex+ez*ez;if(d2>80*80)continue;float w=1/(d2+16);sum+=w*road[i].y;weight+=w;nearest=Mathf.Min(nearest,d2);}
    float far=Massif(x,z);if(weight<=0)return far;
    float near=sum/weight,b=Smooth01((Mathf.Sqrt(nearest)-18)/80);
    return Mathf.Lerp(near-.3f,far,b)+(Fbm(x*.03f,z*.03f,2)-.5f)*3*Smooth01((Mathf.Sqrt(nearest)-12)/20);
   };
   GradeShoulder=4;TerrainMap t;try{t=StartTerrainMap(scene,m,flat,2200,820,-10,Shape,.12f,AsphaltMaterial(),1702);}finally{GradeShoulder=11;}var terrain=t.terrain;var df=t.df;var track=t.track;
   float SnowLine(float x,float z)=>top-35+Fbm(x*.01f,z*.01f,3)*40;
   PaintMap(terrain,df,ThemeLayers("mountain"),(x,z,steep,h,d)=>{float fine=Mathf.PerlinNoise(x*.13f+300,z*.13f-200);float snow=Smooth01((h-SnowLine(x,z))/25)*(1-Smooth01((steep-44)/8));float rock=Smooth01((steep-31-(fine-.5f)*10)/9)*(1-snow);float scree=Smooth01((steep-20)/10)*.35f*(1-rock-snow);var w=new Vector4(Mathf.Max(0,1-snow-rock-scree),rock,snow,scree);return RoadBed(w,d,fine);});
   // Guard rails wherever the ground falls away beside the road (all the switchback edges), so nobody drops down the face.
   var rails=new GameObject("Guard rails").transform;rails.SetParent(t.root.transform,false);var steel=Lit("Guard rail",new Color(.72f,.74f,.76f),null,.55f);var post=Lit("Guard rail post",new Color(.25f,.26f,.28f),null,.3f);var reflector=Unlit("Guard rail reflector",new Color(1,.35f,.1f));
   int railCount=0;var o=terrain.transform.position;
   foreach(int side in new[]{-1,1})for(int i=0;i<n;i++)
   {
    var a=track.Lateral(i,side*(t.half+1.4f));var b=track.Lateral(i+1,side*(t.half+1.4f));
    float drop=track.Point(i).y-(terrain.SampleHeight(track.Lateral(i,side*(t.half+9)))+o.y);if(drop<2.5f)continue;
    float ga=terrain.SampleHeight(a)+o.y,gb=terrain.SampleHeight(b)+o.y;a.y=Mathf.Max(ga,track.Point(i).y-.2f);b.y=Mathf.Max(gb,track.Point(i+1).y-.2f);
    var mid=(a+b)*.5f;var dir=b-a;if(dir.sqrMagnitude<.01f)continue;var rot=Quaternion.LookRotation(dir.normalized);
    Box(rails,"Rail",mid+Vector3.up*.75f,rot,new Vector3(.25f,.45f,dir.magnitude+.1f),steel,true);
    var pp=a+Vector3.up*.45f;Box(rails,"Rail post",pp,Quaternion.Euler(0,rot.eulerAngles.y,0),new Vector3(.2f,1.1f,.2f),post,false).layer=2;
    if(i%3==0)Box(rails,"Reflector",a+Vector3.up*.95f-side*track.Right(i)*.14f,Quaternion.Euler(0,rot.eulerAngles.y,0),new Vector3(.05f,.12f,.25f),reflector,false).layer=2;
    railCount++;
   }
   var firs=Many(PalmovP+"Trees/Fir trees",CountryP+"Pine_Tree.prefab",SimpleP+"Natures/Natures_Fir Tree.prefab");
   bool Low(Vector3 p,float below)=>p.y<SnowLine(p.x,p.z)-below;
   // The valley village round the start: chalets, barns, a mill, fences, farm things and horses.
   int village=0;var chalets=Many(SkydenP+"House 1 .prefab",SkydenP+"House 2 .prefab",SkydenP+"House 3 .prefab",SkydenP+"House 4 .prefab",SkydenP+"House 5 .prefab",SkydenP+"Mill .prefab",CountryP+"Farmhouse_Enterable.prefab",CountryP+"Barn_Red_Loft.prefab",CountryP+"Barn_Timber_Loft.prefab",CountryP+"Granary_Mezzanine.prefab",CountryP+"Windmill_Loft.prefab");
   var farm=Many(CountryP+"Hay_Bales_High_Stack.prefab",CountryP+"Hay_Bales_Round_Pair.prefab",CountryP+"Tractor.prefab",CountryP+"Feed_Sacks_Stack.prefab",CountryP+"Timber_Log_Pile.prefab",CountryP+"Water_Trough.prefab",CountryP+"Stone_Well.prefab",SkydenP+"Water Well.prefab",SkydenP+"Cart01.prefab");
   var horses=Many(PalmovP+"Animals");var fences=Many(SkydenP+"Fence01.prefab",SkydenP+"Fence02.prefab",SkydenP+"Fence04.prefab");
   foreach(int c in new[]{track.Wrap(-12),track.Wrap(track.Count-90)})
   {
    for(int k=-24;k<=24;k+=3)foreach(int side in new[]{-1,1})
    {
     var p=track.Lateral(c+k,side*(t.half+Rng(16,34)));if(slopeAt(p)>16||!Free(p,8))continue;var face=-track.Right(c+k)*side;float yaw=Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg;
     if(Put(Pick(chalets),p,yaw+Rng(-8,8),0,true,true,8,.3f)!=null)village++;
     var f=track.Lateral(c+k,side*(t.half+7));if(Free(f,1.8f)&&slopeAt(f)<25)Put(Pick(fences),f,track.Yaw(c+k)+90,3.9f,false,true,1.8f,.1f);
     var b=p+Quaternion.Euler(0,yaw,0)*new Vector3(Rng(-9,9),0,Rng(6,12));if(slopeAt(b)<18&&Free(b,2))Put(Pick(farm),b,Rng(0,360),0,true,true,2);
    }
    for(int k=0;k<8;k++){var p=track.Lateral(c+rnd.Next(-20,21),(k%2==0?1:-1)*(t.half+Rng(40,80)));if(slopeAt(p)<15&&Free(p,2))Put(Pick(horses),p,Rng(0,360),0,true,true,1.5f);}
   }
   // The pass: a mountain hut and a lookout tower at the top, flags, benches.
   int summitIndex=0;for(int i=0;i<n;i++)if(track.Point(i).y>track.Point(summitIndex).y)summitIndex=i;int huts=0;
   foreach(int side in new[]{-1,1}){var p=track.Lateral(summitIndex+side*6,side*(t.half+18));if(Put(Asset(SkydenP+"House 3 .prefab"),p,track.Yaw(summitIndex)+(side>0?-90:90),0,true,true,8,.3f)!=null)huts++;}
   Put(Asset(SkydenP+"Watch Tower .prefab"),track.Lateral(summitIndex-14,-(t.half+14)),0,20,true,true,6,.3f);
   for(int k=-3;k<=3;k++){var p=track.Lateral(summitIndex+k*3,t.half+5);Put(Asset(SimpleP+"Props/Props_Bench_1.prefab"),p,track.Yaw(summitIndex)-90,0,true,false,1,0);}
   // Power line in the valley, forests below the snow, rocks, flowers, waterfalls down the faces, far forests.
   for(int i=0;i<n;i+=8){var p=track.Lateral(i,-(t.half+7));if(p.y<top*.45f&&slopeAt(p)<26&&Free(p,1))Put(Asset(PalmovP+"Environment/electric pole.prefab"),p,track.Yaw(i)+90,8,true,true,1,.2f);}
   int near=Scatter(firs,900,df,t.area,t.half+9,220,70,34,9,17,6,true,p=>Low(p,40)&&Fbm(p.x*.01f+50,p.z*.01f+50,2)>.38f);
   int rocks=Scatter(Many(SkydenP+"Rock 1 .prefab",SkydenP+"Rock 2 .prefab",SkydenP+"Rock 3 .prefab",SkydenP+"Rock 4 .prefab",SkydenP+"Rock 5 .prefab",PalmovP+"Stones/Stones large gray blue",CountryP+"Field_Boulder_Cluster.prefab"),360,df,t.area,t.half+8,260,110,48,1.5f,6,6,true);
   rocks+=Scatter(Many(SkydenP+"Cliff 4.prefab",SkydenP+"Cliff 5.prefab",SkydenP+"Cliff 6.prefab"),50,df,t.area,t.half+35,300,120,48,6,12,24,true);
   Scatter(Many(PalmovP+"Plants/Grass",PalmovP+"Plants/plants yellow.prefab",PalmovP+"Plants/bush plant.prefab",PalmovP+"Plants/shrub.prefab",PalmovP+"Plants/Mushrooms brown"),600,df,t.area,t.half+3,120,50,30,.4f,1.3f,2,false,p=>Low(p,60));
   for(int k=0,got=0;k<500&&got<5;k++){int i=rnd.Next(n);int side=rnd.Next(2)*2-1;var p=track.Lateral(i,side*(t.half+Rng(45,90)));if(slopeAt(p)<28||!Free(p,16))continue;var face=-track.Right(i)*side;if(Put(Asset(SkydenP+"Water Fall.prefab"),p,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,30,false,true,16,1.5f)!=null)got++;}
   int far=TerrainTrees(terrain,firs.Where(f=>f.name!="Pine_Tree").ToArray(),7000,df,140,1300,36,9,18,p=>Low(p,50)&&Fbm(p.x*.008f,p.z*.008f,2)>.36f);
   MapLighting(scene,new Color(1,.97f,.9f),1.3f,new Vector3(42,-150,0),new Color(.55f,.68f,.88f),new Color(.66f,.7f,.72f),new Color(.35f,.36f,.3f),new Color(.74f,.8f,.88f),.0009f,Sky("summit",new Color(.38f,.55f,.9f),new Color(.36f,.36f,.34f),1.25f,.7f,true));
   return FinishTerrainMap(t,": "+shapeNote+", "+railCount+" guard rail sections, "+village+" village buildings, "+huts+" summit huts, "+near+" firs by the road + "+far+" in the forests, "+rocks+" rocks");
  }
 }
}
