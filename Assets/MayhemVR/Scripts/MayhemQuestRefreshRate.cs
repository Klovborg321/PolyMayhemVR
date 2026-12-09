using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
namespace MayhemVR
{
#if UNITY_EDITOR
    [UnityEditor.XR.OpenXR.Features.OpenXRFeature(UiName="Arcade Quest frame pacing",BuildTargetGroups=new[]{UnityEditor.BuildTargetGroup.Android},Company="Niels",Version="1",FeatureId=FeatureId,OpenxrExtensionStrings="XR_FB_display_refresh_rate")]
#endif
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormQuestRefreshRate")]
    public sealed class MayhemQuestRefreshRate:OpenXRFeature
    {
        public const string FeatureId="com.niels.arcade.refresh-rate";
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int GetProc(ulong instance,[MarshalAs(UnmanagedType.LPStr)]string name,out IntPtr pointer);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int EnumerateRates(ulong session,uint capacity,out uint count,[Out]float[] rates);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int RequestRate(ulong session,float rate);
        EnumerateRates enumerate;RequestRate request;ulong session;
        static MayhemQuestRefreshRate active;static float[] rates=new float[0];
        /// <summary>The refresh rate last asked for (0 before the headset session starts).</summary>
        public static float Current {get;private set;}
        public static bool Has(float hz){foreach(var r in rates)if(Mathf.Abs(r-hz)<.5f)return true;return false;}
        /// <summary>Ask the headset for this refresh rate, if it offers it. Also sets the game's frame rate target.</summary>
        public static bool Request(float hz)
        {
            var f=active;if(f==null||f.request==null||f.session==0)return false;
            foreach(float r in rates)if(Mathf.Abs(r-hz)<.5f){int result=f.request(f.session,r);if(result==0){Current=r;Application.targetFrameRate=Mathf.RoundToInt(r);}Debug.Log("Quest "+r+" Hz display request: "+result);return result==0;}
            return false;
        }
        protected override bool OnInstanceCreate(ulong instance)
        {
            if(!OpenXRRuntime.IsExtensionEnabled("XR_FB_display_refresh_rate"))return false;
            var get=Marshal.GetDelegateForFunctionPointer<GetProc>(xrGetInstanceProcAddr);
            if(get(instance,"xrEnumerateDisplayRefreshRatesFB",out var a)!=0||get(instance,"xrRequestDisplayRefreshRateFB",out var b)!=0||a==IntPtr.Zero||b==IntPtr.Zero)return false;
            enumerate=Marshal.GetDelegateForFunctionPointer<EnumerateRates>(a);request=Marshal.GetDelegateForFunctionPointer<RequestRate>(b);active=this;return true;
        }
        protected override void OnSessionBegin(ulong xrSession)
        {
            session=xrSession;
            if(enumerate==null||request==null||enumerate(session,0,out uint count,null)!=0||count==0||count>32)return;
            var found=new float[count];if(enumerate(session,count,out count,found)!=0)return;rates=found;
            // 90 Hz where the headset offers it; the frame monitor drops a map back to 72 Hz if it can't keep up.
            if(!Request(90)&&!Request(72))Debug.LogWarning("90/72 Hz unavailable; retaining headset refresh rate.");
        }
        protected override void OnSessionEnd(ulong xrSession){session=0;}
        protected override void OnInstanceDestroy(ulong instance){enumerate=null;request=null;if(active==this)active=null;}
    }
}
