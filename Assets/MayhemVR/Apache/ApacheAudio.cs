using System;
using System.Collections.Generic;
using UnityEngine;

namespace MayhemVR
{
    /// <summary>All Apache Strike sound is synthesized at runtime (rotor, guns, explosions, radio static) except
    /// the briefings and radio callouts, which are generated voice files under Resources/ApacheAudio.</summary>
    public sealed class ApacheAudio
    {
        const int Rate = 22050;
        readonly Dictionary<string, AudioClip> voiceCache = new Dictionary<string, AudioClip>();
        readonly AudioSource[] worldSources = new AudioSource[10];
        Transform root;
        AudioSource rotor, turbine, wind, ambience, gun, voice, staticSource, ui;
        AudioClip rotorClip, turbineClip, windClip, menuClip, missionClip, gunClip, rocketClip, explosionClip, hitClip, beepClip, clickClip, staticClip;
        int nextWorld;
        float staticUntil;
        public bool VoicePlaying => voice != null && voice.isPlaying;
        public float VoiceRemaining => VoicePlaying ? Mathf.Max(0f, voice.clip.length - voice.time) : 0f;

        public void Initialize(Transform parent)
        {
            root = new GameObject("Apache audio").transform;
            root.SetParent(parent, false);
            rotorClip = MakeRotor();
            turbineClip = MakeTurbine();
            windClip = MakeWind();
            menuClip = MakeMenuDrone();
            missionClip = MakeMissionDrone();
            gunClip = MakeGun();
            rocketClip = MakeRocket();
            explosionClip = MakeExplosion();
            hitClip = MakeHit();
            beepClip = MakeBeep();
            clickClip = MakeClick();
            staticClip = MakeStatic();

            rotor = Source("Rotor", rotorClip, true, 0f);
            turbine = Source("Turbine", turbineClip, true, 0f);
            wind = Source("Wind", windClip, true, 0f);
            ambience = Source("Ambience", menuClip, true, 0f);
            gun = Source("Gun", null, false, 0f);
            ui = Source("UI", null, false, 0f);
            staticSource = Source("Radio static", staticClip, true, 0f);
            voice = Source("Radio voice", null, false, 0f);
            voice.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3100f;
            voice.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 280f;

            for (int i = 0; i < worldSources.Length; i++)
            {
                var go = new GameObject("World sound " + i);
                go.transform.SetParent(root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 25f;
                source.maxDistance = 2400f;
                source.dopplerLevel = 0f;
                worldSources[i] = source;
            }
        }

        AudioSource Source(string name, AudioClip clip, bool loop, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            return source;
        }

        public void PlayMenuAmbience()
        {
            if (ambience == null) return;
            if (ambience.clip != menuClip) ambience.clip = menuClip;
            if (!ambience.isPlaying) ambience.Play();
            ambience.volume = 0.11f;
            rotor.volume = 0.06f; turbine.volume = 0.02f; wind.volume = 0.03f;
            if (!rotor.isPlaying) rotor.Play();
            if (!turbine.isPlaying) turbine.Play();
            if (!wind.isPlaying) wind.Play();
            rotor.pitch = 0.78f; turbine.pitch = 0.8f;
        }

        public void PlayMissionAmbience()
        {
            if (ambience == null) return;
            if (ambience.clip != missionClip) ambience.clip = missionClip;
            if (!ambience.isPlaying) ambience.Play();
            ambience.volume = 0.075f;
            if (!rotor.isPlaying) rotor.Play();
            if (!turbine.isPlaying) turbine.Play();
            if (!wind.isPlaying) wind.Play();
        }

        public void StopAmbience()
        {
            if (ambience != null) ambience.Stop();
            if (rotor != null) rotor.Stop();
            if (turbine != null) turbine.Stop();
            if (wind != null) wind.Stop();
            if (staticSource != null) staticSource.Stop();
            if (voice != null) voice.Stop();
        }

        public void Tick(float speed01, float throttle01, bool paused, bool menu, float dt)
        {
            if (rotor == null) return;
            float targetRotor = paused ? 0.04f : menu ? 0.07f : 0.18f + throttle01 * 0.17f;
            rotor.volume = Mathf.MoveTowards(rotor.volume, targetRotor, dt * 0.35f);
            rotor.pitch = Mathf.MoveTowards(rotor.pitch, menu ? 0.78f : 0.86f + throttle01 * 0.22f, dt * 0.2f);
            turbine.volume = Mathf.MoveTowards(turbine.volume, paused ? 0.01f : menu ? 0.02f : 0.035f + throttle01 * 0.02f, dt * 0.15f);
            wind.volume = Mathf.MoveTowards(wind.volume, paused ? 0.01f : menu ? 0.025f : 0.02f + speed01 * 0.1f, dt * 0.2f);
            if (staticSource != null)
            {
                if (staticUntil > 0f) staticUntil -= dt;
                staticSource.volume = staticUntil > 0f ? 0.022f : Mathf.MoveTowards(staticSource.volume, 0f, dt * 0.15f);
                if (staticSource.volume <= 0.001f && staticSource.isPlaying) staticSource.Stop();
            }
        }

        public float PlayVoice(string resource)
        {
            if (string.IsNullOrEmpty(resource) || voice == null) return 0f;
            if (!voiceCache.TryGetValue(resource, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(resource);
                voiceCache[resource] = clip;
            }
            if (clip == null)
            {
                Debug.LogWarning("Apache Strike: missing voice clip " + resource);
                return 0f;
            }
            voice.Stop();
            voice.clip = clip;
            voice.volume = 0.95f;
            voice.Play();
            if (staticSource != null)
            {
                if (!staticSource.isPlaying) staticSource.Play();
                staticSource.volume = 0.024f;
                staticUntil = clip.length + 0.4f;
            }
            return clip.length;
        }

        public void StopVoice()
        {
            if (voice != null) voice.Stop();
            if (staticSource != null) staticUntil = 0f;
        }

        public void Gun()
        {
            if (gun != null && gunClip != null) gun.PlayOneShot(gunClip, 0.5f);
        }

        public void Rocket()
        {
            if (gun != null && rocketClip != null) gun.PlayOneShot(rocketClip, 0.75f);
        }

        public void Explosion(Vector3 position, float size, bool distant)
        {
            var source = NextWorld();
            source.transform.position = position;
            source.clip = explosionClip;
            source.volume = Mathf.Clamp01(0.55f + size * 0.035f);
            source.pitch = Mathf.Clamp(1.15f - size * 0.015f, 0.72f, 1.1f);
            source.Play();
            if (!distant && hitClip != null)
            {
                var hit = NextWorld();
                hit.transform.position = position;
                hit.clip = hitClip;
                hit.volume = 0.35f;
                hit.pitch = UnityEngine.Random.Range(0.9f, 1.2f);
                hit.Play();
            }
        }

        public void EnemyShot(Vector3 position)
        {
            var source = NextWorld();
            source.transform.position = position;
            source.clip = gunClip;
            source.volume = 0.22f;
            source.pitch = UnityEngine.Random.Range(0.82f, 0.98f);
            source.Play();
        }

        public void Beep(float volume = 0.22f, float pitch = 1f)
        {
            if (ui != null && beepClip != null)
            {
                ui.pitch = pitch;
                ui.PlayOneShot(beepClip, volume);
            }
        }

        public void Click()
        {
            if (ui != null && clickClip != null)
            {
                ui.pitch = UnityEngine.Random.Range(0.95f, 1.08f);
                ui.PlayOneShot(clickClip, 0.25f);
            }
        }

        public void Alarm()
        {
            if (ui != null && beepClip != null)
            {
                ui.pitch = 0.72f;
                ui.PlayOneShot(beepClip, 0.3f);
            }
        }

        AudioSource NextWorld()
        {
            var source = worldSources[nextWorld++ % worldSources.Length];
            source.Stop();
            return source;
        }

        AudioClip MakeRotor()
        {
            const float seconds = 2f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float blade = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 17f)), 10f);
                float thump = Mathf.Sin(t * Mathf.PI * 2f * 17f) * 0.22f + Mathf.Sin(t * Mathf.PI * 2f * 34f) * 0.12f;
                float body = 0f;
                body += Mathf.Sin(t * Mathf.PI * 2f * 51f + 0.4f) * 0.07f;
                body += Mathf.Sin(t * Mathf.PI * 2f * 89f + 1.7f) * 0.05f;
                body += Mathf.Sin(t * Mathf.PI * 2f * 127f + 2.6f) * 0.035f;
                body += Mathf.Sin(t * Mathf.PI * 2f * 211f + 0.9f) * 0.018f;
                data[i] = (thump + body + blade * 0.22f) * 0.55f;
            }
            return MakeClip("Rotor loop", data);
        }

        AudioClip MakeTurbine()
        {
            const float seconds = 2f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[i] = (Mathf.Sin(t * Mathf.PI * 2f * 620f) * 0.14f + Mathf.Sin(t * Mathf.PI * 2f * 930f + 1.1f) * 0.1f + Mathf.Sin(t * Mathf.PI * 2f * 1480f + 2.2f) * 0.05f) * 0.4f;
            }
            return MakeClip("Turbine loop", data);
        }

        AudioClip MakeWind()
        {
            const float seconds = 3f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float n = 0f;
                for (int k = 1; k <= 18; k++)
                {
                    float f = k * 1.333f;
                    n += Mathf.Sin(t * Mathf.PI * 2f * f + Mathf.Sin(k * 2.17f) * 3.1f) * (1f / (k + 2f));
                }
                data[i] = n * 0.05f;
            }
            return MakeClip("Wind loop", data);
        }

        AudioClip MakeMenuDrone()
        {
            const float seconds = 4f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float swell = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f * 0.25f);
                data[i] = (Mathf.Sin(t * Mathf.PI * 2f * 55f) * 0.13f + Mathf.Sin(t * Mathf.PI * 2f * 82.5f + 0.8f) * 0.08f + Mathf.Sin(t * Mathf.PI * 2f * 110f + 2.1f) * 0.035f) * swell * 0.6f;
            }
            return MakeClip("Menu drone", data);
        }

        AudioClip MakeMissionDrone()
        {
            const float seconds = 4f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 1.5f);
                data[i] = (Mathf.Sin(t * Mathf.PI * 2f * 41.2f) * 0.08f + Mathf.Sin(t * Mathf.PI * 2f * 61.7f + 1.3f) * 0.045f) * (0.55f + pulse * 0.45f);
            }
            return MakeClip("Mission drone", data);
        }

        AudioClip MakeGun()
        {
            const float seconds = 0.14f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            var random = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float envelope = Mathf.Exp(-t * 32f);
                data[i] = (noise * 0.55f + Mathf.Sin(t * Mathf.PI * 2f * 82f) * 0.5f) * envelope * 0.9f;
            }
            return MakeClip("30 mm burst", data);
        }

        AudioClip MakeRocket()
        {
            const float seconds = 0.7f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            var random = new System.Random(11);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float env = Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 30f);
                data[i] = (noise * 0.45f + Mathf.Sin(t * Mathf.PI * 2f * (130f - t * 110f)) * 0.25f) * env;
            }
            return MakeClip("Rocket launch", data);
        }

        AudioClip MakeExplosion()
        {
            const float seconds = 1.7f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            var random = new System.Random(19);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float env = Mathf.Exp(-t * 3.2f);
                data[i] = (noise * 0.5f + Mathf.Sin(t * Mathf.PI * 2f * 42f) * 0.55f + Mathf.Sin(t * Mathf.PI * 2f * 71f) * 0.25f) * env * 0.95f;
            }
            return MakeClip("Explosion", data);
        }

        AudioClip MakeHit()
        {
            const float seconds = 0.16f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            var random = new System.Random(23);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                data[i] = noise * Mathf.Exp(-t * 42f) * 0.7f;
            }
            return MakeClip("Impact", data);
        }

        AudioClip MakeBeep()
        {
            const float seconds = 0.13f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.01f) * Mathf.PI * 0.5f) * Mathf.Clamp01((seconds - t) / 0.03f);
                data[i] = Mathf.Sin(t * Mathf.PI * 2f * 860f) * env * 0.55f;
            }
            return MakeClip("Warning beep", data);
        }

        AudioClip MakeClick()
        {
            const float seconds = 0.05f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Sin(t * Mathf.PI * 2f * 1450f) * Mathf.Exp(-t * 70f) * 0.55f;
            }
            return MakeClip("UI click", data);
        }

        AudioClip MakeStatic()
        {
            const float seconds = 2f;
            int count = Mathf.RoundToInt(Rate * seconds);
            var data = new float[count];
            var random = new System.Random(31);
            float filtered = 0f;
            for (int i = 0; i < count; i++)
            {
                float raw = (float)(random.NextDouble() * 2.0 - 1.0);
                filtered = Mathf.Lerp(filtered, raw, 0.18f);
                data[i] = filtered * 0.17f;
            }
            return MakeClip("Radio static", data);
        }

        static AudioClip MakeClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            // Destroy only clips we synthesized; the briefing WAVs are Resources assets.
            if (rotorClip != null) UnityEngine.Object.Destroy(rotorClip);
            if (turbineClip != null) UnityEngine.Object.Destroy(turbineClip);
            if (windClip != null) UnityEngine.Object.Destroy(windClip);
            if (menuClip != null) UnityEngine.Object.Destroy(menuClip);
            if (missionClip != null) UnityEngine.Object.Destroy(missionClip);
            if (gunClip != null) UnityEngine.Object.Destroy(gunClip);
            if (rocketClip != null) UnityEngine.Object.Destroy(rocketClip);
            if (explosionClip != null) UnityEngine.Object.Destroy(explosionClip);
            if (hitClip != null) UnityEngine.Object.Destroy(hitClip);
            if (beepClip != null) UnityEngine.Object.Destroy(beepClip);
            if (clickClip != null) UnityEngine.Object.Destroy(clickClip);
            if (staticClip != null) UnityEngine.Object.Destroy(staticClip);
        }
    }
}
