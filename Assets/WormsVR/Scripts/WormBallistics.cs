using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormsVR
{
    public sealed class WormLaserCycle
    {
        public float StartedAt {get;private set;}=-10;
        public float ReadyAt {get;private set;}
        public bool Active(float now)=>now>=StartedAt&&now<StartedAt+2;
        public bool TryStart(float now){if(Active(now)||now<ReadyAt)return false;StartedAt=now;ReadyAt=now+4;return true;}
        public void Cancel(float now){if(Active(now)){StartedAt=now-2;ReadyAt=Mathf.Max(ReadyAt,now+2);}}
    }
    // Shared by local guns and the co-op host: visible bolt size, range and damage
    // must use the same rules in both paths.
    public static class WormBallistics
    {
        public const float Range = 300f;
        public const float BoltRadius = .1f;
        static readonly RaycastHit[] beamObstacles=new RaycastHit[256];
        public static Vector3 BeamEnd(Vector3 start,Vector3 direction,PhysicsScene world,ulong shooter=ulong.MaxValue)
        {
            float distance=Range;int count=world.SphereCast(start,.08f,direction,beamObstacles,Range,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(beamObstacles[i].collider.GetComponentInParent<WormFencePanel>()==null&&!(beamObstacles[i].collider.GetComponentInParent<WormHitTarget>() is WormHitTarget self&&self.isPlayer&&self.actor==shooter)&&beamObstacles[i].collider.GetComponentInParent<WormSegment>()==null&&beamObstacles[i].collider.GetComponentInParent<WormRaider>()==null)distance=Mathf.Min(distance,beamObstacles[i].distance);
            return start+direction*distance;
        }
        public sealed class ShotResult
        {
            public Vector3[] Ends;
            public bool Hit;
            public int Destroyed;
        }
        public static ShotResult Fire(Vector3 start, Vector3 forward, WeaponKind weapon, bool damage)
            => Fire(start,forward,weapon,damage,Physics.defaultPhysicsScene);
        public static ShotResult Fire(Vector3 start, Vector3 forward, WeaponKind weapon, bool damage, PhysicsScene world,ulong shooter=0)
        {
            Physics.SyncTransforms();
            int pellets = weapon == WeaponKind.Scatter ? 11 : 1;
            float range=weapon==WeaponKind.Paint?24:Range;
            var result = new ShotResult { Ends = new Vector3[pellets] };
            var touched = new HashSet<WormSegment>();
            var touchedPilots=new HashSet<WormRaider>();var touchedTargets=new HashSet<WormHitTarget>();
            var hits=new RaycastHit[512];
            forward.Normalize();
            var basis = Quaternion.LookRotation(forward);
            for (int i = 0; i < pellets; i++)
            {
                Vector3 direction = forward;
                if (i > 0)
                {
                    var spread = UnityEngine.Random.insideUnitCircle * .035f;
                    direction = (forward + basis * new Vector3(spread.x, spread.y, 0)).normalized;
                }
                if(weapon==WeaponKind.Paint)direction=(forward+basis*(Vector3)(UnityEngine.Random.insideUnitCircle*.05f)).normalized;
                result.Ends[i] = start + direction * range;
                int hitCount=world.SphereCast(start,weapon==WeaponKind.Rail?.24f:weapon==WeaponKind.Scatter?.19f:weapon==WeaponKind.Paint?.35f:BoltRadius,direction,hits,range,~4,QueryTriggerInteraction.Ignore);
                Array.Sort(hits,0,hitCount,Comparer<RaycastHit>.Create((a,b)=>a.distance.CompareTo(b.distance)));
                int penetrated = 0;
                for(int h=0;h<hitCount;h++)
                {
                    var hit=hits[h];if(hit.collider==null||hit.collider.GetComponentInParent<WormFencePanel>()!=null)continue;
                    result.Ends[i] = hit.distance > 0 ? hit.point : start;
                    var segment = hit.collider.GetComponentInParent<WormSegment>();
                    var pilot=hit.collider.GetComponentInParent<WormRaider>();
                    var target=hit.collider.GetComponentInParent<WormHitTarget>();
                    if(target!=null&&target.isPlayer&&target.actor==shooter)continue;
                    if (segment == null && pilot==null&&target==null) break; // Actual scenery still stops shots.
                    if (segment!=null && segment.Owner != null && touched.Add(segment))
                    {
                        if (!damage) result.Hit = true;
                        else if (segment.Owner.Hit(segment)) { result.Hit = true; result.Destroyed++; }
                    }
                    if(pilot!=null&&touchedPilots.Add(pilot))
                    {
                        if(!damage)result.Hit=true;
                        else if(pilot.TakeHit(WormRules.Damage(weapon,true),shooter)){result.Hit=true;if(pilot.Health==0)result.Destroyed++;}
                    }
                    if(target!=null&&touchedTargets.Add(target))
                    {if(!damage)result.Hit=true;else if(target.Hit(shooter,weapon,start)){result.Hit=true;}}
                    if(damage&&weapon==WeaponKind.Paint&&pilot!=null)pilot.Coat(shooter);
                    if(damage&&weapon==WeaponKind.Rocket&&result.Hit)
                    {
                        var nearby=new Collider[64];int n=world.OverlapSphere(result.Ends[i],4f,nearby,~4,QueryTriggerInteraction.Ignore);
                        for(int j=0;j<n;j++)
                        {
                            var ship=nearby[j].GetComponentInParent<WormRaider>();var victim=nearby[j].GetComponentInParent<WormHitTarget>();
                            var point=nearby[j].bounds.center;if(!WormGeometry.ClearSight(world,result.Ends[i],point))continue;
                            if(ship!=null&&touchedPilots.Add(ship))ship.TakeHit(5,shooter);
                            if(victim!=null&&touchedTargets.Add(victim))victim.Hit(shooter,weapon,start);
                        }
                    }
                    if (weapon != WeaponKind.Rail || ++penetrated >= 8) break;
                }
            }
            return result;
        }
    }
}
