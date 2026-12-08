using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace MayhemVR.Editor
{
    [InitializeOnLoad]
    public static class QuestProjectSetup
    {
        public const string ScenePath="Assets/MayhemVR/Scenes/MayhemCity.unity";
        const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Lib(string file)=>Path.Combine(Root,"Library",file);
        static double nextPoll;
        static bool attempted;
        static readonly List<string> errors=new List<string>();
        [Serializable] sealed class Report
        {
            public bool success,playing,xrConfigured;
            public int assertions,level,mayhem,segments,credits;
            public string detail,scene,utc,phase,environment;
            public string[] errors;
        }
        static QuestProjectSetup()
        {
            EditorApplication.update+=Poll;
            Application.logMessageReceived+=(message,trace,type)=> { if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert) { if(errors.Count<20) errors.Add(message); } };
        }
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<nextPoll) return; nextPoll=EditorApplication.timeSinceStartup+1;
            if(EditorApplication.isCompiling||EditorApplication.isUpdating) return;
            if(File.Exists(Lib("MayhemVR.build-pending")) && EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                File.Delete(Lib("MayhemVR.build-pending")); BuildQuestApk(); return;
            }
            string path=Lib("MayhemVR.request");
            if(File.Exists(path)) { string command=File.ReadAllText(path).Trim().ToLowerInvariant(); File.Delete(path); Request(command); return; }
            if(attempted||EditorApplication.isPlayingOrWillChangePlaymode||File.Exists(Lib("MayhemVR-setup-v1.done"))||Find("UnityEngine.XR.OpenXR.OpenXRSettings")==null) return;
            attempted=true;
            try { ConfigureQuest(); CreatePlayableScene(); var report=RunChecks(); if(report.success) File.WriteAllText(Lib("MayhemVR-setup-v1.done"),DateTime.UtcNow.ToString("O")); }
            catch(Exception e) { Debug.LogWarning("Mayhem VR setup: "+e.GetBaseException()); }
        }
        [MenuItem("Mayhem VR/Stages/Add Stage Markers")]
        public static void AddStageMarkers()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(SceneManager.GetActiveScene().name.Equals("Stage_00_lobby",StringComparison.OrdinalIgnoreCase))return;
            var stage=Object.FindAnyObjectByType<MayhemStage>();
            if(stage==null){var go=new GameObject("Mayhem Stage");Undo.RegisterCreatedObjectUndo(go,"Add mayhem stage");stage=Undo.AddComponent<MayhemStage>(go);var rule=MayhemCourseRules.DefaultFor(SceneManager.GetActiveScene().path);stage.stageName=rule.displayName;stage.groundedMovement=!rule.flying;stage.availableMissions=rule.missions;stage.mission=rule.missions.Length==1?rule.missions[0]:MayhemMission.Random;}
            if(stage.battleCenter==null){var go=new GameObject("Battle Center");Undo.RegisterCreatedObjectUndo(go,"Add battle center");go.transform.SetParent(stage.transform);go.transform.position=new Vector3(0,1,1);stage.battleCenter=go.transform;}
            if(stage.playerSpawn==null){var go=new GameObject("Player Spawn");Undo.RegisterCreatedObjectUndo(go,"Add spawn");go.transform.SetParent(stage.transform);go.transform.position=new Vector3(0,.65f,-12);stage.playerSpawn=go.transform;}
            MayhemPvpSpawnAuthoring.Ensure(stage);EditorUtility.SetDirty(stage);EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);Selection.activeGameObject=stage.gameObject;
        }
        [MenuItem("Mayhem VR/Stages/Register Open Scene")]
        public static void RegisterStage()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var scene=SceneManager.GetActiveScene();if(string.IsNullOrEmpty(scene.path)){EditorUtility.DisplayDialog("Save stage first","Save this scene as a .unity file before registering it.","OK");return;}
            if(scene.name.Equals("Stage_00_lobby",StringComparison.OrdinalIgnoreCase)){Debug.Log("Lobby is the startup scene, not a campaign course.");return;}
            AddStageMarkers();
            var list=Resources.Load<MayhemStageList>("MayhemStages");
            if(list==null){System.IO.Directory.CreateDirectory("Assets/MayhemVR/Resources");list=ScriptableObject.CreateInstance<MayhemStageList>();AssetDatabase.CreateAsset(list,"Assets/MayhemVR/Resources/MayhemStages.asset");}
            Undo.RecordObject(list,"Register mayhem stage");if(!list.scenes.Contains(scene.path))list.scenes.Add(scene.path);EditorUtility.SetDirty(list);AssetDatabase.SaveAssets();
            var entries=EditorBuildSettings.scenes.ToList();int index=entries.FindIndex(entry=>entry.path==scene.path);
            if(index<0)entries.Add(new EditorBuildSettingsScene(scene.path,true));else entries[index].enabled=true;EditorBuildSettings.scenes=entries.ToArray();
            EditorSceneManager.SaveScene(scene);Selection.activeObject=list;
        }
        [MenuItem("Mayhem VR/Configure Quest")]
        public static void ConfigureQuest()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode before XR setup.");
            Type storeType=Require("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget"), metadata=Require("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore"), settingsType=Require("UnityEngine.XR.OpenXR.OpenXRSettings"),helpers=Require("UnityEditor.XR.OpenXR.Features.FeatureHelpers");
            object store=storeType.GetMethod("GetOrCreate",All).Invoke(null,null);
            foreach(var group in new[]{BuildTargetGroup.Android,BuildTargetGroup.Standalone})
            {
                object general=storeType.GetMethod("SettingsForBuildTarget",All).Invoke(store,new object[]{group});
                if(general==null) { storeType.GetMethod("CreateDefaultSettingsForBuildTarget",All).Invoke(store,new object[]{group}); general=storeType.GetMethod("SettingsForBuildTarget",All).Invoke(store,new object[]{group}); }
                var managerProperty=general.GetType().GetProperty("Manager",All); object manager=managerProperty.GetValue(general);
                if(manager==null) { storeType.GetMethod("CreateDefaultManagerSettingsForBuildTarget",All).Invoke(store,new object[]{group}); manager=managerProperty.GetValue(general); }
                general.GetType().GetProperty("InitManagerOnStart",All).SetValue(general,true);
                Set(manager,"automaticLoading",true); Set(manager,"automaticRunning",true);
                var assign=metadata.GetMethods(All).Single(m=>m.Name=="AssignLoader"&&m.GetParameters().Length==3);
                if(!(bool)assign.Invoke(null,new[]{manager,"UnityEngine.XR.OpenXR.OpenXRLoader",(object)group})) throw new InvalidOperationException("OpenXR assignment failed for "+group);
                helpers.GetMethod("RefreshFeatures",All).Invoke(null,new object[]{group});
                object settings=settingsType.GetMethod("GetSettingsForBuildTargetGroup",All).Invoke(null,new object[]{group});
                Enable(helpers,group,"com.unity.openxr.feature.input.oculustouch");
                if(group==BuildTargetGroup.Android) Enable(helpers,group,"com.unity.openxr.feature.metaquest");
                var mode=settings.GetType().GetProperty("renderMode",All); if(mode!=null) mode.SetValue(settings,Enum.Parse(mode.PropertyType,"SinglePassInstanced"));
                EditorUtility.SetDirty((Object)general); EditorUtility.SetDirty((Object)manager); EditorUtility.SetDirty((Object)settings);
            }
            EditorUtility.SetDirty((Object)store);
            PlayerSettings.productName="Mayhem"; PlayerSettings.companyName="Niels";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.niels.wormsrift");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel34; // Meta Horizon Store: 34 or lower
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
            PlayerSettings.colorSpace=ColorSpace.Linear; PlayerSettings.runInBackground=true;
            var mobile=AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_RPAsset.asset");
            if(mobile!=null) { Set(mobile,"requiresDepthTexture",false); Set(mobile,"requiresOpaqueTexture",false); Set(mobile,"supportsHDR",false); Set(mobile,"msaaSampleCount",4); EditorUtility.SetDirty(mobile); }
            AssetDatabase.SaveAssets(); Debug.Log("Mayhem VR: Quest + Quest Link OpenXR configured.");
        }
        static void Enable(Type helpers,BuildTargetGroup group,string id)
        {
            object feature=helpers.GetMethod("GetFeatureWithIdForBuildTarget",All).Invoke(null,new object[]{group,id});
            if(feature==null) throw new InvalidOperationException("Missing OpenXR feature "+id);
            feature.GetType().GetProperty("enabled",All).SetValue(feature,true); EditorUtility.SetDirty((Object)feature);
        }
        [MenuItem("Mayhem VR/Create playable scene")]
        public static void CreatePlayableScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode before creating scene.");
            Directory.CreateDirectory(Path.Combine(Root,"Assets/MayhemVR/Scenes")); Directory.CreateDirectory(Path.Combine(Root,"Assets/MayhemVR/Materials")); AssetDatabase.Refresh();
            if(!File.Exists(Path.Combine(Root,ScenePath)))
            {
                var previous=SceneManager.GetActiveScene(); var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                try
                {
                    SceneManager.SetActiveScene(scene); var game=new GameObject("Mayhem").AddComponent<MayhemGame>();
                    var refs=new List<Material>();
                    foreach(string name in new[]{"Lit","Unlit"})
                    {
                        string path="Assets/MayhemVR/Materials/Runtime"+name+".mat";
                        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(mat==null) { mat=new Material(Shader.Find("Universal Render Pipeline/"+name)); if(name=="Lit") { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",Color.white); } AssetDatabase.CreateAsset(mat,path); }
                        refs.Add(mat);
                    }
                    // Runtime shader materials are retained under Assets/MayhemVR/Resources.
                    EditorSceneManager.SaveScene(scene,ScenePath);
                }
                finally { if(previous.IsValid()&&previous.isLoaded) SceneManager.SetActiveScene(previous); EditorSceneManager.ClosePreviewScene(scene); }
            }
            // Preserve the user's starting scene and scene order.
            if(!EditorBuildSettings.scenes.Any(s=>s.path==ScenePath))
                EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(ScenePath,true)}).ToArray();
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Mayhem VR/Open city scene")]
        public static void OpenCityScene() { CreatePlayableScene(); if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }
        [MenuItem("Mayhem VR/Run smoke checks")]
        public static void SmokeChecks() { RunChecks(); }
        static Report RunChecks()
        {
            var report=NewReport(); var preview=EditorSceneManager.NewPreviewScene(); GameObject root=null;
            try
            {
                root=new GameObject("Mayhem tests"); SceneManager.MoveGameObjectToScene(root,preview); var swarm=root.AddComponent<MayhemSwarm>();
                swarm.Initialize(101,new Vector3Int(-12,1,-12),new Vector3Int(12,9,12),1); swarm.Running=false;
                Check(swarm.Spawn(7,new Vector3Int(3,3,3),Vector3Int.right,4,Color.green),"spawn",report);
                var before=swarm.GetComponentsInChildren<MayhemSegment>().ToDictionary(s=>s,s=>s.transform.position);
                var middle=SegmentAt(swarm,new Vector3(0,3,3)); Check(swarm.Hit(middle),"middle accepted",report);
                Check(swarm.MayhemCount==2&&swarm.SegmentCount==6,"middle produces two chains with six survivors",report);
                Check(!swarm.Hit(middle),"duplicate hit rejected",report);
                foreach(var segment in swarm.GetComponentsInChildren<MayhemSegment>()) Check(Vector3.Distance(segment.transform.position,before[segment])<.0001f,"split preserves visual positions",report);
                swarm.Hit(SegmentAt(swarm,new Vector3(3,3,3))); Check(swarm.MayhemCount==2&&swarm.SegmentCount==5,"head shortens",report);
                swarm.Hit(SegmentAt(swarm,new Vector3(-1,3,3))); Check(swarm.MayhemCount==2&&swarm.SegmentCount==4,"tail shortens",report);
                foreach(var segment in swarm.GetComponentsInChildren<MayhemSegment>()) swarm.Hit(segment);
                Check(swarm.MayhemCount==0&&swarm.SegmentCount==0,"clear all fragments",report);
                Check(swarm.Spawn(1,new Vector3Int(1,2,1),Vector3Int.forward,2,Color.cyan),"singleton spawn",report);
                swarm.Hit(swarm.GetComponentInChildren<MayhemSegment>()); Check(swarm.MayhemCount==0,"singleton removed",report);
                Check(!swarm.Spawn(3,new Vector3Int(12,3,3),Vector3Int.left,3,Color.white),"bounds rejected",report);
                Check(swarm.Spawn(17,new Vector3Int(8,3,3),Vector3Int.right,4,Color.yellow),"long spawn",report);
                Check(!swarm.Spawn(2,new Vector3Int(7,3,3),Vector3Int.right,4,Color.yellow),"overlap rejected",report);
                var remaining=new HashSet<int>(Enumerable.Range(-8,17)); var random=new System.Random(991);
                while(remaining.Count>0)
                {
                    int target=remaining.OrderBy(x=>x).ElementAt(random.Next(remaining.Count)); swarm.Hit(SegmentAt(swarm,new Vector3(target,3,3))); remaining.Remove(target);
                    Check(swarm.SegmentCount==remaining.Count,"random cut conservation",report);
                    Check(swarm.MayhemCount==remaining.Count(x=>!remaining.Contains(x-1)),"random cut connected components",report);
                }
                var twinObject=new GameObject("Twin"); twinObject.transform.SetParent(root.transform,false); var twin=twinObject.AddComponent<MayhemSwarm>();
                var min=new Vector3Int(-8,1,-8); var max=new Vector3Int(8,8,8); swarm.Initialize(1221,min,max,1); twin.Initialize(1221,min,max,1);
                swarm.Spawn(7,new Vector3Int(3,3,3),Vector3Int.right,5,Color.green); twin.Spawn(7,new Vector3Int(3,3,3),Vector3Int.right,5,Color.green);
                for(int step=0;step<300;step++)
                {
                    swarm.AdvanceSimulation(.1f); twin.AdvanceSimulation(.1f); var a=swarm.SnapshotCells(); var b=twin.SnapshotCells(); var occupied=new HashSet<Vector3Int>();
                    Check(a.Count==b.Count,"deterministic chain count",report);
                    for(int c=0;c<a.Count;c++)
                    {
                        Check(a[c].SequenceEqual(b[c]),"deterministic movement",report);
                        for(int i=0;i<a[c].Length;i++)
                        {
                            var cell=a[c][i]; Check(cell.x>=min.x&&cell.x<=max.x&&cell.y>=min.y&&cell.y<=max.y&&cell.z>=min.z&&cell.z<=max.z,"movement in bounds",report);
                            Check(occupied.Add(cell),"no logical overlap",report);
                            if(i>0) { var d=cell-a[c][i-1]; Check(Mathf.Abs(d.x)+Mathf.Abs(d.y)+Mathf.Abs(d.z)==1,"cardinal adjacency",report); }
                        }
                    }
                    Check(swarm.SegmentCount==7,"movement conserves links",report);
                }
                report.success=true; report.detail="Split, endpoint, singleton, random cuts, conservation, bounds, adjacency and deterministic movement passed.";
                swarm.Initialize(42,min,max,1);
                swarm.Spawn(4,new Vector3Int(3,5,3),Vector3Int.right,4,Color.green);
                var foodCell=new Vector3Int(-3,1,-2); int bites=0;
                swarm.FoodEaten+=cell=> { Check(cell==foodCell,"correct food consumed",report); bites++; };
                swarm.SetFood(new[]{foodCell});
                for(int step=0;step<1200 && swarm.FoodCount>0;step++) swarm.AdvanceSimulation(.1f);
                Check(swarm.FoodCount==0 && bites==1,"mayhem seeks and consumes food exactly once",report);
                for(int step=0;step<100;step++) swarm.AdvanceSimulation(.1f);
                Check(bites==1 && swarm.SegmentCount==4,"feeding does not duplicate bites or remove mayhem links",report);
                swarm.Initialize(42,min,max,1);
                swarm.Spawn(4,new Vector3Int(3,5,3),Vector3Int.right,4,Color.green);
                bool biteStarted=false; bool biteCancelled=false;
                swarm.FoodBiteChanged+=(cell,started)=> { if(started) biteStarted=true; else biteCancelled=true; };
                swarm.SetFood(new[]{foodCell});
                for(int step=0;step<1200 && !biteStarted;step++) swarm.AdvanceSimulation(.05f);
                Check(biteStarted && swarm.FoodCount==1,"food survives until chewing finishes",report);
                swarm.AdvanceSimulation(.5f);
                var eatingHead=SegmentAt(swarm,(Vector3)foodCell);
                Check(eatingHead.MouthOpening>.1f,"jaw opens during chewing",report);
                swarm.Hit(eatingHead);
                Check(biteCancelled && swarm.FoodCount==1,"shooting interrupts bite and preserves food",report);
                var clamped=MayhemPlayer.ClampIntersectionPosition(new Vector3(100,1.7f,-100));
                Check(clamped==new Vector3(10,1.7f,-12),"movement clamps to square and preserves height",report);
                Check(MayhemPlayer.ClampIntersectionPosition(new Vector3(-2,1.7f,4))==new Vector3(-2,1.7f,4),"movement inside square unchanged",report);
                var replicated=swarm.CaptureNetworkFrame();
                Check(replicated.Select(s=>s.id).Distinct().Count()==swarm.SegmentCount,"network segment IDs unique",report);
                twin.ApplyNetworkFrame(replicated);
                Check(twin.SegmentCount==swarm.SegmentCount&&twin.MayhemCount==swarm.MayhemCount,"replica matches authoritative counts",report);
                string json=JsonUtility.ToJson(new MayhemGame.GameFrame{mayhem=replicated,food=new[]{foodCell},phase="Fighting"});
                var compressed=MayhemMultiplayer.Zip(json);
                Check(MayhemMultiplayer.Unzip(compressed)==json,"compressed snapshot round trip",report);
                var restored=JsonUtility.FromJson<MayhemGame.GameFrame>(MayhemMultiplayer.Unzip(compressed));
                Check(restored.mayhem.Length==replicated.Length&&restored.food[0]==foodCell,"network frame serialization",report);
                swarm.Hit(swarm.GetComponentsInChildren<MayhemSegment>().First(s=>s.Owner==swarm));
                twin.ApplyNetworkFrame(swarm.CaptureNetworkFrame());
                Check(twin.SegmentCount==swarm.SegmentCount,"replica removes destroyed segments",report);
                report.detail+=" Replication IDs, compression and snapshot checks passed.";
                report.detail+=" Feeding pursuit and single-consumption checks passed.";
                CheckBallistics(report);
                Debug.Log("Mayhem VR smoke checks passed: "+report.assertions+" assertions.");
            }
            catch(Exception e) { report.success=false;report.detail=e.GetBaseException().ToString(); Debug.LogError(report.detail); }
            finally { if(root!=null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(preview); Write("MayhemVRSmokeCheck.json",report); }
            return report;
        }
        static MayhemSegment SegmentAt(MayhemSwarm swarm,Vector3 position) => swarm.GetComponentsInChildren<MayhemSegment>().First(s=>Vector3.Distance(s.transform.position,position)<.001f);
        static void CheckBallistics(Report report)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            var root=new GameObject("Shot test swarm");SceneManager.MoveGameObjectToScene(root,scene);
            try
            {
                var world=scene.GetPhysicsScene();var swarm=root.AddComponent<MayhemSwarm>();
                Action reset=()=> { swarm.Initialize(42,new Vector3Int(-200,1,-200),new Vector3Int(200,20,200),1);swarm.Running=false;swarm.Spawn(7,new Vector3Int(3,3,100),Vector3Int.right,2,Color.green);Physics.SyncTransforms(); };
                reset();
                var shot=MayhemBallistics.Fire(new Vector3(0,3,0),Vector3.forward,WeaponKind.Pulse,true,world);
                Check(shot.Hit&&shot.Destroyed==1&&swarm.MayhemCount==2&&swarm.SegmentCount==6,"100 metre middle hit splits snake",report);
                reset();
                var wall=new GameObject("Actual wall");wall.transform.SetParent(root.transform,false);wall.transform.position=new Vector3(0,3,50);wall.AddComponent<BoxCollider>().size=new Vector3(20,20,1);Physics.SyncTransforms();
                shot=MayhemBallistics.Fire(new Vector3(0,3,0),Vector3.forward,WeaponKind.Rail,true,world);
                Check(!shot.Hit&&swarm.SegmentCount==7,"scenery blocks long range shots",report);
                Object.DestroyImmediate(wall);Physics.SyncTransforms();
                shot=MayhemBallistics.Fire(new Vector3(3.53f,3,0),Vector3.forward,WeaponKind.Pulse,true,world);
                Check(shot.Hit&&swarm.SegmentCount==6,"visible bolt width registers grazing hit",report);
                reset();
                shot=MayhemBallistics.Fire(new Vector3(0,3,0),Vector3.forward,WeaponKind.Pulse,false,world);
                Check(shot.Hit&&swarm.SegmentCount==7,"client prediction cannot damage authoritative state",report);
                swarm.Clear();swarm.Spawn(7,new Vector3Int(0,3,80),Vector3Int.back,2,Color.green);Physics.SyncTransforms();
                shot=MayhemBallistics.Fire(new Vector3(0,3,0),Vector3.forward,WeaponKind.Rail,true,world);
                Check(shot.Destroyed==7&&swarm.SegmentCount==0,"laser tick pierces all seven aligned segments",report);
                report.detail+=" Long-range damage, wall blocking, bolt width and rail checks passed.";
            }
            finally { Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene); }
        }
        static void Check(bool condition,string detail,Report report) { report.assertions++; if(!condition) throw new InvalidOperationException(detail); }
        static void Request(string command)
        {
            var report=NewReport();
            try
            {
                switch(command)
                {
                    case "build":
                        if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before building.");
                        ConfigureQuest(); CreatePlayableScene();
                        File.WriteAllText(Lib("MayhemVR.build-pending"),DateTime.UtcNow.ToString("O"));
                        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android);
                        report.success=true; report.detail="Quest APK build queued."; break;
                    case "setup": ConfigureQuest(); CreatePlayableScene(); report=RunChecks(); break;
                    case "smoke": report=RunChecks(); break;
                    case "play":
                        CreatePlayableScene();
                        for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save modified scenes first.");
                        EditorSceneManager.OpenScene(ScenePath); EditorApplication.isPlaying=true; report.success=true; report.detail="Play requested."; break;
                    case "stop": EditorApplication.isPlaying=false; report.success=true; break;
                    case "capture":
                        if(!EditorApplication.isPlaying) throw new InvalidOperationException("Capture requires Play mode.");
                        Directory.CreateDirectory(Path.Combine(Root,".utmp")); ScreenCapture.CaptureScreenshot(Path.Combine(Root,".utmp/mayhem-city.png")); report.success=true; break;
                    case "status": report.success=true; report.detail="Editor responsive."; break;
                    default: throw new ArgumentException("Unknown fixed command: "+command);
                }
            }
            catch(Exception e) { report.detail=e.GetBaseException().ToString(); }
            report.playing=EditorApplication.isPlaying; report.scene=SceneManager.GetActiveScene().path; report.errors=errors.ToArray();
            var game=Object.FindAnyObjectByType<MayhemGame>();
            if(game!=null&&game.Player!=null) { report.level=game.CurrentLevel; report.phase=game.CurrentPhase; report.environment=game.CurrentEnvironment; report.mayhem=game.Swarm.MayhemCount; report.segments=game.Swarm.SegmentCount; report.credits=game.LifetimeCredits; }
            Write("MayhemVR.response.json",report);
        }
        static Report NewReport() => new Report { utc=DateTime.UtcNow.ToString("O"),xrConfigured=Find("UnityEngine.XR.OpenXR.OpenXRSettings")!=null,scene=SceneManager.GetActiveScene().path,playing=EditorApplication.isPlaying };
        [MenuItem("Mayhem VR/Build Quest APK")]
        public static void BuildQuestApk()
        {
            var report=NewReport();
            try
            {
                string directory=Path.Combine(Root,"Builds/Quest"); Directory.CreateDirectory(directory);
                var selectedGroup=typeof(EditorUserBuildSettings).GetProperty("selectedBuildTargetGroup",All); if(selectedGroup!=null && selectedGroup.CanWrite) selectedGroup.SetValue(null,BuildTargetGroup.Android);
                report.detail="Building Quest APK..."; Write("MayhemVRBuild.json",report);
                // Resources retains both runtime Lit variants and Unlit in the APK.
                Directory.CreateDirectory(Path.Combine(Root,"Assets/MayhemVR/Resources")); AssetDatabase.Refresh();
                foreach(string variant in new[]{"Lit","LitGlow","Unlit"})
                {
                    string path="Assets/MayhemVR/Resources/Runtime"+variant+".mat";
                    if(AssetDatabase.LoadAssetAtPath<Material>(path)!=null) continue;
                    var mat=new Material(Shader.Find("Universal Render Pipeline/"+(variant=="LitGlow"?"Lit":variant)));
                    if(variant=="LitGlow") { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",Color.white); }
                    AssetDatabase.CreateAsset(mat,path);
                }
                AssetDatabase.SaveAssets();
                var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=Path.Combine(directory,MayhemProjectMigration.ApkName),target=BuildTarget.Android,options=BuildOptions.Development });
                report.success=build.summary.result==BuildResult.Succeeded;
                report.detail=build.summary.result+" / "+build.summary.totalErrors+" errors / "+build.summary.outputPath;
            }
            catch(Exception e) { report.detail=e.GetBaseException().ToString(); }
            Write("MayhemVRBuild.json",report);
        }
        static void Write(string file,Report report) { File.WriteAllText(Lib(file),JsonUtility.ToJson(report,true)); }
        static Type Find(string name) { foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()) { var type=assembly.GetType(name,false); if(type!=null) return type; } return null; }
        static Type Require(string name) => Find(name)??throw new InvalidOperationException("XR packages not imported: "+name);
        static void Set(object target,string property,object value) { target.GetType().GetProperty(property,All)?.SetValue(target,value); }
    }
}



