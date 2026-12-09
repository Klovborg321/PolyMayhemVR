using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace MayhemVR
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormQuestFrameMonitor")]
    public sealed class MayhemQuestFrameMonitor:MonoBehaviour
    {
        readonly List<XRDisplaySubsystem> displays=new List<XRDisplaySubsystem>();
        XRDisplaySubsystem display;float nextDisplayCheck;int frames,lateFrames;float worst,seconds;bool wasFighting;MayhemGame game;
        public int SampledFrames=>frames;public int LateFrames=>lateFrames;public float WorstMilliseconds=>worst*1000;
        void Awake(){game=GetComponent<MayhemGame>();}
        void Update()
        {
            if(Time.unscaledTime>=nextDisplayCheck){nextDisplayCheck=Time.unscaledTime+2;SubsystemManager.GetSubsystems(displays);foreach(var candidate in displays)if(candidate.running){display=candidate;display.foveatedRenderingLevel=.5f;break;}}
            bool fighting=game!=null&&game.IsFighting;
            if(fighting){float dt=Time.unscaledDeltaTime;if(wasFighting&&seconds>2){frames++;if(dt>1.1f/Mathf.Max(60,MayhemQuestRefreshRate.Current))lateFrames++;worst=Mathf.Max(worst,dt);}seconds+=dt;}
            else if(wasFighting){Debug.Log("Quest frame pacing: "+frames+" frames, "+lateFrames+" over 15.3 ms, worst "+(worst*1000).ToString("F1")+" ms. Profile CPU/GPU on device to confirm 72 FPS.");frames=lateFrames=0;seconds=worst=0;}
            wasFighting=fighting;
            Adapt(fighting);
        }
        // 90 Hz when the map keeps up. Over a few seconds of play, if more than one frame in eight misses 90 Hz, this map
        // goes back to 72 Hz (smooth 72 beats stuttering 90). A new map tries 90 again.
        int windowFrames,windowLate;float windowTime;string scene;
        void Adapt(bool playing)
        {
            var now=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if(now!=scene){scene=now;windowFrames=windowLate=0;windowTime=0;if(MayhemQuestRefreshRate.Current>0&&MayhemQuestRefreshRate.Current<89&&MayhemQuestRefreshRate.Has(90))MayhemQuestRefreshRate.Request(90);}
            if(!playing||MayhemQuestRefreshRate.Current<89)return;
            float dt=Time.unscaledDeltaTime;if(dt>.25f)return;windowFrames++;windowTime+=dt;if(dt>1.25f/90)windowLate++;
            if(windowTime<4)return;
            if(windowLate>windowFrames/8){Debug.Log("Quest: "+windowLate+"/"+windowFrames+" frames late at 90 Hz on "+scene+"; using 72 Hz here.");MayhemQuestRefreshRate.Request(72);}
            windowFrames=windowLate=0;windowTime=0;
        }
    }
}
