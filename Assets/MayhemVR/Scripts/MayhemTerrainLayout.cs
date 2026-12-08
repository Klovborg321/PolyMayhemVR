using UnityEngine;
namespace MayhemVR
{
 [System.Serializable]public sealed class MayhemTerrainPath{public string name;public Transform[] points;}
 [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormTerrainLayout")]
    public sealed class MayhemTerrainLayout:MonoBehaviour
 {
  public Terrain terrain;public string layoutName;public Transform spawnBlue,spawnRed;public Transform[] buildingPlots;public Vector2[] plotSizes;public Transform[] convoyRoute;public MayhemTerrainPath[] walkingRoutes;
  void OnDrawGizmosSelected(){if(buildingPlots!=null)for(int i=0;i<buildingPlots.Length;i++){var p=buildingPlots[i];if(p==null)continue;var size=plotSizes!=null&&i<plotSizes.Length?plotSizes[i]:new Vector2(32,26);Gizmos.color=new Color(.2f,1,.4f);Gizmos.matrix=Matrix4x4.TRS(p.position,p.rotation,Vector3.one);Gizmos.DrawWireCube(Vector3.up*.03f,new Vector3(size.x,.06f,size.y));}Gizmos.matrix=Matrix4x4.identity;Gizmos.color=Color.cyan;if(walkingRoutes!=null)foreach(var path in walkingRoutes)if(path.points!=null)for(int i=1;i<path.points.Length;i++)if(path.points[i-1]!=null&&path.points[i]!=null)Gizmos.DrawLine(path.points[i-1].position+Vector3.up*.2f,path.points[i].position+Vector3.up*.2f);}
 }
}
