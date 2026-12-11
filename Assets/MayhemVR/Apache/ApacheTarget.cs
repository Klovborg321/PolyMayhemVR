using UnityEngine;

namespace MayhemVR
{
    public enum ApacheTargetKind { Silo, RidgeTower, PerimeterTower, AntiAir, Radar }

    public sealed class ApacheTarget
    {
        public ApacheTargetKind Kind;
        public string Label;
        public int Index;
        public GameObject Root;
        public BoxCollider Collider;
        public Transform Muzzle;
        public float Health = 100f;
        public float MaxHealth = 100f;
        public float Radius = 5f;
        public float Height = 10f;
        public bool Alive = true;
        public bool Ridge;
        public bool DamagedThisRun;
        public float NextShot;
        public float BurstLeft;
        public float NextBurst;
        public float BurnTimer;
        public Vector3 Centre => Root != null ? Root.transform.position + Vector3.up * (Height * 0.55f) : Vector3.zero;
        public Vector3 Position => Root != null ? Root.transform.position : Vector3.zero;
        public float Health01 => Mathf.Clamp01(Health / Mathf.Max(1f, MaxHealth));
        public bool IsSilo => Kind == ApacheTargetKind.Silo;
        public bool IsRadar => Kind == ApacheTargetKind.Radar;
        public bool Fires => Kind == ApacheTargetKind.RidgeTower || Kind == ApacheTargetKind.PerimeterTower || Kind == ApacheTargetKind.AntiAir;

        public bool ApplyDamage(float amount)
        {
            if (!Alive) return false;
            DamagedThisRun = true;
            Health -= Mathf.Max(0f, amount);
            if (Health > 0f) return false;
            Health = 0f;
            Alive = false;
            return true;
        }
    }
}
