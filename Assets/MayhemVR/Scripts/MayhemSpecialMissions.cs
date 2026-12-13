using System;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    public sealed partial class MayhemMatch
    {
        public int Wave {get;private set;}
        public int WaveSpawned {get;private set;}public int WaveSize {get;private set;}=20;
        public int WaveResolved {get;private set;}
        public readonly int[] Goals={0,0};
        public Vector3 BallVelocity {get;private set;}
        float nextZombie,waveStarts,ballResetUntil,aiPaddleUntil,nextBounceCue,nextPaddleContact;int lastZombieRoute=-1;readonly Dictionary<int,float> zombieSpeeds=new Dictionary<int,float>();
        readonly Dictionary<int,List<Vector3>> zombiePaths=new Dictionary<int,List<Vector3>>();
        readonly Dictionary<int,int> zombieSteps=new Dictionary<int,int>();
        readonly Dictionary<(ulong,int),Vector3> previousPaddles=new Dictionary<(ulong,int),Vector3>();
        readonly Dictionary<(ulong,int),float> paddleTimes=new Dictionary<(ulong,int),float>(),paddleReady=new Dictionary<(ulong,int),float>();
        readonly RaycastHit[] ballHits=new RaycastHit[64];
        public MayhemDifficulty Difficulty {get;private set;}=MayhemDifficulty.Normal;
        public float EnemySpeed=>Difficulty==MayhemDifficulty.Easy?.75f:Difficulty==MayhemDifficulty.Hard?1.25f:1;
        public float EnemyFireInterval=>Difficulty==MayhemDifficulty.Easy?1.45f:Difficulty==MayhemDifficulty.Hard?.75f:1;
        public void SetDifficulty(MayhemDifficulty value){Difficulty=value;}
        void BeginSpecial()
        {
            Wave=WaveSpawned=WaveResolved=0;nextZombie=waveStarts=0;Goals[0]=Goals[1]=0;BallVelocity=Vector3.zero;ballResetUntil=0;
            zombiePaths.Clear();zombieRouteCache.Clear();ballProp=null;zombieSteps.Clear();previousPaddles.Clear();paddleTimes.Clear();paddleReady.Clear();
            if(Mission==MayhemMission.Football)
            {
                AddProp(MayhemPropKind.Ball,world.FootballCenter+Vector3.up*(MayhemBeachBallPhysics.BallRadius+1f));
                for(int team=0;team<2;team++){var goal=AddProp(MayhemPropKind.Goal,world.FootballCenter+world.FootballRotation*(Vector3.forward*(team==0?-world.FootballHalfSize.y:world.FootballHalfSize.y)),-1,team);goal.rotation=world.FootballRotation;}
                ResetBall();
            }
            if(Mission==MayhemMission.Zombies)
            {
                for(int team=0;team<(Pvp?2:1);team++)
                {
                    var center=world.DefenceCenter+(Pvp?Vector3.right*(team==0?-26:26):Vector3.zero);
                    var building=AddProp(MayhemPropKind.DefenceBuilding,center,-1,Pvp?team:-1);building.health=100;
                    if(!world.HasDefenceFence)AddProp(MayhemPropKind.DefenceRing,center,-1,Pvp?team:-1).radius=world.DefenceRadius;
                }
                Wave=1;WaveSize=MayhemRules.ZombiesForPlayers(Fighters.Count);Cue(MayhemFeedbackKind.Wave,world.DefenceCenter,amount:Wave);waveStarts=Elapsed+8;nextZombie=waveStarts;
            }
        }
        Vector3 FootballSpawn(int team,ulong id=ulong.MaxValue)
        {
            int index=0;foreach(var fighter in Fighters.Values)if(fighter.team==team&&fighter.id<id)index++;
            if(world.FootballSpawns.Count>=8)
            {
                var point=world.FootballSpawns[(Pvp&&team==1?4:0)+index%4];
                if(Pvp&&world.HasPvpSpawns){int side=team==1?1:0;var original=world.FootballSpawns[side*4];float defaultYaw=world.FootballRotation.eulerAngles.y+(side==1?180:0);point=(side==0?world.BaseA:world.BaseB)+Quaternion.Euler(0,(side==0?world.SpawnYawA:world.SpawnYawB)-defaultYaw,0)*(point-original);}
                if(!Pvp&&index>=4)point+=world.FootballRotation*(Vector3.back*6);return point;
            }
            if(Pvp&&world.HasPvpSpawns)return world.PvpPosition(team==1?1:0,index%4);
            return world.FootballCenter+world.FootballRotation*new Vector3((index%4-1.5f)*4,1.3f,team==1?world.FootballHalfSize.y*.62f:-world.FootballHalfSize.y*.62f);
        }
        MayhemPropFrame ballProp;
        MayhemPropFrame Ball(){if(ballProp==null||ballProp.kind!=(int)MayhemPropKind.Ball){ballProp=null;foreach(var p in Props)if(p.kind==(int)MayhemPropKind.Ball){ballProp=p;break;}}return ballProp;}
        public void Paddle(ulong player,int hand,Vector3 position,Vector3 forward,float now,bool press=false)
            =>Paddle(player,hand,position,Quaternion.LookRotation(forward),now,press);
        public void Paddle(ulong player,int hand,Vector3 position,Quaternion rotation,float now,bool press=false)
        {
            Vector3 forward=rotation*Vector3.forward;
            if(Mission!=MayhemMission.Football||!CanSimulate||!Fighters.TryGetValue(player,out var fighter)||!fighter.Alive||hand<0||hand>1||Vector3.Distance(fighter.position,position)>3)return;
            var key=(player,hand);var ball=Ball();if(ball==null||Elapsed<ballResetUntil)return;
            var end=position+rotation*MayhemBeachBallPhysics.PaddleHead;float elapsed=paddleTimes.TryGetValue(key,out var before)?now-before:0;
            var velocity=previousPaddles.TryGetValue(key,out var start)&&elapsed>.0001f&&elapsed<.3f?(end-start)/elapsed:Vector3.zero;
            previousPaddles[key]=end;paddleTimes[key]=now;
            if(Elapsed<nextPaddleContact)return;
            if(paddleReady.TryGetValue(key,out float ready)&&now<ready)return;
            if(press)velocity=forward.normalized*12;
            // Sweep the actual visible bat head, including rotation, between samples.
            var movement=elapsed>0&&elapsed<.3f?end-start:Vector3.zero;
            if(press)movement=Vector3.zero;
            float fraction=movement.sqrMagnitude>.000001f?Mathf.Clamp01(Vector3.Dot(ball.position-(end-movement),movement)/movement.sqrMagnitude):1;
            var closest=end-movement+movement*fraction;
            // The paddle is a bat, not a point: the shaft between the controller and the tip can touch too.
            var shaft=ClosestOnSegment(position,end,ball.position);
            if((ball.position-shaft).sqrMagnitude<(ball.position-closest).sqrMagnitude)closest=shaft;
            var relative=ball.position-closest;
            if(relative.magnitude>MayhemBeachBallPhysics.BallRadius+MayhemBeachBallPhysics.PaddleRadius+.05f||!MayhemGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),position,ball.position))return;
            var normal=relative.sqrMagnitude>.0001f?relative.normalized:velocity.sqrMagnitude>.001f?velocity.normalized:rotation*Vector3.right;
            // A real swing brushes the ball on its way past: accept a fast paddle even when its motion is
            // mostly sideways. Only a slow paddle moving away from the ball is ignored.
            if(Vector3.Dot(velocity-BallVelocity,normal)<.1f&&velocity.magnitude<2.5f)return;
            // The striking surface is the paddle's flat face; where on that face you connect steers the ball.
            var faceNormal=rotation*Vector3.right;
            if(Vector3.Dot(faceNormal,ball.position-end)<0f)faceNormal=-faceNormal;
            var offset=ball.position-end;
            var planeFwd=rotation*Vector3.forward;var planeUp=rotation*Vector3.up;
            float side=Mathf.Clamp(Vector3.Dot(offset,planeFwd)/MayhemBeachBallPhysics.BallRadius,-1f,1f);
            float vertical=Mathf.Clamp(Vector3.Dot(offset,planeUp)/MayhemBeachBallPhysics.BallRadius,-1f,1f);
            var aim=(faceNormal+planeFwd*side*.45f+planeUp*vertical*.3f).normalized;
            BallVelocity=MayhemBeachBallPhysics.Strike(BallVelocity,velocity,aim);
            nextPaddleContact=Elapsed+.1f;Cue(MayhemFeedbackKind.Paddle,ball.position,player,hand:hand);ball.position+=normal*.1f;paddleReady[key]=now+.22f;
        }
        static Vector3 ClosestOnSegment(Vector3 a,Vector3 b,Vector3 point)
        {
            var ab=b-a;float length=ab.sqrMagnitude;if(length<.000001f)return a;
            return a+ab*Mathf.Clamp01(Vector3.Dot(point-a,ab)/length);
        }
        void ResetBall()
        {
            var ball=Ball();if(ball==null)return;ball.position=world.FootballCenter+Vector3.up*(MayhemBeachBallPhysics.BallRadius+1f);BallVelocity=Vector3.zero;ballResetUntil=Elapsed+2;
            foreach(var fighter in Fighters.Values){fighter.spawn=FootballSpawn(fighter.team,fighter.id);fighter.position=fighter.spawn+Vector3.up*1.2f;fighter.spawnVersion++;}
        }
        void TickFootball(float dt)
        {
            var ball=Ball();if(ball==null||Elapsed<ballResetUntil)return;
            if(!Pvp)
            {
                var local=Quaternion.Inverse(world.FootballRotation)*(ball.position-world.FootballCenter);
                if(local.z>world.FootballHalfSize.y-5&&Mathf.Abs(local.x)<8&&local.y<7&&Elapsed>=aiPaddleUntil)
                {BallVelocity=world.FootballRotation*new Vector3(Mathf.Sin(Elapsed)*3,1.2f,-(7+EnemySpeed*2));aiPaddleUntil=Elapsed+1.5f;}
                // A gentle centre serve prevents a ball resting forever without human contact.
            }
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt/.016f),1,12);float step=dt/steps;
            for(int i=0;i<steps;i++)
            {
                BallVelocity+=Vector3.down*MayhemBeachBallPhysics.Gravity*step;BallVelocity*=Mathf.Exp(-.12f*step);
                var delta=BallVelocity*step;float distance=delta.magnitude;float nearest=distance;Vector3 normal=Vector3.zero;
                if(distance>.00001f)
                {
                    int count=game.gameObject.scene.GetPhysicsScene().SphereCast(ball.position,MayhemBeachBallPhysics.BallRadius,delta.normalized,ballHits,distance,~4,QueryTriggerInteraction.Ignore);
                    for(int h=0;h<count;h++)
                    {
                        if(ballHits[h].distance>=nearest)continue; // only the nearest blocker matters: skip the hierarchy lookups for the rest
                        var target=ballHits[h].collider.GetComponentInParent<MayhemHitTarget>();
                        if(target!=null||ballHits[h].collider.GetComponentInParent<MayhemRaider>()!=null)continue;
                        if(ballHits[h].distance<nearest){nearest=ballHits[h].distance;normal=ballHits[h].normal;}
                    }
                    ball.position+=delta.normalized*Mathf.Max(0,nearest-.01f);
                    if(normal.sqrMagnitude>.5f){if(Mathf.Abs(Vector3.Dot(BallVelocity,normal))>2.5f&&Elapsed>=nextBounceCue){Cue(MayhemFeedbackKind.Bounce,ball.position);nextBounceCue=Elapsed+.15f;}BallVelocity=Vector3.Reflect(BallVelocity,normal)*(normal.y>.65f?MayhemBeachBallPhysics.GroundBounce:MayhemBeachBallPhysics.WallBounce);ball.position+=normal*.025f;}
                }
                var p=Quaternion.Inverse(world.FootballRotation)*(ball.position-world.FootballCenter);
                var v=Quaternion.Inverse(world.FootballRotation)*BallVelocity;
                if(p.y<=MayhemBeachBallPhysics.BallRadius+.04f)
                {
                    p.y=MayhemBeachBallPhysics.BallRadius+.01f;if(v.y<-1.2f)v.y=-v.y*MayhemBeachBallPhysics.GroundBounce;else if(Mathf.Abs(v.y)<1.2f)v.y=0;
                    var horizontal=Vector3.MoveTowards(new Vector3(v.x,0,v.z),Vector3.zero,MayhemBeachBallPhysics.RollingDeceleration*step);v.x=horizontal.x;v.z=horizontal.z;
                }
                if(Mathf.Abs(p.z)>world.FootballHalfSize.y+1&&Mathf.Abs(p.x)<world.FootballGoalHalfWidth&&p.y<world.FootballGoalHeight)
                {
                    int scoring=p.z>0?0:1;Goals[scoring]++;Cue(MayhemFeedbackKind.Goal,ball.position,amount:scoring);
                    if(Goals[scoring]>=MayhemSessionSettings.FootballGoals){if(!Pvp&&scoring==1)Fail("The beach-ball robots won. Try again!");else Win(Pvp?scoring:-1,"GOAL! Final score "+Goals[0]+" - "+Goals[1]);return;}
                    ResetBall();return;
                }
                if(Mathf.Abs(p.x)>world.FootballHalfSize.x-1){p.x=Mathf.Sign(p.x)*(world.FootballHalfSize.x-1);v.x=-Mathf.Sign(p.x)*Mathf.Abs(v.x)*MayhemBeachBallPhysics.WallBounce;}
                if(Mathf.Abs(p.z)>world.FootballHalfSize.y+1){p.z=Mathf.Sign(p.z)*(world.FootballHalfSize.y+1);v.z=-Mathf.Sign(p.z)*Mathf.Abs(v.z)*MayhemBeachBallPhysics.WallBounce;}
                if(p.y>12){p.y=12;v.y=-Mathf.Abs(v.y)*.2f;}
                ball.position=world.FootballCenter+world.FootballRotation*p;BallVelocity=world.FootballRotation*v;
                if(BallVelocity.sqrMagnitude>.01f)ball.rotation=Quaternion.AngleAxis(BallVelocity.magnitude*step*40,Vector3.Cross(Vector3.up,BallVelocity).normalized)*ball.rotation;
            }
            // The ball is drawn without a collider, so players used to walk clean through it. Bump it out of
            // any body that overlaps it, so touching it always does something.
            foreach(var fighter in Fighters.Values)
            {
                if(!fighter.Alive)continue;
                var body=fighter.position+Vector3.up*.25f;var away=ball.position-body;
                float reach=MayhemBeachBallPhysics.BallRadius+.45f;
                if(away.sqrMagnitude>reach*reach||away.sqrMagnitude<.0001f)continue;
                var push=away.normalized;push.y=Mathf.Max(push.y,0f);
                push=push.sqrMagnitude<.0001f?Vector3.up:push.normalized;
                if(Vector3.Dot(BallVelocity,push)<3f){BallVelocity+=push*4f;ball.position+=push*.05f;}
            }
        }
        void TickZombies(float dt)
        {
            foreach(var building in Props)if(building.kind==(int)MayhemPropKind.DefenceBuilding&&building.health<=0){if(Pvp)Win(1-building.team,"The enemy building fell!");else Fail("The building fell. Try again!");return;}
            if(WaveSpawned<WaveSize&&Elapsed>=nextZombie&&world.ZombieRoutes.Count>0)
            {
                int routeIndex=random.Next(world.ZombieRoutes.Count);if(world.ZombieRoutes.Count>1&&routeIndex==lastZombieRoute)routeIndex=(routeIndex+1+random.Next(world.ZombieRoutes.Count-1))%world.ZombieRoutes.Count;lastZombieRoute=routeIndex;
                var route=world.ZombieRoutes[routeIndex];
                int team=Pvp?WaveSpawned%2:-1;var building=DefenceBuilding(team);
                var path=route;
                // PvP without a fence: one A* search per route and team, cached for the rest of the match (not per zombie).
                if(Pvp&&!world.HasDefenceFence&&building!=null)
                {
                    var key=(routeIndex,team);
                    if(!zombieRouteCache.TryGetValue(key,out path)){path=MayhemGroundPaths.Find(game.gameObject.scene.GetPhysicsScene(),world.CourseBounds,route[0],building.position,world.DefenceRadius-1);zombieRouteCache[key]=path;}
                    if(path==null)
                    {
                        // This approach is blocked: try another route later; only fail when no route reaches this team's building.
                        bool any=false;for(int r=0;r<world.ZombieRoutes.Count;r++)if(!zombieRouteCache.TryGetValue((r,team),out var known)||known!=null){any=true;break;}
                        if(!any){Fail("A zombie approach route became blocked. Clear the roads or move the defence marker.");return;}
                        nextZombie=Elapsed+.2f;goto Walk;
                    }
                }
                if(path!=null)
                {
                    var zombie=Props.Find(p=>p.kind==(int)MayhemPropKind.Zombie&&!p.active);
                    if(zombie==null)zombie=AddProp(MayhemPropKind.Zombie,path[0],-1,team);
                    zombie.position=path[0];zombie.team=team;zombie.health=3;zombie.active=true;zombiePaths[zombie.id]=path;zombieSteps[zombie.id]=1;zombieSpeeds[zombie.id]=.8f+(float)random.NextDouble()*.45f;WaveSpawned++;Spawned++;
                }
                nextZombie=Elapsed+(.35f+(float)random.NextDouble()*1.25f)/EnemySpeed;
            }
            Walk:
            var buildingA=DefenceBuilding(Pvp?0:-1);var buildingB=Pvp?DefenceBuilding(1):buildingA;
            foreach(var zombie in Props)
            {
                if(zombie.kind!=(int)MayhemPropKind.Zombie||!zombie.active||!zombiePaths.TryGetValue(zombie.id,out var path))continue;
                int index=zombieSteps[zombie.id];var goal=path[Mathf.Min(index,path.Count-1)];var delta=goal-zombie.position;
                float step=dt*(2.5f+Wave*.22f)*EnemySpeed*(zombieSpeeds.TryGetValue(zombie.id,out float pace)?pace:1);
                zombie.position=Vector3.MoveTowards(zombie.position,goal,step);if(delta.sqrMagnitude>.01f)zombie.rotation=Quaternion.LookRotation(new Vector3(delta.x,0,delta.z));
                if(Vector3.Distance(zombie.position,goal)<.08f){if(index<path.Count-1)zombieSteps[zombie.id]=index+1;else ZombieBreach(zombie);}
                var building=zombie.team==1?buildingB:buildingA;
                if(zombie.active&&building!=null&&(world.HasDefenceFence?world.InsideDefenceFence(zombie.position):Vector2.Distance(new Vector2(zombie.position.x,zombie.position.z),new Vector2(building.position.x,building.position.z))<world.DefenceRadius))ZombieBreach(zombie);
            }
            if(WaveSpawned==WaveSize&&WaveResolved==WaveSize)
            {
                if(Wave>=5)
                {
                    if(!Pvp)Win(-1,"Building saved! All five waves defeated.");
                    else {var a=Props.Find(p=>p.kind==(int)MayhemPropKind.DefenceBuilding&&p.team==0);var b=Props.Find(p=>p.kind==(int)MayhemPropKind.DefenceBuilding&&p.team==1);Win(a.health==b.health?-1:a.health>b.health?0:1,"Five waves survived. Building health decides the winner.");}
                }
                else {Wave++;WaveSize=MayhemRules.ZombiesForPlayers(Fighters.Count);WaveSpawned=WaveResolved=0;Cue(MayhemFeedbackKind.Wave,world.DefenceCenter,amount:Wave);waveStarts=nextZombie=Elapsed+12;}
            }
        }
        readonly Dictionary<(int,int),List<Vector3>> zombieRouteCache=new Dictionary<(int,int),List<Vector3>>();
        MayhemPropFrame DefenceBuilding(int team){foreach(var p in Props)if(p.kind==(int)MayhemPropKind.DefenceBuilding&&p.team==team)return p;return null;}
        void ZombieBreach(MayhemPropFrame zombie)
        {
            if(!zombie.active)return;zombie.active=false;WaveResolved++;Cue(MayhemFeedbackKind.Breach,zombie.position);
            var building=Props.Find(p=>p.kind==(int)MayhemPropKind.DefenceBuilding&&p.team==zombie.team);if(building==null)return;
            building.health=Mathf.Max(0,building.health-10);if(building.health==0){if(Pvp)Win(1-building.team,"The enemy building fell!");else Fail("The building fell. Try again!");}
        }
        void ZombieKilled(MayhemPropFrame zombie,ulong shooter=ulong.MaxValue)
        {if(!zombie.active)return;zombie.active=false;WaveResolved++;Destroyed++;Cue(MayhemFeedbackKind.Destroyed,zombie.position,shooter);Explosion?.Invoke(zombie.position+Vector3.up);}
    }
}
