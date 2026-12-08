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
        EnumerateRates enumerate;RequestRate request;
        protected override bool OnInstanceCreate(ulong instance)
        {
            if(!OpenXRRuntime.IsExtensionEnabled("XR_FB_display_refresh_rate"))return false;
            var get=Marshal.GetDelegateForFunctionPointer<GetProc>(xrGetInstanceProcAddr);
            if(get(instance,"xrEnumerateDisplayRefreshRatesFB",out var a)!=0||get(instance,"xrRequestDisplayRefreshRateFB",out var b)!=0||a==IntPtr.Zero||b==IntPtr.Zero)return false;
            enumerate=Marshal.GetDelegateForFunctionPointer<EnumerateRates>(a);request=Marshal.GetDelegateForFunctionPointer<RequestRate>(b);return true;
        }
        protected override void OnSessionBegin(ulong session)
        {
            if(enumerate==null||request==null||enumerate(session,0,out uint count,null)!=0||count==0||count>32)return;
            var rates=new float[count];if(enumerate(session,count,out count,rates)!=0)return;
            foreach(float rate in rates)if(Mathf.Abs(rate-72)<.1f){int result=request(session,rate);Debug.Log("Quest 72 Hz display request: "+result);return;}
            Debug.LogWarning("72 Hz unavailable; retaining headset refresh rate.");
        }
        protected override void OnInstanceDestroy(ulong instance){enumerate=null;request=null;}
    }
}
