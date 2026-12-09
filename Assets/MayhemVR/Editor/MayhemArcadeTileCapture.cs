using System.Collections.Generic;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
 /// <summary>
 /// Takes the picture for each tile on the arcade board: opens the game's map (MayhemArcadeGame.pictureScene), puts
 /// a camera up high behind the spawn looking across the map (behind the start line for racing, beside the pitch for
 /// paddle ball), renders it and saves Resources/ArcadeTiles/&lt;id&gt;.png. The game's name is drawn on the tile in the
 /// menu, so the picture has no text. Run it again after changing a map.
 /// </summary>
 public static class MayhemArcadeTileCapture
 {
  const string Folder="Assets/MayhemVR/Resources/ArcadeTiles/";const int Width=768,Height=432;
  [MenuItem("Mayhem VR/Arcade/Capture Tile Pictures")]
  static void Menu()=>Debug.Log("ARCADE TILE PICTURES\n"+CaptureAll());
  public static string CaptureAll()
  {
   Directory.CreateDirectory(Folder);var lines=new List<string>();
   foreach(var g in MayhemArcade.Games){try{lines.Add(g.id+": "+Capture(g));}catch(System.Exception e){lines.Add(g.id+": failed - "+e.Message);}}
   AssetDatabase.Refresh();return string.Join("\n",lines);
  }
  internal static string Capture(MayhemArcadeGame g)
  {
   if(string.IsNullOrEmpty(g.pictureScene)||!File.Exists(g.pictureScene))return "no scene "+g.pictureScene;
   var scene=SceneManager.GetSceneByPath(g.pictureScene);bool opened=false;
   if(!scene.IsValid()||!scene.isLoaded){scene=EditorSceneManager.OpenScene(g.pictureScene,OpenSceneMode.Additive);opened=true;}
   var previous=SceneManager.GetActiveScene();GameObject go=null;RenderTexture rt=null;Texture2D tex=null;
   try
   {
    SceneManager.SetActiveScene(scene);Physics.SyncTransforms();
    Pose(scene,out var position,out var target);
    go=new GameObject("Tile camera");SceneManager.MoveGameObjectToScene(go,scene);var cam=go.AddComponent<Camera>();
    cam.scene=scene;cam.fieldOfView=48;cam.nearClipPlane=.3f;cam.farClipPlane=2000;cam.clearFlags=CameraClearFlags.Skybox;cam.allowMSAA=true;
    cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
    rt=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=1};cam.targetTexture=rt;
    var request=new RenderPipeline.StandardRequest{destination=rt};
    if(RenderPipeline.SupportsRenderRequest(cam,request))RenderPipeline.SubmitRenderRequest(cam,request);else cam.Render();
    var active=RenderTexture.active;RenderTexture.active=rt;tex=new Texture2D(Width,Height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,Width,Height),0,0);tex.Apply();RenderTexture.active=active;
    string path=Folder+g.id+".png";File.WriteAllBytes(path,tex.EncodeToPNG());AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
    var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Default;importer.npotScale=TextureImporterNPOTScale.None;importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=1024;importer.SaveAndReimport();
    return "saved "+path+" from "+scene.name;
   }
   finally
   {
    if(go!=null)Object.DestroyImmediate(go);if(rt!=null){rt.Release();Object.DestroyImmediate(rt);}if(tex!=null)Object.DestroyImmediate(tex);
    if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
    if(opened)EditorSceneManager.CloseScene(scene,true);
   }
  }
  static T Find<T>(Scene scene) where T:Component=>scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).FirstOrDefault();
  // Where the camera stands and what it looks at, from the map's own markers.
  static void Pose(Scene scene,out Vector3 position,out Vector3 target)
  {
   var track=Find<MayhemRaceTrack>(scene);var stage=Find<MayhemStage>(scene);
   if(track!=null&&track.Valid)
   {
    position=track.Lateral(-12,track.roadWidth*.35f)+Vector3.up*6.5f;target=track.Point(3)+Vector3.up*3;
   }
   else if(stage!=null&&stage.footballCenter!=null)
   {
    var c=stage.footballCenter;position=c.position-c.right*Mathf.Max(30,stage.footballHalfSize.x*1.4f)+Vector3.up*16;target=c.position;
   }
   else
   {
    var anchor=stage==null?null:stage.pvpSpawnA!=null?stage.pvpSpawnA:stage.playerSpawn;
    Vector3 a=anchor!=null?anchor.position:Vector3.zero;
    Vector3 b=stage!=null&&stage.defenceCenter!=null?stage.defenceCenter.position:stage!=null&&stage.pvpSpawnB!=null?stage.pvpSpawnB.position:stage!=null&&stage.battleCenter!=null?stage.battleCenter.position:a+(anchor!=null?anchor.forward:Vector3.forward)*60;
    var dir=b-a;dir.y=0;if(dir.sqrMagnitude<1)dir=Vector3.forward;dir.Normalize();float span=Mathf.Clamp(Vector3.Distance(a,b),30,200);
    target=Vector3.Lerp(a,b,.45f)+Vector3.up*2;bool flying=stage!=null&&!stage.groundedMovement;position=target-dir*Mathf.Max(55,span*.7f)+Vector3.up*(flying?60:Mathf.Max(30,span*.3f));
   }
   // Never inside a hill or a building.
   if(Physics.Raycast(position+Vector3.up*300,Vector3.down,out var hit,600,~0,QueryTriggerInteraction.Ignore)&&hit.point.y>position.y-4)position.y=hit.point.y+8;
  }
 }
}
