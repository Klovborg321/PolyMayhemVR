using UnityEngine;
namespace MayhemVR
{
    public static class MayhemBeachBallPhysics
    {
        public static readonly Vector3 PaddleHead=new Vector3(0,0,.36f);
        // A smaller, heavier beach ball: easier to read, less floaty, and the paddle face (not a fixed
        // centre-to-centre push) decides where it goes.
        public const float PaddleRadius=.34f, BallRadius=.7f;
        public const float MaxSpeed=9.5f,Gravity=11f,GroundBounce=.15f,WallBounce=.2f,RollingDeceleration=3.2f;
        public static Vector3 Strike(Vector3 incoming,Vector3 swing,Vector3 face)
        {
            face=face.normalized;
            var velocity=face*2.4f+Vector3.ClampMagnitude(swing,14)*.85f;
            if(Vector3.Dot(incoming,face)<0)velocity+=Vector3.Reflect(incoming,face)*.3f;
            velocity.y=Mathf.Clamp(velocity.y*.55f+.2f,-1.5f,1.6f);
            return Vector3.ClampMagnitude(velocity,MaxSpeed);
        }
    }
}
