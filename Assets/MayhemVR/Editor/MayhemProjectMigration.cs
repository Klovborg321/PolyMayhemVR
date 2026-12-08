using System.IO;using UnityEditor;using UnityEngine;
namespace MayhemVR.Editor
{
 /// <summary>
 /// One-off project fixes that run by themselves the next time the editor loads scripts, once per project
 /// (the done version is kept in ProjectSettings/MayhemMigrations.txt). Version 1: rebuild the construction kit so
 /// its ladders stand against their containers and scaffolds, then settle props onto the terrain in every terrain
 /// stage that is not open. The scene you have open is never touched.
 /// </summary>
 [InitializeOnLoad]
 static class MayhemProjectMigration
 {
  const int Version=1;const string Marker="ProjectSettings/MayhemMigrations.txt";
  public const string ApkName="PolyMayhemVR.apk";
  static MayhemProjectMigration(){RenameApk();if(Application.isBatchMode||Done()>=Version)return;EditorApplication.delayCall+=Run;}
  // Build And Run reuses the last APK path Unity remembers, which was still Snakes.apk: point it at PolyMayhemVR.apk.
  static void RenameApk()
  {
   string old=EditorUserBuildSettings.GetBuildLocation(BuildTarget.Android);string file=Path.GetFileName(old??"");
   if(file==ApkName)return;
   if(string.IsNullOrEmpty(old)||file.Equals("Snakes.apk",System.StringComparison.OrdinalIgnoreCase)||file.Equals("WormsRift.apk",System.StringComparison.OrdinalIgnoreCase)||file.Equals("MayhemRift.apk",System.StringComparison.OrdinalIgnoreCase))
   {string folder=string.IsNullOrEmpty(old)?"Builds/Quest":Path.GetDirectoryName(old);EditorUserBuildSettings.SetBuildLocation(BuildTarget.Android,Path.Combine(folder,ApkName).Replace('\\','/'));}
  }
  static int Done()=>File.Exists(Marker)&&int.TryParse(File.ReadAllText(Marker).Trim(),out int value)?value:0;
  static void Run()
  {
   if(Done()>=Version)return;
   if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating){EditorApplication.delayCall+=Run;return;}
   File.WriteAllText(Marker,Version.ToString());
   try
   {
    MayhemConstructionKitBuilder.Build();
    Debug.Log("MAYHEM PROJECT FIX 1: construction kit rebuilt (ladders moved against their objects).\nPROP GROUNDING\n"+string.Join("\n",MayhemPropGrounding.SettleClosedStages()));
   }
   catch(System.Exception e){Debug.LogError("Mayhem project fix 1 failed: "+e);}
  }
 }
}