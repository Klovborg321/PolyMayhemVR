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
  static MayhemProjectMigration(){if(Application.isBatchMode||Done()>=Version)return;EditorApplication.delayCall+=Run;}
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