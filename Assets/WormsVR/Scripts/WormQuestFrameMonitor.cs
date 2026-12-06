using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace WormsVR
{
    public sealed class WormQuestFrameMonitor:MonoBehaviour
    {
        readonly List<XRDisplaySubsystem> displays=new List<XRDisplaySubsystem>();
        XRDisplaySubsystem display;float nextDisplayCheck;int frames,lateFrames;float worst,seconds;bool wasFighting;WormGame game;
        public int SampledFrames=>frames;public int LateFrames=>lateFrames;public float WorstMilliseconds=>worst*1000;
        void Awake(){game=GetComponent<WormGame>();}
        void Update()
        {
            if(Time.unscaledTime>=nextDisplayCheck){nextDisplayCheck=Time.unscaledTime+2;SubsystemManager.GetSubsystems(displays);foreach(var candidate in displays)if(candidate.running){display=candidate;display.foveatedRenderingLevel=.5f;break;}}
            bool fighting=game!=null&&game.IsFighting;
            if(fighting){float dt=Time.unscaledDeltaTime;if(wasFighting&&seconds>2){frames++;if(dt>1.1f/72)lateFrames++;worst=Mathf.Max(worst,dt);}seconds+=dt;}
            else if(wasFighting){Debug.Log("Quest frame pacing: "+frames+" frames, "+lateFrames+" over 15.3 ms, worst "+(worst*1000).ToString("F1")+" ms. Profile CPU/GPU on device to confirm 72 FPS.");frames=lateFrames=0;seconds=worst=0;}
            wasFighting=fighting;
        }
    }
}
