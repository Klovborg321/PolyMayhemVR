using System;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    [Serializable]public sealed class MayhemMatchFrame
    {
        public int mission,mode,round=1,spawned,destroyed,winner=-1,difficulty,wave,waveSpawned,waveResolved,waveSize,goalCount;public int[] goals;public Vector3 ballVelocity;public bool teamDeathmatch,complete,failed,swapPending;
        public float clock,elapsed,truckProgress;public string result;
        public MayhemRaceShot[] raceShots;public int raceLaps;public float raceLimit;public MayhemFeedbackEvent[] feedback;public MayhemFighter[] fighters;public MayhemPropFrame[] props;public Vector3[] route;public MayhemFlagEvent[] flagEvents;
    }
    public sealed partial class MayhemMatch
    {
        readonly MayhemGame game;readonly MayhemMissionWorld world;readonly MayhemRaiders aliens;
        public readonly Dictionary<ulong,MayhemFighter> Fighters=new Dictionary<ulong,MayhemFighter>();
        public readonly List<MayhemPropFrame> Props=new List<MayhemPropFrame>();
        readonly Dictionary<ulong,MayhemHitTarget> hitboxes=new Dictionary<ulong,MayhemHitTarget>();
        readonly Queue<float> guardReturns=new Queue<float>();readonly System.Random random;
        public MayhemMission Mission {get;private set;}public MayhemRoomMode Mode {get;private set;}
        public bool TeamDeathmatch {get;private set;}public int Round {get;private set;}=1;
        public bool Complete {get;private set;}public bool Failed {get;private set;}public bool SwapPending {get;private set;}
        public string Result {get;private set;}="";public string SeriesNote="";public int Winner {get;private set;}=-1;
        public int Spawned {get;private set;}public int Destroyed {get;private set;}
        public float Elapsed {get;private set;}public float TruckProgress {get;private set;}
        public bool ShieldFree=>Mission==MayhemMission.Deathmatch||Mission==MayhemMission.HiddenFlag;
        public int StartingLife=>ShieldFree?(Difficulty==MayhemDifficulty.Easy?3:Difficulty==MayhemDifficulty.Hard?1:2):5;
        void ConfigureVitals(MayhemFighter fighter){if(Race){ConfigureRaceVitals(fighter);return;}fighter.maxShield=ShieldFree?0:10;fighter.maxLife=StartingLife;fighter.shield=fighter.maxShield;fighter.life=fighter.maxLife;}
        public bool Pvp=>Mode==MayhemRoomMode.PlayerVersusPlayer;
        public bool TeamMode=>MayhemRules.TeamPlay(Mission,Pvp,TeamDeathmatch);
        public bool CanSimulate=>!Complete&&!Failed&&!SwapPending&&(Pvp?!NeedsMorePlayers:AnyAlive());
        public int Goal=>Mission==MayhemMission.Zombies?WaveSize:Mission==MayhemMission.Football?3:MayhemRules.Arena(Mission)?(Pvp?10:20):Mission==MayhemMission.Sabotage?3:1;
        public int Remaining=>Complete?0:Mission==MayhemMission.Zombies?Mathf.Max(0,WaveSize-WaveResolved):Mission==MayhemMission.Football?Mathf.Max(0,3-Mathf.Max(Goals[0],Goals[1])):MayhemRules.Arena(Mission)?(Pvp?Mathf.Max(0,10-LeadingScore()):20-Destroyed):Mission==MayhemMission.Sabotage?LiveGenerators():Mission==MayhemMission.HiddenFlag?1:Mathf.CeilToInt((1-TruckProgress)*100);
        public int DefendingTeam=>(Round-1)%2;
        readonly List<MayhemFlagEvent> flagEvents=new List<MayhemFlagEvent>();int flagSerial;
        public IReadOnlyList<MayhemFlagEvent> FlagEvents=>flagEvents;
        public event Action<Vector3> Explosion;
        int nextId=1,truckSegment,ambush,pickupCopies,spawnSector;bool begun;float nextSpawn,truckDistance;
        readonly float[] roundProgress={0,0},roundTimes={0,0};
        readonly Dictionary<(bool,ulong,int),float> burns=new Dictionary<(bool,ulong,int),float>();
        readonly Dictionary<(bool,ulong,int),ulong> burnOwners=new Dictionary<(bool,ulong,int),ulong>();float nextBurn;
        public MayhemMatch(MayhemGame owner,MayhemMissionWorld stageWorld,MayhemRaiders enemies,MayhemMission mission,MayhemRoomMode mode,bool teamDeathmatch,int seed)
        {game=owner;world=stageWorld;aliens=enemies;Mission=mission;Mode=mission==MayhemMission.Deathmatch||MayhemRules.IsRace(mission)?MayhemRoomMode.PlayerVersusPlayer:mode;TeamDeathmatch=teamDeathmatch;random=new System.Random(seed);}
        public MayhemFighter AddPlayer(ulong id)
        {
            if(Fighters.TryGetValue(id,out var fighter))return fighter;
            if(Fighters.Count>=Capacity)throw new InvalidOperationException(Race?"The race grid is full ("+MayhemRace.MaxCars+" cars).":"Room is full (eight players).");
            int a=0,b=0;foreach(var p in Fighters.Values)if(p.team==0)a++;else b++;
            int free=0;if(Pvp&&!TeamMode){var used=new HashSet<int>();foreach(var p in Fighters.Values)used.Add(p.team);while(used.Contains(free))free++;}
            // A team picked on the arcade lobby board wins over automatic balancing.
            int picked=game.Multiplayer!=null?game.Multiplayer.SeatTeam(id):-1;int team=TeamMode?(picked>=0?picked:(a<=b?0:1)):Pvp?free:0;
            fighter=new MayhemFighter{id=id,team=team,spawn=SpawnFor(team,id),spawnYaw=SpawnYawFor(team),spawnVersion=1,nextShield=Time.unscaledTime+20,invulnerableUntil=Time.unscaledTime+2};fighter.position=fighter.spawn+Vector3.up*1.2f;ConfigureVitals(fighter);Fighters[id]=fighter;
            var go=new GameObject("Player hit volume "+id);go.transform.SetParent(game.transform,false);var target=go.AddComponent<MayhemHitTarget>();target.game=game;target.isPlayer=true;target.actor=id;target.team=team;
            var capsule=go.AddComponent<CapsuleCollider>();capsule.height=1.5f;capsule.radius=.30f;capsule.center=Vector3.down*.12f;if(Race)capsule.enabled=false;hitboxes[id]=target;
            if(begun&&!Race)
            {
                int desired=MayhemRules.PickupCopies(world.CourseArea,Fighters.Count);
                if(Mission!=MayhemMission.Football)for(int copy=pickupCopies;copy<desired;copy++)for(int weapon=1;weapon<MayhemRules.WeaponCount;weapon++)AddPickup((WeaponKind)weapon);
                pickupCopies=Mathf.Max(pickupCopies,desired);
            }
            return fighter;
        }
        public void RemovePlayer(ulong id)
        {
            if(Fighters.TryGetValue(id,out var player)){ReleaseFlags(player);for(int w=1;w<MayhemRules.WeaponCount;w++)if(player.Owns(w))AddPickup((WeaponKind)w);}Fighters.Remove(id);
            if(hitboxes.TryGetValue(id,out var box)){MayhemSwarm.DestroyOwned(box.gameObject);hitboxes.Remove(id);}
        }
        public void MovePlayer(ulong id,Vector3 position,int version){if(!Fighters.ContainsKey(id)&&Fighters.Count>=Capacity)return;var p=AddPlayer(id);if(p.Alive&&version==p.spawnVersion)p.position=position;}
        Vector3 SpawnFor(int team,ulong id=ulong.MaxValue)=>Race?RaceSpawn(id):Pvp&&world.HasPvpSpawns&&Mission!=MayhemMission.Football?world.PvpPosition(SpawnSide(team),SpawnSlot(team,id)):Mission==MayhemMission.Zombies&&world.HasDefenceFence?(Pvp?new Vector3(team==0?-28:28,.65f,20)+world.FenceCenter:world.BaseA):Mission==MayhemMission.Zombies?world.DefenceCenter+Vector3.back*18+Vector3.up*.65f+(Pvp?Vector3.right*(team==0?-26:26):Vector3.zero):Mission==MayhemMission.Football?FootballSpawn(team,id):Mission==MayhemMission.Convoy&&(!Pvp||team==DefendingTeam)&&world.Route.Count>0?world.Route[0]+Vector3.up*6:TeamMode?(Mission==MayhemMission.Convoy?(team==DefendingTeam?world.BaseA:world.BaseB):(team==0?world.BaseA:world.BaseB)):Pvp?(world.SpawnPoints.Count>0?world.SpawnPoints[team%world.SpawnPoints.Count]:(team%2==0?world.BaseA:world.BaseB)):world.BaseA;
        public bool AnyAlive(){foreach(var f in Fighters.Values)if(f.Alive)return true;return false;}
        public bool Friendly(ulong a,ulong b)=>!Pvp||TeamMode&&Fighters.TryGetValue(a,out var x)&&Fighters.TryGetValue(b,out var y)&&x.team==y.team;
        public bool AuthorizeShot(ulong id,WeaponKind gun,float now)=>Fighters.TryGetValue(id,out var p)&&CanSimulate&&p.Consume(gun,now);
        public void Begin()
        {
            ClearFeedback();begun=false;routeLengthPoints=-1;aliens.Clear();aliens.ConfigureGroundMode(world.CourseBounds,world.CourseFloor,Mission==MayhemMission.HiddenFlag&&!Pvp);Props.Clear();flagEvents.Clear();flagSerial=0;guardReturns.Clear();burns.Clear();burnOwners.Clear();nextId=1;Spawned=Destroyed=0;Elapsed=TruckProgress=truckDistance=0;truckSegment=ambush=spawnSector=0;nextSpawn=0;
            foreach(var p in Fighters.Values){ConfigureVitals(p);p.spawn=SpawnFor(p.team,p.id);p.spawnYaw=SpawnYawFor(p.team);p.position=p.spawn+Vector3.up*1.2f;p.spawnVersion++;p.nextShield=Time.unscaledTime+20;p.invulnerableUntil=Time.unscaledTime+3;}
            if(Race){BeginRace();begun=true;return;}
            pickupCopies=MayhemRules.PickupCopies(world.CourseArea,Fighters.Count);
            if(Mission!=MayhemMission.Football)foreach(var kind in new[]{WeaponKind.Scatter,WeaponKind.Rail,WeaponKind.Sniper,WeaponKind.Paint,WeaponKind.Rocket,WeaponKind.Grenade,WeaponKind.Mine})for(int count=0;count<pickupCopies;count++)AddPickup(kind);
            if(Mission!=MayhemMission.Football)for(int i=0;i<3;i++)AddProp(MayhemPropKind.Medicine,HiddenSpot(false));
            if(Mission==MayhemMission.HiddenFlag)
            {
                if(Pvp){AddFlag(0);AddFlag(1);}else{AddProp(MayhemPropKind.Flag,world.BaseA+Vector3.up*.85f,-1,0);AddFlag(1);}
                AddProp(MayhemPropKind.Base,world.BaseA,-1,0);AddProp(MayhemPropKind.Base,Pvp?world.BaseB:Props.Find(p=>p.kind==(int)MayhemPropKind.Flag&&p.team==1).home,-1,1);
            }
            else if(Mission==MayhemMission.Sabotage)
            {
                int teams=Pvp?2:1;for(int t=0;t<teams;t++)for(int i=0;i<3;i++)AddProp(MayhemPropKind.Generator,HiddenSpot(false),-1,Pvp?t:-1);
            }
            else if(Mission==MayhemMission.Convoy)
            {
                var truck=AddProp(MayhemPropKind.Truck,world.Route[0],-1,Pvp?DefendingTeam:-1);truck.health=100;truck.rotation=Quaternion.LookRotation(world.Route[1]-world.Route[0]);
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
                var point=spots[(attempt+offset)%spots.Count];if(outer&&Mission==MayhemMission.HiddenFlag&&!Pvp&&!aliens.GroundFlagSpot(point))continue;float score=(float)random.NextDouble()*5;
                if(team>=0)score-=Vector3.Distance(point,team==0?world.BaseA:world.BaseB)*.2f;
                else
                {
                    float nearest=Mathf.Min(Vector3.Distance(point,world.BaseA),Vector3.Distance(point,world.BaseB));
                    score-=nearest*.015f+Mathf.Max(0,point.y-world.BaseA.y-3)*.07f;
                }
                foreach(var prop in Props)if(prop.active&&Vector3.Distance(prop.position,point)<4)score-=100;
                if(score>highest){highest=score;best=point;}
            }
            if(highest==float.MinValue)throw new InvalidOperationException("No reachable ground-level flag hiding spot on this course.");
            return best;
        }
        MayhemPropFrame AddProp(MayhemPropKind kind,Vector3 position,int gun=-1,int team=-1)
        {var p=new MayhemPropFrame{id=nextId++,kind=(int)kind,position=position,home=position,weapon=gun,team=team};Props.Add(p);return p;}
        void AddPickup(WeaponKind kind)
        {
            var old=Props.Find(p=>p.kind==(int)MayhemPropKind.Weapon&&p.weapon==(int)kind&&!p.active);
            var point=HiddenSpot(false);
            if(old==null){if(Props.FindAll(p=>p.kind==(int)MayhemPropKind.Weapon&&p.weapon==(int)kind).Count<14)AddProp(MayhemPropKind.Weapon,point,(int)kind);return;}
            if(Vector3.Distance(old.position,point)<8)foreach(var other in world.HidingSpots)if(Vector3.Distance(old.position,other)>=8){point=other;break;}
            old.position=old.home=point;old.active=true;old.availableAfter=0;
        }
        void AddFlag(int team){AddProp(MayhemPropKind.Flag,HiddenSpot(true,team),-1,team);}
        public void TickFighters(float now)
        {
            foreach(var fighter in Fighters.Values)
            {
                bool wasAlive=fighter.Alive;fighter.Tick(now);if(!wasAlive&&fighter.Alive)Cue(MayhemFeedbackKind.Respawn,fighter.position,subject:fighter.id);if(hitboxes.TryGetValue(fighter.id,out var target)){target.gameObject.SetActive(fighter.Alive);target.transform.position=fighter.position;}
            }
        }
        public void Tick(float dt,float now)
        {
            TickFighters(now);
            if(Race){if(CanSimulate){Elapsed+=dt;TickRace(dt,now);}return;}
            if(!Pvp&&Fighters.Count>1&&!AnyAlive()){Fail("Everyone was knocked out. Replay the mission to try again.");return;}
            if(!CanSimulate)return;Elapsed+=dt;
            TickPickups();TickFlags();TickBurns(now);
            if(Mission==MayhemMission.Football){TickFootball(dt);return;}
            if(Mission==MayhemMission.Zombies){TickZombies(dt);return;}
            if(!Pvp)TickAliens();
            if(MayhemRules.Arena(Mission))
            {if(Pvp){foreach(var fighter in Fighters.Values)if((TeamMode?TeamScore(fighter.team):fighter.kills)>=10){Win(TeamMode?fighter.team:(int)fighter.id,"10 kills reached!");break;}}else if(Destroyed>=20&&aliens.Count==0)Win(-1,"All 20 spaceships destroyed!");}
            if(Mission==MayhemMission.Sabotage)
            {if(Pvp){for(int team=0;team<2;team++)if(CountGenerators(team)==0)Win(1-team,"All enemy generators destroyed!");}else if(CountGenerators(-1)==0)Win(-1,"All three generators destroyed!");}
            if(Mission==MayhemMission.Convoy)TickTruck(dt);
        }
        void TickPickups()
        {
            foreach(var prop in Props)
            {
                if(!prop.active&&prop.kind==(int)MayhemPropKind.Weapon&&prop.availableAfter>0&&Elapsed>=prop.availableAfter)
                {
                    var previous=prop.position;var point=HiddenSpot(false);
                    if(Vector3.Distance(previous,point)<6)foreach(var other in world.HidingSpots)if(Vector3.Distance(previous,other)>=6){point=other;break;}
                    prop.position=prop.home=point;prop.active=true;prop.availableAfter=0;
                }
                if(!prop.active||(MayhemPropKind)prop.kind!=MayhemPropKind.Weapon&&(MayhemPropKind)prop.kind!=MayhemPropKind.Medicine)continue;
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||Vector3.Distance(f.position,prop.position)>1.65f||!MayhemGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),f.position,prop.position))continue;
                    if((MayhemPropKind)prop.kind==MayhemPropKind.Weapon){if(f.Owns(prop.weapon)&&f.ammo[prop.weapon]!=0)continue;f.Give((WeaponKind)prop.weapon);Cue(MayhemFeedbackKind.Pickup,prop.position,f.id);}else{if(f.life==f.maxLife)continue;f.life=f.maxLife;Cue(MayhemFeedbackKind.Pickup,prop.position,f.id,amount:-1);}
                    prop.active=false;if(prop.kind==(int)MayhemPropKind.Weapon)prop.availableAfter=Elapsed+MayhemRules.WeaponRespawnSeconds;break;
                }
            }
        }
        void TickFlags()
        {
            if(Mission!=MayhemMission.HiddenFlag)return;
            TickCoopFlags();
            foreach(var flag in Props)
            {
                if((MayhemPropKind)flag.kind!=MayhemPropKind.Flag)continue;
                if(flag.carrier!=ulong.MaxValue&&Fighters.TryGetValue(flag.carrier,out var carrier))
                {
                    flag.position=carrier.position+Vector3.up*.6f;
                    var home=carrier.team==0||!Pvp?world.BaseA:world.BaseB;
                    bool ownHome=true;foreach(var own in Props)if((MayhemPropKind)own.kind==MayhemPropKind.Flag&&own.team==carrier.team)ownHome=own.carrier==ulong.MaxValue&&own.alienCarrier<0&&Vector3.Distance(own.position,own.home)<.1f;
                    if(carrier.Alive&&ownHome&&Vector3.Distance(carrier.position,home+Vector3.up*1.1f)<3)
                    {RecordFlag(flag,carrier,MayhemFlagAction.Captured);Win(Pvp?carrier.team:-1,"Flag returned to base!");}continue;
                }
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||Vector3.Distance(f.position,flag.position)>1.8f||!MayhemGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),f.position,flag.position))continue;
                    if(flag.alienCarrier>=0)continue;
                    if(f.team==flag.team){if(Vector3.Distance(flag.position,flag.home)>.1f){flag.position=flag.home;RecordFlag(flag,f,MayhemFlagAction.Returned);}continue;}
                    if(flag.alienCarrier>=0)continue;
                    bool already=false;foreach(var other in Props)if(other.carrier==f.id)already=true;
                    if(!already){flag.carrier=f.id;RecordFlag(flag,f,MayhemFlagAction.Taken);break;}
                }
            }
        }
        void TickAliens()
        {
            if(Mission==MayhemMission.HiddenFlag){TickFlagAlienPopulation();return;}
            if(Elapsed<nextSpawn)return;nextSpawn=Elapsed+2.5f/EnemySpeed;
            if(Mission==MayhemMission.Invasion){if(Spawned<20&&aliens.Count<6){if(SpawnAlien(InvasionCenter()))Spawned++;}}
            else if(Mission==MayhemMission.Sabotage){var generators=Props.FindAll(p=>p.kind==(int)MayhemPropKind.Generator&&p.active&&p.health>0);while(generators.Count>0&&Spawned<8&&aliens.Count<8){if(!SpawnAlien(generators[Spawned%generators.Count].position))break;Spawned++;}}
            else if(Mission==MayhemMission.Convoy&&Spawned<3){if(SpawnAlien(Truck().position)){Spawned++;}}
        }
        Vector3 InvasionCenter(){var alive=new List<MayhemFighter>();foreach(var fighter in Fighters.Values)if(fighter.Alive)alive.Add(fighter);return alive.Count>0?alive[random.Next(alive.Count)].position:world.BaseA;}
        Vector3 FlagHome(){foreach(var p in Props)if((MayhemPropKind)p.kind==MayhemPropKind.Flag&&p.team==1)return p.home;return world.BaseA;}
        bool SpawnAlien(Vector3 center)
        {
            for(int attempt=0;attempt<20;attempt++)
            {
                Vector3 point;
                if(Mission!=MayhemMission.Convoy)point=world.PerimeterPoint(spawnSector+attempt,(float)random.NextDouble(),center.y+12);
                else
                {
                    float angle=(float)random.NextDouble()*Mathf.PI*2;
                    point=center+new Vector3(Mathf.Sin(angle)*(22+attempt%4*5),12+attempt%5*3,Mathf.Cos(angle)*(22+attempt%4*5));
                }
                // Mesh-based courses can have decorative geometry beyond their walkable ground.
                // If a bounds-edge sample has no floor, use a validated concealed outskirts spot.
                if(aliens.LowFlight&&attempt>=8&&world.OuterSpots.Count>0)point=world.OuterSpots[(spawnSector*7+attempt+random.Next(world.OuterSpots.Count))%world.OuterSpots.Count];
                if(!aliens.LowFlight&&!MayhemGeometry.Empty(game.gameObject.scene.GetPhysicsScene(),point,1.8f))continue;
                if(aliens.TrySpawn(point,center)!=null){spawnSector++;return true;}
            }
            return false;
        }
        public void AlienKilled(MayhemRaider alien)
        {
            DropAlienFlag(alien);Destroyed++;Cue(MayhemFeedbackKind.Destroyed,alien.transform.position,alien.LastDamager);Explosion?.Invoke(alien.transform.position);
            if(Mission==MayhemMission.HiddenFlag)guardReturns.Enqueue(Elapsed+20);
        }
        readonly List<Vector3> combatTargets=new List<Vector3>(9);
        public List<Vector3> Targets()
        {
            var result=combatTargets;result.Clear();foreach(var fighter in Fighters.Values)if(fighter.Alive)result.Add(fighter.position);
            if(Mission==MayhemMission.Convoy){var truck=Truck();if(truck!=null&&truck.health>0)result.Add(truck.position+Vector3.up*2);}
            return result;
        }
        public void EnemyHit(Vector3 point,int units)
        {
            foreach(var fighter in Fighters.Values)if(fighter.Alive&&Vector3.Distance(fighter.position,point)<.8f){DamagePlayer(fighter.id,ulong.MaxValue,1);return;}
            if(Mission==MayhemMission.Convoy){var truck=Truck();if(truck!=null)truck.health=Mathf.Max(0,truck.health-1);}
        }
        public bool Hit(MayhemHitTarget target,ulong shooter,WeaponKind weapon)
        {
            if(!CanSimulate||!Fighters.TryGetValue(shooter,out var attacker)||!attacker.Alive)return false;
            if(target.isPlayer)
            {
                if(!Pvp||target.actor==shooter||Friendly(shooter,target.actor))return false;
                bool hit=DamagePlayer(target.actor,shooter,MayhemRules.Damage(weapon,false),weapon);if(hit&&!ShieldFree&&weapon==WeaponKind.Paint)Burn(true,target.actor,0,shooter);return hit;
            }
            var prop=Props.Find(p=>p.id==target.index);if(prop==null||!prop.active||prop.health<=0)return false;
            if(prop.kind==(int)MayhemPropKind.Zombie){prop.health=Mathf.Max(0,prop.health-MayhemRules.Damage(weapon,true));Cue(MayhemFeedbackKind.Hit,prop.position,shooter);if(prop.health==0)ZombieKilled(prop,shooter);return true;}
            if(prop.kind==(int)MayhemPropKind.Ball||Mission==MayhemMission.Football)return false;
            if(Pvp&&prop.team==attacker.team)return false;
            Cue(MayhemFeedbackKind.Hit,prop.position,shooter);prop.health=Mathf.Max(0,prop.health-MayhemRules.Damage(weapon,false));if(weapon==WeaponKind.Paint)Burn(false,0,prop.id,shooter);
            if(prop.health==0){if((MayhemPropKind)prop.kind==MayhemPropKind.Generator){prop.active=false;Cue(MayhemFeedbackKind.Objective,prop.position,shooter);}Explosion?.Invoke(prop.position);}return true;
        }
        /// <summary>
        /// Life points one hit costs in the shield-free modes (Deathmatch, Capture the Flag), where you start with
        /// 3 / 2 / 1 life on Easy / Normal / Hard: the sniper always kills, a mine costs 3, a grenade or rocket 2,
        /// and anything else (each scatter pellet, each alien bolt, each burn tick) 1.
        /// </summary>
        public static int ShieldFreeDamage(WeaponKind? weapon,int maxLife)=>weapon==WeaponKind.Sniper?Mathf.Max(1,maxLife):weapon==WeaponKind.Mine?3:weapon==WeaponKind.Grenade||weapon==WeaponKind.Rocket?2:1;
        bool DamagePlayer(ulong victim,ulong attacker,int damage,WeaponKind? weapon=null)
        {
            if(!Fighters.TryGetValue(victim,out var target))return false;if(ShieldFree&&damage>0)damage=ShieldFreeDamage(weapon,target.maxLife);int weapons=target.owned;
            if(!target.Hit(damage,Time.unscaledTime))return false;Cue(MayhemFeedbackKind.Hurt,target.position,attacker,victim);
            if(!target.Alive)
            {
                Cue(MayhemFeedbackKind.Down,target.position,attacker,victim);ReleaseFlags(target);for(int w=1;w<MayhemRules.WeaponCount;w++)if((weapons&(1<<w))!=0)AddPickup((WeaponKind)w);
                if(attacker!=ulong.MaxValue&&attacker!=victim&&Fighters.TryGetValue(attacker,out var killer))killer.kills++;
            }
            return true;
        }
        void ReleaseFlags(MayhemFighter fighter){foreach(var flag in Props)if(flag.kind==(int)MayhemPropKind.Flag&&flag.carrier==fighter.id){flag.carrier=ulong.MaxValue;flag.position=fighter.position;RecordFlag(flag,fighter,MayhemFlagAction.Dropped);}}
        void RecordFlag(MayhemPropFrame flag,MayhemFighter actor,MayhemFlagAction action)
        {
            flagEvents.Add(new MayhemFlagEvent{serial=++flagSerial,flagTeam=flag.team,actorTeam=actor.team,actor=actor.id,action=(int)action,time=Time.unscaledTime});
            if(flagEvents.Count>16)flagEvents.RemoveAt(0);
        }
        void Burn(bool player,ulong actor,int prop,ulong owner){var key=(player,actor,prop);burns[key]=Time.unscaledTime+1.6f;burnOwners[key]=owner;}
        readonly List<(bool,ulong,int)> burnKeys=new List<(bool,ulong,int)>();
        void TickBurns(float now)
        {
            if(now<nextBurn)return;nextBurn=now+.4f;
            burnKeys.Clear();burnKeys.AddRange(burns.Keys);
            foreach(var key in burnKeys)
            {
                if(now>=burns[key]){burns.Remove(key);burnOwners.Remove(key);continue;}
                if(key.Item1)DamagePlayer(key.Item2,burnOwners[key],1);
                else {var prop=Props.Find(p=>p.id==key.Item3);if(prop!=null&&prop.health>0){prop.health--;if(prop.health==0&&prop.kind==(int)MayhemPropKind.Generator)prop.active=false;}}
            }
        }
        MayhemPropFrame Truck()=>Props.Find(p=>(MayhemPropKind)p.kind==MayhemPropKind.Truck);
        float routeLength;int routeLengthPoints=-1;object routeLengthOf;
        void TickTruck(float dt)
        {
            var truck=Truck();if(truck==null||world.Route.Count<2)return;
            if(truck.health<=0){FinishConvoyRound(false);return;}
            if(!Pvp&&ambush<4&&TruckProgress>=(ambush+1)*.18f){ambush++;Cue(MayhemFeedbackKind.Ambush,truck.position);for(int i=0;i<4;i++)SpawnAlien(truck.position);}
            float step=dt*4.5f;
            while(step>0&&truckSegment<world.Route.Count-1)
            {
                var goal=world.Route[truckSegment+1];var delta=goal-truck.position;float distance=delta.magnitude;
                if(distance<.03f){truckSegment++;continue;}
                float travel=Mathf.Min(step,distance);truck.position+=delta/distance*travel;truck.rotation=Quaternion.RotateTowards(truck.rotation,Quaternion.LookRotation(delta),dt*50);step-=travel;truckDistance+=travel;
            }
            if(routeLengthPoints!=world.Route.Count||routeLengthOf!=world.Route){routeLengthPoints=world.Route.Count;routeLengthOf=world.Route;routeLength=0;for(int i=1;i<world.Route.Count;i++)routeLength+=Vector3.Distance(world.Route[i-1],world.Route[i]);}
            float total=routeLength;TruckProgress=Mathf.Clamp01(truckDistance/Mathf.Max(1,total));
            if(truckSegment>=world.Route.Count-1)FinishConvoyRound(true);
        }
        void FinishConvoyRound(bool delivered)
        {
            if(!Pvp){if(delivered)Win(-1,"Convoy delivered safely!");else Fail("The convoy was destroyed.");return;}
            roundProgress[Round-1]=TruckProgress;roundTimes[Round-1]=Elapsed;
            if(Round==1){Winner=delivered?DefendingTeam:1-DefendingTeam;SwapPending=true;Result="ROUND 1 COMPLETE\n"+(delivered?"Truck delivered.":"Truck destroyed.")+"\nSwap sides for round 2.";return;}
            int winner=Mathf.Abs(roundProgress[0]-roundProgress[1])>.001f?(roundProgress[0]>roundProgress[1]?0:1):Mathf.Abs(roundTimes[0]-roundTimes[1])>.1f?(roundTimes[0]<roundTimes[1]?0:1):-1;
            Win(winner,winner<0?"Convoy match drawn.":"Team "+(winner+1)+" wins the convoy match!");
        }
        public void SwapRound(){Round=2;SwapPending=false;foreach(var p in Fighters.Values){p.owned=1;p.equipped=0;p.ammo=new[]{-1,0,0,0,0,0,0,0};}Begin();}
        int TeamScore(int team){int score=0;foreach(var f in Fighters.Values)if(f.team==team)score+=f.kills;return score;}
        int LeadingScore(){int best=0;foreach(var f in Fighters.Values)best=Mathf.Max(best,TeamMode?TeamScore(f.team):f.kills);return best;}
        int CountGenerators(int team){int count=0;foreach(var p in Props)if(p.kind==(int)MayhemPropKind.Generator&&p.team==team&&p.health>0)count++;return count;}
        int LiveGenerators()=>Pvp?Mathf.Min(CountGenerators(0),CountGenerators(1)):CountGenerators(-1);
        void Win(int winner,string result){if(Complete||Failed)return;Winner=winner;Result=(Pvp&&winner>=0?(TeamMode?(winner==0?"BLUE TEAM":"RED TEAM"):game.PlayerName((ulong)winner).ToUpperInvariant())+" WINS!\n":"")+result;Complete=true;Cue(MayhemFeedbackKind.Finish,Vector3.zero,amount:winner);}
        void Fail(string result){if(Complete||Failed)return;Failed=true;Result=result;Cue(MayhemFeedbackKind.Finish,Vector3.zero,amount:int.MinValue);}
        public MayhemMatchFrame Capture(float now)=>new MayhemMatchFrame{mission=(int)Mission,mode=(int)Mode,teamDeathmatch=TeamDeathmatch,round=Round,spawned=Spawned,destroyed=Destroyed,winner=Winner,difficulty=(int)Difficulty,wave=Wave,waveSize=WaveSize,goalCount=Goal,waveSpawned=WaveSpawned,waveResolved=WaveResolved,goals=(int[])Goals.Clone(),ballVelocity=BallVelocity,complete=Complete,failed=Failed,swapPending=SwapPending,clock=now,elapsed=Elapsed,truckProgress=TruckProgress,result=Result+SeriesNote,feedback=Feedback,fighters=new List<MayhemFighter>(Fighters.Values).ToArray(),props=Props.ToArray(),flagEvents=flagEvents.ToArray(),raceShots=RaceShotFrame(),raceLaps=RaceLaps,raceLimit=RaceTimeLimit,route=Mission==MayhemMission.Convoy?world.Route.ToArray():null};
        /// <summary>Snapshot for clients: only feedback/flag events newer than the last broadcast (snapshots are reliable,
        /// so every client already has the older ones), and the static convoy route only when asked for.</summary>
        public MayhemMatchFrame CaptureNetwork(float now,int feedbackAfter,int flagAfter,bool includeRoute)
        {
            var frame=Capture(now);
            frame.feedback=feedback.FindAll(e=>e.serial>feedbackAfter).ToArray();
            frame.flagEvents=flagEvents.FindAll(e=>e.serial>flagAfter).ToArray();
            if(!includeRoute)frame.route=null;
            return frame;
        }
        public int LastFeedbackSerial=>feedbackSerial;
        public int LastFlagSerial=>flagSerial;
        public void Dispose(){foreach(var box in hitboxes.Values)if(box!=null)MayhemSwarm.DestroyOwned(box.gameObject);hitboxes.Clear();}
    }
}
