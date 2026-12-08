using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    public sealed partial class MayhemMissionWorld
    {
        IEnumerator CloseConvoyRoute(PhysicsScene physics)
        {
            if(Route.Count<2||Vector3.Distance(Route[0],Route[Route.Count-1])<.1f)yield break;
            var start=Route[Route.Count-1];var home=Route[0];var previous=Route[Route.Count-2];
            var direction=start-previous;int initial=Mathf.RoundToInt(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg/90);initial=(initial%4+4)%4;
            var first=new Vector3Int(0,0,initial);var open=new List<Vector3Int>{first};var closed=new HashSet<Vector3Int>();
            var points=new Dictionary<Vector3Int,Vector3>{{first,start}};var costs=new Dictionary<Vector3Int,float>{{first,0}};var parents=new Dictionary<Vector3Int,Vector3Int>();
            var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};bool found=false;var last=first;
            for(int expanded=0;open.Count>0&&expanded<2400;expanded++)
            {
                int best=0;float bestScore=float.MaxValue;
                for(int i=0;i<open.Count;i++){float score=costs[open[i]]+Vector3.Distance(points[open[i]],home);if(score<bestScore){bestScore=score;best=i;}}
                var cell=open[best];open.RemoveAt(best);closed.Add(cell);var p=points[cell];
                if(Vector3.Distance(p,home)<4.1f&&MayhemGeometry.ClearSight(physics,p+Vector3.up*1.9f,home+Vector3.up*1.9f,1.5f)){found=true;last=cell;break;}
                for(int d=0;d<4;d++)
                {
                    if(Mathf.Abs(Mathf.DeltaAngle(cell.z*90,d*90))>100)continue;
                    var next=new Vector3Int(cell.x+directions[d].x,cell.y+directions[d].y,d);if(closed.Contains(next))continue;
                    var desired=start+new Vector3(next.x*4,0,next.y*4);
                    if(desired.x<CourseBounds.min.x+5||desired.x>CourseBounds.max.x-5||desired.z<CourseBounds.min.z+5||desired.z>CourseBounds.max.z-5)continue;
                    if(!MayhemGeometry.Ground(physics,CourseBounds,desired,out var floor)||Mathf.Abs(floor.y-p.y)>1.1f||!MayhemGeometry.TruckClear(physics,floor,d*90)||!MayhemGeometry.ClearSight(physics,p+Vector3.up*1.9f,floor+Vector3.up*1.9f,1.5f))continue;
                    float angle=Mathf.DeltaAngle(cell.z*90,d*90);bool clear=true;
                    for(int step=1;step<=8;step++)if(!MayhemGeometry.TruckClear(physics,p,cell.z*90+angle*step/8)){clear=false;break;}
                    if(!clear)continue;
                    float nearest=float.MaxValue;
                    for(int segment=1;segment<Route.Count;segment++)
                    {var a=Route[segment-1];var delta=Route[segment]-a;float t=delta.sqrMagnitude>.001f?Mathf.Clamp01(Vector3.Dot(floor-a,delta)/delta.sqrMagnitude):0;nearest=Mathf.Min(nearest,Vector3.Distance(floor,a+delta*t));}
                    // Prefer a different road for the way home, but permit a checked turnaround.
                    float cost=costs[cell]+4+(nearest<9?12:0);
                    if(costs.TryGetValue(next,out float existing)&&existing<=cost)continue;
                    points[next]=floor;costs[next]=cost;parents[next]=cell;if(!open.Contains(next))open.Add(next);
                }
                if(expanded%24==0)yield return null;
            }
            if(found)
            {
                var returning=new List<Vector3>();for(var cell=last;cell!=first;cell=parents[cell])returning.Add(points[cell]);returning.Reverse();
                for(int i=0;i<returning.Count;i++)if(i==0||i==returning.Count-1||Vector3.Angle(returning[i]-returning[i-1],returning[i+1]-returning[i])>5)Route.Add(returning[i]);
                Route.Add(home);yield break;
            }
            // A convoy needs a real forward loop. Never substitute a reversed outbound route.
            Route.Clear();
        }
    }
}
