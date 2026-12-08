using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    /// <summary>
    /// A closed race loop: the road centre line, with the start/finish line at point 0 and the grid behind it.
    /// Built by Mayhem VR > Race > Build Canyon Rally Track (Open Scene). Host and clients both read it, so
    /// pickups, boost pads and lap progress come out the same everywhere without being sent over the network.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MayhemRaceTrack:MonoBehaviour
    {
        [Tooltip("Road centre line, world space, about 6 m apart, in driving order. Point 0 is the start/finish line.")]
        public Vector3[] points=new Vector3[0];
        public float roadWidth=13;
        [Tooltip("Laps in a normal race.")] public int laps=3;
        [Tooltip("Car models from the Race Car Package. Each player gets the next one.")] public GameObject[] carPrefabs=new GameObject[0];
        [Tooltip("Semi-transparent material for the boost pads.")] public Material boostMaterial;
        [Tooltip("Driver's eyes, relative to the middle of the car (+Z forward, the ground is about 0.42 m below 0).")]
        public Vector3 seat=new Vector3(0,.62f,-.15f);
        [Tooltip("Tick if the car model's nose points along -Z in the prefab.")] public bool modelFacesBack=true;
        [Tooltip("A car below this height is put back on the track (the sea, or the floor under a sky track).")] public float resetBelow=-10000;
        public bool Valid=>points!=null&&points.Length>=40;
        public int Count=>points.Length;
        public int Wrap(int i){int n=points.Length;i%=n;return i<0?i+n:i;}
        public Vector3 Point(int i)=>points[Wrap(i)];
        public Vector3 Forward(int i){var d=Point(i+2)-Point(i-2);d.y=0;return d.sqrMagnitude>.001f?d.normalized:Vector3.forward;}
        public Vector3 Right(int i){var f=Forward(i);return new Vector3(f.z,0,-f.x);}
        public float Yaw(int i){var f=Forward(i);return Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;}
        public Vector3 Lateral(int i,float offset)=>Point(i)+Right(i)*offset;
        public int IndexAt(float fraction)=>Wrap(Mathf.RoundToInt(fraction*Count));
        /// <summary>Signed distance in points from a to b, the short way round the loop.</summary>
        public int Delta(int a,int b){int n=Count,d=Wrap(b-a);return d>n/2?d-n:d;}
        static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return x*x+z*z;}
        /// <summary>Nearest centre point within a window around a known point (fast, and it cannot jump to a parallel stretch).</summary>
        public int Nearest(Vector3 p,int around,int back,int ahead,out float distance)
        {
            int best=Wrap(around);float bestD=float.MaxValue;
            for(int k=-back;k<=ahead;k++){int i=Wrap(around+k);float d=Flat(points[i],p)+Mathf.Abs(points[i].y-p.y)*2;if(d<bestD){bestD=d;best=i;}}
            distance=Mathf.Sqrt(Flat(points[best],p));return best;
        }
        public int Nearest(Vector3 p,out float distance)
        {
            int best=0;float bestD=float.MaxValue;
            for(int i=0;i<points.Length;i++){float d=Flat(points[i],p)+Mathf.Abs(points[i].y-p.y)*2;if(d<bestD){bestD=d;best=i;}}
            distance=Mathf.Sqrt(Flat(points[best],p));return best;
        }
        /// <summary>Grid slot: two columns, a row every two points behind the start line.</summary>
        public Vector3 GridPosition(int slot,out float yaw)
        {
            int row=slot/2,index=Wrap(-3-row*2);yaw=Yaw(index);
            return Lateral(index,(slot%2==0?-1:1)*Mathf.Min(3.2f,roadWidth*.25f));
        }
        float Bend(int i)=>Vector3.Angle(Forward(i-3),Forward(i+3));
        public int Straightest(int around,int window){int best=Wrap(around);float least=float.MaxValue;for(int k=-window;k<=window;k++){float b=Bend(around+k)+Mathf.Abs(k)*.15f;if(b<least){least=b;best=Wrap(around+k);}}return best;}
        public struct Spot{public int index;public float offset;}
        List<Spot> pads,items,shields,lives;
        /// <summary>Boost pads on the straightest bit near eight even spots round the loop, alternating sides.</summary>
        public List<Spot> BoostPads
        {
            get
            {
                if(pads!=null&&pads.Count>0)return pads;pads=new List<Spot>();
                float[] at={.07f,.2f,.33f,.46f,.58f,.71f,.83f,.95f};
                for(int i=0;i<at.Length;i++)pads.Add(new Spot{index=Straightest(IndexAt(at[i]),8),offset=(i%2==0?-1:1)*roadWidth*.2f});
                return pads;
            }
        }
        /// <summary>Weapon boxes: rows of three across the road.</summary>
        public List<Spot> ItemBoxes
        {
            get
            {
                if(items!=null&&items.Count>0)return items;items=new List<Spot>();
                foreach(float f in new[]{.14f,.39f,.64f,.89f}){int i=Straightest(IndexAt(f),6);for(int k=-1;k<=1;k++)items.Add(new Spot{index=i,offset=k*roadWidth*.28f});}
                return items;
            }
        }
        public List<Spot> ShieldPickups{get{if(shields==null||shields.Count==0)shields=new List<Spot>{new Spot{index=IndexAt(.27f),offset=-roadWidth*.3f},new Spot{index=IndexAt(.77f),offset=roadWidth*.3f}};return shields;}}
        public List<Spot> LifePickups{get{if(lives==null||lives.Count==0)lives=new List<Spot>{new Spot{index=IndexAt(.52f),offset=roadWidth*.3f},new Spot{index=IndexAt(.04f),offset=-roadWidth*.3f}};return lives;}}
        void OnValidate(){pads=items=shields=lives=null;}
        void OnDrawGizmosSelected()
        {
            if(!Valid)return;Gizmos.color=Color.yellow;
            for(int i=0;i<points.Length;i++)Gizmos.DrawLine(points[i]+Vector3.up,points[(i+1)%points.Length]+Vector3.up);
            Gizmos.color=Color.white;Gizmos.DrawLine(Lateral(0,-roadWidth*.5f)+Vector3.up,Lateral(0,roadWidth*.5f)+Vector3.up);
            Gizmos.color=Color.cyan;foreach(var pad in BoostPads)Gizmos.DrawWireCube(Lateral(pad.index,pad.offset)+Vector3.up,new Vector3(4,1,4));
            Gizmos.color=Color.magenta;foreach(var box in ItemBoxes)Gizmos.DrawWireSphere(Lateral(box.index,box.offset)+Vector3.up,1);
            for(int slot=0;slot<MayhemRace.MaxCars;slot++){Gizmos.color=Color.green;Gizmos.DrawWireSphere(GridPosition(slot,out _)+Vector3.up,1.2f);}
        }
    }
}
