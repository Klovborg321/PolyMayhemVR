#if UNITY_ANDROID
using System.IO;using System.Text.RegularExpressions;using UnityEditor.Android;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Removes permissions the game does not use from the Quest build: Bluetooth (added by the voice chat SDK) and eye
 /// tracking (added by eye-tracked foveation in OpenXR). Runs after OpenXR's own manifest step and marks them
 /// tools:node="remove", so the Gradle merge drops them from every library too. RECORD_AUDIO stays: voice chat uses it.
 /// </summary>
 sealed class MayhemStripPermissions:IPostGenerateGradleAndroidProject
 {
  static readonly string[] Unused={"android.permission.BLUETOOTH_CONNECT","android.permission.BLUETOOTH","com.oculus.permission.EYE_TRACKING"};
  public int callbackOrder=>1000;
  public void OnPostGenerateGradleAndroidProject(string path)
  {
   foreach(var manifest in new[]{Path.Combine(path,"src/main/AndroidManifest.xml"),Path.Combine(path,"../launcher/src/main/AndroidManifest.xml")})
   {
    if(!File.Exists(manifest))continue;var xml=File.ReadAllText(manifest);
    foreach(var p in Unused)xml=Regex.Replace(xml,@"\s*<uses-permission[^>]*"""+Regex.Escape(p)+@"""[^>]*/>","");
    xml=Regex.Replace(xml,@"\s*<uses-feature[^>]*""oculus.software.eye_tracking""[^>]*/>","");
    if(!xml.Contains("xmlns:tools="))xml=Regex.Replace(xml,"<manifest","<manifest xmlns:tools=\"http://schemas.android.com/tools\"",RegexOptions.None,System.TimeSpan.FromSeconds(1));
    var remove="";foreach(var p in Unused)remove+="\n  <uses-permission android:name=\""+p+"\" tools:node=\"remove\" />";
    int at=xml.IndexOf("<application");if(at<0)at=xml.LastIndexOf("</manifest>");xml=xml.Insert(at,remove.TrimStart('\n')+"\n  ");
    File.WriteAllText(manifest,xml);
   }
  }
 }
}
#endif
