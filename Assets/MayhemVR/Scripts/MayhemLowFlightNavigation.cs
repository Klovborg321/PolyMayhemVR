using System;using System.Collections;using System.Collections.Generic;using UnityEngine;
namespace MayhemVR {
 // Shared terrain lookup plus small, time-sliced ground route searches. Hovering never lifts over a wall.
 public sealed class MayhemLowFlightNavigation {
  public const float Hover=.9f,Radius=.58f;
  static readonly float[] SteeringAngles={0f,35,-35,70,-70,100,-100};
  readonly PhysicsScene physics;readonly Bounds bounds;readonly float baseFloor;readonly Terrain[] terrains;readonly RaycastHit[] hits=new RaycastHit[48];
  public MayhemLowFlightNavigation(PhysicsScene world,Bounds area,float floor){physics=world;bounds=area;baseFloor=floor;terrains=UnityEngine.Object.FindObjectsByType<Terrain>();}
  public bool Surface(Vector3 p,float reference,out Vector3 root){float floor=float.MinValue;foreach(var terrain in terrains){if(terrain==null||terrain.terrainData==null)continue;var local=p-terrain.transform.position;if(local.x<0||local.z<0||local.x>terrain.terrainData.size.x||local.z>terrain.terrainData.size.z)continue;floor=terrain.SampleHeight(p)+terrain.transform.position.y;break;}
   if(floor==float.MinValue){int n=physics.Raycast(new Vector3(p.x,reference+1.25f,p.z),Vector3.down,hits,9,~4,QueryTriggerInteraction.Ignore);for(int i=0;i<n;i++){var c=hits[i].collider;if(hits[i].normal.y<.7f||c.GetComponentInParent<MayhemRaider>()!=null||c.GetComponentInParent<MayhemZombieBody>()!=null||c.GetComponentInParent<MayhemHitTarget>() is MayhemHitTarget actor&&actor.isPlayer)continue;floor=Mathf.Max(floor,hits[i].point.y);}}
   root=new Vector3(p.x,floor+Hover,p.z);return floor>float.MinValue;
  }
  public bool GroundSurface(Vector3 p,out Vector3 root)=>Surface(p,baseFloor,out root);
  public bool Spawn(Vector3 p,out Vector3 root)=>Surface(p,baseFloor,out root)&&MayhemGeometry.Empty(physics,root,Radius);
  public bool OnGround(Vector3 p)=>Surface(p,baseFloor,out var ground)&&Mathf.Abs(p.y-ground.y)<.22f;
  bool Walkable(Vector3 p,float reference,out Vector3 root)=>Surface(p,reference,out root)&&Mathf.Abs(root.y-Hover-reference)<=.85f&&MayhemGeometry.Empty(physics,root,Radius);
  public bool Move(Vector3 position,Vector3 desired,float travel,out Vector3 next){var delta=desired-position;delta.y=0;next=position;if(delta.sqrMagnitude<.0001f)return false;delta=delta.normalized*Mathf.Min(travel,delta.magnitude);foreach(float angle in SteeringAngles){var point=position+Quaternion.Euler(0,angle,0)*delta;if(!Walkable(point,position.y-Hover,out var candidate)||Mathf.Abs(candidate.y-position.y)>.35f||!MayhemGeometry.ClearSight(physics,position,candidate,Radius,true))continue;next=Vector3.MoveTowards(position,candidate,travel);return true;}return false;}
  public IEnumerator Search(Vector3 start,Vector3 goal,Action<List<Vector3>> complete){
   if(!Walkable(goal,start.y-Hover,out var target)){bool found=false;for(int ring=1;ring<=3&&!found;ring++)for(int i=0;i<8;i++){var candidate=goal+Quaternion.Euler(0,i*45,0)*Vector3.forward*(ring*3);if(Walkable(candidate,start.y-Hover,out target)){found=true;break;}}if(!found){complete(null);yield break;}}
   const float grid=2;Vector3 origin=new Vector3(Mathf.Floor(bounds.min.x/grid)*grid,0,Mathf.Floor(bounds.min.z/grid)*grid);Func<Vector3,Vector2Int> cellFor=p=>new Vector2Int(Mathf.RoundToInt((p.x-origin.x)/grid),Mathf.RoundToInt((p.z-origin.z)/grid));var first=cellFor(start);var open=new List<Vector2Int>{first};var closed=new HashSet<Vector2Int>();var points=new Dictionary<Vector2Int,Vector3>{{first,start}};var costs=new Dictionary<Vector2Int,float>{{first,0}};var parents=new Dictionary<Vector2Int,Vector2Int>();var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};int budget=0;
   for(int expanded=0;open.Count>0&&expanded<2400;expanded++){int best=0;float bestScore=float.MaxValue;for(int i=0;i<open.Count;i++){var q=points[open[i]];float score=costs[open[i]]+Vector2.Distance(new Vector2(q.x,q.z),new Vector2(target.x,target.z));if(score<bestScore){best=i;bestScore=score;}}var cell=open[best];open.RemoveAt(best);closed.Add(cell);var p=points[cell];var flat=target-p;flat.y=0;
    if(flat.magnitude<2.1f&&MayhemGeometry.ClearSight(physics,p,target,Radius,true)){var result=new List<Vector3>{target,p};while(parents.TryGetValue(cell,out var parent)){cell=parent;result.Add(points[cell]);}result.Reverse();complete(result);yield break;}
    foreach(var direction in directions){var next=cell+direction;if(closed.Contains(next))continue;var desired=origin+new Vector3(next.x*grid,0,next.y*grid);if(desired.x<bounds.min.x+2||desired.x>bounds.max.x-2||desired.z<bounds.min.z+2||desired.z>bounds.max.z-2)continue;if(!points.TryGetValue(next,out var q)){if(!Walkable(desired,p.y-Hover,out q))continue;points[next]=q;}if(Mathf.Abs(q.y-p.y)>.85f||!MayhemGeometry.ClearSight(physics,p,q,Radius,true))continue;float cost=costs[cell]+Vector3.Distance(p,q);if(costs.TryGetValue(next,out var old)&&old<=cost)continue;costs[next]=cost;parents[next]=cell;if(!open.Contains(next))open.Add(next);}
    if(++budget==4){budget=0;yield return null;}
   }complete(null);
  }
 }
}
