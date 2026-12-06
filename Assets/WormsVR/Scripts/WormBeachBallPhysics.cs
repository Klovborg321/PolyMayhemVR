using UnityEngine;
namespace WormsVR
{
    public static class WormBeachBallPhysics
    {
        public static readonly Vector3 PaddleHead=new Vector3(0,.34f,.13f);
        public const float MaxSpeed=14,Gravity=6.8f,GroundBounce=.22f,WallBounce=.32f,RollingDeceleration=1.8f;
        public static Vector3 Strike(Vector3 incoming,Vector3 swing,Vector3 face)
        {
            face=Vector3.Dot(swing,face)>=0?face:-face;
            var velocity=incoming*.12f+Vector3.ClampMagnitude(swing,16)*.65f+face*Mathf.Clamp(swing.magnitude*.25f,1.5f,3);
            velocity.y=Mathf.Clamp(velocity.y+.25f,-2,2.2f);return Vector3.ClampMagnitude(velocity,MaxSpeed);
        }
    }
}
