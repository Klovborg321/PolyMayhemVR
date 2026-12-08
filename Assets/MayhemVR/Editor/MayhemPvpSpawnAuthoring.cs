using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace MayhemVR.Editor
{
 public static class MayhemPvpSpawnAuthoring
 {
  [MenuItem("Mayhem VR/Stages/Add PvP Spawn Locations")]
  public static void Create(){QuestProjectSetup.AddStageMarkers();}
  public static void Ensure(MayhemStage stage)
  {
   if(stage==null||stage.gameObject.scene.name.Equals("Stage_00_lobby",System.StringComparison.OrdinalIgnoreCase))return;
   if(stage.pvpSpawnA!=null&&stage.pvpSpawnB!=null)return;bool createdA=stage.pvpSpawnA==null,createdB=stage.pvpSpawnB==null;
   Undo.RecordObject(stage,"Assign PvP spawn locations");Vector3 a=stage.playerSpawn!=null?stage.playerSpawn.position:stage.transform.position+Vector3.back*12;var centre=stage.battleCenter!=null?stage.battleCenter.position:stage.transform.position;
   Vector3 b=centre*2-a;b.y=a.y;if(Vector3.Distance(a,b)<12)b=a+Vector3.forward*24;bool football=stage.footballSpawns!=null&&stage.footballSpawns.Length>=8;
   if(football){a=stage.footballSpawns[0].position;b=stage.footballSpawns[4].position;}else{a=ClearPosition(stage,a);b=ClearPosition(stage,b);}
   if(stage.pvpSpawnA==null)stage.pvpSpawnA=Marker(stage,"PvP Spawn A - Blue",a,b-a);if(stage.pvpSpawnB==null)stage.pvpSpawnB=Marker(stage,"PvP Spawn B - Red",b,a-b);
   if(football){float yaw=stage.footballCenter!=null?stage.footballCenter.eulerAngles.y:0;if(createdA)stage.pvpSpawnA.rotation=Quaternion.Euler(0,yaw,0);if(createdB)stage.pvpSpawnB.rotation=Quaternion.Euler(0,yaw+180,0);}
   EditorUtility.SetDirty(stage);EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
  }
  static Transform Marker(MayhemStage stage,string name,Vector3 position,Vector3 facing){var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create PvP spawn");go.transform.SetParent(stage.transform,false);go.transform.position=position;facing.y=0;go.transform.rotation=facing.sqrMagnitude>.01f?Quaternion.LookRotation(facing):Quaternion.identity;return go.transform;}
  static Vector3 ClearPosition(MayhemStage stage,Vector3 desired)
  {
   var hits=new RaycastHit[48];var overlaps=new Collider[32];var world=stage.gameObject.scene.GetPhysicsScene();
   for(int attempt=0;attempt<97;attempt++){
    var candidate=desired;if(attempt>0)candidate+=Quaternion.Euler(0,(attempt-1)%8*45,0)*Vector3.forward*(1+(attempt-1)/8*2);
    int n=world.Raycast(candidate+Vector3.up*2,Vector3.down,hits,8,~4,QueryTriggerInteraction.Ignore);float best=float.MinValue;for(int i=0;i<n;i++)if(hits[i].normal.y>.7f&&hits[i].point.y<=desired.y+.4f)best=Mathf.Max(best,hits[i].point.y);if(best==float.MinValue)continue;candidate.y=best+(stage.groundedMovement?.05f:.65f);
    if(world.OverlapCapsule(candidate+Vector3.up*.35f,candidate+Vector3.up*1.7f,.3f,overlaps,~4,QueryTriggerInteraction.Ignore)==0)return candidate;
   }
   return desired;
  }
 }
 [CustomEditor(typeof(MayhemStage))]
 [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp-Editor",sourceClassName:"WormStageInspector")]
    public sealed class MayhemStageInspector:UnityEditor.Editor
 {
  public override void OnInspectorGUI(){DrawDefaultInspector();EditorGUILayout.Space();if(GUILayout.Button("Create / Select PvP Spawn Locations")){var stage=(MayhemStage)target;MayhemPvpSpawnAuthoring.Ensure(stage);if(stage.pvpSpawnA!=null&&stage.pvpSpawnB!=null)Selection.objects=new Object[]{stage.pvpSpawnA.gameObject,stage.pvpSpawnB.gameObject};}}
 }
}
