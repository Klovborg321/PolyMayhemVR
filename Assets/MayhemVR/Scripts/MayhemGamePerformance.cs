using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace MayhemVR
{
    public sealed partial class MayhemGame
    {
        void ConfigureFramePacing()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Application.targetFrameRate=MayhemQuestRefreshRate.Current>0?Mathf.RoundToInt(MayhemQuestRefreshRate.Current):90;QualitySettings.vSyncCount=0;Time.maximumDeltaTime=1f/30; // a hitch slows the game briefly instead of 66 ms catch-up steps
            if(GetComponent<MayhemQuestFrameMonitor>()==null)gameObject.AddComponent<MayhemQuestFrameMonitor>();
#endif
        }
    }
}
