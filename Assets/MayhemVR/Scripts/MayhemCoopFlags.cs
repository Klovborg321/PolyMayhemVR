using System;
using UnityEngine;
namespace MayhemVR
{
    public sealed partial class MayhemMatch
    {
        readonly System.Collections.Generic.List<MayhemRaider> flagActors=new System.Collections.Generic.List<MayhemRaider>(8);
        void AlienFlagEvent(MayhemPropFrame flag,MayhemFlagAction action)
        {
            flagEvents.Add(new MayhemFlagEvent{serial=++flagSerial,flagTeam=flag.team,actorTeam=1,actor=ulong.MaxValue,action=(int)action,time=Time.unscaledTime});if(flagEvents.Count>16)flagEvents.RemoveAt(0);
        }
        void DropAlienFlag(MayhemRaider alien)
        {
            foreach(var flag in Props)if(flag.kind==(int)MayhemPropKind.Flag&&flag.alienCarrier==alien.Id)
            {flag.position=alien.transform.position-Vector3.up*.7f;flag.alienCarrier=-1;AlienFlagEvent(flag,MayhemFlagAction.Dropped);}
        }
        public int FlagAlienLimit=>Mathf.Clamp(Fighters.Count,1,MayhemSessionSettings.MaxPlayers);
        void TickFlagAlienPopulation()
        {
            int limit=FlagAlienLimit;
            while(aliens.Count>limit){var actors=aliens.Actors();var alien=actors[actors.Count-1];DropAlienFlag(alien);aliens.Retire(alien.Id);}
            while(guardReturns.Count>Mathf.Max(0,limit-aliens.Count))guardReturns.Dequeue();
            while(guardReturns.Count>0&&guardReturns.Peek()<=Elapsed&&aliens.Count<limit){if(!SpawnAlien(FlagHome()))break;guardReturns.Dequeue();}
            if(Elapsed<nextSpawn)return;nextSpawn=Elapsed+1.1f;
            while(aliens.Count+guardReturns.Count<limit){if(!SpawnAlien(FlagHome()))break;Spawned++;}
        }
        void TickCoopFlags()
        {
            if(Pvp||Mission!=MayhemMission.HiddenFlag)return;
            var ours=Props.Find(p=>p.kind==(int)MayhemPropKind.Flag&&p.team==0);var theirs=Props.Find(p=>p.kind==(int)MayhemPropKind.Flag&&p.team==1);if(ours==null||theirs==null)return;
            if(ours.alienCarrier>=0)
            {
                if(aliens.TryGet(ours.alienCarrier,out var carrier))
                {
                    ours.position=carrier.transform.position-Vector3.up*.7f;
                    bool enemyHome=theirs.carrier==ulong.MaxValue&&theirs.alienCarrier<0&&Vector3.Distance(theirs.position,theirs.home)<.1f;
                    aliens.Order(carrier.Id,theirs.home+Vector3.up*2.1f);
                    if(enemyHome&&Vector3.Distance(carrier.transform.position,theirs.home+Vector3.up*2.1f)<3)
                    {AlienFlagEvent(ours,MayhemFlagAction.Captured);Fail("Aliens captured your flag!");return;}
                }
                else {ours.alienCarrier=-1;AlienFlagEvent(ours,MayhemFlagAction.Dropped);}
            }
            flagActors.Clear();flagActors.AddRange(aliens.Actors());flagActors.Sort((a,b)=>a.Id.CompareTo(b.Id));flagActors.RemoveAll(a=>a.Id==ours.alienCarrier);
            // A player carrying the aliens' flag raises the alarm: every alien knows where the thief is and hunts them.
            MayhemFighter thief=null;if(theirs.carrier!=ulong.MaxValue&&Fighters.TryGetValue(theirs.carrier,out var carrierFighter)&&carrierFighter.Alive)thief=carrierFighter;
            bool ourFlagLoose=ours.alienCarrier<0&&ours.carrier==ulong.MaxValue;
            bool theirFlagLoose=theirs.carrier==ulong.MaxValue&&theirs.alienCarrier<0&&Vector3.Distance(theirs.position,theirs.home)>.1f;
            // At least half the aliens (and always one) go for the players' flag while it is free to take.
            // During a flag theft the rest hunt the thief, but with three or more aliens one still goes for the flag.
            int attackers=!ourFlagLoose?0:thief==null?Mathf.Max(1,(flagActors.Count+1)/2):flagActors.Count>=3?1:0;
            for(int index=0;index<flagActors.Count;index++)
            {
                var alien=flagActors[index];
                bool theirFlagDropped=theirFlagLoose;
                if(theirFlagDropped&&Vector3.Distance(alien.transform.position,theirs.position+Vector3.up*1.4f)<2.5f&&MayhemGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),alien.transform.position,theirs.position))
                {theirs.position=theirs.home;AlienFlagEvent(theirs,MayhemFlagAction.Returned);theirFlagLoose=false;}
                Vector3 goal;int role=(alien.Id+(int)(Elapsed/(7+alien.Id%4)))%4;float angle=alien.Id*2.39996f+Elapsed*(.19f+alien.Id%3*.045f);var spread=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                if(index<attackers)goal=ours.position+Vector3.up*1.4f;
                else if(thief!=null){aliens.Alert(alien.Id,thief.position);goal=thief.position+spread*(3+alien.Id%3*2)+Vector3.up*(2+alien.Id%3);}
                else if(theirFlagLoose&&index==flagActors.Count-1&&flagActors.Count>1)goal=theirs.position+Vector3.up*1.4f; // one alien recovers their dropped flag
                else if(role==0)goal=theirs.home+spread*(10+alien.Id%3*4)+Vector3.up*(3+alien.Id%4);
                else if(role==1){float distance=Vector3.Distance(alien.transform.position,ours.position);goal=ours.position+(distance>12?spread*9:Vector3.zero)+Vector3.up*1.4f;}
                else if(role==2)goal=Vector3.Lerp(ours.home,theirs.home,.25f+(alien.Id%4)*.16f)+spread*18+Vector3.up*(3+alien.Id%3);
                else goal=ours.position+spread*(12+alien.Id%4*3)+Vector3.up*(3+alien.Id%3);
                foreach(var other in aliens.Actors())if(other.Id!=alien.Id){var away=alien.transform.position-other.transform.position;float distance=away.magnitude;if(distance>0&&distance<9)goal+=away.normalized*(9-distance)*1.6f;}
                aliens.Order(alien.Id,goal);
                if(ours.alienCarrier<0&&ours.carrier==ulong.MaxValue&&Vector3.Distance(alien.transform.position,ours.position+Vector3.up*1.4f)<2.3f&&MayhemGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),alien.transform.position,ours.position))
                {ours.alienCarrier=alien.Id;AlienFlagEvent(ours,MayhemFlagAction.Taken);}
            }
        }
    }
}
