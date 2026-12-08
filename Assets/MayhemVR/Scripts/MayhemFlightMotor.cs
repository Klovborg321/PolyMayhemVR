using UnityEngine;
namespace MayhemVR
{
    // Swept capsule movement with contact sliding and bounded overlap recovery.
    public sealed class MayhemFlightMotor
    {
        public const float Skin=.015f;
        readonly RaycastHit[] hits=new RaycastHit[64];readonly Collider[] overlaps=new Collider[64];
        static bool Blocks(Collider other,CapsuleCollider body,Transform owner)
        {
            if(other==null||other==body||(owner!=null&&other.transform.IsChildOf(owner)))return false;
            if(other.GetComponentInParent<MayhemSegment>()!=null||other.GetComponentInParent<MayhemRaider>()!=null)return false;
            var target=other.GetComponentInParent<MayhemHitTarget>();return target==null||!target.isPlayer;
        }
        static void Ends(Vector3 center,float height,float radius,out Vector3 bottom,out Vector3 top)
        {var offset=Vector3.up*Mathf.Max(0,height*.5f-radius);bottom=center-offset;top=center+offset;}
        public Vector3 Move(PhysicsScene world,CapsuleCollider body,Vector3 start,float height,Vector3 movement,Transform owner=null)
        {
            float radius=body.radius;body.height=Mathf.Max(height,radius*2);body.center=Vector3.zero;var center=start;float recoveryBudget=.5f;
            for(int recovery=0;recovery<4&&recoveryBudget>.0001f;recovery++)
            {
                Ends(center,body.height,radius,out var bottom,out var top);
                int count=world.OverlapCapsule(bottom,top,radius,overlaps,~4,QueryTriggerInteraction.Ignore);bool moved=false;
                for(int i=0;i<count;i++)
                {
                    var obstacle=overlaps[i];if(!Blocks(obstacle,body,owner))continue;
                    if(Physics.ComputePenetration(body,center,Quaternion.identity,obstacle,obstacle.transform.position,obstacle.transform.rotation,out var normal,out float depth)&&depth>.0001f)
                    {float push=Mathf.Min(depth+Skin,.25f,recoveryBudget);center+=normal*push;recoveryBudget-=push;moved=true;if(recoveryBudget<=.0001f)break;}
                }
                if(!moved)break;
            }
            var remaining=movement;
            for(int iteration=0;iteration<5&&remaining.sqrMagnitude>.0000001f;iteration++)
            {
                float distance=remaining.magnitude;var direction=remaining/distance;
                Ends(center,body.height,radius,out var bottom,out var top);
                int count=world.CapsuleCast(bottom,top,radius,direction,hits,distance+Skin,~4,QueryTriggerInteraction.Ignore);
                float nearest=float.MaxValue;Vector3 normal=Vector3.zero;
                for(int i=0;i<count;i++)
                {
                    var hit=hits[i];if(!Blocks(hit.collider,body,owner))continue;var contactNormal=hit.normal;
                    if(hit.distance<.0001f&&Physics.ComputePenetration(body,center,Quaternion.identity,hit.collider,hit.collider.transform.position,hit.collider.transform.rotation,out var separation,out _))contactNormal=separation;
                    if(Vector3.Dot(direction,contactNormal)>=-.0001f)continue;
                    if(hit.distance<nearest){nearest=hit.distance;normal=contactNormal;}
                }
                if(nearest==float.MaxValue){center+=remaining;break;}
                float allowed=Mathf.Clamp(nearest-Skin,0,distance);center+=direction*allowed;
                // Keep all motion parallel to the obstacle, including vertical flight.
                remaining=Vector3.ProjectOnPlane(remaining-direction*allowed,normal);
            }
            return center-start;
        }
    }
}
