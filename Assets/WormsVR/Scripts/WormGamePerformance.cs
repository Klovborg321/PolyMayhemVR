using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace WormsVR
{
    public sealed partial class WormGame
    {
        void ConfigureFramePacing()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Application.targetFrameRate=72;QualitySettings.vSyncCount=0;Time.maximumDeltaTime=1f/15;
            if(GetComponent<WormQuestFrameMonitor>()==null)gameObject.AddComponent<WormQuestFrameMonitor>();
#endif
        }
    }
}
