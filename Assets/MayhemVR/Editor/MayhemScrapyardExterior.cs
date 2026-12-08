using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
    public static partial class MayhemScrapyardBuilder
    {
        [MenuItem("Mayhem VR/Stages/Add Approach Houses to Scrapyard")]
        public static void AddApproachHouses()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(ScenePath);var stage=UnityEngine.Object.FindAnyObjectByType<MayhemStage>();
            if(GameObject.Find("Approach neighbourhood - zombie cover")!=null)return;
            random=new System.Random(340905);palette.Clear();var root=Group(null,"Approach neighbourhood - zombie cover");
            for(int gate=0;gate<stage.zombieGates.Length;gate++)
            {
                var opening=stage.zombieGates[gate].position;var outward=gate<2?Vector3.back:gate<4?(gate==2?Vector3.left:Vector3.right):Vector3.forward;var tangent=Vector3.Cross(Vector3.up,outward);
                for(int row=0;row<3;row++)for(int side=-1;side<=1;side+=2)
                {
                    var position=opening+outward*(45+row*35)+tangent*(side*(19+row%2*4));
                    float yaw=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg;
                    int model=1+(row+gate+side+2)%4,colour=1+(gate+row)%3;
                    Asset(root,City+"Buildings/Building_House_0"+model+"_color0"+colour+".prefab",position,17,yaw,"Approach cover house - gate "+(gate+1),0);
                }
                var garage=opening+outward*82+tangent*43;
                Asset(root,City+"Buildings/Building_Auto Service.prefab",garage,21,Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg,"Neighbourhood workshop",1);
            }
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
}
