using UnityEngine;
namespace MayhemVR
{
    public static class MayhemBeachBallPhysics
    {
        public static readonly Vector3 PaddleHead=new Vector3(0,0,.36f);
        public const float PaddleRadius=.275f, BallRadius=1;
        public const float MaxSpeed=14,Gravity=6.8f,GroundBounce=.22f,WallBounce=.32f,RollingDeceleration=1.8f;
        public static Vector3 Strike(Vector3 incoming,Vector3 swing,Vector3 face)
        {
            face=face.normalized;
            var velocity=Vector3.ClampMagnitude(swing,16)*.8f+face*2.8f;
            if(Vector3.Dot(incoming,face)<0)velocity+=Vector3.Reflect(incoming,face)*.45f;
            velocity.y=Mathf.Clamp(velocity.y+.25f,-2,2.2f);return Vector3.ClampMagnitude(velocity,MaxSpeed);
        }
    }
}
