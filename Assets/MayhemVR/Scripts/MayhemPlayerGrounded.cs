using UnityEngine;
using UnityEngine.SceneManagement;
namespace MayhemVR
{
    public sealed partial class MayhemPlayer
    {
        bool groundedOnly,groundGravityMove,groundWalkAttempted,ladderDescending,jumping;
        float fallSpeed,ladderDistance,ladderCooldown;
        MayhemLadder climbingLadder;Vector3 lastPhysicalFeet,lastSafeGround;bool hasSafeGround;
        // Trapped detection: movement is requested for 7 s without the feet actually moving, within a metre of where
        // they started, with at least three directions physically blocked (wedged between obstacles). Pushing one wall and
        // turning, or simply walking along scenery, does not count.
        Vector3 trapOrigin,trapInput;float trapTime;int trapDirections;
        public event System.Action Trapped;
        void TrackTrapped(Vector3 delta,float dt,bool moved)
        {
            if(moved||delta.sqrMagnitude<.000001f||!MovementEnabled){trapTime=Mathf.Max(0,trapTime-dt*.5f);if(moved)trapDirections=0;return;}
            var feet=GroundFeet;if(trapTime<=0){trapOrigin=feet;trapDirections=0;}
            var flat=new Vector2(feet.x-trapOrigin.x,feet.z-trapOrigin.z);if(flat.sqrMagnitude>1){trapTime=0;return;}
            // Count actual blocked directions, not where the stick points: turning while pushing one wall must not
            // look like being wedged in.
            trapDirections=BlockedSectors();trapTime+=dt;int count=0;for(int i=0;i<8;i++)if((trapDirections&(1<<i))!=0)count++;
            if(trapTime>7&&count>=3){trapTime=0;Trapped?.Invoke();}
        }
        int BlockedSectors()
        {
            var physics=gameObject.scene.GetPhysicsScene();var origin=GroundFeet+Vector3.up*.9f;int blocked=0;
            for(int i=0;i<8;i++)
            {
                var direction=Quaternion.Euler(0,i*45f,0)*Vector3.forward;
                if(!physics.Raycast(origin,direction,out var hit,1.1f,~4,QueryTriggerInteraction.Ignore))continue;
                if(hit.collider.transform.IsChildOf(transform))continue;
                var target=hit.collider.GetComponentInParent<MayhemHitTarget>();
                if(target!=null&&target.isPlayer)continue;
                blocked|=1<<i;
            }
            return blocked;
        }
        Vector3 GroundFeet=>view!=null?new Vector3(view.position.x,transform.position.y,view.position.z):transform.position;
        readonly RaycastHit[] groundHits=new RaycastHit[64];
        public bool GroundedOnly
        {
            get=>groundedOnly;
            set{if(value==groundedOnly)return;groundedOnly=value;hasSafeGround=false;jumping=false;climbingLadder=null;fallSpeed=0;if(value)SnapToGround();lastPhysicalFeet=GroundFeet;}
        }
        public bool IsClimbing=>climbingLadder!=null;
        bool GroundAt(Vector3 point,float above,float below,out float ground)
        {
            ground=float.MinValue;int count=gameObject.scene.GetPhysicsScene().Raycast(point+Vector3.up*above,Vector3.down,groundHits,above+below,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=groundHits[i];if(hit.normal.y<.65f||hit.collider.transform.IsChildOf(transform)||hit.collider.GetComponentInParent<MayhemZombieBody>()!=null)continue;
                var actor=hit.collider.GetComponentInParent<MayhemHitTarget>();if(actor!=null&&actor.isPlayer)continue;
                ground=Mathf.Max(ground,hit.point.y);
            }
            return ground>float.MinValue;
        }
        void SnapToGround()
        {if(GroundAt(GroundFeet,1.5f,5,out float floor)){var p=transform.position;p.y=floor+.05f;transform.position=p;}fallSpeed=0;jumping=false;climbingLadder=null;}
        Vector3 GroundDelta(Vector3 delta)
        {
            delta.y=0;groundWalkAttempted|=delta.sqrMagnitude>.000001f;trapInput=delta;
            if(climbingLadder!=null)return Vector3.zero;
            // Map edge: no ground at all below the next step (open edge, hole in the floor) works as an invisible wall.
            if(delta.sqrMagnitude>.000001f&&!GroundAt(GroundFeet+delta.normalized*Mathf.Max(.3f,delta.magnitude),2,40,out _))return Vector3.zero;
            if(jumping)return delta;
            if(GroundAt(GroundFeet+delta,.37f,.55f,out float floor))
            {float rise=floor+.05f-transform.position.y;if(rise>0&&rise<=.32f)delta.y=rise;}
            return delta;
        }
        public bool TryJump(){if(!groundedOnly||!MovementEnabled||LocomotionBlocked||(SelectorMode&&!MenuLocomotion)||jumping||climbingLadder!=null)return false;if(!GroundAt(GroundFeet,.18f,.22f,out float floor)||Mathf.Abs(GroundFeet.y-floor-.05f)>.12f)return false;fallSpeed=-5.6f;jumping=true;groundWalkAttempted=false;return true;}
        public void TickGroundedMovement(float dt)
        {
            if(!groundedOnly||!MovementEnabled||LocomotionBlocked){groundWalkAttempted=false;trapInput=Vector3.zero;trapTime=0;return;}
            ladderCooldown=Mathf.Max(0,ladderCooldown-dt);
            var feet=GroundFeet;bool physicalStep=new Vector2(feet.x-lastPhysicalFeet.x,feet.z-lastPhysicalFeet.z).sqrMagnitude>.0064f;
            TrackTrapped(trapInput,dt,physicalStep);trapInput=Vector3.zero;
            if(physicalStep)lastPhysicalFeet=feet;
            if(!jumping&&climbingLadder==null&&(groundWalkAttempted||physicalStep)&&ladderCooldown<=0)
            {climbingLadder=MayhemLadder.Find(feet,out ladderDescending);ladderDistance=0;}
            groundWalkAttempted=false;
            if(climbingLadder!=null)
            {
                ladderDistance+=dt*climbingLadder.climbSpeed;var offset=GroundFeet-transform.position;offset.y=0;transform.position=climbingLadder.Position(ladderDistance,ladderDescending)-offset;lastPhysicalFeet=GroundFeet;fallSpeed=0;
                if(ladderDistance>=climbingLadder.Length){climbingLadder=null;ladderCooldown=2;}
                return;
            }
            if(fallSpeed>=0&&GroundAt(GroundFeet,.30f,.35f,out float floor)&&transform.position.y-floor<=.20f)
            {var p=transform.position;p.y=floor+.05f;transform.position=p;fallSpeed=0;jumping=false;lastSafeGround=p;hasSafeGround=true;return;}
            // Fell through the floor or off the map: put the player back where they last stood. A long drop with
            // ground still underneath (jumping off a crane) is a normal fall, not a respawn.
            if(hasSafeGround&&transform.position.y<lastSafeGround.y-12f&&!GroundAt(GroundFeet,2,60,out _)){transform.position=lastSafeGround+Vector3.up*.1f;fallSpeed=0;jumping=false;lastPhysicalFeet=GroundFeet;return;}
            fallSpeed=Mathf.Min(18,fallSpeed+9.81f*dt);groundGravityMove=true;
            float beforeY=transform.position.y;try{MoveThroughCity(Vector3.down*fallSpeed*dt);}finally{groundGravityMove=false;}
            if(fallSpeed<0&&transform.position.y-beforeY< -fallSpeed*dt*.2f)fallSpeed=0;
        }
    }
}
