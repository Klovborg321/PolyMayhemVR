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
  const int Version=10;const string Marker="ProjectSettings/MayhemMigrations.txt";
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
    // (Version 2's upgrade now runs as part of version 5.)
    // Version 3: concrete pipes get solid box colliders (kit rebuild above is all it needs).
    // Version 4: props settled again with every corner sampled, so no bottom floats (terrain and mesh stages).
    // (Version 4's pass is replaced by version 5.)
    // Version 5: the terrain stages were put back to their original props and ground (before any settling), so the
    // construction site is upgraded again and every stage is settled once with the final rules: buildings level on
    // flat pads, containers, pipes, walls and the like tilted to follow the slope, nothing floating.
    if(done<5){AssetDatabase.Refresh();log+="\nCONSTRUCTION SITE UPGRADE\n"+string.Join("\n",MayhemConstructionSiteUpgrade.UpgradeClosedSites(false));log+="\nPROP GROUNDING\n"+string.Join("\n",MayhemPropGrounding.SettleClosedStages());}
    // Version 6: stages 06-10 crowded with houses and cover so no standing spot is more than 10 m from cover.
    if(done<6)log+="\nCOVER FILL (10 m rule)\n"+string.Join("\n",MayhemCoverFill.FillClosedStages());
    // Version 7: Stage_11 "Canyon Rally" finished as a race track (graded dirt road along the trail, painted canyon
    // terrain, start gantry, scenery, track and stage settings), and a second, harder cover pass on stages 06-10.
    if(done<7){log+="\nCANYON RALLY\n"+MayhemRaceTrackBuilder.BuildStage();log+="\nCOVER FILL, SECOND PASS\n"+string.Join("\n",MayhemCoverFill.FillClosedStages());}
    // Version 8: a picture for every tile on the arcade game board, taken from each game's map.
    if(done<8)log+="\nARCADE TILE PICTURES\n"+MayhemArcadeTileCapture.CaptureAll();
    // Version 9: Canyon Rally rebuilt with race-day props (grandstands, barriers, signs, cones, billboards, lights, flags).
    if(done<9)log+="\nCANYON RALLY TRACKSIDE\n"+MayhemRaceTrackBuilder.BuildStage()+"\n"+MayhemArcadeTileCapture.CaptureAll();
    // Version 10: racing takes up to 8 cars, so Canyon Rally is rebuilt with 8 painted grid slots.
    if(done<10&&done>=9)log+="\nCANYON RALLY, 8-CAR GRID\n"+MayhemRaceTrackBuilder.BuildStage();
    Debug.Log(log);
   }
   catch(System.Exception e){Debug.LogError("Mayhem project fixes failed: "+e);}
  }
 }
}