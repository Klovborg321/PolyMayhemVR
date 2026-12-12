using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace MayhemVR
{
    /// <summary>A rocket in flight (kind 0) or an explosion (kind 1), replayed by every player's race driver.</summary>
    [Serializable]public sealed class MayhemRaceShot
    {public int serial,kind;public ulong shooter=ulong.MaxValue,target=ulong.MaxValue;public Vector3 start,end;public float duration;}
    public static class MayhemRace
    {
        public const int MaxCars=8,RocketDamage=4,MineDamage=3,MaxCarried=3;
        public const float CheckpointStart=35,CheckpointBonus=11,FastestLapSeconds=300,FinishGrace=45,WreckSeconds=3;
        public static string Time(float seconds){if(seconds<=0)return "-:--.-";int m=Mathf.FloorToInt(seconds/60);float s=seconds-m*60;return m+":"+s.ToString("00.0");}
        public static string ItemName(int item)=>item==(int)WeaponKind.Rocket?"HOMING ROCKET":item==(int)WeaponKind.Mine?"MINE":"";
    }
    // ---------------------------------------------------------------- Host rules
    public sealed partial class MayhemMatch
    {
        public bool Race=>MayhemRules.IsRace(Mission);
        public int Capacity=>Race?MayhemRace.MaxCars:MayhemSessionSettings.MaxPlayers;
        /// <summary>PvP needs two players, except racing, which you can also drive alone.</summary>
        public bool NeedsMorePlayers=>Pvp&&Fighters.Count<(Race?1:2);
        public int RaceLaps {get;private set;}
        public float RaceTimeLimit {get;private set;}
        MayhemRaceTrack raceTrack;
        MayhemRaceTrack Track{get{if(raceTrack==null)raceTrack=UnityEngine.Object.FindAnyObjectByType<MayhemRaceTrack>();return raceTrack;}}
        readonly List<MayhemRaceShot> raceShots=new List<MayhemRaceShot>();int raceShotSerial;
        readonly List<(ulong target,ulong shooter,float at,Vector3 end)> rockets=new List<(ulong,ulong,float,Vector3)>();
        readonly HashSet<ulong> racers=new HashSet<ulong>();readonly Dictionary<ulong,float> knockedOutAt=new Dictionary<ulong,float>();
        float firstFinish=-1;int eliminatedAtLap;
        void ConfigureRaceVitals(MayhemFighter f){f.maxShield=5;f.shield=0;f.maxLife=5;f.life=5;f.nextShield=float.MaxValue;}
        int RaceSlot(ulong id){int slot=0;foreach(var f in Fighters.Values)if(f.id<id)slot++;return slot;}
        Vector3 RaceSpawn(ulong id)=>Track!=null&&Track.Valid?Track.GridPosition(RaceSlot(id),out _):world.BaseA;
        float RaceSpawnYaw()=>Track!=null&&Track.Valid?Track.Yaw(0):0;
        void BeginRace()
        {
            raceShots.Clear();raceShotArray=null;rockets.Clear();racers.Clear();knockedOutAt.Clear();firstFinish=-1;eliminatedAtLap=0;SetUpBots();
            int laps=game.Session!=null&&game.Session.raceLaps>0?game.Session.raceLaps:Track!=null?Mathf.Max(1,Track.laps):3;
            RaceLaps=Mission==MayhemMission.FastestLap?0:Mission==MayhemMission.Elimination?Mathf.Max(laps,Fighters.Count):Mission==MayhemMission.CheckpointRush?5:laps;
            RaceTimeLimit=Mission==MayhemMission.FastestLap?MayhemRace.FastestLapSeconds:0;
            foreach(var f in Fighters.Values){f.spawnYaw=RaceSpawnYaw();InitRacer(f);}
            if(Track==null||!Track.Valid)return;
            foreach(var spot in Track.ItemBoxes)AddProp(MayhemPropKind.RaceItem,PickupPoint(spot));
            foreach(var spot in Track.ShieldPickups)AddProp(MayhemPropKind.RaceShield,PickupPoint(spot));
            foreach(var spot in Track.LifePickups)AddProp(MayhemPropKind.RaceLife,PickupPoint(spot));
        }
        Vector3 PickupPoint(MayhemRaceTrack.Spot spot)=>GroundAt(Track.Lateral(spot.index,spot.offset))+Vector3.up*1.1f;
        Vector3 GroundAt(Vector3 p)
        {
            var physics=game.gameObject.scene.GetPhysicsScene();
            if(physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,20,~(1<<2),QueryTriggerInteraction.Ignore))return hit.point;
            return p;
        }
        void InitRacer(MayhemFighter f)
        {
            racers.Add(f.id);var t=Track;f.lap=0;f.place=Fighters.Count;f.raceRockets=f.raceMines=0;f.checkpoint=0;f.lapStart=Elapsed;f.lastLap=f.bestLap=0;f.finishTime=-1;f.raceOut=false;
            f.raceTimer=Mission==MayhemMission.CheckpointRush?MayhemRace.CheckpointStart:0;f.name=game.PlayerName(f.id);
            if(t!=null&&t.Valid){f.racePoint=t.Nearest(f.spawn,out _);f.raceTotal=t.Delta(0,f.racePoint);}
            // Joining a running elimination or battle race: you watch until the next race.
            if(Elapsed>5&&(Mission==MayhemMission.Elimination||Mission==MayhemMission.BattleRace))KnockOut(f,false);
        }
        void TickRace(float dt,float now)
        {
            var t=Track;if(t==null||!t.Valid)return;int n=t.Count;TickBots(dt);
            foreach(var f in Fighters.Values)
            {
                if(!racers.Contains(f.id))InitRacer(f);
                f.nextShield=float.MaxValue;f.name=game.PlayerName(f.id);
                if(!f.Alive||f.raceOut)continue;
                int index=t.Nearest(f.position,f.racePoint,25,60,out float distance);
                // Host-authored rescue: a car that fell far off the road is put back on the track at its current
                // progress point (the client follows the spawnVersion change). This is not driven by a client claim.
                var reset=t.Point(f.racePoint);
                if(distance>80f||f.position.y<reset.y-10f){f.spawn=reset;f.spawnYaw=t.Yaw(f.racePoint);f.position=reset+Vector3.up*.1f;f.spawnVersion++;continue;}
                // Progress only on (or near) the road, and never faster than a boosted car could drive along the track:
                // cutting across the infield or warping ahead doesn't skip track points.
                if(distance>45){int far=t.Nearest(f.position,out float farDistance);if(farDistance<distance){int back=t.Delta(f.racePoint,far);if(back<0){f.raceTotal+=back;}f.racePoint=far;index=-1;}}
                if(index>=0)
                {
                    int delta=t.Delta(f.racePoint,index);
                    if(delta>0)
                    {
                        if(distance>t.roadWidth*.5f+10)delta=0;
                        float segment=Mathf.Max(.5f,Vector3.Distance(t.Point(f.racePoint),t.Point(f.racePoint+1)));
                        f.raceCarry=Mathf.Min(f.raceCarry+115*dt/segment,8);delta=Mathf.Min(delta,Mathf.FloorToInt(f.raceCarry));f.raceCarry-=delta;
                    }
                    f.raceTotal+=delta;f.racePoint+=delta;f.racePoint=((f.racePoint%n)+n)%n;
                }
                while(f.raceTotal>=(f.lap+1)*n)
                {
                    f.lap++;float time=Elapsed-f.lapStart;f.lastLap=time;if(f.bestLap<=0||time<f.bestLap)f.bestLap=time;f.lapStart=Elapsed;
                    if(RaceLaps>0&&f.lap>=RaceLaps&&f.finishTime<0){f.finishTime=Elapsed;if(firstFinish<0)firstFinish=Elapsed;}
                }
                if(Mission==MayhemMission.CheckpointRush)
                {
                    int reached=Mathf.FloorToInt(f.raceTotal/(n/8f));if(reached>f.checkpoint){f.raceTimer+=(reached-f.checkpoint)*MayhemRace.CheckpointBonus;f.checkpoint=reached;}
                    if(f.finishTime<0){f.raceTimer-=dt;if(f.raceTimer<=0){f.raceTimer=0;KnockOut(f,true);}}
                }
            }
            TickRacePickups();TickMines();TickRockets(now);RankRace();
            if(Mission==MayhemMission.Elimination)
            {
                int lead=0,active=0;foreach(var f in Fighters.Values)if(!f.raceOut){active++;lead=Mathf.Max(lead,f.lap);}
                if(lead>eliminatedAtLap){eliminatedAtLap=lead;if(active>1){MayhemFighter last=null;foreach(var f in Fighters.Values)if(!f.raceOut&&(last==null||f.place>last.place))last=f;KnockOut(last,true);RankRace();}}
            }
            CheckRaceEnd();
        }
        void KnockOut(MayhemFighter f,bool announce){if(f==null||f.raceOut)return;f.raceOut=true;f.raceRockets=f.raceMines=0;knockedOutAt[f.id]=Elapsed;if(announce)Cue(MayhemFeedbackKind.Down,f.position,subject:f.id);}
        void TickRacePickups()
        {
            foreach(var prop in Props)
            {
                var kind=(MayhemPropKind)prop.kind;if(kind!=MayhemPropKind.RaceItem&&kind!=MayhemPropKind.RaceShield&&kind!=MayhemPropKind.RaceLife)continue;
                if(!prop.active){if(prop.availableAfter>0&&Elapsed>=prop.availableAfter){prop.active=true;prop.availableAfter=0;}continue;}
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||f.raceOut)continue;var d=f.position-prop.position;if(d.x*d.x+d.z*d.z>3.4f*3.4f||Mathf.Abs(d.y)>4)continue;
                    if(kind==MayhemPropKind.RaceItem){if(f.raceRockets>=MayhemRace.MaxCarried&&f.raceMines>=MayhemRace.MaxCarried)continue;bool rocket=random.NextDouble()<.6;if(rocket&&f.raceRockets>=MayhemRace.MaxCarried)rocket=false;else if(!rocket&&f.raceMines>=MayhemRace.MaxCarried)rocket=true;if(rocket)f.raceRockets++;else f.raceMines++;Cue(MayhemFeedbackKind.Pickup,prop.position,f.id,amount:100+(int)(rocket?WeaponKind.Rocket:WeaponKind.Mine));prop.availableAfter=Elapsed+6;}
                    else if(kind==MayhemPropKind.RaceShield){if(f.shield>=f.maxShield)continue;f.shield=f.maxShield;Cue(MayhemFeedbackKind.Pickup,prop.position,f.id,amount:-2);prop.availableAfter=Elapsed+15;}
                    else{if(f.life>=f.maxLife)continue;f.life=f.maxLife;Cue(MayhemFeedbackKind.Pickup,prop.position,f.id,amount:-1);prop.availableAfter=Elapsed+15;}
                    prop.active=false;break;
                }
            }
        }
        void TickMines()
        {
            for(int i=Props.Count-1;i>=0;i--)
            {
                var mine=Props[i];if(mine.kind!=(int)MayhemPropKind.RaceMine)continue;
                if(Elapsed>mine.radius){Props.RemoveAt(i);continue;}if(Elapsed<mine.availableAfter)continue;
                foreach(var f in Fighters.Values)
                {
                    if(!f.Alive||f.raceOut||f.id==mine.carrier)continue;var d=f.position-mine.position;if(d.x*d.x+d.z*d.z>3.2f*3.2f||Mathf.Abs(d.y)>3.5f)continue;
                    AddRaceShot(1,mine.carrier,f.id,mine.position,mine.position,0);RaceDamage(f.id,mine.carrier,MayhemRace.MineDamage);Props.RemoveAt(i);break;
                }
            }
        }
        void TickRockets(float now)
        {
            for(int i=rockets.Count-1;i>=0;i--)
            {
                var rocket=rockets[i];if(now<rocket.at)continue;rockets.RemoveAt(i);
                if(rocket.target!=ulong.MaxValue&&Fighters.TryGetValue(rocket.target,out var victim)&&victim.Alive&&!victim.raceOut){AddRaceShot(1,rocket.shooter,victim.id,victim.position,victim.position,0);RaceDamage(victim.id,rocket.shooter,MayhemRace.RocketDamage);}
                else AddRaceShot(1,rocket.shooter,ulong.MaxValue,rocket.end,rocket.end,0);
            }
        }
        /// <summary>A player pressed A (rocket) or X (mine): use the weapon they carry, once.</summary>
        public void RaceFire(ulong id,WeaponKind kind)
        {
            var t=Track;if(!Race||t==null||!t.Valid||!CanSimulate||!Fighters.TryGetValue(id,out var f)||!f.Alive||f.raceOut)return;
            if(kind==WeaponKind.Mine){if(f.raceMines<=0)return;f.raceMines--;}else{if(f.raceRockets<=0)return;f.raceRockets--;kind=WeaponKind.Rocket;}
            var forward=t.Forward(f.racePoint);
            if(kind==WeaponKind.Mine)
            {
                var spot=GroundAt(f.position-forward*4.5f)+Vector3.up*.12f;var mine=AddProp(MayhemPropKind.RaceMine,spot);mine.carrier=id;mine.availableAfter=Elapsed+.8f;mine.radius=Elapsed+60;return;
            }
            MayhemFighter best=null;float bestGap=float.MaxValue;
            foreach(var other in Fighters.Values)
            {
                if(other.id==id||!other.Alive||other.raceOut||TeamMode&&other.team==f.team)continue;
                float gap=other.raceTotal-f.raceTotal,distance=Vector3.Distance(other.position,f.position);
                if(gap>=-2&&gap<45&&distance<240&&gap<bestGap){bestGap=gap;best=other;}
            }
            if(best==null)foreach(var other in Fighters.Values){if(other.id==id||!other.Alive||other.raceOut||TeamMode&&other.team==f.team)continue;float distance=Vector3.Distance(other.position,f.position);if(distance<60&&distance<bestGap){bestGap=distance;best=other;}}
            var start=f.position+Vector3.up*.5f+forward*2;
            if(best==null){var end=t.Point(f.racePoint+18)+Vector3.up;AddRaceShot(0,id,ulong.MaxValue,start,end,1.1f);rockets.Add((ulong.MaxValue,id,Time.unscaledTime+1.1f,end));return;}
            float flight=Mathf.Clamp(Vector3.Distance(start,best.position)/80,.3f,2.6f);
            AddRaceShot(0,id,best.id,start,best.position,flight);rockets.Add((best.id,id,Time.unscaledTime+flight,best.position));
        }
        void AddRaceShot(int kind,ulong shooter,ulong target,Vector3 start,Vector3 end,float duration)
        {raceShots.Add(new MayhemRaceShot{serial=++raceShotSerial,kind=kind,shooter=shooter,target=target,start=start,end=end,duration=duration});if(raceShots.Count>12)raceShots.RemoveAt(0);raceShotArray=null;}
        MayhemRaceShot[] raceShotArray; // rebuilt only when a shot is added, not every frame
        public MayhemRaceShot[] RaceShotFrame()=>Race?raceShotArray??=raceShots.ToArray():null;
        bool RaceDamage(ulong victim,ulong attacker,int units)
        {
            if(!Fighters.TryGetValue(victim,out var f)||f.raceOut)return false;bool wasAlive=f.Alive;bool hit=DamagePlayer(victim,attacker,units);
            if(wasAlive&&!f.Alive)
            {
                f.raceRockets=f.raceMines=0;
                if(Mission==MayhemMission.BattleRace){KnockOut(f,false);f.respawnAt=float.MaxValue;}
                else{var t=Track;f.respawnAt=Time.unscaledTime+MayhemRace.WreckSeconds;f.spawn=t.Point(f.racePoint);f.spawnYaw=t.Yaw(f.racePoint);}
            }
            return hit;
        }
        readonly List<MayhemFighter> standings=new List<MayhemFighter>();
        int CompareRacers(MayhemFighter a,MayhemFighter b)
        {
            if(Mission==MayhemMission.FastestLap){bool ha=a.bestLap>0,hb=b.bestLap>0;if(ha!=hb)return ha?-1:1;if(ha&&a.bestLap!=b.bestLap)return a.bestLap.CompareTo(b.bestLap);return b.raceTotal.CompareTo(a.raceTotal);}
            bool fa=a.finishTime>=0,fb=b.finishTime>=0;if(fa!=fb)return fa?-1:1;if(fa)return a.finishTime.CompareTo(b.finishTime);
            if(a.raceOut!=b.raceOut)return a.raceOut?1:-1;
            if(a.raceOut){float oa=knockedOutAt.TryGetValue(a.id,out var x)?x:0,ob=knockedOutAt.TryGetValue(b.id,out var y)?y:0;if(oa!=ob)return ob.CompareTo(oa);}
            return b.raceTotal.CompareTo(a.raceTotal);
        }
        void RankRace(){standings.Clear();standings.AddRange(Fighters.Values);standings.Sort(CompareRacers);for(int i=0;i<standings.Count;i++)standings[i].place=i+1;}
        static readonly int[] TeamPoints={12,9,7,5,4,3,2,1};
        void CheckRaceEnd()
        {
            if(Complete||Failed||Fighters.Count==0)return;
            int active=0,running=0,humans=0,humansRunning=0;float humansDone=0;foreach(var f in Fighters.Values){if(!f.raceOut){active++;if(f.finishTime<0)running++;}if(!MayhemRaceBots.IsBot(f.id)){humans++;if(!f.raceOut&&f.finishTime<0)humansRunning++;else humansDone=Mathf.Max(humansDone,f.finishTime);}}
            bool end=Mission==MayhemMission.FastestLap?Elapsed>=RaceTimeLimit:active==0||running==0||firstFinish>=0&&Elapsed>firstFinish+MayhemRace.FinishGrace;
            // Every real player is over the line: end now (after a moment to see FINISHED) instead of waiting for the bots.
            if(RaceLaps>0&&humans>0&&humansRunning==0&&Elapsed>humansDone+4)end=true;
            if((Mission==MayhemMission.BattleRace||Mission==MayhemMission.Elimination||Mission==MayhemMission.CheckpointRush)&&Fighters.Count>1&&active<=1)end=true;
            if(!end)return;RankRace();var text=new StringBuilder();int winner=MayhemRaceBots.IsBot(standings[0].id)?-2:(int)standings[0].id; // a bot win must not alias a player id (bot ids are 1<<40+i)
            if(TeamMode)
            {
                int[] points={0,0};for(int i=0;i<standings.Count;i++)points[Mathf.Clamp(standings[i].team,0,1)]+=i<TeamPoints.Length?TeamPoints[i]:0;
                winner=points[0]==points[1]?standings[0].team:points[0]>points[1]?0:1;
                text.Append(winner==0?"BLUE TEAM WINS":"RED TEAM WINS").Append("  ").Append(points[0]).Append(" : ").Append(points[1]).Append('\n');
            }
            else text.Append(standings[0].name.ToUpperInvariant()).Append(" WINS\n");
            for(int i=0;i<standings.Count;i++)
            {
                var f=standings[i];text.Append(i+1).Append(". ").Append(f.name).Append("   ");
                if(Mission==MayhemMission.FastestLap)text.Append("best lap ").Append(MayhemRace.Time(f.bestLap));
                else if(f.finishTime>=0)text.Append(MayhemRace.Time(f.finishTime));
                else if(f.raceOut)text.Append("out");else text.Append("lap ").Append(Mathf.Min(f.lap+1,Mathf.Max(1,RaceLaps)));
                if(TeamMode)text.Append(f.team==0?"  (blue)":"  (red)");
                text.Append('\n');
            }
            RaceFinish(winner,text.ToString().TrimEnd());
        }
        void RaceFinish(int winner,string text){if(Complete||Failed)return;Winner=winner;Result=text;Complete=true;Cue(MayhemFeedbackKind.Finish,Vector3.zero,amount:winner);}
    }
    // ---------------------------------------------------------------- Game glue
    public sealed partial class MayhemGame
    {
        MayhemRaceDriver raceDriver;MayhemRaceTrack raceTrack;Scene raceTrackScene;
        public MayhemRaceTrack RaceTrack{get{var scene=SceneManager.GetActiveScene();if(raceTrackScene!=scene||raceTrack==null&&Time.frameCount%120==0){raceTrackScene=scene;raceTrack=FindAnyObjectByType<MayhemRaceTrack>();}return raceTrack;}}
        public MayhemMission CurrentMission=>Match!=null?Match.Mission:remote?.match!=null?(MayhemMission)remote.match.mission:SelectedMission;
        public bool RaceActive=>!AtMainMenu&&!stageLoading&&(Match!=null||remote?.match!=null)&&MayhemRules.IsRace(CurrentMission)&&RaceTrack!=null&&RaceTrack.Valid;
        /// <summary>True once the lights are green: the local car may drive.</summary>
        public bool RaceGreen=>RaceActive&&phase==Phase.Fighting&&IsFighting;
        public bool RaceResults=>RaceActive&&ResultsActive;
        public float RaceClock=>Match!=null?Match.Elapsed:remote?.match!=null?remote.match.elapsed+(phase==Phase.Fighting&&!ResultsActive?Time.unscaledTime-remoteReceivedAt:0):0;
        public int RaceLapsTarget=>Match!=null?Match.RaceLaps:remote?.match?.raceLaps??3;
        public float RaceTimeLimit=>Match!=null?Match.RaceTimeLimit:remote?.match?.raceLimit??0;
        public float RaceCountdown=>phase!=Phase.Ready?-1:networkClient&&remote!=null?(remote.waitingForPlayers?99:remote.countdownRemaining-(Time.unscaledTime-remoteReceivedAt)):(Match!=null&&(Match.NeedsMorePlayers||!multiplayer.AllPlayersInStage(ActiveScenePath,runId))?99:phaseUntil-Time.unscaledTime);
        public MayhemRaceShot[] RaceShots=>Match!=null?Match.RaceShotFrame():remote?.match?.raceShots;
        public IEnumerable<MayhemFighter> RaceFighters{get{if(Match!=null)return Match.Fighters.Values;return remote?.match?.fighters??Array.Empty<MayhemFighter>();}}
        public bool RaceTeams=>MayhemRules.TeamPlay(CurrentMission,true,false);
        public string PlayerName(ulong id)=>MayhemRaceBots.IsBot(id)?MayhemRaceBots.Name(id):multiplayer!=null?multiplayer.NameOf(id):"Player";
        public void RaceFire(ulong id,WeaponKind kind){if(IsAuthority&&IsFighting)Match?.RaceFire(id,kind);}
        public void RequestRaceFire(WeaponKind kind){if(!networkClient)RaceFire(LocalId,kind);else multiplayer.SendRaceFire(kind);}
        public void FillRacePose(MayhemMultiplayer.PoseFrame pose){if(raceDriver!=null)raceDriver.Fill(pose);}
        public void ShowRacePose(MayhemMultiplayer.PoseFrame pose){if(raceDriver!=null)raceDriver.ShowRemote(pose);}
        public void RaceBlast(Vector3 point){Burst(point);PlayAt(downClip,point,.55f);}
        public void RaceSound(bool boost){Play(boost?startClip:pickupClip,boost?1.6f:1.3f);}
        public void RaceNotice(string text,Color color){Notice(text,color);}
        string RaceBriefing(MayhemMission mission)
        {
            int laps=Match!=null?Match.RaceLaps:3;
            string goal=mission==MayhemMission.FastestLap?"Set the best lap in 5 minutes":mission==MayhemMission.Elimination?"Last car is out every lap":mission==MayhemMission.BattleRace?"Weapons on. A wreck is out":mission==MayhemMission.TeamRace?"Blue v red. Places score team points":mission==MayhemMission.CheckpointRush?"Beat the clock. Checkpoints add time":laps+" laps. First home wins";
            return MayhemRules.RaceName(mission).ToUpperInvariant()+"\n"+goal;
        }
        string RaceStatusLine()
        {
            var f=LocalFighter;if(f==null)return "";int cars=0;foreach(var _ in RaceFighters)cars++;
            if(f.raceOut)return "OUT / place "+f.place+" of "+cars;
            int laps=RaceLapsTarget;return "P"+f.place+" / "+cars+(laps>0?"   LAP "+Mathf.Min(f.lap+1,laps)+" / "+laps:"   LAPS "+f.lap);
        }
        void UpdateRaceBar(MayhemFighter f)
        {
            if(f==null)return;int laps=RaceLapsTarget;float limit=RaceTimeLimit;
            if(CurrentMission==MayhemMission.CheckpointRush){shipCount.text=Mathf.CeilToInt(f.raceTimer)+" s";shipFill.fillAmount=Mathf.Clamp01(f.raceTimer/60f);return;}
            if(limit>0){float left=Mathf.Max(0,limit-RaceClock);shipCount.text=MayhemRace.Time(left)+" left";shipFill.fillAmount=Mathf.Clamp01(left/limit);return;}
            shipCount.text="LAP "+Mathf.Min(f.lap+1,Mathf.Max(1,laps))+" / "+laps;shipFill.fillAmount=Mathf.Clamp01((float)f.lap/Mathf.Max(1,laps));
        }
        string RaceItemText(MayhemFighter f)=>f==null?"":f.raceRockets+f.raceMines>0?"ROCKETS "+f.raceRockets+" (A)   MINES "+f.raceMines+" (X)":"No weapon / drive through ? boxes";
        string RacePickupText(int item)=>item==(int)WeaponKind.Rocket?"HOMING ROCKET! Press A to fire":item==(int)WeaponKind.Mine?"MINE! Press X to drop it behind you":"Weapon collected";
        string RaceStandingsSuffix()=>RaceActive?"\n\n"+(Match!=null?Match.Result:remote?.match?.result??""):"";
        string RaceStatusText()
        {
            var f=LocalFighter;if(f==null||ResultsActive)return null;
            if(f.raceOut&&phase==Phase.Fighting)return null;
            if(!f.Alive&&!f.raceOut){float clock=networkClient&&remote?.match!=null?remote.match.clock+Time.unscaledTime-remoteReceivedAt:Time.unscaledTime;return "WRECKED!\nBack on the track in "+Mathf.CeilToInt(Mathf.Max(0,f.respawnAt-clock));}
            return null;
        }
    }
    // ---------------------------------------------------------------- Pickup visuals
    public sealed partial class MayhemMissionWorld
    {
        public void PrepareRace(Bounds bounds,MayhemStage stage)
        {
            Clear();ReadDefenceLayout(stage);CourseBounds=bounds;CourseArea=bounds.size.x*bounds.size.z;ReadPvpSpawns(stage,false);
            var track=FindAnyObjectByType<MayhemRaceTrack>();BaseA=BaseB=track!=null&&track.Valid?track.Point(0):bounds.center;SpawnPoints.Add(BaseA);SpawnPoints.Add(BaseB);Ready=true;
        }
        static bool RaceKind(MayhemPropKind kind)=>kind==MayhemPropKind.RaceItem||kind==MayhemPropKind.RaceShield||kind==MayhemPropKind.RaceLife||kind==MayhemPropKind.RaceMine;
        TextMesh RaceLabel(Transform parent,string text,Vector3 position,Color color,float size)
        {var go=new GameObject("Label");go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;var mesh=go.AddComponent<TextMesh>();mesh.text=text;mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;mesh.fontSize=48;mesh.characterSize=size;mesh.color=color;mesh.fontStyle=FontStyle.Bold;return mesh;}
        bool BuildRaceProp(Transform root,MayhemPropFrame prop)
        {
            var kind=(MayhemPropKind)prop.kind;if(!RaceKind(kind))return false;
            if(kind==MayhemPropKind.RaceMine)
            {
                Shape(root,"Mine body",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.9f,.08f,.9f),new Color(.12f,.13f,.15f));
                Shape(root,"Mine ring",PrimitiveType.Cylinder,Vector3.up*.05f,new Vector3(.6f,.05f,.6f),new Color(1,.55f,.1f));
                Shape(root,"Mine light",PrimitiveType.Sphere,Vector3.up*.14f,Vector3.one*.18f,Color.red);return true;
            }
            var spin=new GameObject("Race spin").transform;spin.SetParent(root,false);
            Shape(root,"Glow ring",PrimitiveType.Cylinder,Vector3.down*1.05f,new Vector3(2.4f,.02f,2.4f),kind==MayhemPropKind.RaceItem?new Color(1,.3f,.9f):kind==MayhemPropKind.RaceShield?new Color(.15f,.7f,1):new Color(.3f,1,.4f));
            if(kind==MayhemPropKind.RaceItem)
            {
                Shape(spin,"Weapon box",PrimitiveType.Cube,Vector3.zero,Vector3.one*1.1f,new Color(.95f,.25f,.85f));
                Shape(spin,"Box edge",PrimitiveType.Cube,Vector3.zero,new Vector3(1.16f,.14f,1.16f),new Color(1,.85f,.2f));
                for(int side=0;side<4;side++){var label=RaceLabel(spin,"?",Quaternion.Euler(0,side*90,0)*new Vector3(0,0,-.57f),Color.white,.09f);label.transform.localRotation=Quaternion.Euler(0,side*90,0);}
            }
            else if(kind==MayhemPropKind.RaceShield)
            {
                var hex=Shape(spin,"Shield disc",PrimitiveType.Cylinder,Vector3.zero,new Vector3(1.2f,.08f,1.2f),new Color(.2f,.75f,1));hex.transform.localRotation=Quaternion.Euler(90,0,0);
                var inner=Shape(spin,"Shield core",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.75f,.1f,.75f),new Color(.8f,.95f,1));inner.transform.localRotation=Quaternion.Euler(90,0,0);
                RaceLabel(root,"SHIELD",Vector3.up*1.05f,new Color(.4f,.85f,1),.05f);
            }
            else
            {
                Shape(spin,"Repair kit",PrimitiveType.Cube,Vector3.zero,new Vector3(1.1f,.8f,.6f),Color.white);
                Shape(spin,"Red cross",PrimitiveType.Cube,Vector3.zero,new Vector3(.5f,.14f,.64f),Color.red);Shape(spin,"Red cross",PrimitiveType.Cube,Vector3.zero,new Vector3(.14f,.5f,.64f),Color.red);
                RaceLabel(root,"LIFE",Vector3.up*1.05f,new Color(.4f,1,.5f),.05f);
            }
            return true;
        }
        void AnimateRaceProp(Transform visual,MayhemPropFrame prop,VisualParts parts)
        {
            var kind=(MayhemPropKind)prop.kind;if(!RaceKind(kind))return;
            if(kind==MayhemPropKind.RaceMine){var light=parts.mineLight;if(light!=null)light.gameObject.SetActive(Mathf.Repeat(Time.time*2.5f,1)<.5f);return;}
            var spin=parts.spin;if(spin!=null){spin.localRotation=Quaternion.Euler(0,Time.time*90,0);spin.localPosition=Vector3.up*Mathf.Sin(Time.time*2.2f+prop.id)*.12f;}
            if(game!=null&&game.Player!=null)foreach(var label in parts.faceLabels)if(label.gameObject.activeInHierarchy)label.transform.rotation=Quaternion.LookRotation(label.transform.position-game.Player.View.position);
        }
    }
    // ---------------------------------------------------------------- Network
    public sealed partial class MayhemMultiplayer
    {
        public void SendRaceFire(WeaponKind weapon){if(Connected&&!IsHost)Send(0,new Message{kind=weapon==WeaponKind.Mine?"racemine":"racefire"});else game.RaceFire(LocalId,weapon);}
        public string NameOf(ulong id)
        {
            if(id==LocalId)return LocalDisplayName;
            if(MayhemRaceBots.IsBot(id))return MayhemRaceBots.Name(id);
            if(playerNames.TryGetValue(id,out var name)&&!string.IsNullOrEmpty(name))return name;
            if(remoteLobby?.joined!=null)for(int i=0;i<remoteLobby.joined.Length;i++)if(remoteLobby.joined[i]==id&&remoteLobby.names!=null&&i<remoteLobby.names.Length&&!string.IsNullOrEmpty(remoteLobby.names[i]))return remoteLobby.names[i];
            return "Player "+(id+1);
        }
    }
    public sealed partial class MayhemPlayer
    {
        /// <summary>While you hold a steering wheel the guns go away and you get mittens (see MayhemPlayerMittens).</summary>
        public void SetDrivingHands(bool driving){drivingMittens=driving;}
    }
}
