using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace MayhemVR
{
    public sealed partial class MayhemApacheStrike
    {
        sealed class ApacheRocket
        {
            public GameObject Root;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 Aim;
            public ApacheTarget Target;
            public float Life;
            public float SmokeTimer;
            public float Speed = 34f;
        }

        struct ApacheBullet
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Life;
            public float Damage;
        }

        readonly List<ApacheRocket> liveRockets = new List<ApacheRocket>();
        readonly List<ApacheBullet> liveBullets = new List<ApacheBullet>();
        readonly List<ApacheTarget> splashBuffer = new List<ApacheTarget>();
        Mesh rocketMesh;
        bool rocketHeldLast;
        int rocketPodSide;
        float nextEnemyWarning;

        partial void UpdateWeapons(float dt)
        {
            if (CurrentState != State.Playing) { rocketHeldLast = bHeld; return; }
            // B switches weapon. Trigger or A fires the selected one: the cannon while held, a rocket every
            // 0.38 s while held.
            if (bHeld && !rocketHeldLast)
            {
                rocketMode = !rocketMode;
                UI.ShowWarning(rocketMode ? "HYDRA ROCKETS" : "30MM CANNON", rocketMode ? new Color(1f, 0.62f, 0.22f) : new Color(0.55f, 1f, 0.92f), 0.9f);
                Audio.Beep(0.12f, rocketMode ? 1.35f : 1f);
                if (!rocketMode) { lockTarget = null; lockProgress = 0f; }
            }
            rocketHeldLast = bHeld;
            bool fire = aHeld || trigger > 0.55f;
            if (!fire) return;
            if (!rocketMode) { if (gunAmmo > 0 && Time.time >= nextGun) FireGun(); }
            else if (rockets > 0 && Time.time >= nextRocket) FireRocket();
            else if (rockets <= 0 && Time.unscaledTime > nextHudVoice) { nextHudVoice = Time.unscaledTime + 1.2f; UI.ShowWarning("RACKS EMPTY", new Color(1f, 0.4f, 0.2f), 0.7f); }
        }

        void FireGun()
        {
            if (gunAmmo <= 0)
            {
                if (Time.unscaledTime > nextHudVoice) { UI.ShowWarning("CANNON DRY", new Color(1f, 0.4f, 0.2f), 0.7f); nextHudVoice = Time.unscaledTime + 1.2f; }
                return;
            }
            Vector3 muzzle = Cockpit.GunMuzzle.position;
            Vector3 forward = Cockpit.GunPivot != null ? Cockpit.GunPivot.forward : Cockpit.Root.transform.forward;
            Vector3 spread = new Vector3(Random.Range(-0.004f, 0.004f), Random.Range(-0.004f, 0.004f), 1f);
            Vector3 direction = (Quaternion.LookRotation(forward, Vector3.up) * spread).normalized;
            FindAimHit(muzzle, direction, 2200f, out Vector3 hitPoint, out ApacheTarget target, out bool terrainHit);
            Vector3 endpoint = hitPoint;
            if (target != null)
            {
                DamageTarget(target, target.IsSilo ? 4.5f : 12f, endpoint, false);
                Vfx.Impact(endpoint, -direction, 0.7f);
            }
            else if (terrainHit)
            {
                Vfx.Impact(endpoint, -direction, 0.9f);
            }
            Vfx.TracerLine(muzzle, endpoint, new Color(1f, 0.82f, 0.45f), 0.10f, 0.06f);
            Vfx.Glow(muzzle, -direction * 3f, 0.35f, new Color(1f, 0.7f, 0.3f, 1f), 0.07f, 0f, 0.3f);
            Audio.Gun();
            gunAmmo--;
            nextGun = Time.time + 0.085f;
            gunRecoil = Mathf.Min(0.9f, gunRecoil + 0.32f);
            AddShake(0.0022f);
            PulseHands(0.16f, 0.025f);
        }

        void FireRocket()
        {
            if (!aimValid) return;
            // Unlocked rockets go where the crosshair is.
            Vector3 sight = (gunSightPoint - View.transform.position).normalized;
            FindAimHit(View.transform.position, sight, 2300f, out Vector3 point, out ApacheTarget target, out _);
            // A completed seeker lock wins over the raw boresight: the rocket goes after the locked target.
            if (lockProgress >= 1f && lockTarget != null && lockTarget.Alive) target = lockTarget;
            if (target != null && (target.Centre - View.transform.position).sqrMagnitude > 1700f * 1700f) target = null;
            Vector3 aim = target != null ? target.Centre : point;
            Transform pod = (rocketPodSide++ & 1) == 0 ? Cockpit.RocketLeft : Cockpit.RocketRight;
            EnsureRocketMesh();
            var go = new GameObject("Hydra 70");
            go.transform.SetParent(World.Root.transform, false);
            go.transform.position = pod.position;
            go.transform.rotation = Quaternion.LookRotation(Cockpit.Root.transform.forward, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = rocketMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Opaque;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Vector3 velocity = Cockpit.Root.transform.forward * 34f;
            liveRockets.Add(new ApacheRocket
            {
                Root = go, Position = go.transform.position, Velocity = velocity,
                Aim = aim, Target = target, Life = 8f, SmokeTimer = 0f, Speed = 34f
            });
            rockets--;
            nextRocket = Time.time + 0.38f;
            Vfx.Glow(pod.position + velocity.normalized * 0.4f, velocity * 0.25f, 1.1f, new Color(1f, 0.55f, 0.2f, 1f), 0.25f, 0f, 1.2f);
            Audio.Rocket();
            AddShake(0.005f);
            PulseHands(0.4f, 0.06f);
        }

        void EnsureRocketMesh()
        {
            if (rocketMesh != null) return;
            var builder = new ApacheMeshBuilder { SunDirection = Vector3.up, Ambient = 0.8f, SunStrength = 0.65f };
            Color body = new Color(0.22f, 0.23f, 0.2f);
            Color dark = new Color(0.06f, 0.06f, 0.055f);
            builder.AddCylinder(new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, 0.55f), 0.10f, 8, body);
            builder.AddCone(new Vector3(0f, 0f, 0.55f), new Vector3(0f, 0f, 0.92f), 0.10f, 8, new Color(0.75f, 0.2f, 0.12f));
            builder.AddBox(new Vector3(0f, 0f, -0.55f), new Vector3(0.06f, 0.32f, 0.18f), Quaternion.identity, dark);
            builder.AddBox(new Vector3(0f, 0f, -0.55f), new Vector3(0.32f, 0.06f, 0.18f), Quaternion.identity, dark);
            rocketMesh = builder.Build("Hydra 70 mesh");
        }

        partial void UpdateProjectiles(float dt)
        {
            for (int i = liveRockets.Count - 1; i >= 0; i--)
            {
                var rocket = liveRockets[i];
                if (rocket.Root == null || rocket.Target != null && !rocket.Target.Alive) { if (rocket.Root != null) Destroy(rocket.Root); liveRockets.RemoveAt(i); continue; }
                if (rocket.Target != null) rocket.Aim = rocket.Target.Centre;
                Vector3 desired = (rocket.Aim - rocket.Position).sqrMagnitude > 0.1f ? (rocket.Aim - rocket.Position).normalized : rocket.Velocity.normalized;
                rocket.Velocity = Vector3.RotateTowards(rocket.Velocity.normalized, desired, 2.4f * dt, 0f) * Mathf.MoveTowards(rocket.Velocity.magnitude, 128f, 110f * dt);
                rocket.Position += rocket.Velocity * dt;
                rocket.Life -= dt;
                rocket.Speed = rocket.Velocity.magnitude;
                rocket.Root.transform.position = rocket.Position;
                if (rocket.Velocity.sqrMagnitude > 0.01f) rocket.Root.transform.rotation = Quaternion.LookRotation(rocket.Velocity, Vector3.up);
                rocket.SmokeTimer -= dt;
                if (rocket.SmokeTimer <= 0f)
                {
                    rocket.SmokeTimer = 0.032f;
                    Vector3 tail = rocket.Position - rocket.Velocity.normalized * 0.7f;
                    Vfx.Smoke(tail, -rocket.Velocity.normalized * 3f + Vector3.up * 0.4f, 0.45f, new Color(0.55f, 0.55f, 0.52f, 0.55f), 0.9f, -0.1f, 1.2f);
                    Vfx.Glow(tail, -rocket.Velocity.normalized * 2f, 0.3f, new Color(1f, 0.58f, 0.2f, 1f), 0.12f, 0f, 1f);
                }
                bool hit = false;
                if (rocket.Target != null && rocket.Target.Alive && rocket.Target.Collider != null)
                {
                    if (rocket.Target.Collider.bounds.SqrDistance(rocket.Position) < 4.5f) hit = true;
                }
                if (!hit && rocket.Position.y < Mathf.Max(0f, Map.Height(rocket.Position.x, rocket.Position.z)) + 0.8f) hit = true;
                if (!hit && rocket.Life <= 0f) hit = true;
                if (hit)
                {
                    ExplodeRocket(rocket);
                    liveRockets.RemoveAt(i);
                }
                else liveRockets[i] = rocket;
            }

            Vector3 player = PlayerCentre();
            for (int i = liveBullets.Count - 1; i >= 0; i--)
            {
                var bullet = liveBullets[i];
                Vector3 previous = bullet.Position;
                bullet.Position += bullet.Velocity * dt;
                bullet.Life -= dt;
                Vfx.TracerLine(previous, bullet.Position, new Color(1f, 0.32f, 0.12f), 0.18f, 0.07f);
                bool remove = false;
                if (DistancePointSegment(player, previous, bullet.Position) < 3.4f)
                {
                    DamagePlayer(bullet.Damage, bullet.Position);
                    Vfx.Impact(bullet.Position, -bullet.Velocity.normalized, 0.8f);
                    remove = true;
                }
                else if (bullet.Life <= 0f) remove = true;
                else if (bullet.Position.y < Mathf.Max(0f, Map.Height(bullet.Position.x, bullet.Position.z)))
                {
                    Vfx.Impact(bullet.Position, Vector3.up, 0.55f);
                    remove = true;
                }
                if (remove) liveBullets.RemoveAt(i); else liveBullets[i] = bullet;
            }
        }

        void ExplodeRocket(ApacheRocket rocket)
        {
            Vector3 point = rocket.Position;
            if (rocket.Root != null) Destroy(rocket.Root);
            if (rocket.Target != null && rocket.Target.Alive) DamageTarget(rocket.Target, 160f, point, true);
            ApplySplashDamage(point, 13f, 75f, rocket.Target);
            Vfx.Explosion(point, 8.5f);
            Audio.Explosion(point, 12f, false);
            float distance = Vector3.Distance(point, Cockpit.Root.transform.position);
            AddShake(Mathf.Clamp(0.05f - distance * 0.00006f, 0.004f, 0.05f));
            if (distance < 16f) DamagePlayer(24f, point);
        }

        partial void UpdateEnemies(float dt)
        {
            if (World == null) return;
            Vector3 player = PlayerCentre();
            // Radar horizon: hugging the deck hides the gunship. The radar site (a bonus target) extends the
            // gunners' reach at altitude; once it is destroyed, only what a gunner can actually see counts.
            float ground = Mathf.Max(0f, Map.Height(player.x, player.z));
            float altitude = player.y - ground;
            float hiding = Mathf.InverseLerp(46f, 8f, altitude); // 1 when low, 0 when high
            bool radarGuided = !radarDown && World.Radar != null && World.Radar.Alive;
            int active = 0;
            for (int i = 0; i < World.AllTargets.Count; i++)
            {
                var target = World.AllTargets[i];
                if (target == null || !target.Alive || !target.Fires || target.Muzzle == null) continue;
                float range = target.Kind == ApacheTargetKind.RidgeTower ? 760f : target.Kind == ApacheTargetKind.AntiAir ? 620f : 500f;
                range *= Mathf.Lerp(1f, 0.32f, hiding);
                if (!radarGuided) range *= 0.6f;
                else if (altitude > 55f) range *= 1.1f;
                float distance = Vector3.Distance(target.Muzzle.position, player);
                if (distance > range || !HasLineOfSight(target.Muzzle.position, player))
                {
                    target.BurstLeft = 0f;
                    continue;
                }
                if (target.BurstLeft <= 0f)
                {
                    if (active >= 4 || Time.time < target.NextBurst) continue;
                    float interval = target.Kind == ApacheTargetKind.AntiAir ? 1.25f : target.Kind == ApacheTargetKind.RidgeTower ? 1.7f : 1.4f;
                    target.BurstLeft = 2f;
                    target.NextBurst = Time.time + interval;
                    target.NextShot = Time.time;
                }
                if (active >= 4) continue;
                active++;
                if (target.BurstLeft > 0f && Time.time >= target.NextShot)
                {
                    FireEnemyBullet(target, distance);
                    target.BurstLeft--;
                    target.NextShot = Time.time + 0.13f;
                }
            }
            if (Time.time - lastIncomingShot < 1.6f && Time.unscaledTime > nextEnemyWarning)
            {
                nextEnemyWarning = Time.unscaledTime + 2.4f;
                UI.ShowWarning("AA FIRE", new Color(1f, 0.6f, 0.2f), 1.2f);
            }
        }

        void FireEnemyBullet(ApacheTarget target, float distance)
        {
            Vector3 origin = target.Muzzle.position;
            float bulletSpeed = target.Kind == ApacheTargetKind.AntiAir ? 250f : target.Kind == ApacheTargetKind.RidgeTower ? 190f : 220f;
            float travel = distance / bulletSpeed;
            Vector3 aim = PlayerCentre() + currentVelocity * travel * 0.65f;
            float spread = target.Kind == ApacheTargetKind.AntiAir ? 7f : target.Kind == ApacheTargetKind.RidgeTower ? 10f : 12f;
            if (radarDown) spread *= 1.45f;
            if (ridgeCleared) spread *= 1.18f;
            aim += Random.insideUnitSphere * spread;
            Vector3 velocity = (aim - origin).normalized * bulletSpeed;
            float damage = target.Kind == ApacheTargetKind.AntiAir ? 2.4f : target.Kind == ApacheTargetKind.RidgeTower ? 2.8f : 2.2f;
            liveBullets.Add(new ApacheBullet { Position = origin, Velocity = velocity, Life = travel + 0.65f, Damage = damage });
            lastIncomingShot = Time.time;
            Vfx.Glow(origin, velocity.normalized * 3f, 1.2f, new Color(1f, 0.6f, 0.22f, 1f), 0.10f, 0f, 1f);
            Audio.EnemyShot(origin);
        }

        void DamageTarget(ApacheTarget target, float amount, Vector3 point, bool byRocket)
        {
            if (target == null || !target.Alive) return;
            bool killed = target.ApplyDamage(amount);
            if (killed) HandleTargetKilled(target, byRocket);
            else Vfx.Impact(point, Vector3.up, byRocket ? 1.4f : 0.6f);
        }

        partial void HandleTargetKilled(ApacheTarget target, bool byRocket)
        {
            if (target == null || target.Root == null) return;
            Vector3 centre = target.Centre;
            target.Root.SetActive(false);
            World.SpawnWreck(target);
            float size = target.IsSilo ? 17f : target.IsRadar ? 10f : 7f;
            Vfx.Explosion(centre, size);
            Vfx.Shockwave(centre, size * 3.2f);
            Audio.Explosion(centre, size, false);
            float d = Vector3.Distance(centre, Cockpit.Root.transform.position);
            AddShake(Mathf.Clamp(0.055f - d * 0.00005f, 0.004f, 0.055f));
            burning.Add(new BurnPoint { Position = target.Position, Life = target.IsSilo ? 38f : 22f, NextSmoke = 0f });
            switch (target.Kind)
            {
                case ApacheTargetKind.Silo:
                    siloKills++;
                    UI.ShowSubtitle("FUEL SILO DESTROYED   " + siloKills + " / " + World.Silos.Count, 3.2f);
                    if (siloKills == 1) Voice("ApacheAudio/silo_down", "Overlord: direct hit. Fuel storage is burning.", 3.8f);
                    ApplySplashDamage(centre, 31f, 62f, target);
                    break;
                case ApacheTargetKind.RidgeTower:
                    ridgeKills++;
                    UI.ShowSubtitle("RIDGE TOWER DESTROYED   " + ridgeKills + " / " + World.RidgeTowers.Count, 2.8f);
                    if (ridgeKills == 1) Voice("ApacheAudio/tower_down", "Overlord: good hit, Firestorm One. Ridge tower down.", 3.2f);
                    break;
                case ApacheTargetKind.PerimeterTower:
                    UI.ShowSubtitle("PERIMETER GUN DESTROYED", 2.2f);
                    break;
                case ApacheTargetKind.AntiAir:
                    UI.ShowSubtitle("AA BATTERY DESTROYED", 2.2f);
                    break;
                case ApacheTargetKind.Radar:
                    radarDown = true;
                    Voice("ApacheAudio/radar_down", "Overlord: enemy radar destroyed. Their gunners are blind.", 4.2f);
                    UI.ShowSubtitle("ENEMY RADAR DESTROYED", 3f);
                    break;
            }
        }

        partial void ApplySplashDamage(Vector3 point, float radius, float damage, ApacheTarget ignore)
        {
            if (World == null) return;
            splashBuffer.Clear();
            for (int i = 0; i < World.AllTargets.Count; i++)
            {
                var target = World.AllTargets[i];
                if (target == null || !target.Alive || target == ignore) continue;
                float distance = Vector3.Distance(point, target.Centre);
                if (distance <= radius) splashBuffer.Add(target);
            }
            for (int i = 0; i < splashBuffer.Count; i++)
            {
                var target = splashBuffer[i];
                if (target == null || !target.Alive) continue;
                float distance = Vector3.Distance(point, target.Centre);
                float falloff = Mathf.Clamp01(1f - distance / Mathf.Max(1f, radius));
                DamageTarget(target, damage * (0.35f + falloff * 0.65f), target.Centre, false);
            }
            splashBuffer.Clear();
        }

        void DamagePlayer(float amount, Vector3 source)
        {
            if (CurrentState != State.Playing || amount <= 0f) return;
            // Several gunners can land rounds on the same frame; do not let one volley stack into an instant kill.
            if (Time.time - lastDamageTime < 0.09f) return;
            health -= amount;
            lastDamageTime = Time.time;
            lastIncomingShot = Time.time;
            UI.DamageFlash();
            UI.ShowWarning("HULL HIT", new Color(1f, 0.3f, 0.16f), 0.9f);
            AddShake(0.008f + amount * 0.0012f);
            if (Time.unscaledTime > nextDamageBeep) { nextDamageBeep = Time.unscaledTime + 0.55f; Audio.Alarm(); }
            PulseHands(Mathf.Clamp01(0.25f + amount * 0.03f), 0.08f);
            if (health <= 0f)
            {
                health = 0f;
                FailMission("AIRFRAME DESTROYED", true);
            }
        }

        void PulseHands(float strength, float duration)
        {
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid && right.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                right.SendHapticImpulse(0, strength, duration);
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid && left.TryGetHapticCapabilities(out var leftCaps) && leftCaps.supportsImpulse)
                left.SendHapticImpulse(0, strength * 0.55f, duration);
        }

        Vector3 PlayerCentre() => Cockpit.Root.transform.position + Vector3.up * 1.1f;

        bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            // About one sample every 10 m, so a canyon wall between a gunner and you really blocks the shot.
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) / 10f), 14, 90);
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                Vector3 point = Vector3.Lerp(from, to, t);
                float ground = Mathf.Max(0f, Map.Height(point.x, point.z));
                if (point.y < ground + 2.5f) return false;
            }
            return true;
        }

        void FindAimHit(Vector3 origin, Vector3 direction, float range, out Vector3 point, out ApacheTarget target, out bool terrainHit)
        {
            float best = range;
            target = null;
            terrainHit = false;
            var ray = new Ray(origin, direction);
            if (World != null)
            {
                for (int i = 0; i < World.AllTargets.Count; i++)
                {
                    var candidate = World.AllTargets[i];
                    if (candidate == null || !candidate.Alive || candidate.Collider == null) continue;
                    if (candidate.Collider.Raycast(ray, out RaycastHit hit, range) && hit.distance < best)
                    {
                        best = hit.distance;
                        target = candidate;
                    }
                }
            }
            float terrain = TerrainDistance(origin, direction, Mathf.Min(range, best));
            if (terrain < best)
            {
                best = terrain;
                target = null;
                terrainHit = true;
            }
            point = origin + direction * Mathf.Clamp(best, 0f, range);
        }

        float TerrainDistance(Vector3 origin, Vector3 direction, float range)
        {
            const float step = 22f;
            float distance = 0f;
            while (distance < range)
            {
                distance += step;
                Vector3 point = origin + direction * distance;
                float ground = Mathf.Max(0f, Map.Height(point.x, point.z));
                if (point.y <= ground)
                {
                    // Refine the impact point so dust lands on the slope instead of floating.
                    float a = Mathf.Max(0f, distance - step);
                    float b = distance;
                    for (int i = 0; i < 5; i++)
                    {
                        float mid = (a + b) * 0.5f;
                        Vector3 p = origin + direction * mid;
                        if (p.y <= Mathf.Max(0f, Map.Height(p.x, p.z))) b = mid; else a = mid;
                    }
                    return b;
                }
            }
            return range;
        }

        static float DistancePointSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float length = ab.sqrMagnitude;
            if (length < 0.00001f) return Vector3.Distance(point, a);
            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / length);
            return Vector3.Distance(point, a + ab * t);
        }

        partial void ClearCombat()
        {
            for (int i = 0; i < liveRockets.Count; i++) if (liveRockets[i].Root != null) Destroy(liveRockets[i].Root);
            liveRockets.Clear();
            liveBullets.Clear();
            rocketHeldLast = false;
            rocketPodSide = 0;
        }
    }
}
