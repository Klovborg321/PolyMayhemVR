using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    public sealed class WormLadder:MonoBehaviour
    {
        public Transform bottom,top;
        public float climbSpeed=2.7f;
        static readonly List<WormLadder> active=new List<WormLadder>();
        void OnEnable(){if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);}
        public static WormLadder Find(Vector3 feet,out bool descending)
        {
            descending=false;
            foreach(var ladder in active)
            {
                if(ladder==null||ladder.bottom==null||ladder.top==null)continue;
                var p=feet-ladder.bottom.position;if(new Vector2(p.x,p.z).magnitude<.8f&&Mathf.Abs(p.y)<.8f)return ladder;
                p=feet-ladder.top.position;if(new Vector2(p.x,p.z).magnitude<.7f&&Mathf.Abs(p.y)<.5f){descending=true;return ladder;}
            }
            return null;
        }
        public Vector3 Position(float distance,bool descending)
        {
            var a=bottom.position;var b=new Vector3(a.x,top.position.y,a.z);var c=top.position;float vertical=Vector3.Distance(a,b),total=vertical+Vector3.Distance(b,c);
            float along=descending?total-distance:distance;
            return along<=vertical?Vector3.Lerp(a,b,Mathf.Clamp01(along/Mathf.Max(.01f,vertical))):Vector3.Lerp(b,c,Mathf.Clamp01((along-vertical)/Mathf.Max(.01f,Vector3.Distance(b,c))));
        }
        public float Length=>Mathf.Abs(top.position.y-bottom.position.y)+Vector2.Distance(new Vector2(top.position.x,top.position.z),new Vector2(bottom.position.x,bottom.position.z));
    }
}
