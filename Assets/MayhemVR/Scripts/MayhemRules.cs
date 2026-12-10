using System;
using UnityEngine;
namespace MayhemVR
{
    public enum MayhemMission {Random=-1,Invasion,HiddenFlag,Sabotage,Convoy,Football,Zombies,Deathmatch,Race,FastestLap,Elimination,BattleRace,TeamRace,CheckpointRush}
    public enum MayhemRoomMode {Cooperative,PlayerVersusPlayer}
    public enum MayhemFlagAction {Taken,Dropped,Returned,Captured}
    [Serializable]public sealed class MayhemFlagEvent
    {public int serial,flagTeam,actorTeam,action;public ulong actor;public float time;}
    public static class MayhemTeamVisuals
    {
        public static Color ColorFor(int team)=>team==0?new Color(.12f,.62f,1):team==1?new Color(1,.17f,.22f):team==2?new Color(1,.65f,.12f):new Color(.73f,.3f,1);
        public static string FlagMessage(MayhemFlagEvent entry,ulong localId,int team,bool pvp)
        {
            var action=(MayhemFlagAction)entry.action;
            if(!pvp&&entry.flagTeam==0)return action==MayhemFlagAction.Taken?"ALIENS TOOK YOUR FLAG!":action==MayhemFlagAction.Captured?"ALIENS CAPTURED YOUR FLAG!":action==MayhemFlagAction.Dropped?"YOUR FLAG WAS DROPPED! Recover it.":"Your flag is safely home.";
            if(!pvp)return action==MayhemFlagAction.Taken?(entry.actor==localId?"You found the flag! Bring it home.":"Your teammate found the flag!"):action==MayhemFlagAction.Dropped?"Flag dropped! Recover it.":action==MayhemFlagAction.Returned?"Flag returned.":"Flag captured!";
            bool yours=entry.flagTeam==team,ourAction=entry.actorTeam==team;
            if(action==MayhemFlagAction.Taken)return yours?"ENEMY TOOK YOUR FLAG!":ourAction?(entry.actor==localId?"You took the enemy flag. Bring it home!":"Your team took the enemy flag!"):"Flag taken.";
            if(action==MayhemFlagAction.Captured)return yours?"ENEMY CAPTURED YOUR FLAG!":ourAction?"YOUR TEAM CAPTURED THE ENEMY FLAG!":"Flag captured.";
            if(action==MayhemFlagAction.Returned)return yours?"Your flag is safely home.":"The enemy returned their flag.";
            return yours?"Your flag was dropped. Recover it!":ourAction?"Your team dropped the enemy flag!":"Enemy flag dropped.";
        }
    }
    public static class MayhemRules
    {
        public const int DeathmatchKills=10,ShieldPoints=10,LifePoints=5,AlienCount=20,FlagGuards=10;
        public const float ShieldTick=20,RespawnSeconds=10,GuardRespawnSeconds=20;
        public const int WeaponCount=8;
        public const float WeaponRespawnSeconds=45;
        public static int ZombiesForPlayers(int players)=>players<=1?8:Mathf.Clamp(Mathf.RoundToInt(10+(players-2)*40f/6),10,50);
        public static int PickupCopies(float courseArea,int players)=>Mathf.Clamp(Mathf.Max(6,Mathf.CeilToInt(courseArea/15000f),players*3),6,12);
        public static bool Arena(MayhemMission mission)=>mission==MayhemMission.Invasion||mission==MayhemMission.Deathmatch;
        public static bool IsRace(MayhemMission mission)=>mission>=MayhemMission.Race&&mission<=MayhemMission.CheckpointRush;
        /// <summary>Whether players are split into two teams. Only the team race (up to 4 v 4) does that among the race modes.</summary>
        public static bool TeamPlay(MayhemMission mission,bool pvp,bool teamDeathmatch)=>pvp&&(IsRace(mission)?mission==MayhemMission.TeamRace:!Arena(mission)||teamDeathmatch);
        public static string RaceName(MayhemMission mission)=>mission==MayhemMission.FastestLap?"Fastest lap":mission==MayhemMission.Elimination?"Elimination":mission==MayhemMission.BattleRace?"Battle race":mission==MayhemMission.TeamRace?"Team race":mission==MayhemMission.CheckpointRush?"Checkpoint rush":"Race";
        public static string MissionName(MayhemMission mission,bool pvp)=>IsRace(mission)?RaceName(mission):mission==MayhemMission.Deathmatch?"Deathmatch":mission==MayhemMission.Invasion?(pvp?"Deathmatch":"Alien invasion"):mission==MayhemMission.HiddenFlag?"Capture the hidden flag":mission==MayhemMission.Sabotage?"Find generators":mission==MayhemMission.Football?"Paddle football":mission==MayhemMission.Zombies?"Zombie defence":"Convoy defence";
        public static bool Throwable(WeaponKind kind)=>kind==WeaponKind.Grenade||kind==WeaponKind.Mine;
        public static string WeaponName(WeaponKind kind)=>kind==WeaponKind.Grenade?"Hand grenades":kind==WeaponKind.Mine?"Proximity mines":kind==WeaponKind.Pulse?"Standard blaster":kind==WeaponKind.Scatter?"Scatter blaster":kind==WeaponKind.Rail?"Laser":kind==WeaponKind.Sniper?"Sniper rifle":kind==WeaponKind.Paint?"Paint cannon":"Rocket launcher";
        public static float Interval(WeaponKind kind)=>Throwable(kind)?.7f:kind==WeaponKind.Pulse?.17f:kind==WeaponKind.Scatter?.32f:kind==WeaponKind.Rail?.1f:kind==WeaponKind.Sniper?1.3f:kind==WeaponKind.Paint?.12f:1.0f;
        public static int Supply(WeaponKind kind)=>kind==WeaponKind.Grenade?4:kind==WeaponKind.Mine?3:kind==WeaponKind.Scatter?24:kind==WeaponKind.Sniper?10:kind==WeaponKind.Paint?160:kind==WeaponKind.Rocket?6:-1;
        public static int Damage(WeaponKind kind,bool alien)=>Throwable(kind)?(alien?10:kind==WeaponKind.Mine?12:8):kind==WeaponKind.Sniper?(alien?10:ShieldPoints+LifePoints):kind==WeaponKind.Rocket?(alien?10:5):kind==WeaponKind.Scatter?3:1;
        public static MayhemMission ChooseMission(int seed,MayhemMission previous,MayhemMission[] available)
        {
            var choices=Array.FindAll(available,m=>m>=MayhemMission.Invasion&&m<=MayhemMission.CheckpointRush&&m!=previous);
            if(choices.Length==0)choices=Array.FindAll(available,m=>m>=MayhemMission.Invasion&&m<=MayhemMission.CheckpointRush);
            return choices.Length==0?MayhemMission.Invasion:choices[new System.Random(seed).Next(choices.Length)];
        }
    }
    [Serializable]public sealed class MayhemFighter
    {
        public ulong id;public int team,shield=10,life=5,kills,deaths,owned=1,equipped,spawnVersion;
        public int maxShield=10,maxLife=5;
        // Racing: the host fills these in; clients read them from snapshots for the dashboard.
        public string name="";public int lap,racePoint,raceTotal,place,raceItem=-1,raceRockets,raceMines,checkpoint;public float lapStart,lastLap,bestLap,finishTime=-1,raceTimer;[NonSerialized]public float raceCarry;public bool raceOut;
        public int[] ammo={-1,0,0,0,0,0,0,0};
        public Vector3 position,spawn;public float spawnYaw,respawnAt,nextShield,paintRefillAt,invulnerableUntil;
        public bool Alive=>life>0;
        public bool Owns(int gun)=>gun>=0&&gun<MayhemRules.WeaponCount&&(owned&(1<<gun))!=0;
        public void Give(WeaponKind kind){int gun=(int)kind;owned|=1<<gun;ammo[gun]=MayhemRules.Supply(kind);equipped=gun;}
        public bool Consume(WeaponKind kind,float now)
        {
            int gun=(int)kind;if(!Alive||!Owns(gun))return false;
            if(ammo[gun]<0)return true;if(ammo[gun]<=0)return false;
            ammo[gun]--;if(kind==WeaponKind.Paint&&ammo[gun]==0)paintRefillAt=now+3;return true;
        }
        public bool Hit(int units,float now)
        {
            if(!Alive||now<invulnerableUntil||units<=0)return false;
            int absorbed=Mathf.Min(shield,Mathf.Max(0,units));shield-=absorbed;life=Mathf.Max(0,life-(units-absorbed));
            if(life==0){deaths++;respawnAt=now+MayhemRules.RespawnSeconds;owned=1;equipped=0;ammo=new[]{-1,0,0,0,0,0,0,0};}
            return true;
        }
        public bool Tick(float now)
        {
            if(!Alive)
            {
                if(now<respawnAt)return false;
                shield=maxShield;life=maxLife;position=spawn+Vector3.up*1.2f;spawnVersion++;nextShield=now+20;invulnerableUntil=now+2;return true;
            }
            if(nextShield<=0)nextShield=now+20;
            if(now>=nextShield){int ticks=1+Mathf.FloorToInt((now-nextShield)/20);shield=Mathf.Min(maxShield,shield+ticks);nextShield+=ticks*20;}
            if(shield==maxShield)nextShield=now+20;
            if(Owns((int)WeaponKind.Paint)&&ammo[(int)WeaponKind.Paint]==0&&paintRefillAt>0&&now>=paintRefillAt){ammo[(int)WeaponKind.Paint]=MayhemRules.Supply(WeaponKind.Paint);paintRefillAt=0;}
            return false;
        }
    }
}
