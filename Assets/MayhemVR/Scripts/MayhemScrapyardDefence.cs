using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    public sealed partial class MayhemMissionWorld
    {
        public bool GroundedCourse;public float CourseFloor;readonly List<Vector3> ladderLandings=new List<Vector3>();
        public bool SceneFootballGoals;public float FootballGoalHalfWidth=6,FootballGoalHeight=7;
        public bool HasDefenceFence {get;private set;}
        public Vector3 FenceCenter {get;private set;}
        public Quaternion FenceRotation {get;private set;}=Quaternion.identity;
        public Vector2 FenceHalfSize {get;private set;}
        public GameObject AuthoredDefenceBuilding {get;private set;}
        public readonly List<Vector3> DefenceGates=new List<Vector3>(),ZombieEntries=new List<Vector3>();
        readonly System.Collections.Generic.List<Terrain> courseTerrains=new System.Collections.Generic.List<Terrain>();
        public void ReadDefenceLayout(MayhemStage stage)
        {
            SceneFootballGoals=stage!=null&&stage.footballUsesSceneGoals;FootballGoalHalfWidth=stage!=null?stage.footballGoalHalfWidth:6;FootballGoalHeight=stage!=null?stage.footballGoalHeight:7;
            courseTerrains.Clear();if(stage!=null)foreach(var root in stage.gameObject.scene.GetRootGameObjects())courseTerrains.AddRange(root.GetComponentsInChildren<Terrain>());
            GroundedCourse=stage!=null&&stage.groundedMovement;CourseFloor=stage!=null&&stage.playerSpawn!=null?stage.playerSpawn.position.y-.65f:0;ladderLandings.Clear();
            if(GroundedCourse)foreach(var root in stage.gameObject.scene.GetRootGameObjects())foreach(var ladder in root.GetComponentsInChildren<MayhemLadder>())if(ladder.top!=null)ladderLandings.Add(ladder.top.position);
            HasDefenceFence=stage!=null&&stage.defenceBoundary!=null&&stage.defenceHalfSize.x>0&&stage.defenceHalfSize.y>0;
            AuthoredDefenceBuilding=stage!=null?stage.defenceStructure:null;DefenceGates.Clear();ZombieEntries.Clear();
            if(!HasDefenceFence)return;
            FenceCenter=stage.defenceBoundary.position;FenceRotation=stage.defenceBoundary.rotation;FenceHalfSize=stage.defenceHalfSize;
            if(stage.zombieGates!=null)foreach(var gate in stage.zombieGates)if(gate!=null)DefenceGates.Add(gate.position);
            if(stage.zombieEntryPoints!=null)foreach(var entry in stage.zombieEntryPoints)if(entry!=null)ZombieEntries.Add(entry.position);
        }
        public bool ReachablePickupHeight(Vector3 point)
        {
            if(!GroundedCourse)return true;bool terrainBelow=false;
            foreach(var terrain in courseTerrains){var data=terrain.terrainData;if(data==null)continue;var p=point-terrain.transform.position;if(p.x<0||p.z<0||p.x>data.size.x||p.z>data.size.z)continue;terrainBelow=true;float height=terrain.SampleHeight(point)+terrain.transform.position.y;if(Mathf.Abs(point.y-height-.85f)<.6f&&data.GetInterpolatedNormal(p.x/data.size.x,p.z/data.size.z).y>.7f)return true;}
            if(!terrainBelow&&point.y<=CourseFloor+1.6f)return true;
            foreach(var landing in ladderLandings)if(Mathf.Abs(point.y-landing.y-.8f)<1&&new Vector2(point.x-landing.x,point.z-landing.z).magnitude<5)return true;
            return false;
        }
        public bool InsideDefenceFence(Vector3 point)
        {
            var local=Quaternion.Inverse(FenceRotation)*(point-FenceCenter);
            return HasDefenceFence&&Mathf.Abs(local.x)<FenceHalfSize.x&&Mathf.Abs(local.z)<FenceHalfSize.y;
        }
        public float DistanceFromDefenceFence(Vector3 point)
        {
            var local=Quaternion.Inverse(FenceRotation)*(point-FenceCenter);
            return new Vector2(Mathf.Max(0,Mathf.Abs(local.x)-FenceHalfSize.x),Mathf.Max(0,Mathf.Abs(local.z)-FenceHalfSize.y)).magnitude;
        }
        IEnumerator PrepareFenceApproaches()
        {
            var physics=gameObject.scene.GetPhysicsScene();
            // Interleave entrances so even the first six walkers use all six openings.
            for(int lane=0;lane<8;lane++)for(int gate=0;gate<DefenceGates.Count;gate++)
            {
                var opening=DefenceGates[gate];var outward=(opening-FenceCenter);outward.y=0;
                var local=Quaternion.Inverse(FenceRotation)*outward;
                outward=FenceRotation*(Mathf.Abs(local.x/FenceHalfSize.x)>.99f?new Vector3(Mathf.Sign(local.x),0,0):new Vector3(0,0,Mathf.Sign(local.z)));
                var tangent=Vector3.Cross(Vector3.up,outward);
                var origin=ZombieEntries.Count>gate?ZombieEntries[gate]:opening+outward*150;
                var desired=origin+tangent*((lane-3.5f)*7)+outward*(lane%3*6);
                if(DistanceFromDefenceFence(desired)<100)continue;
                if(MayhemGeometry.Ground(physics,CourseBounds,desired,out var start)&&MayhemGeometry.Empty(physics,start+Vector3.up,.6f))
                {
                    var target=opening-outward*3;
                    if(MayhemGeometry.Ground(physics,CourseBounds,target,out target))
                    {
                        var route=MayhemGroundPaths.Find(physics,CourseBounds,start,target,3.2f);
                        if(route!=null&&MayhemGeometry.ClearSight(physics,route[route.Count-1]+Vector3.up,target+Vector3.up,.45f,true))
                        {route.Add(target);if(InsideDefenceFence(target))ZombieRoutes.Add(route);}
                    }
                }
                yield return null;
            }
        }
    }
}
