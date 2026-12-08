using System.IO;using System.Linq;using UnityEditor;using UnityEditor.Build;using UnityEditor.Build.Reporting;using UnityEngine;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Meta Horizon Store requirements for the Quest APK, applied every time the editor loads scripts:
 /// target SDK 34 or lower, android:installLocation="auto" and a landscape screen orientation. Also adds
 /// "Mayhem VR > Build > Quest Store APK (Release)", which builds a signed release (not development) APK with
 /// a higher version code, ready to upload.
 /// </summary>
 [InitializeOnLoad]
 public static class MayhemStoreBuild
 {
  static MayhemStoreBuild(){if(!Application.isBatchMode)EditorApplication.delayCall+=()=>Apply(false);}
  /// <summary>Puts the store settings in place; returns true if anything changed.</summary>
  public static bool Apply(bool log)
  {
   bool changed=false;
   if(PlayerSettings.Android.targetSdkVersion!=AndroidSdkVersions.AndroidApiLevel34){PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel34;changed=true;}
   if(PlayerSettings.Android.preferredInstallLocation!=AndroidPreferredInstallLocation.Auto){PlayerSettings.Android.preferredInstallLocation=AndroidPreferredInstallLocation.Auto;changed=true;}
   if(PlayerSettings.defaultInterfaceOrientation!=UIOrientation.LandscapeLeft){PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;changed=true;}
   if(changed){AssetDatabase.SaveAssets();Debug.Log("Mayhem VR: Quest store settings applied (target SDK 34, install location auto, landscape).");}
   else if(log)Debug.Log("Mayhem VR: Quest store settings already in place.");
   return changed;
  }
  [MenuItem("Mayhem VR/Build/Quest Store APK (Release)")]
  static void BuildRelease()
  {
   Apply(true);
   if(!PlayerSettings.Android.useCustomKeystore||string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)||!File.Exists(PlayerSettings.Android.keystoreName))
   {EditorUtility.DisplayDialog("Release keystore needed","Set a release keystore in Project Settings > Player > Android > Publishing Settings first.","OK");SettingsService.OpenProjectSettings("Project/Player");return;}
   if(string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)||string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
   {EditorUtility.DisplayDialog("Keystore passwords needed","Unity forgets the keystore passwords when it restarts. Type the keystore and key passwords in Project Settings > Player > Android > Publishing Settings, then run this menu again.","OK");SettingsService.OpenProjectSettings("Project/Player");return;}
   if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android&&!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android))return;
   int code=PlayerSettings.Android.bundleVersionCode;PlayerSettings.Android.bundleVersionCode=code+1; // every store upload needs a higher version code
   EditorUserBuildSettings.development=false;EditorUserBuildSettings.buildAppBundle=false;
   string path=Path.GetFullPath("Builds/Quest/"+MayhemProjectMigration.ApkName);Directory.CreateDirectory(Path.GetDirectoryName(path));
   var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=path,target=BuildTarget.Android,options=BuildOptions.None});
   if(report.summary.result==BuildResult.Succeeded){AssetDatabase.SaveAssets();Debug.Log("Mayhem VR: store APK built, version code "+PlayerSettings.Android.bundleVersionCode+": "+path);EditorUtility.RevealInFinder(path);}
   else{PlayerSettings.Android.bundleVersionCode=code;Debug.LogError("Mayhem VR: store APK build "+report.summary.result+" ("+report.summary.totalErrors+" errors).");}
  }
 }
}
