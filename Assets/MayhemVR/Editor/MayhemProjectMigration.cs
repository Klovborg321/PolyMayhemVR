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
  const int Version=4;const string Marker="ProjectSettings/MayhemMigrations.txt";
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
   int done=Done();if(done>=Version)return;
   if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating){EditorApplication.delayCall+=Run;return;}
   File.WriteAllText(Marker,Version.ToString());
   try
   {
    MayhemConstructionKitBuilder.Build();var log="MAYHEM PROJECT FIXES "+(done+1)+"-"+Version+": construction kit rebuilt.";
    // Version 2: coloured, windowed and graffiti containers, container forts, crane ladders, pipe floors.
    if(done<2)log+="\nCONSTRUCTION SITE UPGRADE\n"+string.Join("\n",MayhemConstructionSiteUpgrade.UpgradeClosedSites());
    // Version 3: concrete pipes get solid box colliders (kit rebuild above is all it needs).
    // Version 4: props settled again with every corner sampled, so no bottom floats (terrain and mesh stages).
    if(done<4)log+="\nPROP GROUNDING\n"+string.Join("\n",MayhemPropGrounding.SettleClosedStages());
    Debug.Log(log);
   }
   catch(System.Exception e){Debug.LogError("Mayhem project fixes failed: "+e);}
  }
 }
}