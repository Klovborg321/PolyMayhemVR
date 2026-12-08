using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormHitTarget")]
    public sealed class MayhemHitTarget:MonoBehaviour
    {
        public MayhemGame game;public ulong actor;public int index,team;public bool isPlayer;
        public bool Hit(ulong shooter,WeaponKind weapon,Vector3 origin)=>game!=null&&game.ResolveHit(this,shooter,weapon,origin);
        /// <summary>In shield-free modes every scatter pellet that hits a player counts as its own hit.</summary>
        public bool CountsEachPellet=>isPlayer&&game!=null&&game.Match!=null&&game.Match.ShieldFree;
        static readonly HashSet<MayhemHitTarget> live=new HashSet<MayhemHitTarget>();
        void OnEnable()=>live.Add(this);
        void OnDisable()=>live.Remove(this);
        /// <summary>The active player hit volume for actor, or the active target of the mission prop with this index.</summary>
        public static MayhemHitTarget Find(bool player,ulong actor,int index)
        {foreach(var target in live)if(target!=null&&target.isPlayer==player&&(player?target.actor==actor:target.index==index))return target;return null;}
    }
}