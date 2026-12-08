using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace MayhemVR.Editor
{
    public static class MayhemThemeCourseBuilder
    {
        [MenuItem("Mayhem VR/Stages/Create Football and Zombie Example Courses")]
        public static void CreateExamples()
        {
            if(string.IsNullOrEmpty(SceneManager.GetActiveScene().path))throw new InvalidOperationException("Open a saved course scene before creating example courses.");
            Directory.CreateDirectory("Assets/Scenes");Directory.CreateDirectory("Assets/MayhemVR/Materials/Themes");
            Create("Assets/Scenes/Stage_04_football.unity",true);Create("Assets/Scenes/Stage_05_zombies.unity",false);
            var list=Resources.Load<MayhemStageList>("MayhemStages");
            foreach(var path in new[]{"Assets/Scenes/Stage_04_football.unity","Assets/Scenes/Stage_05_zombies.unity"})
            {
                if(list!=null&&!list.scenes.Contains(path)){list.scenes.Add(path);EditorUtility.SetDirty(list);}
                if(!EditorBuildSettings.scenes.Any(s=>s.path==path))EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();
            }
            AssetDatabase.SaveAssets();
        }
        static Material Mat(string name,Color colour)
        {
            string path="Assets/MayhemVR/Materials/Themes/"+name+".mat";var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing!=null)return existing;
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")){name=name,color=colour};if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",colour);AssetDatabase.CreateAsset(material,path);return material;
        }
        static GameObject Box(Transform root,string name,Vector3 position,Vector3 size,Material material,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;if(!solid)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        static Transform Marker(Transform root,string name,Vector3 position)
        {var marker=new GameObject(name).transform;marker.SetParent(root,false);marker.position=position;return marker;}
        static void Create(string path,bool football)
        {
            if(File.Exists(path))return;
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                var root=new GameObject(football?"Beach Ball Stadium":"Zombie Defence Course").transform;
                var grass=Mat("Pitch green",new Color(.12f,.4f,.22f));var white=Mat("Warm white",new Color(.92f,.94f,.88f));var dark=Mat("Stadium steel",new Color(.14f,.22f,.3f));var blue=Mat("Blue seating",new Color(.10f,.40f,.8f));var red=Mat("Red seating",new Color(.85f,.18f,.12f));var stone=Mat("Defence paving",new Color(.35f,.38f,.35f));
                var stage=new GameObject("Mayhem Stage").AddComponent<MayhemStage>();stage.stageName=football?"Paddle Stadium":"Scrapyard";stage.groundedMovement=true;stage.mission=football?MayhemMission.Football:MayhemMission.Zombies;stage.availableMissions=new[]{stage.mission};
                stage.playerSpawn=Marker(stage.transform,"Player Spawn",new Vector3(0,.65f,football?-28:-18));stage.battleCenter=Marker(stage.transform,"Battle Center",Vector3.up);
                if(football)
                {
                    stage.footballCenter=Marker(stage.transform,"Football pitch centre",Vector3.zero);
                    Box(root,"Stadium field",new Vector3(0,-.5f,0),new Vector3(84,1,120),grass);
                    for(int i=0;i<10;i++)Box(root,"Mown grass stripe",new Vector3(0,.006f,-43.2f+i*9.6f),new Vector3(60,.01f,4.8f),i%2==0?Mat("Pitch light green",new Color(.16f,.48f,.25f)):grass,false);
                    Box(root,"Halfway line",new Vector3(0,.02f,0),new Vector3(60,.015f,.13f),white,false);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Box(root,"Touchline",new Vector3(side*30,.02f,0),new Vector3(.13f,.015f,90),white,false);
                        Box(root,"Goal line",new Vector3(0,.02f,side*45),new Vector3(60,.015f,.13f),white,false);
                        Box(root,"Side barrier",new Vector3(side*32,.7f,0),new Vector3(.5f,1.4f,98),dark);
                        for(int row=0;row<4;row++)Box(root,"Long grandstand seating",new Vector3(side*(34+row*2),1+row*.9f,0),new Vector3(1.7f,.7f,99),side<0?blue:red);
                        for(int row=0;row<3;row++)Box(root,"End grandstand seating",new Vector3(0,1+row*.9f,side*(52+row*2)),new Vector3(65,.7f,1.7f),side<0?blue:red);
                        for(int x=-1;x<=1;x+=2){Box(root,"Floodlight mast",new Vector3(x*39,9,side*47),new Vector3(.5f,18,.5f),dark);Box(root,"Floodlight panel",new Vector3(x*39,18,side*47),new Vector3(4,1.8f,1),white);}
                    }
                    for(int i=0;i<64;i++){float angle=i*Mathf.PI/32;var segment=Box(root,"Centre circle",new Vector3(Mathf.Sin(angle)*9,.03f,Mathf.Cos(angle)*9),new Vector3(.13f,.015f,.9f),white,false);segment.transform.rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg+90,0);}
                }
                else
                {
                    stage.defenceCenter=Marker(stage.transform,"Defend this building",Vector3.zero);stage.defenceRadius=12;
                    Box(root,"Defence ground",new Vector3(0,-.5f,0),new Vector3(240,1,240),stone);
                    var spots=new List<Transform>();
                    for(int i=0;i<16;i++)
                    {
                        float angle=i*Mathf.PI/8,radius=36+(i%3)*20;var position=new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
                        var cover=new GameObject("Concealed supply shelter "+i).transform;cover.SetParent(root,false);cover.position=position;cover.rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
                        Box(cover,"Cover back wall",new Vector3(0,2,2),new Vector3(9,4,1),dark);Box(cover,"Cover side wall",new Vector3(-4,2,0),new Vector3(1,4,5),blue);
                        spots.Add(Marker(stage.transform,"Supply marker "+i,cover.TransformPoint(new Vector3(-2,.85f,.2f))));
                    }
                    stage.hidingSpots=spots.ToArray();
                    for(int i=0;i<24;i++){float angle=i*Mathf.PI/12;Box(root,"Distant perimeter column",new Vector3(Mathf.Sin(angle)*112,3,Mathf.Cos(angle)*112),new Vector3(2,6,2),dark);}
                }
                var light=new GameObject("Daylight").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(45,-25,0);light.shadows=LightShadows.None;
                RenderSettings.ambientLight=new Color(.55f,.65f,.75f);RenderSettings.fog=false;
                EditorSceneManager.SaveScene(scene,path);
                var list=Resources.Load<MayhemStageList>("MayhemStages");if(list!=null&&!list.scenes.Contains(path)){list.scenes.Add(path);EditorUtility.SetDirty(list);}
                if(!EditorBuildSettings.scenes.Any(s=>s.path==path))EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();
            }
            finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }
    }
    // Unity preserves scene GUIDs on rename; keep the path-based course list in sync too.
    public sealed class MayhemStageRenameWatcher:AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] from)
        {
            var list=Resources.Load<MayhemStageList>("MayhemStages");if(list==null)return;bool changed=false;
            for(int i=0;i<moved.Length;i++){int index=list.scenes.IndexOf(from[i]);if(index>=0&&moved[i].EndsWith(".unity",StringComparison.OrdinalIgnoreCase)){list.scenes[index]=moved[i];changed=true;}}
            if(changed)
            {
                EditorUtility.SetDirty(list);var oldPaths=(string[])from.Clone();var newPaths=(string[])moved.Clone();
                EditorApplication.delayCall+=()=>
                {
                    if(list!=null)AssetDatabase.SaveAssetIfDirty(list);
                    var entries=EditorBuildSettings.scenes;bool update=false;
                    for(int i=0;i<oldPaths.Length;i++)for(int j=0;j<entries.Length;j++)if(entries[j].path==oldPaths[i]){entries[j]=new EditorBuildSettingsScene(newPaths[i],entries[j].enabled);update=true;}
                    if(update)EditorBuildSettings.scenes=entries;
                };
            }
        }
    }
}
