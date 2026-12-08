using System;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    // Looping 3D engine/growl sounds. Each nearby ship, zombie or the convoy truck keeps its own looping source
    // (up to AmbientVoices at once, nearest first), so sounds no longer jump between enemies or restart with a pop.
    public sealed partial class MayhemGame
    {
        const int AmbientVoices=6;
        float nextCourseAudio;AudioClip truckLoop,alienLoop,zombieLoop;
        readonly List<AudioSource> ambientSources=new List<AudioSource>(AmbientVoices);
        readonly Dictionary<int,AudioSource> ambientByKey=new Dictionary<int,AudioSource>();
        readonly List<AmbientCandidate> ambientCandidates=new List<AmbientCandidate>();
        readonly HashSet<int> ambientKeep=new HashSet<int>();readonly List<int> ambientDrop=new List<int>();
        struct AmbientCandidate{public int Key;public Vector3 Position;public AudioClip Clip;public float Distance,Volume;}
        const int PropKeyOffset=1000000;
        AudioClip EngineLoop(string name,float frequency,float roughness)
        {
            const int rate=22050;var data=new float[rate*4];var random=new System.Random((int)frequency);float noise=0;
            for(int i=0;i<data.Length;i++){float t=(float)i/rate;noise=Mathf.Lerp(noise,(float)random.NextDouble()*2-1,.07f);float envelope=.65f+.35f*Mathf.Sin(t*Mathf.PI*.5f);data[i]=(Mathf.Sin(t*frequency*Mathf.PI*2)*.08f+noise*roughness)*envelope;}
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        void CreateCourseAudio()
        {
            truckLoop=EngineLoop("Convoy diesel engine",70,.06f);alienLoop=EngineLoop("Alien thruster hum",110,.025f);zombieLoop=EngineLoop("Nearby zombie growl",45,.2f);
            var root=Child("Directional course audio");
            for(int i=0;i<AmbientVoices;i++)
            {
                var go=new GameObject("Ambient loop "+i);go.transform.SetParent(root.transform,false);var source=go.AddComponent<AudioSource>();
                source.playOnAwake=false;source.loop=true;source.spatialBlend=1;source.dopplerLevel=0;source.minDistance=4;source.maxDistance=65;source.rolloffMode=AudioRolloffMode.Linear;source.spatialize=true;
                ambientSources.Add(source);
            }
        }
        void StopAmbient(){foreach(var source in ambientSources)if(source.isPlaying)source.Stop();ambientByKey.Clear();}
        void UpdateCourseAudio()
        {
            if(ambientSources.Count==0)return;
            if(!IsFighting||EffectsVolume<=0){if(ambientByKey.Count>0)StopAmbient();return;}
            if(Time.unscaledTime<nextCourseAudio)return;nextCourseAudio=Time.unscaledTime+.1f;
            var mission=Match!=null?Match.Mission:remote?.match!=null?(MayhemMission)remote.match.mission:MayhemMission.Random;
            var listener=player.BodyPosition;ambientCandidates.Clear();
            if(mission==MayhemMission.Convoy||mission==MayhemMission.Zombies)
            {
                IReadOnlyList<MayhemPropFrame> props=Match!=null?(IReadOnlyList<MayhemPropFrame>)Match.Props:remote?.match?.props;
                var kind=(int)(mission==MayhemMission.Convoy?MayhemPropKind.Truck:MayhemPropKind.Zombie);
                if(props!=null)for(int i=0;i<props.Count;i++){var prop=props[i];if(!prop.active||prop.kind!=kind)continue;
                    ambientCandidates.Add(new AmbientCandidate{Key=PropKeyOffset+prop.id,Position=prop.position+Vector3.up,Clip=mission==MayhemMission.Convoy?truckLoop:zombieLoop,Distance=(prop.position-listener).sqrMagnitude,Volume=mission==MayhemMission.Convoy?.3f:.2f});}
            }
            if(mission!=MayhemMission.Football&&mission!=MayhemMission.Zombies)
                foreach(var ship in raiders.Actors())if(ship!=null&&ship.Health>0)
                    ambientCandidates.Add(new AmbientCandidate{Key=ship.Id,Position=ship.transform.position,Clip=alienLoop,Distance=(ship.transform.position-listener).sqrMagnitude,Volume=.25f});
            ambientCandidates.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
            ambientKeep.Clear();int count=Mathf.Min(AmbientVoices,ambientCandidates.Count);
            for(int i=0;i<count;i++)ambientKeep.Add(ambientCandidates[i].Key);
            ambientDrop.Clear();foreach(var pair in ambientByKey)if(!ambientKeep.Contains(pair.Key)){pair.Value.Stop();ambientDrop.Add(pair.Key);}
            foreach(var key in ambientDrop)ambientByKey.Remove(key);
            for(int i=0;i<count;i++)
            {
                var candidate=ambientCandidates[i];
                if(!ambientByKey.TryGetValue(candidate.Key,out var source))
                {
                    source=null;foreach(var free in ambientSources)if(!free.isPlaying){source=free;break;}if(source==null)continue;
                    source.clip=candidate.Clip;source.transform.position=candidate.Position;
                    // Start each loop at a random point so several identical engines do not phase together.
                    source.time=UnityEngine.Random.Range(0,candidate.Clip.length*.9f);source.Play();ambientByKey[candidate.Key]=source;
                }
                source.transform.position=candidate.Position;source.volume=candidate.Volume*EffectsVolume;
            }
        }
        void DisposeCourseAudio(){foreach(var clip in new[]{truckLoop,alienLoop,zombieLoop})if(clip!=null)MayhemSwarm.DestroyOwned(clip);}
    }
}
