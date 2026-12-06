using UnityEngine;
using UnityEngine.SceneManagement;
namespace WormsVR
{
    public sealed partial class WormPlayer
    {
        bool groundedOnly,groundGravityMove,groundWalkAttempted,ladderDescending;
        float fallSpeed,ladderDistance,ladderCooldown;
        WormLadder climbingLadder;Vector3 lastPhysicalFeet;
        Vector3 GroundFeet=>view!=null?new Vector3(view.position.x,transform.position.y,view.position.z):transform.position;
        readonly RaycastHit[] groundHits=new RaycastHit[64];
        public bool GroundedOnly
        {
            get=>groundedOnly;
            set{if(value==groundedOnly)return;groundedOnly=value;climbingLadder=null;fallSpeed=0;if(value)SnapToGround();lastPhysicalFeet=GroundFeet;}
        }
        public bool IsClimbing=>climbingLadder!=null;
        bool GroundAt(Vector3 point,float above,float below,out float ground)
        {
            ground=float.MinValue;int count=gameObject.scene.GetPhysicsScene().Raycast(point+Vector3.up*above,Vector3.down,groundHits,above+below,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=groundHits[i];if(hit.normal.y<.65f||hit.collider.transform.IsChildOf(transform)||hit.collider.GetComponentInParent<WormZombieBody>()!=null)continue;
                var actor=hit.collider.GetComponentInParent<WormHitTarget>();if(actor!=null&&actor.isPlayer)continue;
                ground=Mathf.Max(ground,hit.point.y);
            }
            return ground>float.MinValue;
        }
        void SnapToGround()
        {if(GroundAt(GroundFeet,1.5f,5,out float floor)){var p=transform.position;p.y=floor+.05f;transform.position=p;}fallSpeed=0;climbingLadder=null;}
        Vector3 GroundDelta(Vector3 delta)
        {
            delta.y=0;groundWalkAttempted|=delta.sqrMagnitude>.000001f;
            if(climbingLadder!=null)return Vector3.zero;
            if(GroundAt(GroundFeet+delta,.37f,.55f,out float floor))
            {float rise=floor+.05f-transform.position.y;if(rise>0&&rise<=.32f)delta.y=rise;}
            return delta;
        }
        public void TickGroundedMovement(float dt)
        {
            if(!groundedOnly||!MovementEnabled||InputBlocked){groundWalkAttempted=false;return;}
            ladderCooldown=Mathf.Max(0,ladderCooldown-dt);
            var feet=GroundFeet;bool physicalStep=new Vector2(feet.x-lastPhysicalFeet.x,feet.z-lastPhysicalFeet.z).sqrMagnitude>.0064f;
            if(physicalStep)lastPhysicalFeet=feet;
            if(climbingLadder==null&&(groundWalkAttempted||physicalStep)&&ladderCooldown<=0)
            {climbingLadder=WormLadder.Find(feet,out ladderDescending);ladderDistance=0;}
            groundWalkAttempted=false;
            if(climbingLadder!=null)
            {
                ladderDistance+=dt*climbingLadder.climbSpeed;var offset=GroundFeet-transform.position;offset.y=0;transform.position=climbingLadder.Position(ladderDistance,ladderDescending)-offset;lastPhysicalFeet=GroundFeet;fallSpeed=0;
                if(ladderDistance>=climbingLadder.Length){climbingLadder=null;ladderCooldown=2;}
                return;
            }
            if(GroundAt(GroundFeet,.30f,.35f,out float floor)&&transform.position.y-floor<=.20f)
            {var p=transform.position;p.y=floor+.05f;transform.position=p;fallSpeed=0;return;}
            fallSpeed=Mathf.Min(18,fallSpeed+9.81f*dt);groundGravityMove=true;
            try{MoveThroughCity(Vector3.down*fallSpeed*dt);}finally{groundGravityMove=false;}
        }
    }
}
