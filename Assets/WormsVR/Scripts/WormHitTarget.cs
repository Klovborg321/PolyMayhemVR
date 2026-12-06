using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    public sealed class WormHitTarget:MonoBehaviour
    {
        public WormGame game;public ulong actor;public int index,team;public bool isPlayer;
        public bool Hit(ulong shooter,WeaponKind weapon,Vector3 origin)=>game!=null&&game.ResolveHit(this,shooter,weapon,origin);
        static readonly HashSet<WormHitTarget> live=new HashSet<WormHitTarget>();
        void OnEnable()=>live.Add(this);
        void OnDisable()=>live.Remove(this);
        /// <summary>The active player hit volume for actor, or the active target of the mission prop with this index.</summary>
        public static WormHitTarget Find(bool player,ulong actor,int index)
        {foreach(var target in live)if(target!=null&&target.isPlayer==player&&(player?target.actor==actor:target.index==index))return target;return null;}
    }
}