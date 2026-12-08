using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    public static class MayhemGroundPaths
    {
        // Grounded A* routes keep walkers in streets instead of sending them through buildings.
        public static List<Vector3> Find(PhysicsScene physics,Bounds bounds,Vector3 start,Vector3 goal,float stopRadius)
        {
            const float grid=4;
            var origin=new Vector3(start.x,0,start.z);
            var first=Vector2Int.zero;var open=new List<Vector2Int>{first};var closed=new HashSet<Vector2Int>();
            var points=new Dictionary<Vector2Int,Vector3>{{first,start}};var cost=new Dictionary<Vector2Int,float>{{first,0}};var parents=new Dictionary<Vector2Int,Vector2Int>();
            var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
            for(int expanded=0;open.Count>0&&expanded<1600;expanded++)
            {
                int best=0;float bestScore=float.MaxValue;
                for(int i=0;i<open.Count;i++){float score=cost[open[i]]+Vector3.Distance(points[open[i]],goal);if(score<bestScore){bestScore=score;best=i;}}
                var cell=open[best];open.RemoveAt(best);closed.Add(cell);var p=points[cell];
                if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(goal.x,goal.z))<stopRadius)
                {
                    var result=new List<Vector3>{p};while(parents.TryGetValue(cell,out var parent)){cell=parent;result.Add(points[cell]);}result.Reverse();return result;
                }
                foreach(var direction in directions)
                {
                    var next=cell+direction;if(closed.Contains(next))continue;
                    var desired=origin+new Vector3(next.x*grid,0,next.y*grid);
                    if(desired.x<bounds.min.x+2||desired.x>bounds.max.x-2||desired.z<bounds.min.z+2||desired.z>bounds.max.z-2)continue;
                    if(!points.TryGetValue(next,out var floor))
                    {
                        if(!MayhemGeometry.Ground(physics,bounds,desired,out floor)||!MayhemGeometry.Empty(physics,floor+Vector3.up,.5f))continue;
                        points[next]=floor;
                    }
                    if(Mathf.Abs(floor.y-p.y)>1.2f||!MayhemGeometry.ClearSight(physics,p+Vector3.up,floor+Vector3.up,.45f,true))continue;
                    float candidate=cost[cell]+Vector3.Distance(floor,p);
                    if(cost.TryGetValue(next,out float previous)&&previous<=candidate)continue;
                    cost[next]=candidate;parents[next]=cell;if(!open.Contains(next))open.Add(next);
                }
            }
            return null;
        }
    }
}
