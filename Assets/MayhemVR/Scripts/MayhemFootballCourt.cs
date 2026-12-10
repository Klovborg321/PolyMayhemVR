using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormFootballCourt")]
    public sealed class MayhemFootballCourt:MonoBehaviour
    {
        readonly List<Collider> disabled=new List<Collider>();
        void Box(string name,Vector3 position,Vector3 size)
        {var go=new GameObject(name);go.transform.SetParent(transform,false);go.transform.localPosition=position;go.AddComponent<BoxCollider>().size=size;}
        public void Build(MayhemStage stage,Vector3 center,Quaternion rotation,Vector2 half,float goalWidth,float goalHeight)
        {
            transform.SetPositionAndRotation(center,rotation);
            if(stage!=null&&stage.footballUsesSceneGoals)
            {
                // Decorative stadium meshes can include closed net/stand faces in the goal mouths.
                foreach(var root in stage.gameObject.scene.GetRootGameObjects())foreach(var mesh in root.GetComponentsInChildren<MeshCollider>())
                {
                    if(!mesh.enabled||mesh.transform.IsChildOf(transform)||mesh.GetComponent<MeshRenderer>()==null)continue;
                    // Only small net/stand parts reaching into a goal mouth. A large ground or stand mesh has an AABB
                    // that also crosses the mouth volume; disabling it would remove collision for the whole pitch.
                    var b=mesh.bounds;if(b.size.x>40f||b.size.z>40f||b.size.y>30f)continue;bool mouth=false;
                    for(int end=-1;end<=1&&!mouth;end+=2)
                    {
                        var mouthCenter=transform.TransformPoint(new Vector3(0,goalHeight*.5f,end*(half.y+2.5f)));
                        var mouthBox=new Bounds(mouthCenter,Vector3.zero);
                        foreach(var corner in new[]{new Vector3(-goalWidth-.5f,0,end*(half.y-.5f)),new Vector3(goalWidth+.5f,goalHeight+.5f,end*(half.y+5.5f))})mouthBox.Encapsulate(transform.TransformPoint(corner));
                        mouth=mouthBox.Intersects(b);
                    }
                    if(mouth){disabled.Add(mesh);mesh.enabled=false;}
                }
            }
            Box("Playable pitch floor",new Vector3(0,-.25f,0),new Vector3(half.x*2+8,.5f,half.y*2+10));
            for(int side=-1;side<=1;side+=2)
            {
                Box("Side board",new Vector3(side*(half.x+.25f),3,0),new Vector3(.5f,6,half.y*2+8));
                float wing=half.x-goalWidth;
                for(int end=-1;end<=1;end+=2)Box("End board beside goal",new Vector3(end*(goalWidth+wing*.5f),3,side*(half.y+.25f)),new Vector3(wing,6,.5f));
                Box("Goal back net",new Vector3(0,goalHeight*.5f,side*(half.y+4)),new Vector3(goalWidth*2,goalHeight,.2f));
                for(int post=-1;post<=1;post+=2)Box("Goal post",new Vector3(post*(goalWidth+.1f),goalHeight*.5f,side*half.y),new Vector3(.2f,goalHeight,.2f));
                Box("Goal crossbar",new Vector3(0,goalHeight+.1f,side*half.y),new Vector3(goalWidth*2+.4f,.2f,.2f));
            }
        }
        public void Restore(){foreach(var collider in disabled)if(collider!=null)collider.enabled=true;disabled.Clear();}
        void OnDestroy(){Restore();}
    }
}
