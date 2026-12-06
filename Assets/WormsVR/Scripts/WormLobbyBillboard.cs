using UnityEngine;
using UnityEngine.SceneManagement;
namespace WormsVR
{
    public sealed class WormLobbyBillboard:MonoBehaviour
    {
        [Tooltip("Optional override for another billboard or a custom menu surface.")]public Transform screen;
        public Vector3 localScreenCenter=new Vector3(.0006f,3.8955f,0);
        public Vector2 screenSize=new Vector2(7.72f,2.18f);
        public Transform playerSpawn;public bool backFace;
        public static bool Place(Transform menu,WormPlayer player,bool enter)
        {
            if(!SceneManager.GetActiveScene().name.Equals("Stage_00_lobby",System.StringComparison.OrdinalIgnoreCase))return false;
            var marker=Object.FindAnyObjectByType<WormLobbyBillboard>();Transform board=marker!=null?marker.screen:null;
            if(board==null)foreach(var candidate in Object.FindObjectsByType<MeshRenderer>())if(candidate.name.IndexOf("BillBoard_large",System.StringComparison.OrdinalIgnoreCase)>=0){board=candidate.transform;break;}
            if(board==null)return false;
            var local=marker!=null?marker.localScreenCenter:new Vector3(.0006f,3.8955f,0);var size=marker!=null?marker.screenSize:new Vector2(7.72f,2.18f);
            Vector3 outward=marker!=null&&marker.backFace?-board.forward:board.forward;
            local.z=Vector3.Dot(outward,board.forward)>0?.11f:-.13f;
            menu.SetPositionAndRotation(board.TransformPoint(local)+outward*.035f,Quaternion.LookRotation(-outward,board.up));
            float scale=Mathf.Min(size.x*Mathf.Abs(board.lossyScale.x)/2320,size.y*Mathf.Abs(board.lossyScale.y)/650);menu.localScale=Vector3.one*scale;
            if(enter){var point=menu.position+outward*5;point.y=board.position.y+.65f;var facing=Quaternion.LookRotation(-outward,Vector3.up).eulerAngles.y;if(marker!=null&&marker.playerSpawn!=null){point=marker.playerSpawn.position;facing=marker.playerSpawn.eulerAngles.y;}player.Teleport(point,facing);}
            return true;
        }
    }
}
