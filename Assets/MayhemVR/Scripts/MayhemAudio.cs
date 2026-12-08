using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    // Sound effects play from small pools of AudioSources instead of one shared source:
    // 2D sources for the local player's own gun, pickups and UI, and 3D sources for anything happening in the world
    // (other players' shots, enemy hits, explosions, the ball) so VR players can hear where it is.
    // Each sound gets its own source, so a new sound no longer changes the pitch of sounds still playing.
    public sealed partial class MayhemGame
    {
        const int FlatVoices=8,WorldVoices=16;
        const float EffectsBaseVolume=.4f;
        const string EffectsVolumeKey="PolyMayhem.EffectsVolume.v1",VoiceVolumeKey="PolyMayhem.VoiceVolume.v1";
        readonly List<AudioSource> flatSources=new List<AudioSource>(FlatVoices),worldSources=new List<AudioSource>(WorldVoices);
        int nextFlat,nextWorld;
        /// <summary>Sound-effects volume, 0 to 1 in quarter steps (menu: EFFECTS).</summary>
        public float EffectsVolume {get;private set;}=1;
        /// <summary>Voice-chat volume, 0 to 1 in quarter steps (menu: VOICE).</summary>
        public float VoiceVolume {get;private set;}=1;
        void CreateAudioPools()
        {
            EffectsVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolumeKey,1));VoiceVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(VoiceVolumeKey,1));
            Session.sound=EffectsVolume>0;MayhemVoice.OutputVolume=VoiceVolume;
            var flat=Child("Sound effects 2D");
            for(int i=0;i<FlatVoices;i++){var source=flat.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;flatSources.Add(source);}
            var world=Child("Sound effects 3D");
            for(int i=0;i<WorldVoices;i++)
            {
                var go=new GameObject("World sound "+i);go.transform.SetParent(world.transform,false);var source=go.AddComponent<AudioSource>();
                source.playOnAwake=false;source.spatialBlend=1;source.dopplerLevel=0;source.rolloffMode=AudioRolloffMode.Logarithmic;source.minDistance=3;source.maxDistance=70;source.spatialize=true;
                worldSources.Add(source);
            }
        }
        static AudioSource NextSource(List<AudioSource> pool,ref int cursor)
        {
            for(int i=0;i<pool.Count;i++){var source=pool[(cursor+i)%pool.Count];if(!source.isPlaying){cursor=(cursor+i+1)%pool.Count;return source;}}
            var oldest=pool[cursor];cursor=(cursor+1)%pool.Count;return oldest;
        }
        /// <summary>Plays a non-positional sound (the local player's own actions and UI).</summary>
        void Play(AudioClip clip,float pitch,float volume=1)
        {
            if(clip==null||flatSources.Count==0||EffectsVolume<=0)return;
            var source=NextSource(flatSources,ref nextFlat);source.Stop();source.clip=clip;source.pitch=pitch;source.volume=EffectsBaseVolume*volume*EffectsVolume;source.Play();
        }
        /// <summary>Plays a sound from a point in the world.</summary>
        void PlayAt(AudioClip clip,Vector3 position,float pitch,float volume=1)
        {
            if(clip==null||worldSources.Count==0||EffectsVolume<=0)return;
            var source=NextSource(worldSources,ref nextWorld);source.Stop();source.transform.position=position;source.clip=clip;source.pitch=pitch;
            source.volume=Mathf.Clamp01(EffectsBaseVolume*1.6f*volume*EffectsVolume);source.Play();
        }
        public void AdjustEffectsVolume(float delta){EffectsVolume=Mathf.Clamp01(EffectsVolume+delta);Session.sound=EffectsVolume>0;PlayerPrefs.SetFloat(EffectsVolumeKey,EffectsVolume);PlayerPrefs.Save();}
        public void AdjustVoiceVolume(float delta){VoiceVolume=Mathf.Clamp01(VoiceVolume+delta);PlayerPrefs.SetFloat(VoiceVolumeKey,VoiceVolume);PlayerPrefs.Save();MayhemVoice.OutputVolume=VoiceVolume;MayhemVoice.RefreshOutput();}
        static float NextVolumeStep(float value)=>value>=.99f?0:Mathf.Min(1,Mathf.Round(value*4)/4f+.25f);
        public void CycleEffectsVolume()
        {
            EffectsVolume=NextVolumeStep(EffectsVolume);Session.sound=EffectsVolume>0;PlayerPrefs.SetFloat(EffectsVolumeKey,EffectsVolume);PlayerPrefs.Save();
            Play(pickupClip,1);
        }
        public void CycleVoiceVolume()
        {
            VoiceVolume=NextVolumeStep(VoiceVolume);PlayerPrefs.SetFloat(VoiceVolumeKey,VoiceVolume);PlayerPrefs.Save();
            MayhemVoice.OutputVolume=VoiceVolume;MayhemVoice.RefreshOutput();
        }
    }
}
