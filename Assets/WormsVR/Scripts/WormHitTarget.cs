using UnityEngine;
namespace WormsVR
{
    public sealed class WormHitTarget:MonoBehaviour
    {
        public WormGame game;public ulong actor;public int index,team;public bool isPlayer;
        public bool Hit(ulong shooter,WeaponKind weapon,Vector3 origin)=>game!=null&&game.ResolveHit(this,shooter,weapon,origin);
    }
}
