using System;
using UnityEngine;
namespace WormsVR
{
    public enum WormMission {Random=-1,Invasion,HiddenFlag,Sabotage,Convoy,Football,Zombies}
    public enum WormRoomMode {Cooperative,PlayerVersusPlayer}
    public enum WormFlagAction {Taken,Dropped,Returned,Captured}
    [Serializable]public sealed class WormFlagEvent
    {public int serial,flagTeam,actorTeam,action;public ulong actor;public float time;}
    public static class WormTeamVisuals
    {
        public static Color ColorFor(int team)=>team==0?new Color(.12f,.62f,1):team==1?new Color(1,.17f,.22f):team==2?new Color(1,.65f,.12f):new Color(.73f,.3f,1);
        public static string FlagMessage(WormFlagEvent entry,ulong localId,int team,bool pvp)
        {
            var action=(WormFlagAction)entry.action;
            if(!pvp&&entry.flagTeam==0)return action==WormFlagAction.Taken?"ALIENS TOOK YOUR FLAG!":action==WormFlagAction.Captured?"ALIENS CAPTURED YOUR FLAG!":action==WormFlagAction.Dropped?"YOUR FLAG WAS DROPPED! Recover it.":"Your flag is safely home.";
            if(!pvp)return action==WormFlagAction.Taken?(entry.actor==localId?"You found the flag! Bring it home.":"Your teammate found the flag!"):action==WormFlagAction.Dropped?"Flag dropped! Recover it.":action==WormFlagAction.Returned?"Flag returned.":"Flag captured!";
            bool yours=entry.flagTeam==team,ourAction=entry.actorTeam==team;
            if(action==WormFlagAction.Taken)return yours?"ENEMY TOOK YOUR FLAG!":ourAction?(entry.actor==localId?"You took the enemy flag. Bring it home!":"Your team took the enemy flag!"):"Flag taken.";
            if(action==WormFlagAction.Captured)return yours?"ENEMY CAPTURED YOUR FLAG!":ourAction?"YOUR TEAM CAPTURED THE ENEMY FLAG!":"Flag captured.";
            if(action==WormFlagAction.Returned)return yours?"Your flag is safely home.":"The enemy returned their flag.";
            return yours?"Your flag was dropped. Recover it!":ourAction?"Your team dropped the enemy flag!":"Enemy flag dropped.";
        }
    }
    public static class WormRules
    {
        public const int DeathmatchKills=10,ShieldPoints=10,LifePoints=5,AlienCount=20,FlagGuards=10;
        public const float ShieldTick=20,RespawnSeconds=10,GuardRespawnSeconds=20;
        public const int WeaponCount=6;
        public const float WeaponRespawnSeconds=45;
        public static int ZombiesForPlayers(int players)=>players<=1?8:Mathf.Clamp(Mathf.RoundToInt(10+(players-2)*40f/6),10,50);
        public static int PickupCopies(float courseArea,int players)=>Mathf.Clamp(Mathf.Max(6,Mathf.CeilToInt(courseArea/15000f),players*3),6,12);
        public static string MissionName(WormMission mission,bool pvp)=>mission==WormMission.Invasion?(pvp?"Deathmatch":"Alien invasion"):mission==WormMission.HiddenFlag?"Capture the hidden flag":mission==WormMission.Sabotage?"Sabotage":mission==WormMission.Football?"Paddle football":mission==WormMission.Zombies?"Zombie defence":"Convoy defence";
        public static string WeaponName(WeaponKind kind)=>kind==WeaponKind.Pulse?"Standard blaster":kind==WeaponKind.Scatter?"Scatter blaster":kind==WeaponKind.Rail?"Laser":kind==WeaponKind.Sniper?"Sniper rifle":kind==WeaponKind.Paint?"Paint cannon":"Rocket launcher";
        public static float Interval(WeaponKind kind)=>kind==WeaponKind.Pulse?.17f:kind==WeaponKind.Scatter?.32f:kind==WeaponKind.Rail?.1f:kind==WeaponKind.Sniper?1.3f:kind==WeaponKind.Paint?.12f:1.0f;
        public static int Supply(WeaponKind kind)=>kind==WeaponKind.Scatter?24:kind==WeaponKind.Sniper?10:kind==WeaponKind.Paint?160:kind==WeaponKind.Rocket?6:-1;
        public static int Damage(WeaponKind kind,bool alien)=>kind==WeaponKind.Sniper?(alien?10:ShieldPoints+LifePoints):kind==WeaponKind.Rocket?(alien?10:5):kind==WeaponKind.Scatter?3:1;
        public static WormMission ChooseMission(int seed,WormMission previous,WormMission[] available)
        {
            var choices=Array.FindAll(available,m=>m>=WormMission.Invasion&&m<=WormMission.Zombies&&m!=previous);
            if(choices.Length==0)choices=Array.FindAll(available,m=>m>=WormMission.Invasion&&m<=WormMission.Zombies);
            return choices.Length==0?WormMission.Invasion:choices[new System.Random(seed).Next(choices.Length)];
        }
    }
    [Serializable]public sealed class WormFighter
    {
        public ulong id;public int team,shield=10,life=5,kills,deaths,owned=1,equipped,spawnVersion;
        public int[] ammo={-1,0,0,0,0,0};
        public Vector3 position,spawn;public float respawnAt,nextShield,paintRefillAt,invulnerableUntil;
        public bool Alive=>life>0;
        public bool Owns(int gun)=>gun>=0&&gun<WormRules.WeaponCount&&(owned&(1<<gun))!=0;
        public void Give(WeaponKind kind){int gun=(int)kind;owned|=1<<gun;ammo[gun]=WormRules.Supply(kind);equipped=gun;}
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
            if(life==0){deaths++;respawnAt=now+WormRules.RespawnSeconds;owned=1;equipped=0;ammo=new[]{-1,0,0,0,0,0};}
            return true;
        }
        public bool Tick(float now)
        {
            if(!Alive)
            {
                if(now<respawnAt)return false;
                shield=10;life=5;position=spawn+Vector3.up*1.2f;spawnVersion++;nextShield=now+20;invulnerableUntil=now+2;return true;
            }
            if(nextShield<=0)nextShield=now+20;
            if(now>=nextShield){int ticks=1+Mathf.FloorToInt((now-nextShield)/20);shield=Mathf.Min(10,shield+ticks);nextShield+=ticks*20;}
            if(shield==10)nextShield=now+20;
            if(Owns((int)WeaponKind.Paint)&&ammo[(int)WeaponKind.Paint]==0&&paintRefillAt>0&&now>=paintRefillAt){ammo[(int)WeaponKind.Paint]=WormRules.Supply(WeaponKind.Paint);paintRefillAt=0;}
            return false;
        }
    }
}
