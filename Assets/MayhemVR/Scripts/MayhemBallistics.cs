using System;
using System.Collections.Generic;
using UnityEngine;

namespace MayhemVR
{
    public sealed class MayhemLaserCycle
    {
        public float StartedAt {get;private set;}=-10;
        public float ReadyAt {get;private set;}
        public bool Active(float now)=>now>=StartedAt&&now<StartedAt+2;
        public bool TryStart(float now){if(Active(now)||now<ReadyAt)return false;StartedAt=now;ReadyAt=now+4;return true;}
        public void Cancel(float now){if(Active(now)){StartedAt=now-2;ReadyAt=Mathf.Max(ReadyAt,now+2);}}
    }
    // Shared by local guns and the co-op host: visible bolt size, range and damage
    // must use the same rules in both paths.
    public static class MayhemBallistics
    {
        public const float Range = 300f;
        public const float BoltRadius = .1f;
        public static float VisualSpeed(WeaponKind kind)=>kind==WeaponKind.Sniper?4000f:55f;
        static readonly RaycastHit[] beamObstacles=new RaycastHit[256];
        public static Vector3 BeamEnd(Vector3 start,Vector3 direction,PhysicsScene world,ulong shooter=ulong.MaxValue)
        {
            float distance=Range;int count=world.SphereCast(start,.08f,direction,beamObstacles,Range,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(beamObstacles[i].collider.GetComponentInParent<MayhemFencePanel>()==null&&!(beamObstacles[i].collider.GetComponentInParent<MayhemHitTarget>() is MayhemHitTarget self&&self.isPlayer&&self.actor==shooter)&&beamObstacles[i].collider.GetComponentInParent<MayhemSegment>()==null&&beamObstacles[i].collider.GetComponentInParent<MayhemRaider>()==null)distance=Mathf.Min(distance,beamObstacles[i].distance);
            return start+direction*distance;
        }
        public sealed class ShotResult
        {
            public Vector3[] Ends;
            public bool Hit;
            public int Destroyed;
            // What the shot touched. A co-op client sends these to the host, which checks and applies the damage.
            public HashSet<MayhemSegment> Segments;public HashSet<MayhemRaider> Pilots;public HashSet<MayhemHitTarget> Targets;
        }
        public static float Radius(WeaponKind weapon)=>weapon==WeaponKind.Rail?.24f:weapon==WeaponKind.Scatter?.19f:weapon==WeaponKind.Paint?.35f:BoltRadius;
        public static float Reach(WeaponKind weapon)=>weapon==WeaponKind.Paint?24:Range;
        /// <summary>Distance from a point to the shot ray (clamped to the ray's reach); along is how far down the ray the closest point lies.</summary>
        public static float RayDistance(Vector3 start,Vector3 direction,float reach,Vector3 point,out float along)
        {along=Mathf.Clamp(Vector3.Dot(point-start,direction),0,reach);return Vector3.Distance(start+direction*along,point);}
        public const float BodyRadius=.32f;
        /// <summary>Closest distance from the shot ray to a player body hanging below the given head position (the host hit volume spans about 1.3 m).</summary>
        public static float BodyDistance(Vector3 start,Vector3 direction,float reach,Vector3 head,out float along)
        {
            float best=float.MaxValue;along=0;
            for(int i=0;i<4;i++){float d=RayDistance(start,direction,reach,head+Vector3.down*(i*.43f),out float a);if(d<best){best=d;along=a;}}
            return best;
        }
        public static void Splash(PhysicsScene world,Vector3 point,WeaponKind weapon,ulong shooter,Vector3 start,HashSet<MayhemRaider> pilots,HashSet<MayhemHitTarget> targets)
        {
            var nearby=SplashNearby;int n=world.OverlapSphere(point,4f,nearby,~4,QueryTriggerInteraction.Ignore);
            for(int j=0;j<n;j++)
            {
                var ship=nearby[j].GetComponentInParent<MayhemRaider>();var victim=nearby[j].GetComponentInParent<MayhemHitTarget>();
                var centre=nearby[j].bounds.center;if(!MayhemGeometry.ClearSight(world,point,centre))continue;
                if(ship!=null&&pilots.Add(ship))ship.TakeHit(5,shooter);
                if(victim!=null&&targets.Add(victim))victim.Hit(shooter,weapon,start);
            }
        }
        // Shared buffers: Fire runs on the main thread only, so one hit array, comparer, touch sets and splash buffer
        // serve every pellet. Callers consume the returned ShotResult synchronously before the next shot.
        static readonly RaycastHit[] FireHits=new RaycastHit[512];
        static readonly Collider[] SplashNearby=new Collider[64];
        static readonly HashSet<MayhemSegment> FireSegments=new HashSet<MayhemSegment>();
        static readonly HashSet<MayhemRaider> FirePilots=new HashSet<MayhemRaider>();
        static readonly HashSet<MayhemHitTarget> FireTargets=new HashSet<MayhemHitTarget>();
        static readonly Comparer<RaycastHit> ByDistance=Comparer<RaycastHit>.Create((a,b)=>a.distance.CompareTo(b.distance));
        public static ShotResult Fire(Vector3 start, Vector3 forward, WeaponKind weapon, bool damage)
            => Fire(start,forward,weapon,damage,Physics.defaultPhysicsScene);
        public static ShotResult Fire(Vector3 start, Vector3 forward, WeaponKind weapon, bool damage, PhysicsScene world,ulong shooter=0)
        {
            if(MayhemRules.Throwable(weapon))return new ShotResult{Ends=new[]{start}};
            Physics.SyncTransforms();
            int pellets = weapon == WeaponKind.Scatter ? 11 : 1;
            float range=Reach(weapon);
            var result = new ShotResult { Ends = new Vector3[pellets] };
            var touched=FireSegments;var touchedPilots=FirePilots;var touchedTargets=FireTargets;
            touched.Clear();touchedPilots.Clear();touchedTargets.Clear();
            var hits=FireHits;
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
                int hitCount=world.SphereCast(start,Radius(weapon),direction,hits,range,~4,QueryTriggerInteraction.Ignore);
                Array.Sort(hits,0,hitCount,ByDistance);
                int penetrated = 0;
                for(int h=0;h<hitCount;h++)
                {
                    var hit=hits[h];if(hit.collider==null||hit.collider.GetComponentInParent<MayhemFencePanel>()!=null)continue;
                    result.Ends[i] = hit.distance > 0 ? hit.point : start;
                    var segment = hit.collider.GetComponentInParent<MayhemSegment>();
                    var pilot=hit.collider.GetComponentInParent<MayhemRaider>();
                    var target=hit.collider.GetComponentInParent<MayhemHitTarget>();
                    if(target!=null&&target.isPlayer&&target.actor==shooter)continue;
                    var practice=hit.collider.GetComponentInParent<MayhemPracticeTarget>();if(practice!=null){result.Hit=damage?practice.Hit(MayhemRules.Damage(weapon,true)):true;break;}
                    if (segment == null && pilot==null&&target==null) break; // Actual scenery still stops shots.
                    if (segment!=null && segment.Owner != null && touched.Add(segment))
                    {
                        if (!damage) result.Hit = true;
                        else if (segment.Owner.Hit(segment)) { result.Hit = true; result.Destroyed++; }
                    }
                    if(pilot!=null&&touchedPilots.Add(pilot))
                    {
                        if(!damage)result.Hit=true;
                        else if(pilot.TakeHit(MayhemRules.Damage(weapon,true),shooter)){result.Hit=true;if(pilot.Health==0)result.Destroyed++;}
                    }
                    if(target!=null&&(touchedTargets.Add(target)||(weapon==WeaponKind.Scatter&&damage&&target.CountsEachPellet)))
                    {if(!damage)result.Hit=true;else if(target.Hit(shooter,weapon,start)){result.Hit=true;}}
                    if(damage&&weapon==WeaponKind.Paint&&pilot!=null)pilot.Coat(shooter);
                    if(damage&&weapon==WeaponKind.Rocket&&result.Hit)Splash(world,result.Ends[i],weapon,shooter,start,touchedPilots,touchedTargets);
                    if (weapon != WeaponKind.Rail || ++penetrated >= 8) break;
                }
            }
            result.Segments=touched;result.Pilots=touchedPilots;result.Targets=touchedTargets;
            return result;
        }
    }
}
