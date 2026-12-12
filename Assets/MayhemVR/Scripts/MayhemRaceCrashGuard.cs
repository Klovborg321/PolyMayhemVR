using UnityEngine;
namespace MayhemVR
{
    /// <summary>Lives on the player's race car, whose Rigidbody owns the collision callbacks; the driver component
    /// sits on a child object and would never see them.</summary>
    public sealed class MayhemRaceCrashGuard:MonoBehaviour
    {
        public MayhemRaceDriver driver;
        void OnCollisionEnter(Collision collision){if(driver!=null)driver.HardImpact(collision);}
    }
}
