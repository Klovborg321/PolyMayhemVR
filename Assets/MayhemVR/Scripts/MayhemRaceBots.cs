using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    /// <summary>
    /// Computer drivers for racing on your own. When a race starts with one player on the grid, the host adds bot cars to
    /// fill it up. Bots are ordinary fighters (laps, places, pickups, rockets and mines all work for them) whose position the
    /// host moves along the track. Every machine draws them from the fighter list, like other players' cars.
    /// </summary>
    public static class MayhemRaceBots
    {
        public const ulong FirstId=1UL<<40;
        public const int SoloCars=6;
        public static bool IsBot(ulong id)=>id>=FirstId&&id<FirstId+MayhemRace.MaxCars;
        static readonly string[] Names={"Turbo Tina","Rusty","Nitro Ned","Skid Kid","Blaze","Max Throttle","Dizzy","Gravel Gus"};
        public static string Name(ulong id)=>Names[(int)((id-FirstId)%(ulong)Names.Length)];
    }
    public sealed partial class MayhemMatch
    {
        sealed class Bot{public float along,speed,lane,laneTarget,skill,nextLaneChange,fireAt=-1,boostUntil,bumpedUntil;public bool wrecked;}
        readonly Dictionary<ulong,Bot> bots=new Dictionary<ulong,Bot>();
        /// <summary>Called at the start of each race: clears last race's bots and fills the grid if you race alone.</summary>
        void SetUpBots()
        {
            foreach(var id in new List<ulong>(bots.Keys))RemovePlayer(id);bots.Clear();
            var t=Track;if(t==null||!t.Valid||Mission==MayhemMission.CheckpointRush)return;
            int humans=0;foreach(var f in Fighters.Values)if(!MayhemRaceBots.IsBot(f.id))humans++;
            if(humans!=1)return;
            for(int i=0;i<MayhemRaceBots.SoloCars-1;i++)
            {
                ulong id=MayhemRaceBots.FirstId+(ulong)i;var f=AddPlayer(id);
                // Mixed field: a couple of quick ones, a couple you can beat.
                var bot=new Bot{skill=.93f+.03f*((i*3)%5)+(float)random.NextDouble()*.02f};
                f.spawn=RaceSpawn(id);f.spawnYaw=RaceSpawnYaw();
                int index=t.Nearest(f.spawn,out _);bot.along=index;bot.lane=bot.laneTarget=Vector3.Dot(f.spawn-t.Point(index),t.Right(index));
                f.position=GroundAt(f.spawn)+Vector3.up*.47f;bots[id]=bot;
            }
        }
        void TickBots(float dt)
        {
            var t=Track;if(t==null||!t.Valid||bots.Count==0)return;int n=t.Count;
            MayhemFighter human=null;foreach(var f in Fighters.Values)if(!MayhemRaceBots.IsBot(f.id)){human=f;break;}
            foreach(var pair in bots)
            {
                if(!Fighters.TryGetValue(pair.Key,out var f))continue;var bot=pair.Value;
                if(f.raceOut||f.finishTime>=0&&f.lap>=RaceLaps+1){bot.speed=Mathf.MoveTowards(bot.speed,0,20*dt);}
                if(!f.Alive){bot.wrecked=true;bot.speed=0;continue;}
                if(bot.wrecked){bot.wrecked=false;bot.along=f.racePoint;bot.speed=0;}
                int i=Mathf.FloorToInt(bot.along);
                // Corner speed: look a few points ahead and slow down for the sharpest bend coming up.
                float bend=0;for(int k=2;k<=14;k+=3)bend=Mathf.Max(bend,Vector3.Angle(t.Forward(i+k-2),t.Forward(i+k+2)));
                float target=Mathf.Lerp(47,23,Mathf.InverseLerp(4,40,bend))*bot.skill;
                // Rubber band, so the race stays close: bots far ahead ease off, bots far behind push harder.
                if(human!=null){float gap=f.raceTotal-human.raceTotal;target*=gap>60?.9f:gap>25?.97f:gap<-60?1.18f:gap<-25?1.09f:1;}
                if(Elapsed<bot.boostUntil)target=Mathf.Max(target,58*bot.skill);
                if(Elapsed<bot.bumpedUntil)target*=.7f;
                if(f.raceOut)target=0;
                bot.speed=Mathf.MoveTowards(bot.speed,target,(bot.speed<target?14:22)*dt);
                float segment=Mathf.Max(.5f,Vector3.Distance(t.Point(i),t.Point(i+1)));bot.along+=bot.speed*dt/segment;if(bot.along>=n)bot.along-=n;
                // Racing line: drift to the inside of the bend coming up, back out on the straights, with a little wander.
                float edge=t.roadWidth*.32f;
                var now=t.Forward(i);var later=t.Forward(i+10);float turn=now.x*later.z-now.z*later.x;
                float line=-Mathf.Clamp(turn*2.2f,-1,1)*edge;
                if(Elapsed>bot.nextLaneChange){bot.laneTarget=((float)random.NextDouble()*2-1)*edge*.5f;bot.nextLaneChange=Elapsed+3+(float)random.NextDouble()*5;}
                float wanted=Mathf.Abs(line)>edge*.25f?line:bot.laneTarget;
                // Boost pads ahead: line up with one and take it.
                foreach(var pad in t.BoostPads)
                {
                    int ahead=t.Delta(i,pad.index);
                    if(ahead>=0&&ahead<22){wanted=pad.offset;if(ahead<=1&&Mathf.Abs(bot.lane-pad.offset)<2.6f&&Elapsed>bot.boostUntil+1)bot.boostUntil=Elapsed+2.2f;break;}
                }
                // Weapon boxes when empty-handed.
                if(f.raceRockets+f.raceMines<2)foreach(var box in t.ItemBoxes){int ahead=t.Delta(i,box.index);if(ahead>=0&&ahead<16){float best=float.MaxValue;foreach(var other in t.ItemBoxes)if(other.index==box.index&&Mathf.Abs(other.offset-bot.lane)<best){best=Mathf.Abs(other.offset-bot.lane);wanted=other.offset;}break;}}
                // Traffic: move over when a car is just ahead, and back off after a bump.
                foreach(var other in Fighters.Values)
                {
                    if(other.id==f.id||!other.Alive||other.raceOut)continue;var d=other.position-f.position;float ahead=Vector3.Dot(d,now);float side=Vector3.Dot(d,t.Right(i));
                    if(ahead>0&&ahead<14&&Mathf.Abs(side)<2.6f){wanted=side>0?bot.lane-3.2f:bot.lane+3.2f;wanted=Mathf.Clamp(wanted,-edge*1.1f,edge*1.1f);}
                    if(d.sqrMagnitude<3.2f*3.2f&&!MayhemRaceBots.IsBot(other.id))bot.bumpedUntil=Elapsed+.8f;
                }
                bot.lane=Mathf.MoveTowards(bot.lane,wanted,(2+bot.speed*.08f)*dt);
                float frac=bot.along-Mathf.Floor(bot.along);i=Mathf.FloorToInt(bot.along);
                // Sit on the road surface itself (the centre line can be below the deck), so bot cars do not hover.
                f.position=GroundAt(Vector3.Lerp(t.Lateral(i,bot.lane),t.Lateral(i+1,bot.lane),frac))+Vector3.up*.47f;
                // Weapons: use what they pick up after a moment.
                if(f.raceRockets+f.raceMines>0){if(bot.fireAt<0)bot.fireAt=Elapsed+1.5f+(float)random.NextDouble()*4;else if(Elapsed>=bot.fireAt){bot.fireAt=-1;RaceFire(f.id,f.raceRockets>0&&(f.raceMines==0||random.NextDouble()<.6)?WeaponKind.Rocket:WeaponKind.Mine);}}
            }
        }
        /// <summary>A bot's car speed, for the engine sound and the wheels.</summary>
        public float BotSpeed(ulong id)=>bots.TryGetValue(id,out var b)?b.speed:0;
    }
}
