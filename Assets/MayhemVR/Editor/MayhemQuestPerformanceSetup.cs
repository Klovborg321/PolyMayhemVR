using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
namespace MayhemVR.Editor
{
    public sealed class MayhemQuestPerformanceSetup:IPreprocessBuildWithReport
    {
        public int callbackOrder=>-10000;
        public void OnPreprocessBuild(BuildReport report){if(report.summary.platform==BuildTarget.Android)Configure();}
        [InitializeOnLoadMethod]static void Queue(){EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlayingOrWillChangePlaymode&&!AssetDatabase.IsAssetImportWorkerProcess()&&AssetDatabase.LoadMainAssetAtPath("Assets/XR/Settings/OpenXRPackageSettings.asset")!=null)Configure();};}
        public static void Configure()
        {
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if(settings!=null){var pacing=settings.GetFeature<MayhemQuestRefreshRate>();if(pacing!=null&&!pacing.enabled){pacing.enabled=true;EditorUtility.SetDirty(pacing);}var foveation=settings.GetFeature<FoveatedRenderingFeature>();if(foveation!=null&&!foveation.enabled){foveation.enabled=true;EditorUtility.SetDirty(foveation);}if(settings.foveatedRenderingApi!=OpenXRSettings.BackendFovationApi.SRPFoveation){settings.foveatedRenderingApi=OpenXRSettings.BackendFovationApi.SRPFoveation;EditorUtility.SetDirty(settings);}}
            var mobile=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if(mobile!=null){mobile.shadowDistance=25;mobile.shadowCascadeCount=1;mobile.maxAdditionalLightsCount=2;mobile.supportsHDR=false;mobile.supportsCameraDepthTexture=false;mobile.supportsCameraOpaqueTexture=false;mobile.renderScale=.8f;mobile.msaaSampleCount=4;var data=new SerializedObject(mobile);data.FindProperty("m_SoftShadowsSupported").boolValue=false;data.FindProperty("m_AdditionalLightsRenderingMode").intValue=2;data.FindProperty("m_AdditionalLightShadowsSupported").boolValue=false;data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(mobile);}
            PlayerSettings.Android.optimizedFramePacing=true;AssetDatabase.SaveAssets();
        }
    }
}
