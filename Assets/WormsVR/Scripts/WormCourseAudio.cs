using System;
using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    public sealed partial class WormGame
    {
        float nextCourseAudio;AudioSource courseAudio;AudioClip truckLoop,alienLoop,zombieLoop;
        AudioClip EngineLoop(string name,float frequency,float roughness)
        {
            const int rate=22050;var data=new float[rate*4];var random=new System.Random((int)frequency);float noise=0;
            for(int i=0;i<data.Length;i++){float t=(float)i/rate;noise=Mathf.Lerp(noise,(float)random.NextDouble()*2-1,.07f);float envelope=.65f+.35f*Mathf.Sin(t*Mathf.PI*.5f);data[i]=(Mathf.Sin(t*frequency*Mathf.PI*2)*.08f+noise*roughness)*envelope;}
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        void CreateCourseAudio()
        {
            truckLoop=EngineLoop("Convoy diesel engine",70,.06f);alienLoop=EngineLoop("Alien thruster hum",110,.025f);zombieLoop=EngineLoop("Nearby zombie growl",45,.2f);
            var go=Child("Directional course audio");courseAudio=go.AddComponent<AudioSource>();courseAudio.loop=true;courseAudio.spatialBlend=1;courseAudio.dopplerLevel=0;courseAudio.minDistance=4;courseAudio.maxDistance=65;courseAudio.rolloffMode=AudioRolloffMode.Linear;courseAudio.volume=.30f;
        }
        void UpdateCourseAudio()
        {
            if(courseAudio==null)return;
            if(!IsFighting){if(courseAudio.isPlaying)courseAudio.Stop();return;}
            if(Time.unscaledTime<nextCourseAudio)return;nextCourseAudio=Time.unscaledTime+.1f;
            var mission=Match!=null?Match.Mission:(WormMission)remote.match.mission;AudioClip clip=null;Vector3 location=Vector3.zero;float nearest=float.MaxValue;
            IReadOnlyList<WormPropFrame> props=Match!=null?Match.Props:remote?.match?.props;
            if(mission==WormMission.Convoy||mission==WormMission.Zombies)
            {
                if(props!=null)foreach(var prop in props)if(prop.active&&prop.kind==(int)(mission==WormMission.Convoy?WormPropKind.Truck:WormPropKind.Zombie))
                {float distance=(prop.position-player.BodyPosition).sqrMagnitude;if(distance<nearest){nearest=distance;location=prop.position+Vector3.up;clip=mission==WormMission.Convoy?truckLoop:zombieLoop;}}
            }
            else if(mission!=WormMission.Football)
            {
                var frame=raiders.CaptureNetworkFrame();if(frame?.pilots!=null)foreach(var pilot in frame.pilots){float distance=(pilot.position-player.BodyPosition).sqrMagnitude;if(distance<nearest){nearest=distance;location=pilot.position;clip=alienLoop;}}
            }
            if(clip==null){if(courseAudio.isPlaying)courseAudio.Stop();return;}
            courseAudio.transform.position=location;if(courseAudio.clip!=clip){courseAudio.Stop();courseAudio.clip=clip;}if(!courseAudio.isPlaying)courseAudio.Play();
        }
        void DisposeCourseAudio(){foreach(var clip in new[]{truckLoop,alienLoop,zombieLoop})if(clip!=null)WormSwarm.DestroyOwned(clip);}
    }
}
