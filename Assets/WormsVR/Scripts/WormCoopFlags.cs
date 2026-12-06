using System;
using UnityEngine;
namespace WormsVR
{
    public sealed partial class WormMatch
    {
        void AlienFlagEvent(WormPropFrame flag,WormFlagAction action)
        {
            flagEvents.Add(new WormFlagEvent{serial=++flagSerial,flagTeam=flag.team,actorTeam=1,actor=ulong.MaxValue,action=(int)action,time=Time.unscaledTime});if(flagEvents.Count>16)flagEvents.RemoveAt(0);
        }
        void DropAlienFlag(WormRaider alien)
        {
            foreach(var flag in Props)if(flag.kind==(int)WormPropKind.Flag&&flag.alienCarrier==alien.Id)
            {flag.position=alien.transform.position-Vector3.up*.7f;flag.alienCarrier=-1;AlienFlagEvent(flag,WormFlagAction.Dropped);}
        }
        void TickCoopFlags()
        {
            if(Pvp||Mission!=WormMission.HiddenFlag)return;
            var ours=Props.Find(p=>p.kind==(int)WormPropKind.Flag&&p.team==0);var theirs=Props.Find(p=>p.kind==(int)WormPropKind.Flag&&p.team==1);if(ours==null||theirs==null)return;
            if(ours.alienCarrier>=0)
            {
                if(aliens.TryGet(ours.alienCarrier,out var carrier))
                {
                    ours.position=carrier.transform.position-Vector3.up*.7f;
                    bool enemyHome=theirs.carrier==ulong.MaxValue&&theirs.alienCarrier<0&&Vector3.Distance(theirs.position,theirs.home)<.1f;
                    aliens.Order(carrier.Id,theirs.home+Vector3.up*2.1f);
                    if(enemyHome&&Vector3.Distance(carrier.transform.position,theirs.home+Vector3.up*2.1f)<3)
                    {AlienFlagEvent(ours,WormFlagAction.Captured);Fail("Aliens captured your flag!");return;}
                }
                else {ours.alienCarrier=-1;AlienFlagEvent(ours,WormFlagAction.Dropped);}
            }
            foreach(var alien in aliens.Actors())
            {
                if(alien.Id==ours.alienCarrier)continue;
                bool theirFlagDropped=theirs.carrier==ulong.MaxValue&&Vector3.Distance(theirs.position,theirs.home)>.1f;
                if(theirFlagDropped&&Vector3.Distance(alien.transform.position,theirs.position+Vector3.up*1.4f)<2.5f&&WormGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),alien.transform.position,theirs.position))
                {theirs.position=theirs.home;AlienFlagEvent(theirs,WormFlagAction.Returned);}
                Vector3 goal;
                if(alien.Id%3==0)goal=theirs.position+new Vector3(Mathf.Sin(Elapsed*.35f+alien.Id)*7,3,Mathf.Cos(Elapsed*.35f+alien.Id)*7);
                else if(theirs.carrier!=ulong.MaxValue&&Fighters.TryGetValue(theirs.carrier,out var thief))goal=thief.position+Vector3.up*2;
                else if(ours.alienCarrier>=0&&aliens.TryGet(ours.alienCarrier,out var leader))goal=leader.transform.position+new Vector3(Mathf.Sin(alien.Id)*4,1,Mathf.Cos(alien.Id)*4);
                else goal=ours.position+Vector3.up*1.4f;
                aliens.Order(alien.Id,goal);
                if(ours.alienCarrier<0&&ours.carrier==ulong.MaxValue&&Vector3.Distance(alien.transform.position,ours.position+Vector3.up*1.4f)<2.3f&&WormGeometry.ClearSight(game.gameObject.scene.GetPhysicsScene(),alien.transform.position,ours.position))
                {ours.alienCarrier=alien.Id;AlienFlagEvent(ours,WormFlagAction.Taken);}
            }
        }
    }
}
