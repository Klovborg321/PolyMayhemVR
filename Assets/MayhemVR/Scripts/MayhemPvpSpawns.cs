using UnityEngine;
using UnityEngine.SceneManagement;
namespace MayhemVR
{
 public sealed partial class MayhemMissionWorld
 {
  public bool HasPvpSpawns{get;private set;}public float SpawnYawA,SpawnYawB,DefaultSpawnYaw;
  bool spawnGrounded;readonly Collider[] spawnOverlaps=new Collider[32];readonly RaycastHit[] spawnFloors=new RaycastHit[32];
  void ReadPvpSpawns(MayhemStage stage,bool pvp){HasPvpSpawns=pvp&&stage!=null&&stage.pvpSpawnA!=null&&stage.pvpSpawnB!=null;DefaultSpawnYaw=stage!=null&&stage.playerSpawn!=null?stage.playerSpawn.eulerAngles.y:0;SpawnYawA=HasPvpSpawns?stage.pvpSpawnA.eulerAngles.y:DefaultSpawnYaw;SpawnYawB=HasPvpSpawns?stage.pvpSpawnB.eulerAngles.y:DefaultSpawnYaw;spawnGrounded=stage!=null&&stage.groundedMovement;}
  bool SpawnClear(Vector3 point)=>gameObject.scene.GetPhysicsScene().OverlapCapsule(point+Vector3.up*.35f,point+Vector3.up*1.7f,.28f,spawnOverlaps,~4,QueryTriggerInteraction.Ignore)==0;
  void BuildPvpSpawnSlots()
  {
   for(int slot=1;slot<4;slot++)for(int side=0;side<2;side++){
    var origin=side==0?BaseA:BaseB;var rotation=Quaternion.Euler(0,side==0?SpawnYawA:SpawnYawB,0);var result=origin;bool found=false;
    for(int attempt=0;attempt<48;attempt++){
     float radius=1.2f+(attempt/8)*.9f;var offset=Quaternion.Euler(0,(attempt%8)*45+slot*90,0)*Vector3.forward*radius;var candidate=origin+rotation*offset;
     if(spawnGrounded){int n=gameObject.scene.GetPhysicsScene().Raycast(candidate+Vector3.up*.8f,Vector3.down,spawnFloors,2,~4,QueryTriggerInteraction.Ignore);float best=float.MinValue;for(int i=0;i<n;i++)if(spawnFloors[i].normal.y>.7f)best=Mathf.Max(best,spawnFloors[i].point.y);if(best==float.MinValue)continue;candidate.y=best+.05f;}
     if(!SpawnClear(candidate))continue;bool spaced=true;foreach(var previous in SpawnPoints)if(Vector3.Distance(previous,candidate)<.8f){spaced=false;break;}if(!spaced)continue;result=candidate;found=true;break;
    }
    if(!found)Debug.LogWarning("PvP spawn area needs more clear space for four players near "+(side==0?"Blue":"Red")+".");SpawnPoints.Add(result);
   }
  }
  public Vector3 PvpPosition(int side,int slot)=>SpawnPoints[Mathf.Clamp(side+slot*2,0,SpawnPoints.Count-1)];
 }
 public sealed partial class MayhemMatch
 {
  int SpawnSide(int team)=>Mission==MayhemMission.Convoy&&TeamMode?(team==DefendingTeam?0:1):team%2;
  int SpawnSlot(int team,ulong id){if(!TeamMode)return team/2;int index=0;foreach(var fighter in Fighters.Values)if(fighter.team==team&&fighter.id<id)index++;return index%4;}
  float SpawnYawFor(int team)=>Race?RaceSpawnYaw():Pvp&&world.HasPvpSpawns?(SpawnSide(team)==0?world.SpawnYawA:world.SpawnYawB):Mission==MayhemMission.Football?world.FootballRotation.eulerAngles.y+(Pvp&&team==1?180:0):world.DefaultSpawnYaw;
 }
}
