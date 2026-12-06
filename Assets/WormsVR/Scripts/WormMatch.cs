using System;
using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    [Serializable]public sealed class WormMatchFrame
    {
        public int mission,mode,round=1,spawned,destroyed,winner=-1,difficulty,wave,waveSpawned,waveResolved,waveSize,goalCount;public int[] goals;public Vector3 ballVelocity;public bool teamDeathmatch,complete,failed,swapPending;
        public float clock,elapsed,truckProgress;public string result;
        public WormFeedbackEvent[] feedback;public WormFighter[] fighters;public WormPropFrame[] props;public Vector3[] route;public WormFlagEvent[] flagEvents;
    }
    public sealed partial class WormMatch
    {
        readonly WormGame game;readonly WormMissionWorld world;readonly WormRaiders aliens;
        public readonly Dictionary<ulong,WormFighter> Fighters=new Dictionary<ulong,WormFighter>();
        public readonly List<WormPropFrame> Props=new List<WormPropFrame>();
        readonly Dictionary<ulong,WormHitTarget> hitboxes=new Dictionary<ulong,WormHitTarget>();
        readonly Queue<float> guardReturns=new Queue<float>();readonly System.Random random;
        public WormMission Mission {get;private set;}public WormRoomMode Mode {get;private set;}
        public bool TeamDeathmatch {get;private set;}public int Round {get;private set;}=1;
        public bool Complete {get;private set;}public bool Failed {get;private set;}public bool SwapPending {get;private set;}
        public string Result {get;private set;}="";public int Winner {get;private set;}=-1;
        public int Spawned {get;private set;}public int Destroyed {get;private set;}
        public float Elapsed {get;private set;}public float TruckProgress {get;private set;}
        public bool Pvp=>Mode==WormRoomMode.PlayerVersusPlayer;
        public bool TeamMode=>Pvp&&(Mission!=WormMission.Invasion||TeamDeathmatch);
        public bool CanSimulate=>!Complete&&!Failed&&!SwapPending&&(Pvp?Fighters.Count>=2:AnyAlive());
        public int Goal=>Mission==WormMission.Zombies?WaveSize:Mission==WormMission.Football?3:Mission==WormMission.Invasion?(Pvp?10:20):Mission==WormMission.Sabotage?3:1;
        public int Remaining=>Complete?0:Mission==WormMission.Zombies?Mathf.Max(0,WaveSize-WaveResolved):Mission==WormMission.Football?Mathf.Max(0,3-Mathf.Max(Goals[0],Goals[1])):Mission==WormMission.Invasion?(Pvp?Mathf.Max(0,10-LeadingScore()):20-Destroyed):Mission==WormMission.Sabotage?LiveGenerators():Mission==WormMission.HiddenFlag?1:Mathf.CeilToInt((1-TruckProgress)*100);
        public int DefendingTeam=>(Round-1)%2;
        readonly List<WormFlagEvent> flagEvents=new List<WormFlagEvent>();int flagSerial;
        public IReadOnlyList<WormFlagEvent> FlagEvents=>flagEvents;
        public event Action<Vector3> Explosion;
        int nextId=1,truckSegment,ambush,pickupCopies,spawnSector;bool begun;float nextSpawn,truckDistance;bool truckStopped;
        readonly float[] roundProgress={0,0},roundTimes={0,0};
        readonly Dictionary<(bool,ulong,int),float> burns=new Dictionary<(bool,ulong,int),float>();
        readonly Dictionary<(bool,ulong,int),ulong> burnOwners=new Dictionary<(bool,ulong,int),ulong>();float nextBurn;
        public WormMatch(WormGame owner,WormMissionWorld stageWorld,WormRaiders enemies,WormMission mission,WormRoomMode mode,bool teamDeathmatch,int seed)
        {game=owner;world=stageWorld;aliens=enemies;Mission=mission;Mode=mode;TeamDeathmatch=teamDeathmatch;random=new System.Random(seed);}
        public WormFighter AddPlayer(ulong id)
        {
            if(Fighters.TryGetValue(id,out var fighter))return fighter;
            if(Fighters.Count>=WormSessionSettings.MaxPlayers)throw new InvalidOperationException("Room is full (eight players).");
            int a=0,b=0;foreach(var p in Fighters.Values)if(p.team==0)a++;else b++;
            int free=0;while(Pvp&&!TeamMode&&new List<WormFighter>(Fighters.Values).Exists(p=>p.team==free))free++;
            int team=TeamMode?(a<=b?0:1):Pvp?free:0;
            fighter=new WormFighter{id=id,team=team,spawn=SpawnFor(team),spawnVersion=1,nextShield=Time.unscaledTime+20,invulnerableUntil=Time.unscaledTime+2};fighter.position=fighter.spawn+Vector3.up*1.2f;Fighters[id]=fighter;
            var go=new GameObject("Player hit volume "+id);go.transform.SetParent(game.transform,false);var target=go.AddComponent<WormHitTarget>();target.game=game;target.isPlayer=true;target.actor=id;target.team=team;
            var capsule=go.AddComponent<CapsuleCollider>();capsule.height=1.5f;capsule.radius=.30f;capsule.center=Vector3.down*.12f;hitboxes[id]=target;
            if(begun)
            {
                int desired=WormRules.PickupCopies(world.CourseArea,Fighters.Count);
                if(Mission!=WormMission.Football)for(int copy=pickupCopies;copy<desired;copy++)for(int weapon=1;weapon<6;weapon++)AddPickup((WeaponKind)weapon);
                pickupCopies=Mathf.Max(pickupCopies,desired);
            }
            return fighter;
        }
        public void RemovePlayer(ulong id)
        {
            if(Fighters.TryGetValue(id,out var player)){ReleaseFlags(player);for(int w=1;w<6;w++)if(player.Owns(w))AddPickup((WeaponKind)w);}Fighters.Remove(id);
            if(hitboxes.TryGetValue(id,out var box)){WormSwarm.DestroyOwned(box.gameObject);hitboxes.Remove(id);}
        }
        public void MovePlayer(ulong id,Vector3 position,int version){if(!Fighters.ContainsKey(id)&&Fighters.Count>=WormSessionSettings.MaxPlayers)return;var p=AddPlayer(id);if(p.Alive&&version==p.spawnVersion)p.position=position;}
        Vector3 SpawnFor(int team,ulong id=ulong.MaxValue)=>Mission==WormMission.Zombies&&world.HasDefenceFence?(Pvp?new Vector3(team==0?-28:28,.65f,20)+world.FenceCenter:world.BaseA):Mission==WormMission.Zombies?world.DefenceCenter+Vector3.back*18+Vector3.up*.65f+(Pvp?Vector3.right*(team==0?-26:26):Vector3.zero):Mission==WormMission.Football?FootballSpawn(team,id):Mission==WormMission.Convoy&&(!Pvp||team==DefendingTeam)&&world.Route.Count>0?world.Route[0]+Vector3.up*6:TeamMode?(Mission==WormMission.Convoy?(team==DefendingTeam?world.BaseA:world.BaseB):(team==0?world.BaseA:world.BaseB)):Pvp?(world.SpawnPoints.Count>0?world.SpawnPoints[team%world.SpawnPoints.Count]:(team%2==0?world.BaseA:world.BaseB)):world.BaseA;
        public bool AnyAlive(){foreach(var f in Fighters.Values)if(f.Alive)return true;return false;}
        public bool Friendly(ulong a,ulong b)=>!Pvp||TeamMode&&Fighters.TryGetValue(a,out var x)&&Fighters.TryGetValue(b,out var y)&&x.team==y.team;
        public bool AuthorizeShot(ulong id,WeaponKind gun,float now)=>Fighters.TryGetValue(id,out var p)&&CanSimulate&&p.Consume(gun,now);
        public void Begin()
        {
            ClearFeedback();begun=false;aliens.Clear();Props.Clear();flagEvents.Clear();flagSerial=0;guardReturns.Clear();burns.Clear();burnOwners.Clear();nextId=1;Spawned=Destroyed=0;Elapsed=TruckProgress=truckDistance=0;truckSegment=ambush=spawnSector=0;truckStopped=false;nextSpawn=0;
            foreach(var p in Fighters.Values){p.shield=10;p.life=5;p.spawn=SpawnFor(p.team,p.id);p.position=p.spawn+Vector3.up*1.2f;p.spawnVersion++;p.nextShield=Time.unscaledTime+20;p.invulnerableUntil=Time.unscaledTime+3;}
            pickupCopies=WormRules.PickupCopies(world.CourseArea,Fighters.Count);
            if(Mission!=WormMission.Football)foreach(var kind in new[]{WeaponKind.Scatter,WeaponKind.Rail,WeaponKind.Sniper,WeaponKind.Paint,WeaponKind.Rocket})for(int count=0;count<pickupCopies;count++)AddPickup(kind);
            if(Mission!=WormMission.Football)for(int i=0;i<3;i++)AddProp(WormPropKind.Medicine,HiddenSpot(false));
            if(Mission==WormMission.HiddenFlag)
            {
                if(Pvp){AddFlag(0);AddFlag(1);}else{AddProp(WormPropKind.Flag,world.BaseA+Vector3.up*.85f,-1,0);AddFlag(1);}
                AddProp(WormPropKind.Base,world.BaseA,-1,0);AddProp(WormPropKind.Base,Pvp?world.BaseB:Props.Find(p=>p.kind==(int)WormPropKind.Flag&&p.team==1).home,-1,1);
            }
            else if(Mission==WormMission.Sabotage)
            {
                int teams=Pvp?2:1;for(int t=0;t<teams;t++)for(int i=0;i<3;i++)AddProp(WormPropKind.Generator,HiddenSpot(false),-1,Pvp?t:-1);
            }
            else if(Mission==WormMission.Convoy)
            {
                var truck=AddProp(WormPropKind.Truck,world.Route[0],-1,Pvp?DefendingTeam:-1);truck.health=100;truck.rotation=Quaternion.LookRotation(world.Route[1]-world.Route[0]);
            }
            BeginSpecial();begun=true;
        }
        Vector3 HiddenSpot(bool outer,int team=-1)
        {
            var spots=outer?world.OuterSpots:world.HidingSpots;if(spots.Count==0)throw new InvalidOperationException("No validated concealed hiding spots on this course.");
            Vector3 best=spots[random.Next(spots.Count)];float highest=float.MinValue;
            int offset=random.Next(spots.Count);
            for(int attempt=0;attempt<spots.Count;attempt++)
            {
                var point=spots[(attempt+offset)%spots.Count];float score=(float)random.NextDouble()*5;
                if(team>=0)score-=Vector3.Distance(point,team==0?world.BaseA:world.BaseB)*.2f;
                else
                {
                    float nearest=Mathf.Min(Vector3.Distance(point,world.BaseA),Vector3.Distance(point,world.BaseB));
                    score-=nearest*.015f+Mathf.Max(0,point.y-world.BaseA.y-3)*.07f;
                }
                foreach(var prop in Props)if(prop.active&&Vector3.Distance(prop.position,point)<4)score-=100;
                if(score>highest){highest=score;best=point;}
            }
            return best;
        }
        WormPropFrame AddProp(WormPropKind kind,Vector3 position,int gun=-1,int team=-1)
        {var p=new WormPropFrame{id=nextId++,kind=(int)kind,position=position,home=position,weapon=gun,team=team};Props.Add(p);return p;}
        void AddPickup(WeaponKind kind)
        {
            var old=Props.Find(p=>p.kind==(int)WormPropKind.Weapon&&p.weapon==(int)kind&&!p.active);
            var point=HiddenSpot(false);
            if(old==null){if(Props.FindAll(p=>p.kind==(int)WormPropKind.Weapon&&p.weapon==(int)kind).Count<18)AddProp(WormPropKind.Weapon,point,(int)kind);return;}
            if(Vector3.Distance(old.position,point)<8)foreach(var other in world.HidingSpots)if(Vector3.Distance(old.position,other)>=8){point=other;break;}
            old.position=old.home=point;old.active=true;old.availableAfter=0;
        }
        void AddFlag(int team){AddProp(WormPropKind.Flag,HiddenSpot(true,team),-1,team);}
        public void TickFighters(float now)
        {
            foreach(var fighter in Fighters.Values)
            {
                bool wasAlive=fighter.Alive;fighter.Tick(now);if(!wasAlive&&fighter.Alive)Cue(WormFeedbackKind.Respawn,fighter.position,subject:fighter.id);if(hitboxes.TryGetValue(fighter.id,out var target)){target.gameObject.SetActive(fighter.Alive);target.transform.position=fighter.position;}
            }
        }
        public void Tick(float dt,float now)
        {
            TickFighters(now);
            if(!Pvp&&Fighters.Count>1&&!AnyAlive()){Fail("Everyone was knocked out. Replay the mission to try again.");return;}
            if(!CanSimulate)return;Elapsed+=dt;
            TickPickups();TickFlags();TickBurns(now);
            if(Mission==WormMission.Football){TickFootball(dt);return;}
            if(Mission==WormMission.Zombies){TickZombies(dt);return;}
            if(!Pvp)TickAliens();
            if(Mission==WormMission.Invasion)
            {if(Pvp){foreach(var fighter in Fighters.Values)if((TeamMode?TeamScore(fighter.team):fighter.kills)>=10){Win(TeamMode?fighter.team:(int)fighter.id,"10 kills reached!");break;}}else if(Destroyed>=20&&aliens.Count==0)Win(-1,"All 20 spaceships destroyed!");}
            if(Mission==WormMission.Sabotage)
            {if(Pvp){for(int team=0;team<2;team++)if(CountGenerators(team)==0)Win(1-team,"All enemy generators destroyed!");}else if(CountGenerators(-1)==0)Win(-1,"All three generators destroyed!");}
            if(Mission==WormMission.Convoy)TickTruck(dt);
        }
        void TickPickups()
        {
            foreach(var prop in Props)
            {
                if(!prop.active&&prop.kind==(int)WormPropKind.Weapon&&prop.availableAfter>0&&Elapsed>=prop.availableAfter)
                {
                    var previous=prop.position;var point=HiddenSpot(false);
                    if(Vector3.Distance(previous,point)<6)foreach(var other in world.HidingSpots)if(Vector3.Distance(previous,other)>=6){point=other;break;}
                    prop.position=prop.home=point;prop.active=true;prop.availableAfter=0;
                }
                if(!prop.active||(WormPropKind)prop.kind!=WormPropKind.Weapon&&(WormPropKind)prop.kind!=WormPropKind.Medicine)continue;
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||Vector3.Distance(f.position,prop.position)>1.65f||!WormGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),f.position,prop.position))continue;
                    if((WormPropKind)prop.kind==WormPropKind.Weapon){if(f.Owns(prop.weapon)&&f.ammo[prop.weapon]!=0)continue;f.Give((WeaponKind)prop.weapon);Cue(WormFeedbackKind.Pickup,prop.position,f.id);}else{if(f.life==5)continue;f.life=5;Cue(WormFeedbackKind.Pickup,prop.position,f.id,amount:-1);}
                    prop.active=false;if(prop.kind==(int)WormPropKind.Weapon)prop.availableAfter=Elapsed+WormRules.WeaponRespawnSeconds;break;
                }
            }
        }
        void TickFlags()
        {
            if(Mission!=WormMission.HiddenFlag)return;
            TickCoopFlags();
            foreach(var flag in Props)
            {
                if((WormPropKind)flag.kind!=WormPropKind.Flag)continue;
                if(flag.carrier!=ulong.MaxValue&&Fighters.TryGetValue(flag.carrier,out var carrier))
                {
                    flag.position=carrier.position+Vector3.up*.6f;
                    var home=carrier.team==0||!Pvp?world.BaseA:world.BaseB;
                    bool ownHome=true;foreach(var own in Props)if((WormPropKind)own.kind==WormPropKind.Flag&&own.team==carrier.team)ownHome=own.carrier==ulong.MaxValue&&own.alienCarrier<0&&Vector3.Distance(own.position,own.home)<.1f;
                    if(carrier.Alive&&ownHome&&Vector3.Distance(carrier.position,home+Vector3.up*1.1f)<3)
                    {RecordFlag(flag,carrier,WormFlagAction.Captured);Win(Pvp?carrier.team:-1,"Flag returned to base!");}continue;
                }
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||Vector3.Distance(f.position,flag.position)>1.8f||!WormGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),f.position,flag.position))continue;
                    if(flag.alienCarrier>=0)continue;
                    if(f.team==flag.team){if(Vector3.Distance(flag.position,flag.home)>.1f){flag.position=flag.home;RecordFlag(flag,f,WormFlagAction.Returned);}continue;}
                    if(flag.alienCarrier>=0)continue;
                    bool already=false;foreach(var other in Props)if(other.carrier==f.id)already=true;
                    if(!already){flag.carrier=f.id;RecordFlag(flag,f,WormFlagAction.Taken);break;}
                }
            }
        }
        void TickAliens()
        {
            if(Mission==WormMission.HiddenFlag)while(guardReturns.Count>0&&guardReturns.Peek()<=Elapsed&&aliens.Count<10)
            {if(!SpawnAlien(FlagHome()))break;guardReturns.Dequeue();}
            if(Elapsed<nextSpawn)return;nextSpawn=Elapsed+2.5f/EnemySpeed;
            if(Mission==WormMission.Invasion){if(Spawned<20&&aliens.Count<6){if(SpawnAlien(InvasionCenter()))Spawned++;}}
            else if(Mission==WormMission.HiddenFlag)
            {
                while(Spawned<10){if(!SpawnAlien(FlagHome()))break;Spawned++;}
            }
            else if(Mission==WormMission.Sabotage){var generators=Props.FindAll(p=>p.kind==(int)WormPropKind.Generator);while(Spawned<8&&aliens.Count<8){if(!SpawnAlien(generators[Spawned%generators.Count].position))break;Spawned++;}}
            else if(Mission==WormMission.Convoy&&Spawned<3){if(SpawnAlien(Truck().position)){Spawned++;}}
        }
        Vector3 InvasionCenter(){var alive=new List<WormFighter>();foreach(var fighter in Fighters.Values)if(fighter.Alive)alive.Add(fighter);return alive.Count>0?alive[random.Next(alive.Count)].position:world.BaseA;}
        Vector3 FlagHome(){foreach(var p in Props)if((WormPropKind)p.kind==WormPropKind.Flag&&p.team==1)return p.home;return world.BaseA;}
        bool SpawnAlien(Vector3 center)
        {
            for(int attempt=0;attempt<20;attempt++)
            {
                Vector3 point;
                if(Mission!=WormMission.Convoy)point=world.PerimeterPoint(spawnSector+attempt,(float)random.NextDouble(),center.y+12);
                else
                {
                    float angle=(float)random.NextDouble()*Mathf.PI*2;
                    point=center+new Vector3(Mathf.Sin(angle)*(22+attempt%4*5),12+attempt%5*3,Mathf.Cos(angle)*(22+attempt%4*5));
                }
                if(!WormGeometry.Empty(game.gameObject.scene.GetPhysicsScene(),point,1.8f))continue;
                if(aliens.TrySpawn(point,center)!=null){spawnSector++;return true;}
            }
            return false;
        }
        public void AlienKilled(WormRaider alien)
        {
            DropAlienFlag(alien);Destroyed++;Cue(WormFeedbackKind.Destroyed,alien.transform.position,alien.LastDamager);Explosion?.Invoke(alien.transform.position);
            if(Mission==WormMission.HiddenFlag)guardReturns.Enqueue(Elapsed+20);
        }
        readonly List<Vector3> combatTargets=new List<Vector3>(9);
        public List<Vector3> Targets()
        {
            var result=combatTargets;result.Clear();foreach(var fighter in Fighters.Values)if(fighter.Alive)result.Add(fighter.position);
            if(Mission==WormMission.Convoy){var truck=Truck();if(truck!=null&&truck.health>0)result.Add(truck.position+Vector3.up*2);}
            return result;
        }
        public void EnemyHit(Vector3 point,int units)
        {
            foreach(var fighter in Fighters.Values)if(fighter.Alive&&Vector3.Distance(fighter.position,point)<.8f){DamagePlayer(fighter.id,ulong.MaxValue,1);return;}
            if(Mission==WormMission.Convoy){var truck=Truck();if(truck!=null)truck.health=Mathf.Max(0,truck.health-1);}
        }
        public bool Hit(WormHitTarget target,ulong shooter,WeaponKind weapon)
        {
            if(!CanSimulate||!Fighters.TryGetValue(shooter,out var attacker)||!attacker.Alive)return false;
            if(target.isPlayer)
            {
                if(!Pvp||target.actor==shooter||Friendly(shooter,target.actor))return false;
                bool hit=DamagePlayer(target.actor,shooter,WormRules.Damage(weapon,false));if(hit&&weapon==WeaponKind.Paint)Burn(true,target.actor,0,shooter);return hit;
            }
            var prop=Props.Find(p=>p.id==target.index);if(prop==null||!prop.active||prop.health<=0)return false;
            if(prop.kind==(int)WormPropKind.Zombie){prop.health=Mathf.Max(0,prop.health-WormRules.Damage(weapon,true));Cue(WormFeedbackKind.Hit,prop.position,shooter);if(prop.health==0)ZombieKilled(prop,shooter);return true;}
            if(prop.kind==(int)WormPropKind.Ball||Mission==WormMission.Football)return false;
            if(Pvp&&prop.team==attacker.team)return false;
            Cue(WormFeedbackKind.Hit,prop.position,shooter);prop.health=Mathf.Max(0,prop.health-WormRules.Damage(weapon,false));if(weapon==WeaponKind.Paint)Burn(false,0,prop.id,shooter);
            if(prop.health==0){if((WormPropKind)prop.kind==WormPropKind.Generator){prop.active=false;Cue(WormFeedbackKind.Objective,prop.position,shooter);}Explosion?.Invoke(prop.position);}return true;
        }
        bool DamagePlayer(ulong victim,ulong attacker,int damage)
        {
            if(!Fighters.TryGetValue(victim,out var target))return false;int weapons=target.owned;
            if(!target.Hit(damage,Time.unscaledTime))return false;Cue(WormFeedbackKind.Hurt,target.position,attacker,victim);
            if(!target.Alive)
            {
                Cue(WormFeedbackKind.Down,target.position,attacker,victim);ReleaseFlags(target);for(int w=1;w<6;w++)if((weapons&(1<<w))!=0)AddPickup((WeaponKind)w);
                if(attacker!=ulong.MaxValue&&attacker!=victim&&Fighters.TryGetValue(attacker,out var killer))killer.kills++;
            }
            return true;
        }
        void ReleaseFlags(WormFighter fighter){foreach(var flag in Props)if(flag.carrier==fighter.id){flag.carrier=ulong.MaxValue;flag.position=fighter.position;RecordFlag(flag,fighter,WormFlagAction.Dropped);}}
        void RecordFlag(WormPropFrame flag,WormFighter actor,WormFlagAction action)
        {
            flagEvents.Add(new WormFlagEvent{serial=++flagSerial,flagTeam=flag.team,actorTeam=actor.team,actor=actor.id,action=(int)action,time=Time.unscaledTime});
            if(flagEvents.Count>16)flagEvents.RemoveAt(0);
        }
        void Burn(bool player,ulong actor,int prop,ulong owner){var key=(player,actor,prop);burns[key]=Time.unscaledTime+1.6f;burnOwners[key]=owner;}
        void TickBurns(float now)
        {
            if(now<nextBurn)return;nextBurn=now+.4f;
            foreach(var key in new List<(bool,ulong,int)>(burns.Keys))
            {
                if(now>=burns[key]){burns.Remove(key);burnOwners.Remove(key);continue;}
                if(key.Item1)DamagePlayer(key.Item2,burnOwners[key],1);
                else {var prop=Props.Find(p=>p.id==key.Item3);if(prop!=null&&prop.health>0){prop.health--;if(prop.health==0&&prop.kind==(int)WormPropKind.Generator)prop.active=false;}}
            }
        }
        WormPropFrame Truck()=>Props.Find(p=>(WormPropKind)p.kind==WormPropKind.Truck);
        void TickTruck(float dt)
        {
            var truck=Truck();if(truck==null||world.Route.Count<2)return;
            if(truck.health<=0){FinishConvoyRound(false);return;}
            if(!Pvp)
            {
                if(ambush<4&&TruckProgress>=(ambush+1)*.18f&&!truckStopped)
                {truckStopped=true;ambush++;Cue(WormFeedbackKind.Ambush,truck.position);for(int i=0;i<4;i++)SpawnAlien(truck.position);}
                if(truckStopped){if(aliens.Count==0)truckStopped=false;else return;}
            }
            else
            {
                bool escort=false,enemy=false;foreach(var f in Fighters.Values)if(f.Alive&&Vector3.Distance(f.position,truck.position)<22){if(f.team==DefendingTeam)escort=true;else enemy=true;}
                if(!escort||enemy)return;
            }
            float step=dt*4.5f;
            while(step>0&&truckSegment<world.Route.Count-1)
            {
                var goal=world.Route[truckSegment+1];var delta=goal-truck.position;float distance=delta.magnitude;
                if(distance<.03f){truckSegment++;continue;}
                float travel=Mathf.Min(step,distance);truck.position+=delta/distance*travel;truck.rotation=Quaternion.RotateTowards(truck.rotation,Quaternion.LookRotation(truckSegment>=world.BackingFrom?-delta:delta),dt*50);step-=travel;truckDistance+=travel;
            }
            float total=0;for(int i=1;i<world.Route.Count;i++)total+=Vector3.Distance(world.Route[i-1],world.Route[i]);TruckProgress=Mathf.Clamp01(truckDistance/Mathf.Max(1,total));
            if(truckSegment>=world.Route.Count-1)FinishConvoyRound(true);
        }
        void FinishConvoyRound(bool delivered)
        {
            if(!Pvp){if(delivered)Win(-1,"Convoy delivered safely!");else Fail("The convoy was destroyed.");return;}
            roundProgress[Round-1]=TruckProgress;roundTimes[Round-1]=Elapsed;
            if(Round==1){SwapPending=true;Result="ROUND 1 COMPLETE\n"+(delivered?"Truck delivered.":"Truck destroyed.")+"\nSwap sides for round 2.";return;}
            int winner=Mathf.Abs(roundProgress[0]-roundProgress[1])>.001f?(roundProgress[0]>roundProgress[1]?0:1):Mathf.Abs(roundTimes[0]-roundTimes[1])>.1f?(roundTimes[0]<roundTimes[1]?0:1):-1;
            Win(winner,winner<0?"Convoy match drawn.":"Team "+(winner+1)+" wins the convoy match!");
        }
        public void SwapRound(){Round=2;SwapPending=false;foreach(var p in Fighters.Values){p.owned=1;p.equipped=0;p.ammo=new[]{-1,0,0,0,0,0};}Begin();}
        int TeamScore(int team){int score=0;foreach(var f in Fighters.Values)if(f.team==team)score+=f.kills;return score;}
        int LeadingScore(){int best=0;foreach(var f in Fighters.Values)best=Mathf.Max(best,TeamMode?TeamScore(f.team):f.kills);return best;}
        int CountGenerators(int team){int count=0;foreach(var p in Props)if(p.kind==(int)WormPropKind.Generator&&p.team==team&&p.health>0)count++;return count;}
        int LiveGenerators()=>Pvp?Mathf.Min(CountGenerators(0),CountGenerators(1)):CountGenerators(-1);
        void Win(int winner,string result){if(Complete||Failed)return;Winner=winner;Result=(Pvp&&winner>=0?(TeamMode?"TEAM "+(winner+1):"PLAYER "+(winner+1))+" WINS!\n":"")+result;Complete=true;Cue(WormFeedbackKind.Finish,Vector3.zero,amount:winner);}
        void Fail(string result){if(Complete||Failed)return;Failed=true;Result=result;Cue(WormFeedbackKind.Finish,Vector3.zero,amount:int.MinValue);}
        public WormMatchFrame Capture(float now)=>new WormMatchFrame{mission=(int)Mission,mode=(int)Mode,teamDeathmatch=TeamDeathmatch,round=Round,spawned=Spawned,destroyed=Destroyed,winner=Winner,difficulty=(int)Difficulty,wave=Wave,waveSize=WaveSize,goalCount=Goal,waveSpawned=WaveSpawned,waveResolved=WaveResolved,goals=(int[])Goals.Clone(),ballVelocity=BallVelocity,complete=Complete,failed=Failed,swapPending=SwapPending,clock=now,elapsed=Elapsed,truckProgress=TruckProgress,result=Result,feedback=Feedback,fighters=new List<WormFighter>(Fighters.Values).ToArray(),props=Props.ToArray(),flagEvents=flagEvents.ToArray(),route=Mission==WormMission.Convoy?world.Route.ToArray():null};
        /// <summary>Snapshot for clients: only feedback/flag events newer than the last broadcast (snapshots are reliable,
        /// so every client already has the older ones), and the static convoy route only when asked for.</summary>
        public WormMatchFrame CaptureNetwork(float now,int feedbackAfter,int flagAfter,bool includeRoute)
        {
            var frame=Capture(now);
            frame.feedback=feedback.FindAll(e=>e.serial>feedbackAfter).ToArray();
            frame.flagEvents=flagEvents.FindAll(e=>e.serial>flagAfter).ToArray();
            if(!includeRoute)frame.route=null;
            return frame;
        }
        public int LastFeedbackSerial=>feedbackSerial;
        public int LastFlagSerial=>flagSerial;
        public void Dispose(){foreach(var box in hitboxes.Values)if(box!=null)WormSwarm.DestroyOwned(box.gameObject);hitboxes.Clear();}
    }
}
