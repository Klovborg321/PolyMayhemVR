using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace MayhemVR
{
    [DefaultExecutionOrder(-50)][UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormGame")]
    public sealed partial class MayhemGame:MonoBehaviour
    {
        enum Phase{Menu,Preparing,Ready,Fighting,Cleared,Won,GameOver,Stopped}
        public enum EnvironmentSource{Automatic,Scene,Generated}
        [SerializeField]EnvironmentSource environmentSource=EnvironmentSource.Automatic;
        [SerializeField]bool addMissingCityColliders=true;
        public const int ShipsPerStage=20;
        const string CreditsKey="WormsRift.LifetimeCredits.v1",BestKey="WormsRift.BestScore.v1",UnlockKey="AlienInvasion.UnlockedCourse";
        readonly Color gold=new Color(1,.70f,.16f);
        MayhemPlayer player;MayhemRaiders raiders;MayhemMultiplayer multiplayer;MayhemSwarm swarm;
        MayhemStageList stages;MayhemStage stage;CityEnvironment environment;MayhemMissionWorld missionWorld;MayhemConvoyMap convoyMap;
        public MayhemMatch Match {get;private set;}
        public MayhemRoomMode SelectedMode=MayhemRoomMode.Cooperative;
        public MayhemMission SelectedMission=MayhemMission.Random;
        public bool TeamDeathmatch;public int SelectedCourse=0;
        float readySince=-1,preparingSince=-1,nextAutoEquip;public Bounds CourseBounds=>cityBounds;Bounds cityBounds=new Bounds(new Vector3(0,0,2),new Vector3(30,18,30));Color stageBackground;CameraClearFlags stageClearFlags;
        bool built,useSceneEnvironment,networkClient,stageLoading,paidReward;int prepareVersion,lastSpawn=-1;
        int level=1,score,credits,best,runId,earnedCredits,stagePrize;float phaseUntil,remoteReceivedAt;
        Phase phase;string resultMessage="",loadingPath="";GameFrame remote,pendingFrame;
        Canvas hudCanvas,resultCanvas,vitalsCanvas,flagAlertCanvas;Text stageLabel,missionLabel,shipCount,resultText,shieldText,lifeText,weaponText,flagAlertText,flagStatus;
        int flagCursor;float flagAlertUntil;string flagAlert="";Color flagAlertColor=Color.white;
        GameObject shieldHudIcon,lifeHudIcon;Image shipFill,shieldFill,lifeFill,missionIcon;Texture2D shipIcon,shieldIcon,lifeIcon;Sprite shipSprite,shieldSprite,lifeSprite;MayhemMission iconMission=(MayhemMission)(-99);GUIStyle bannerStyle;
        readonly List<GameObject> resultButtons=new List<GameObject>();
        AudioClip shotClip,hitClip,rewardClip;Material effectMaterial;
        GameObject[] sparks;Vector3[] sparkVelocity;float[] sparkLife;int nextSpark;
        public MayhemPlayer Player=>player;public MayhemSwarm Swarm=>swarm;public MayhemRaiders Raiders=>raiders;
        public MayhemMultiplayer Multiplayer=>multiplayer;
        public int CurrentLevel=>level;public int Score=>score;public int LifetimeCredits=>credits;
        public int SuppliesRemaining=>0;public string CurrentEnvironment=>StageName;
        public string StageName=>stage!=null?stage.stageName:SceneManager.GetActiveScene().name.Replace("Stage_","Stage ");
        public string CurrentPhase=>phase.ToString();public string ActiveScenePath=>SceneManager.GetActiveScene().path;
        public int CourseCount=>stages!=null?stages.scenes.Count:1;
        public string CourseScene(int course)=>stages?.SceneForLevel(course);
        public int UnlockedCourses=>Mathf.Clamp(PlayerPrefs.GetInt(UnlockKey,1),1,CourseCount);
        public ulong LocalId=>multiplayer!=null?multiplayer.LocalId:0;
        public bool IsAuthority=>!networkClient;
        public bool ResultsActive=>phase==Phase.Cleared||phase==Phase.Won||phase==Phase.GameOver||phase==Phase.Stopped;
        public bool IsFighting=>phase==Phase.Fighting&&!stageLoading&&(networkClient||Match!=null&&Match.CanSimulate);
        public int ActiveShips=>raiders!=null?raiders.Count:0;
        public int ShipsRemaining=>Match!=null?Mathf.Max(0,ShipsPerStage-Match.Destroyed):remote?.match!=null?Mathf.Max(0,ShipsPerStage-remote.match.destroyed):ShipsPerStage;
        public bool IsConvoyMission=>networkClient?remote?.match!=null&&(MayhemMission)remote.match.mission==MayhemMission.Convoy:Match!=null&&Match.Mission==MayhemMission.Convoy;
        public MayhemMatchFrame ConvoyMapState=>networkClient?remote?.match:Match!=null&&Match.Mission==MayhemMission.Convoy?Match.Capture(Time.unscaledTime):null;
        public MayhemRaiders.Frame ConvoyMapEnemies=>networkClient?remote?.raiders:raiders?.CaptureNetworkFrame();
        public MayhemFighter LocalFighter
        {
            get{if(!networkClient&&Match!=null&&Match.Fighters.TryGetValue(LocalId,out var p))return p;if(remote?.match?.fighters!=null)foreach(var f in remote.match.fighters)if(f.id==LocalId)return f;return null;}
        }
        [Serializable]public sealed class GameFrame
        {
            public int level,score,run,earned,prize;public string phase,scene,result;public bool loading;public float replayRemaining, countdownRemaining;public bool waitingForPlayers;
            public MayhemMatchFrame match;public MayhemRaiders.Frame raiders;public MayhemExplosiveFrame[] explosives;
            public MayhemSwarm.SegmentFrame[] mayhem;public Vector3Int[] food; // Legacy editor codec checks.
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Bootstrap()
        {
            var scene=SceneManager.GetActiveScene();var list=Resources.Load<MayhemStageList>("MayhemStages");
            if((scene.name=="Stage_00_lobby"||scene.name=="SampleScene"||scene.name=="MayhemCity"||(list!=null&&list.scenes.Contains(scene.path))||FindAnyObjectByType<MayhemStage>()!=null)&&FindAnyObjectByType<MayhemGame>()==null)new GameObject("Alien Missions").AddComponent<MayhemGame>();
        }
        void Start(){BuildGame();}
        bool facedBoard;float faceBoardAt=-1;
        public void FaceLobbyBoard(){if(MayhemLobbyBillboard.ScreenCentre(out var centre))player.FaceTowards(centre);}
        public void BuildGame()
        {
            if(built)return;built=true;if(Application.isPlaying)DontDestroyOnLoad(gameObject);stages=Resources.Load<MayhemStageList>("MayhemStages");ConfigureStageEnvironment();
            swarm=Child("Legacy swarm (inactive)").AddComponent<MayhemSwarm>();swarm.Running=false;
            player=Child("Player Rig").AddComponent<MayhemPlayer>();player.Initialize(swarm,OnShot);player.WeaponRequested+=RequestWeapon;player.Trapped+=()=>{if(!RaceActive)Unstuck();};player.AuthorizeShot=AuthorizeLocalShot;
            player.GroundedOnly=!CurrentCourseRule.flying;if(stage!=null&&stage.playerSpawn!=null)player.Teleport(stage.playerSpawn.position,stage.playerSpawn.eulerAngles.y);
            player.RestrictMovementToBounds=false;player.MovementBounds=cityBounds;player.View.GetComponent<Camera>().backgroundColor=stageBackground;player.View.GetComponent<Camera>().clearFlags=stageClearFlags;
            raiders=Child("Alien spaceships").AddComponent<MayhemRaiders>();raiders.Initialize(this);raiders.BodyHit+=EnemyHit;raiders.ShipDestroyed+=AlienKilled;
            missionWorld=Child("Mission world").AddComponent<MayhemMissionWorld>();missionWorld.Initialize(this);missionWorld.ReadDefenceLayout(stage);
            credits=Mathf.Max(0,PlayerPrefs.GetInt(CreditsKey,0));best=PlayerPrefs.GetInt(BestKey,0);
            CreateAudioPools();
            shotClip=Tone("Blaster",420,.10f,730);hitClip=Tone("Hit",720,.07f,130);rewardClip=Tone("Victory",880,.45f,-660);effectMaterial=Material("Explosion sparks",gold);
            ConfigureFramePacing();CreateEffects();CreateVRHud();CreateFeedback();CreateCourseAudio();multiplayer=gameObject.AddComponent<MayhemMultiplayer>();multiplayer.Initialize(this);CreateExplosives();SetupLobbyArsenal();CreateResultButtons();convoyMap=Child("Convoy HUD map").AddComponent<MayhemConvoyMap>();convoyMap.Initialize(this);raceDriver=Child("Race driver").AddComponent<MayhemRaceDriver>();raceDriver.Initialize(this);SetSound(true);player.MovementEnabled=player.ShootingEnabled=false;phase=Phase.Menu;multiplayer.ShowMenu();
        }
        GameObject Child(string name){var go=new GameObject(name);go.transform.SetParent(transform,false);return go;}
        // Network snapshot cursors: each event is broadcast once, the static convoy route every 16th snapshot (2 s).
        MayhemMatch sentMatch;int sentRun=-1,sentFeedback,sentFlags,routeCountdown;
        public GameFrame CaptureNetworkFrame()
        {
            MayhemMatchFrame match=null;
            if(Match!=null)
            {
                if(Match!=sentMatch||runId!=sentRun){sentMatch=Match;sentRun=runId;sentFeedback=sentFlags=0;routeCountdown=0;}
                if(Match.LastFeedbackSerial<sentFeedback||Match.LastFlagSerial<sentFlags)sentFeedback=sentFlags=0; // Begin() restarted the serials.
                bool route=--routeCountdown<=0;if(route)routeCountdown=16;
                match=Match.CaptureNetwork(Time.unscaledTime,sentFeedback,sentFlags,route);
                sentFeedback=Match.LastFeedbackSerial;sentFlags=Match.LastFlagSerial;
            }
            return new GameFrame{level=level,score=score,run=runId,earned=earnedCredits,prize=stagePrize,phase=phase.ToString(),scene=stageLoading?loadingPath:ActiveScenePath,result=resultMessage,loading=stageLoading,replayRemaining=Mathf.Max(0,(Match!=null&&Match.SwapPending?phaseUntil:replayUntil)-Time.unscaledTime),countdownRemaining=phase==Phase.Ready?Mathf.Max(0,phaseUntil-Time.unscaledTime):0,waitingForPlayers=phase==Phase.Ready&&((Match!=null&&Match.NeedsMorePlayers)||!multiplayer.AllPlayersInStage(ActiveScenePath,runId)),match=match,raiders=raiders.CaptureNetworkFrame(),explosives=explosives.Capture()};
        }
        // Client side: events from every snapshot are kept here, so none are lost when two snapshots arrive in one frame.
        readonly List<MayhemFeedbackEvent> clientFeedback=new List<MayhemFeedbackEvent>();
        readonly List<MayhemFlagEvent> clientFlagEvents=new List<MayhemFlagEvent>();
        Vector3[] clientRoute;
        void AccumulateNetworkEvents(MayhemMatchFrame match)
        {
            if(match.feedback!=null){clientFeedback.AddRange(match.feedback);if(clientFeedback.Count>96)clientFeedback.RemoveRange(0,clientFeedback.Count-96);}
            if(match.flagEvents!=null){clientFlagEvents.AddRange(match.flagEvents);if(clientFlagEvents.Count>16)clientFlagEvents.RemoveRange(0,clientFlagEvents.Count-16);}
            if(match.route!=null&&match.route.Length>0)clientRoute=match.route;else match.route=clientRoute;
        }
        public void SetNetworkClient(bool value)
        {
            networkClient=value;lastSpawn=-1;Match?.Dispose();Match=null;
            if(value){StopLobbyPractice();explosives?.Clear();returnMenuRequested=false;++prepareVersion;raiders.Clear();clientFeedback.Clear();clientFlagEvents.Clear();clientRoute=null;readySince=preparingSince=-1;player.ShootingEnabled=false;phase=Phase.Preparing;}else{ReturnToMenu();}
        }
        // Clients close the menu once when a new course / round starts, not on every network frame: closing it 8 times a
        // second made the pause menu (RESUME / BACK TO LOBBY) impossible to use for anyone who joined a room.
        string menuClosedFor="";
        void CloseMenuOnce(GameFrame frame){string key=frame.scene+"|"+frame.run+"|"+frame.level;if(key==menuClosedFor)return;menuClosedFor=key;multiplayer.CloseForMatch();}
        public void ApplyNetworkFrame(GameFrame frame)
        {
            if(!networkClient||frame==null)return;
            if(frame.phase=="Menu"){EnterRoomLobby(true);if(!InLobbyScene&&!stageLoading&&Application.CanStreamedLevelBeLoaded(LobbyScenePath))StartCoroutine(OpenLobbyScene());return;}
            pendingFrame=frame;if(stageLoading)return;
            if(!string.IsNullOrEmpty(frame.scene)&&frame.scene!=ActiveScenePath)
            {
                // A course this build doesn't have: leave the room with a message instead of retrying (and failing) every frame.
                if(!Application.CanStreamedLevelBeLoaded(frame.scene)){multiplayer.LeaveWithMessage("The host picked a course this version doesn't have. Update the game and join again.");return;}
                StopLobbyPractice();explosives.Clear();phase=Phase.Preparing;CloseMenuOnce(frame);StartCoroutine(LoadStage(frame.scene,true));return;
            }
            if(frame.loading||frame.match==null){player.ShootingEnabled=false;phase=Phase.Preparing;CloseMenuOnce(frame);return;}
            if(frame.match.fighters==null||frame.match.fighters.Length>MayhemSessionSettings.MaxPlayers||frame.match.props==null||frame.match.props.Length>160||frame.raiders==null)return;
            StopLobbyPractice();CloseMenuOnce(frame);
            bool newRun=level!=frame.level||remote?.run!=frame.run; // before remote is replaced below
            if(newRun){missionWorld.Clear();raiders.Clear();lastSpawn=-1;paidReward=false;stagePrize=0;ResetFlagAlerts();clientFeedback.Clear();clientFlagEvents.Clear();clientRoute=null;}
            AccumulateNetworkEvents(frame.match);
            explosives.Apply(frame.explosives);replayUntil=frame.replayRemaining>0?Time.unscaledTime+frame.replayRemaining:0;remote=frame;remoteReceivedAt=Time.unscaledTime;level=frame.level;Session.difficulty=(MayhemDifficulty)Mathf.Clamp(frame.match.difficulty,0,2);score=frame.score;resultMessage=frame.match.complete?(frame.match.result??""):(frame.result??"");
            if(Enum.TryParse(frame.phase,out Phase state))phase=state;SelectedMode=(MayhemRoomMode)frame.match.mode;
            multiplayer.ReportStageReady(ActiveScenePath,frame.run);
            if((MayhemMission)frame.match.mission==MayhemMission.Football&&stage!=null&&stage.footballCenter!=null&&(newRun||missionWorld.transform.Find("Open football playfield collision")==null)){missionWorld.FootballCenter=stage.footballCenter.position;missionWorld.FootballRotation=stage.footballCenter.rotation;missionWorld.FootballHalfSize=stage.footballHalfSize;missionWorld.BuildFootballCourt(stage);}
            raiders.ApplyNetworkFrame(frame.raiders);missionWorld.SetReplicaBallVelocity(frame.match.ballVelocity);missionWorld.Synchronize(frame.match.props,true);
            bool alreadyPaid=paidReward;PayRewardIfNeeded(frame.match.complete,frame.match.winner,frame.match.teamDeathmatch,(MayhemMission)frame.match.mission);
            if(alreadyPaid&&frame.match.complete)resultMessage+="\nYour reward: +"+stagePrize+" credits\nThe host can replay before the countdown ends.";
        }
        public void RestartCoopRun(){if(!networkClient)StartRun(true);}
        public bool StartSelectedSession(bool solo=false){if(stageLoading){MenuError="Please wait for the course to finish loading.";return false;}if(!PlanSession(solo))return false;ResetSeries();sessionSolo=solo;networkClient=false;StartRun(true);return true;}
        void StartRun(bool fromFirstStage=false)
        {
            StopLobbyPractice();explosives.Clear();runId++;earnedCredits=score=0;level=1;paidReward=false;lastSpawn=-1;remote=null;
            if(!fromFirstStage&&stages!=null){int index=stages.scenes.IndexOf(ActiveScenePath);if(index>=0)level=index+1;}
            if(fromFirstStage)level=Mathf.Clamp(plannedCourse,1,CourseCount);
            string path=stages?.SceneForLevel(level);player.ResetPose();
            if(!string.IsNullOrEmpty(path)&&path!=ActiveScenePath){phase=Phase.Preparing;StartCoroutine(LoadStage(path,false));}else StartLevel();
        }
        void StartLevel(){returnMenuRequested=false;replayUntil=0;StartCoroutine(PrepareMission(++prepareVersion));}
        IEnumerator PrepareMission(int version)
        {
            phase=Phase.Preparing;runId++;score=0;stagePrize=0;paidReward=false;lastSpawn=-1;ResetFlagAlerts();resultMessage="Preparing course...";Match?.Dispose();Match=null;raiders.Clear();swarm.Clear();swarm.Running=false;
            if(stage!=null&&stage.playerSpawn!=null)player.Teleport(stage.playerSpawn.position,stage.playerSpawn.eulerAngles.y);
            player.SetFlightFloor(cityBounds.min.y+.65f);player.View.GetComponent<Camera>().farClipPlane=Mathf.Max(300,cityBounds.size.magnitude+80);
            if(!useSceneEnvironment){environment.Build(level);player.View.GetComponent<Camera>().backgroundColor=RenderSettings.fogColor;}
            int seed=Guid.NewGuid().GetHashCode();var chosen=SelectedMission==MayhemMission.Random?(stage!=null?stage.mission:MayhemMission.Random):SelectedMission;
            bool raceCourse=RaceTrack!=null&&RaceTrack.Valid;
            if(raceCourse)missionWorld.PrepareRace(cityBounds,stage);
            else yield return missionWorld.Prepare(cityBounds,stage,player.transform.position,seed,chosen==MayhemMission.Random||chosen==MayhemMission.Convoy,SelectedMode==MayhemRoomMode.PlayerVersusPlayer);
            if(version!=prepareVersion||networkClient||returnMenuRequested)yield break;
            if(chosen==MayhemMission.Zombies){yield return missionWorld.PrepareZombieRoutes();if(missionWorld.ZombieRoutes.Count<4){phase=Phase.GameOver;resultMessage="This course needs ground routes from the outskirts to the defence building.";yield break;}}
            if(version!=prepareVersion||networkClient||returnMenuRequested)yield break;
            if(chosen!=MayhemMission.Football&&!raceCourse&&missionWorld.HidingSpots.Count<10){phase=Phase.GameOver;resultMessage="This course needs more concealed weapon locations.\nAdd hiding spot markers on Mayhem Stage, then replay.";yield break;}
            var available=new List<MayhemMission>(CurrentCourseRule.missions);
            if(missionWorld.OuterSpots.Count<(SelectedMode==MayhemRoomMode.PlayerVersusPlayer?2:1))available.Remove(MayhemMission.HiddenFlag);
            if(missionWorld.Route.Count<2)available.Remove(MayhemMission.Convoy);
            if(chosen==MayhemMission.Random)
            {var previous=(MayhemMission)PlayerPrefs.GetInt("Alien.LastMission."+ActiveScenePath,-1);chosen=MayhemRules.ChooseMission(seed,previous,available.ToArray());}
            if((chosen==MayhemMission.Football||chosen==MayhemMission.Zombies)&&MayhemSessionSettings.NamedTheme(ActiveScenePath)==chosen&&!available.Contains(chosen))available.Add(chosen);
            if(!Session.Allows(chosen)||!CurrentCourseRule.Allows(chosen)){phase=Phase.GameOver;resultMessage="That game is not allowed on this course. Pick another one.";yield break;}
            if(!available.Contains(chosen)){phase=Phase.GameOver;resultMessage="This course needs "+(chosen==MayhemMission.Convoy?"a clear truck route":"hidden outskirts flag locations")+". Add markers on Mayhem Stage, then replay.";yield break;}
            if(chosen==MayhemMission.Football)missionWorld.BuildFootballCourt(stage);
            PlayerPrefs.SetInt("Alien.LastMission."+ActiveScenePath,(int)chosen);
            Match=new MayhemMatch(this,missionWorld,raiders,chosen,SelectedMode,TeamDeathmatch,seed);Match.SetDifficulty(Session.difficulty);Match.Explosion+=Burst;
            Match.AddPlayer(LocalId);foreach(var id in multiplayer.ConnectedIds)if(Match.Fighters.ContainsKey(id)||Match.Fighters.Count<Match.Capacity)Match.AddPlayer(id);Match.Begin();multiplayer.ReportStageReady(ActiveScenePath,runId);
            phase=Phase.Ready;phaseUntil=Time.unscaledTime+5;resultMessage=Briefing(chosen,SelectedMode==MayhemRoomMode.PlayerVersusPlayer);missionWorld.Synchronize(Match.Props,false);
        }
        string Briefing(MayhemMission mission,bool pvp)=>MayhemRules.IsRace(mission)?RaceBriefing(mission):mission==MayhemMission.Deathmatch?"Deathmatch":mission==MayhemMission.HiddenFlag?"Capture the flag":mission==MayhemMission.Zombies?"Zombie Breach":mission==MayhemMission.Convoy?"Escort the convoy":mission==MayhemMission.Football?"Beach-ball football":mission==MayhemMission.Sabotage?"Destroy the generators":pvp?"Deathmatch":"Stop the alien invasion";
        public void AddActor(ulong id){if(IsAuthority&&Match!=null&&(Match.Fighters.ContainsKey(id)||Match.Fighters.Count<Match.Capacity))Match.AddPlayer(id);}
        public void RemoveActor(ulong id){if(IsAuthority)Match?.RemovePlayer(id);}
        public void MoveActor(ulong id,Vector3 position,int version){if(IsAuthority)Match?.MovePlayer(id,position,version);}
        public bool EquipActor(ulong id,int weapon)
        {if(Match==null||!Match.Fighters.TryGetValue(id,out var f)||!f.Owns(weapon))return false;f.equipped=weapon;return true;}
        public bool AuthorizeRemoteShot(ulong id,WeaponKind weapon)=>IsFighting&&!IsFootball&&Match!=null&&Match.AuthorizeShot(id,weapon,Time.unscaledTime);
        bool AuthorizeLocalShot(WeaponKind kind)
        {
            if(LobbyPractice)return true;
            if(!IsFighting||IsFootball)return false;
            if(!networkClient)return Match!=null&&Match.AuthorizeShot(LocalId,kind,Time.unscaledTime);
            var f=LocalFighter;return f!=null&&f.Consume(kind,Time.unscaledTime);
        }
        public bool ResolveHit(MayhemHitTarget target,ulong shooter,WeaponKind kind,Vector3 origin)=>IsAuthority&&IsFighting&&Match!=null&&Match.Hit(target,shooter,kind);
        public IReadOnlyList<Vector3> CombatTargets()=>Match!=null?Match.Targets():Array.Empty<Vector3>();
        void EnemyHit(Vector3 point,int units){if(IsAuthority&&IsFighting){Match?.EnemyHit(point,units);PlayAt(hitClip,point,.55f);}}
        void AlienKilled(MayhemRaider alien){if(IsAuthority&&Match!=null){Match.AlienKilled(alien);score+=100;}}
        void RequestWeapon(int requested)
        {
            if(LobbyPractice){player.EquippedWeapon=(WeaponKind)Mathf.Clamp(requested,0,MayhemRules.WeaponCount-1);return;}
            var f=LocalFighter;if(f==null||!f.Alive)return;
            for(int i=0;i<MayhemRules.WeaponCount;i++){int index=(requested+i)%MayhemRules.WeaponCount;if(f.Owns(index)&&(f.ammo[index]!=0||index==(int)WeaponKind.Paint)){f.equipped=index;player.EquippedWeapon=(WeaponKind)index;multiplayer.RequestEquip(index);break;}}
        }
        void Update()
        {
            if(!built)return;TickMusic();
            // On start-up, once the headset is tracking, turn the player to face the lobby board.
            if(!facedBoard&&AtMainMenu&&InLobbyScene){if(faceBoardAt<0)faceBoardAt=Time.unscaledTime+1.2f;else if(Time.unscaledTime>=faceBoardAt){facedBoard=true;FaceLobbyBoard();}}player.MenuLocomotion=AtMainMenu&&InLobbyScene;
            player.TickMittens(AtMainMenu&&InLobbyScene&&!LobbyPractice);
            if(AtMainMenu){TickLobbyPractice();return;}
            // Watchdog: a course that never finishes preparing (load or setup failure) must not leave anyone stuck on
            // "Preparing course...". Solo: show the result screen, which returns to the lobby. Online client: leave the room.
            if(phase==Phase.Preparing){if(preparingSince<0)preparingSince=Time.unscaledTime;else if(Time.unscaledTime-preparingSince>(stageLoading?150:90)){preparingSince=-1;if(networkClient)multiplayer.LeaveWithMessage("The round did not start. You are back in solo.");else{phase=Phase.GameOver;resultMessage="This course could not be prepared.";}return;}}else preparingSince=-1;
            player.ShooterId=LocalId;
            if(IsAuthority&&Match!=null&&!stageLoading)
            {
                var local=Match.AddPlayer(LocalId);if(lastSpawn==local.spawnVersion)Match.MovePlayer(LocalId,player.BodyPosition,lastSpawn);
                if(phase==Phase.Fighting&&Match.NeedsMorePlayers){phase=Phase.Ready;phaseUntil=Time.unscaledTime+5;resultMessage=Briefing(Match.Mission,true);}
                // A client that never reports the stage loaded (missing scene, crash) must not hold the round forever: 30 s at most.
                if(phase!=Phase.Ready)readySince=-1;else if(readySince<0)readySince=Time.unscaledTime;
                bool allIn=readySince>=0&&Time.unscaledTime-readySince>30||multiplayer.AllPlayersInStage(ActiveScenePath,runId);
                // Nobody to play against for a whole minute (players left): back to the lobby together rather than waiting forever.
                if(phase==Phase.Ready&&Match.NeedsMorePlayers&&readySince>=0&&Time.unscaledTime-readySince>60){readySince=-1;ReturnToMenu();multiplayer.ShowStatus("Not enough players left for this round.");return;}
                if(phase==Phase.Ready){Match.TickFighters(Time.unscaledTime);if(Match.NeedsMorePlayers||!allIn)phaseUntil=Time.unscaledTime+5;}
                if(phase==Phase.Ready&&Time.unscaledTime>=phaseUntil&&!Match.NeedsMorePlayers&&allIn){phase=Phase.Fighting;Match.Cue(MayhemFeedbackKind.Start,player.BodyPosition);}
                if(phase==Phase.Fighting)
                {
                    explosives.Tick(Time.deltaTime);Match.Tick(Time.deltaTime,Time.unscaledTime);
                    if(Match.Complete||Match.Failed||Match.SwapPending)
                    {
                        explosives.Clear();phase=Match.Failed?Phase.GameOver:Phase.Cleared;phaseUntil=Time.unscaledTime+5;resultMessage=Match.Result;replayUntil=Match.SwapPending?0:Time.unscaledTime+MayhemSessionSettings.ReplaySeconds;
                        PayRewardIfNeeded(Match.Complete,Match.Winner,Match.TeamDeathmatch,Match.Mission);if(!Match.SwapPending)CountSeriesRound();
                    }
                }
                missionWorld.Synchronize(Match.Props,false);
            }
            TickResultFlow(Time.unscaledTime);
            player.GroundedOnly=!CurrentCourseRule.flying;
            player.SetPaddleMode(IsFootball);
            var fighter=LocalFighter;
            if(fighter!=null)
            {
                if(lastSpawn!=fighter.spawnVersion){if(RaceActive)raceDriver.Place(fighter.spawn,fighter.spawnYaw);else{player.Teleport(fighter.spawn,fighter.spawnYaw);player.SetFlightFloor(cityBounds.min.y+.65f);}lastSpawn=fighter.spawnVersion;}
                if(fighter.ammo[fighter.equipped]==0&&fighter.equipped!=(int)WeaponKind.Paint){fighter.equipped=0;if(Time.unscaledTime>=nextAutoEquip){nextAutoEquip=Time.unscaledTime+.5f;multiplayer.RequestEquip(0);}}
                player.EquippedWeapon=(WeaponKind)Mathf.Clamp(fighter.equipped,0,MayhemRules.WeaponCount-1);
            }
            player.MovementEnabled=!RaceActive&&phase==Phase.Fighting&&fighter!=null&&fighter.Alive;
            player.ShootingEnabled=!IsFootball&&!RaceActive&&IsFighting&&fighter!=null&&fighter.Alive;
            if(IsFootball&&IsAuthority&&IsFighting&&!player.InputBlocked&&!player.SelectorMode)
            {
                bool press=false;
#if ENABLE_INPUT_SYSTEM
                press=!player.IsVR&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame;
#endif
                SubmitPaddles(LocalId,player.LeftSelector.position,player.LeftSelector.rotation,player.RightSelector.position,player.RightSelector.rotation,player.IsVR,press);
            }
            // Result buttons (ROUND 2 / REPLAY / MENU) with the laser pointer, so they can be clicked in VR.
            // REPLAY and ROUND 2 belong to the host; MENU works for everyone.
            bool results=ResultsActive&&!multiplayer.MenuOpen;multiplayer.SetResultsPointer(results);bool swapping=Match?.SwapPending??remote?.match?.swapPending??false;
            for(int b=0;b<resultButtons.Count;b++)resultButtons[b].SetActive(results&&(b==2||IsAuthority&&(b!=0||swapping)));
            for(int i=0;i<sparks.Length;i++){if(sparkLife[i]<=0)continue;sparkLife[i]-=Time.deltaTime;sparks[i].SetActive(sparkLife[i]>0);if(sparkLife[i]<=0)continue;sparks[i].transform.position+=sparkVelocity[i]*Time.deltaTime;sparkVelocity[i]+=Vector3.down*Time.deltaTime*3;sparks[i].transform.localScale=Vector3.one*Mathf.Max(.015f,sparkLife[i]*.18f);}
            if(Match!=null){foreach(var other in Match.Fighters.Values)if(other.id!=LocalId)player.SetPeerState(other.id,other.Alive,Match.Friendly(LocalId,other.id));}
            else if(remote?.match?.fighters!=null&&fighter!=null)foreach(var other in remote.match.fighters)if(other.id!=LocalId)player.SetPeerState(other.id,other.Alive,remote.match.mode==0||MayhemRules.TeamPlay((MayhemMission)remote.match.mission,true,remote.match.teamDeathmatch)&&other.team==fighter.team);
            player.SetPeerNameTags(AtMainMenu);
            ProcessFeedback();UpdateCourseAudio();ProcessFlagAlerts(fighter);
            UpdateHud(fighter);
#if ENABLE_INPUT_SYSTEM
            if(ResultsActive&&Keyboard.current!=null){if(Keyboard.current.nKey.wasPressedThisFrame)ChooseResult(0);if(Keyboard.current.rKey.wasPressedThisFrame)ChooseResult(1);if(Keyboard.current.escapeKey.wasPressedThisFrame)ChooseResult(2);}
#endif
        }
        void PayRewardIfNeeded(bool complete,int winner,bool teamDM,MayhemMission mission)
        {
            if(!complete||paidReward)return;paidReward=true;var f=LocalFighter;
            bool pvp=SelectedMode==MayhemRoomMode.PlayerVersusPlayer;bool team=MayhemRules.TeamPlay(mission,pvp,teamDM);
            bool race=MayhemRules.IsRace(mission);bool won=!pvp&&!race||winner>=0&&f!=null&&(team?f.team==winner:(int)f.id==winner);
            stagePrize=won?250+level*50:75;credits+=stagePrize;earnedCredits+=stagePrize;
            if(!pvp)PlayerPrefs.SetInt(UnlockKey,Mathf.Max(PlayerPrefs.GetInt(UnlockKey,1),Mathf.Min(CourseCount,level+1)));
            resultMessage+=(won?"\nVictory!":"\nMatch finished.")+" +"+stagePrize+" credits\nReplay within 5 seconds, or continue to the next selected course.";SaveProgress();
        }
        public void ChooseResult(int choice)
        {
            if(choice==2){ReturnToMenu();return;}
            if(!IsAuthority)return;
            if(choice==0&&Match!=null&&Match.SwapPending){Match.SwapRound();runId++;ResetFlagAlerts();multiplayer.ReportStageReady(ActiveScenePath,runId);lastSpawn=-1;phase=Phase.Ready;phaseUntil=Time.unscaledTime+5;resultMessage=Briefing(Match.Mission,true);return;}
            if(choice==0)return;
            if(choice==1){StartLevel();return;}
            if(Match==null||!Match.Complete){multiplayer.ShowMenu();return;}
            if(level>=CourseCount){multiplayer.ShowMenu();return;}
            level++;SelectedCourse=level;string path=stages.SceneForLevel(level);StartCoroutine(LoadStage(path,false));
        }
        IEnumerator LoadStage(string path,bool client)
        {
            if(!Application.CanStreamedLevelBeLoaded(path)){phase=Phase.GameOver;resultMessage="Course missing from Build Profiles: "+path;yield break;}
            ++prepareVersion;stageLoading=true;loadingPath=path;phase=Phase.Preparing;Match?.Dispose();Match=null;raiders.Clear();missionWorld.Clear();
            if(environment!=null){MayhemSwarm.DestroyOwned(environment.gameObject);environment=null;}var oldSun=transform.Find("Evening Sun");if(oldSun!=null)MayhemSwarm.DestroyOwned(oldSun.gameObject);
            yield return SceneManager.LoadSceneAsync(path,LoadSceneMode.Single);ConfigureStageEnvironment();stageLoading=false;loadingPath="";lastSpawn=-1;
            if(returnMenuRequested){phase=Phase.Menu;multiplayer.ShowMenu();yield break;}
            if(client){if(pendingFrame!=null)ApplyNetworkFrame(pendingFrame);}else StartLevel();
        }
        public void InvestigateShot(Vector3 position){if(IsAuthority)raiders.Investigate(position);}
        void OnShot(Vector3 endpoint,bool hit){if(IsAuthority)raiders.Investigate(player.View.position);Play(hit?hitClip:shotClip,player.EquippedWeapon==WeaponKind.Scatter?.7f:1);}
        void Burst(Vector3 point){for(int n=0;n<12;n++){int i=nextSpark++%sparks.Length;sparks[i].transform.position=point;sparkVelocity[i]=UnityEngine.Random.onUnitSphere*5;sparkLife[i]=.6f;sparks[i].SetActive(true);}}
        void SaveProgress(){best=Mathf.Max(best,score);PlayerPrefs.SetInt(CreditsKey,credits);PlayerPrefs.SetInt(BestKey,best);PlayerPrefs.Save();}
        void OnApplicationPause(bool paused){if(paused&&built)SaveProgress();}
        void OnApplicationQuit(){if(built)SaveProgress();}
        void ConfigureStageEnvironment()
        {
            cityBounds=new Bounds(new Vector3(0,0,2),new Vector3(30,18,30));
            useSceneEnvironment = environmentSource == EnvironmentSource.Scene ||
                (environmentSource == EnvironmentSource.Automatic && SceneManager.GetActiveScene().name != "MayhemCity");
            if(useSceneEnvironment)
            {
                bool first=true;
                foreach(var renderer in FindObjectsByType<MeshRenderer>())
                {
                    if(renderer.transform.IsChildOf(transform)) continue;
                    if(first) { cityBounds=renderer.bounds;first=false; } else cityBounds.Encapsulate(renderer.bounds);
                    if(addMissingCityColliders && renderer.gameObject.layer!=2 && renderer.GetComponent<Collider>()==null && renderer.GetComponent<MeshFilter>()!=null)
                    {
                        var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                        if(mesh!=null && mesh.isReadable && renderer.GetComponentInParent<Collider>()==null)
                        {
                            var collider=renderer.gameObject.AddComponent<MeshCollider>();
                            collider.sharedMesh=mesh;
                        }
                    }
                }
                foreach(var terrain in FindObjectsByType<Terrain>()){if(terrain.terrainData==null||terrain.gameObject.scene!=gameObject.scene&&terrain.gameObject.scene!=SceneManager.GetActiveScene())continue;var bounds=new Bounds(terrain.transform.position+terrain.terrainData.size*.5f,terrain.terrainData.size);if(first){cityBounds=bounds;first=false;}else cityBounds.Encapsulate(bounds);}
                if(cityBounds.size.x<20||cityBounds.size.z<20) cityBounds=new Bounds(new Vector3(0,0,2),new Vector3(30,18,30));
            }
            Camera sceneCamera=null;
            foreach(var candidate in FindObjectsByType<Camera>())if(!candidate.transform.IsChildOf(transform)){sceneCamera=candidate;break;}
            var cameraBackground = sceneCamera != null ? sceneCamera.backgroundColor : RenderSettings.fogColor;
            var cameraClearFlags = sceneCamera != null ? sceneCamera.clearFlags : CameraClearFlags.Skybox;
            stageBackground=cameraBackground;stageClearFlags=cameraClearFlags;
            foreach(var camera in FindObjectsByType<Camera>())
                if(!camera.transform.IsChildOf(transform)) { camera.enabled=false; var listener=camera.GetComponent<AudioListener>(); if(listener!=null) listener.enabled=false; }
            if(!useSceneEnvironment)
            {
                foreach(var light in FindObjectsByType<Light>()) light.enabled=false;
                var sun=new GameObject("Evening Sun").AddComponent<Light>(); sun.transform.SetParent(transform,false); sun.type=LightType.Directional; sun.intensity=1.4f; sun.color=new Color(1,.83f,.68f); sun.transform.rotation=Quaternion.Euler(40,-35,0); sun.shadows=LightShadows.None;
                environment=Child("Level Environment").AddComponent<CityEnvironment>();
            }
            stage=FindAnyObjectByType<MayhemStage>();
            if(stage!=null&&stage.playAreaSize.x>0&&stage.playAreaSize.y>0)cityBounds=new Bounds(new Vector3(stage.playAreaCenter.x,cityBounds.center.y,stage.playAreaCenter.z),new Vector3(stage.playAreaSize.x,cityBounds.size.y,stage.playAreaSize.y));
            if(missionWorld!=null)missionWorld.ReadDefenceLayout(stage);
            
            if(player!=null)
            {
                player.MovementBounds=cityBounds;
                player.View.GetComponent<Camera>().backgroundColor=cameraBackground;player.View.GetComponent<Camera>().clearFlags=cameraClearFlags;
                if(stage!=null&&stage.playerSpawn!=null)player.Teleport(stage.playerSpawn.position,stage.playerSpawn.eulerAngles.y);
            }
        }
        AudioClip Tone(string name,float frequency,float seconds,float slide)
        {
            const int rate=22050; var data=new float[(int)(rate*seconds)]; float phaseValue=0;
            for(int i=0;i<data.Length;i++) { float t=(float)i/data.Length; phaseValue+=2*Mathf.PI*(frequency-slide*t)/rate; data[i]=Mathf.Sin(phaseValue)*Mathf.Pow(1-t,2)*.45f; }
            var clip=AudioClip.Create(name,data.Length,1,rate,false); clip.SetData(data,0); return clip;
        }
        Material Material(string name,Color color)
        { var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){name=name,color=color}; return mat; }
        GameObject Primitive(string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(type); go.name=name; go.transform.SetParent(transform,false); go.transform.localPosition=position; go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>(); collider.enabled=false; MayhemSwarm.DestroyOwned(collider); go.GetComponent<Renderer>().sharedMaterial=material; return go;
        }
        void CreateEffects()
        {
            sparks=new GameObject[48]; sparkVelocity=new Vector3[48]; sparkLife=new float[48];
            for(int i=0;i<sparks.Length;i++) { sparks[i]=Primitive("Impact spark",PrimitiveType.Cube,Vector3.zero,Vector3.one*.05f,effectMaterial); sparks[i].SetActive(false); }
        }
        void CreateVRHud()
        {
            var result=new GameObject("Mission briefing and result",typeof(RectTransform),typeof(Canvas));result.transform.SetParent(player.View,false);resultCanvas=result.GetComponent<Canvas>();resultCanvas.renderMode=RenderMode.WorldSpace;resultCanvas.worldCamera=player.View.GetComponent<Camera>();
            var r=result.GetComponent<RectTransform>();r.sizeDelta=new Vector2(940,440);r.localScale=Vector3.one*.002f;r.localPosition=new Vector3(0,.1f,2.4f);
            HudImage(result.transform,"Background",Vector2.zero,new Vector2(940,440),new Color(.025f,.04f,.065f,.95f));resultText=HudText(result.transform,"Mission instructions",new Vector2(0,40),new Vector2(880,310),28,Color.white);
            shipIcon=CreateEnemyIcon(true);shipSprite=Sprite.Create(shipIcon,new Rect(0,0,64,64),Vector2.one*.5f);
            var go=new GameObject("Mission progress",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(player.View,false);hudCanvas=go.GetComponent<Canvas>();hudCanvas.renderMode=RenderMode.WorldSpace;hudCanvas.worldCamera=player.View.GetComponent<Camera>();
            r=go.GetComponent<RectTransform>();r.sizeDelta=new Vector2(340,140);r.localScale=Vector3.one*.002f;r.localPosition=new Vector3(-.84f,.65f,2.4f);
            stageLabel=HudText(go.transform,"Stage name and number",new Vector2(0,65),new Vector2(420,36),23,Color.white);
            missionLabel=HudText(go.transform,"Mission",new Vector2(0,32),new Vector2(420,30),20,gold);CreateEnemyBar(go.transform,-5,shipSprite,gold,out shipFill,out shipCount);missionIcon=go.transform.Find("Enemy icon").GetComponent<Image>();
            var vital=new GameObject("Shield and life",typeof(RectTransform),typeof(Canvas));vital.transform.SetParent(player.View,false);vitalsCanvas=vital.GetComponent<Canvas>();vitalsCanvas.renderMode=RenderMode.WorldSpace;vitalsCanvas.worldCamera=player.View.GetComponent<Camera>();
            r=vital.GetComponent<RectTransform>();r.sizeDelta=new Vector2(340,150);r.localScale=Vector3.one*.002f;r.localPosition=new Vector3(.84f,.65f,2.4f);
            shieldIcon=CreateHudIcon(4);lifeIcon=CreateHudIcon(5);shieldSprite=Sprite.Create(shieldIcon,new Rect(0,0,64,64),Vector2.one*.5f);lifeSprite=Sprite.Create(lifeIcon,new Rect(0,0,64,64),Vector2.one*.5f);
            CreateEnemyBar(vital.transform,30,shieldSprite,new Color(.1f,.75f,1),out shieldFill,out shieldText);shieldHudIcon=vital.transform.Find("Enemy icon").gameObject;shieldHudIcon.name="Shield icon";CreateEnemyBar(vital.transform,-15,lifeSprite,new Color(.2f,1,.35f),out lifeFill,out lifeText);lifeHudIcon=vital.transform.Find("Enemy icon").gameObject;lifeHudIcon.name="Life icon";
            flagStatus=HudText(go.transform,"Flag warning",new Vector2(0,-48),new Vector2(440,32),19,new Color(1,.35f,.2f));
            var alert=new GameObject("Capture the flag alerts",typeof(RectTransform),typeof(Canvas));alert.transform.SetParent(player.View,false);flagAlertCanvas=alert.GetComponent<Canvas>();flagAlertCanvas.renderMode=RenderMode.WorldSpace;flagAlertCanvas.worldCamera=player.View.GetComponent<Camera>();flagAlertCanvas.sortingOrder=8;
            var ar=alert.GetComponent<RectTransform>();ar.sizeDelta=new Vector2(760,75);ar.localScale=Vector3.one*.002f;ar.localPosition=new Vector3(0,.35f,2.4f);
            HudImage(alert.transform,"Alert background",Vector2.zero,new Vector2(760,75),new Color(.025f,.04f,.065f,.9f));flagAlertText=HudText(alert.transform,"Flag alert",Vector2.zero,new Vector2(730,65),27,Color.white);alert.SetActive(false);
            weaponText=HudText(vital.transform,"Gun and ammunition",new Vector2(0,-60),new Vector2(420,40),18,Color.white);
        }
        void CreateResultButtons()
        {
            string[] labels={"ROUND 2 / N","REPLAY / R","MENU / ESC"};
            for(int i=0;i<3;i++){int choice=i;var button=HudImage(resultCanvas.transform,labels[i],new Vector2((i-1)*280,-160),new Vector2(250,60),new Color(.06f,.3f,.4f));var collider=button.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(250,60,8);collider.isTrigger=true;multiplayer.RegisterAction(collider,()=>ChooseResult(choice));HudText(button.transform,labels[i],Vector2.zero,new Vector2(240,55),24,Color.white).text=labels[i];resultButtons.Add(button.gameObject);}
        }
        string StatusText()
        {
            if(ResultsActive){var frame=remote?.match;bool complete=Match?.Complete??frame?.complete??false;bool swap=Match?.SwapPending??frame?.swapPending??false;int winner=Match?.Winner??frame?.winner??-1;bool team=Match?.TeamMode??(frame!=null&&MayhemRules.TeamPlay((MayhemMission)frame.mission,true,frame.teamDeathmatch));var local=LocalFighter;bool won=swap?(local!=null&&local.team==winner):complete&&(SelectedMode==MayhemRoomMode.Cooperative&&!MayhemRules.IsRace((MayhemMission)(Match!=null?(int)Match.Mission:frame?.mission??0))||local!=null&&winner>=0&&(team?local.team==winner:(int)local.id==winner));float end=swap?phaseUntil:replayUntil;float remaining=networkClient&&remote!=null?Mathf.Max(0,remote.replayRemaining-(Time.unscaledTime-remoteReceivedAt)):Mathf.Max(0,end-Time.unscaledTime);return (won?"YOU WIN":"YOU LOSE")+"\nNEXT START IN "+Mathf.Clamp(Mathf.CeilToInt(remaining),1,5)+RaceStandingsSuffix();}
            if(RaceActive){var raceStatus=RaceStatusText();if(raceStatus!=null)return raceStatus;}
            var f=LocalFighter;if(f!=null&&!f.Alive&&!ResultsActive){float clock=networkClient&&remote?.match!=null?remote.match.clock+Time.unscaledTime-remoteReceivedAt:Time.unscaledTime;return "Knocked out\nRespawn in "+Mathf.CeilToInt(Mathf.Max(0,f.respawnAt-clock))+" seconds\nCollected weapons lost. Standard gun retained.";}
            if(phase==Phase.Ready&&IsAuthority&&multiplayer.Connected&&!multiplayer.AllPlayersInStage(ActiveScenePath,runId))return resultMessage+"\nWaiting for all players to join / load";
            if(phase==Phase.Ready){if(networkClient&&remote!=null&&remote.waitingForPlayers)return resultMessage+"\nWaiting for all players to join / load";float seconds=networkClient&&remote!=null?remote.countdownRemaining-(Time.unscaledTime-remoteReceivedAt):phaseUntil-Time.unscaledTime;return resultMessage+"\n"+Mathf.Clamp(Mathf.CeilToInt(seconds),1,5);}
            return resultMessage;
        }
        void ResetFlagAlerts(){feedbackCursor=0;flagCursor=0;flagAlertUntil=0;flagAlert="";if(flagAlertCanvas!=null)flagAlertCanvas.gameObject.SetActive(false);}
        void ProcessFlagAlerts(MayhemFighter fighter)
        {
            if(fighter==null)return;IReadOnlyList<MayhemFlagEvent> entries=Match!=null?Match.FlagEvents:networkClient?clientFlagEvents:null;if(entries==null)return;
            float clock=IsAuthority?Time.unscaledTime:remote?.match?.clock??Time.unscaledTime;bool pvp=SelectedMode==MayhemRoomMode.PlayerVersusPlayer;
            foreach(var entry in entries)
            {
                if(entry.serial<=flagCursor)continue;flagCursor=entry.serial;if(clock-entry.time>8)continue;
                flagAlert=MayhemTeamVisuals.FlagMessage(entry,LocalId,fighter.team,pvp);flagAlertUntil=Time.unscaledTime+4;
                bool danger=entry.flagTeam==fighter.team&&(entry.action==(int)MayhemFlagAction.Taken||entry.action==(int)MayhemFlagAction.Captured);
                flagAlertColor=danger?new Color(1,.25f,.18f):entry.actorTeam==fighter.team?new Color(.3f,1,.65f):Color.white;Play(danger?alarmClip:pickupClip,1);if(danger)player.PulseHand(-1,.3f,.10f);
            }
        }
        float nextHudUpdate;
        void UpdateHud(MayhemFighter f)
        {
            if(Time.unscaledTime<nextHudUpdate)return;nextHudUpdate=Time.unscaledTime+.1f;
            // Racing has its own small HUD in the car, so the stage HUD (stage name, lap bar, shield/life bars) stays hidden there.
            bool stageHud=player.IsVR&&!AtMainMenu&&!ResultsActive&&!RaceActive;
            hudCanvas.gameObject.SetActive(stageHud);vitalsCanvas.gameObject.SetActive(stageHud);stageLabel.text="STAGE "+level+" / "+StageName;
            var mission=Match!=null?Match.Mission:remote?.match!=null?(MayhemMission)remote.match.mission:SelectedMission;bool pvp=SelectedMode==MayhemRoomMode.PlayerVersusPlayer;
            missionLabel.text=MayhemRules.MissionName(mission,pvp);
            if(iconMission!=mission){iconMission=mission;if(shipSprite!=null)MayhemSwarm.DestroyOwned(shipSprite);if(shipIcon!=null)MayhemSwarm.DestroyOwned(shipIcon);shipIcon=MayhemRules.Arena(mission)?CreateEnemyIcon(true):CreateHudIcon(MayhemRules.IsRace(mission)?1:mission==MayhemMission.Football?6:mission==MayhemMission.Zombies?7:(int)mission);shipSprite=Sprite.Create(shipIcon,new Rect(0,0,64,64),Vector2.one*.5f);missionIcon.sprite=shipSprite;}
            int remaining=Match!=null?Match.Remaining:RemoteRemaining();int goal=MayhemRules.Arena(mission)?(pvp?10:20):mission==MayhemMission.Sabotage?3:mission==MayhemMission.Zombies?(Match?.Goal??remote?.match?.goalCount??100):mission==MayhemMission.Convoy?100:mission==MayhemMission.Football?3:1;
            shipCount.text=remaining.ToString()+(mission==MayhemMission.Convoy?"% to go":"");shipFill.fillAmount=Mathf.Clamp01((float)remaining/Mathf.Max(1,goal));
            if(MayhemRules.IsRace(mission))UpdateRaceBar(f);
            flagStatus.text=Match!=null?LocalSpecialHud():SpecialHud(remote?.match);
            if(f!=null&&mission==MayhemMission.HiddenFlag&&!ResultsActive)
            {
                IReadOnlyList<MayhemPropFrame> props=Match!=null?(IReadOnlyList<MayhemPropFrame>)Match.Props:remote?.match?.props;
                if(props!=null)foreach(var prop in props)if(prop.kind==(int)MayhemPropKind.Flag)
                {
                    if(prop.team==f.team&&(prop.carrier!=ulong.MaxValue||prop.alienCarrier>=0)){flagStatus.text="YOUR FLAG IS TAKEN!";break;}
                    if(prop.team==f.team&&prop.alienCarrier<0&&Vector3.Distance(prop.position,prop.home)>.1f){flagStatus.text="YOUR FLAG IS DROPPED!";break;}
                    if(prop.carrier==f.id)flagStatus.text="RETURN FLAG TO SPAWN";
                }
            }
            flagAlertCanvas.gameObject.SetActive(player.IsVR&&!ResultsActive&&Time.unscaledTime<flagAlertUntil);flagAlertText.text=flagAlert;flagAlertText.color=flagAlertColor;
            if(f!=null){bool hasShield=f.maxShield>0;shieldFill.fillAmount=hasShield?(float)f.shield/f.maxShield:0;lifeFill.fillAmount=(float)f.life/Mathf.Max(1,f.maxLife);shieldText.text=hasShield?f.shield+" / "+f.maxShield:"";lifeText.text=f.life+" / "+f.maxLife;SetShieldHudVisible(hasShield);weaponText.text=MayhemRules.WeaponName((WeaponKind)f.equipped)+(f.ammo[f.equipped]>=0?"  "+f.ammo[f.equipped]:"");
                if(f.equipped==(int)WeaponKind.Paint&&f.ammo[f.equipped]==0)weaponText.text="Paint tank refilling...";
                if(f.equipped==(int)WeaponKind.Rail)weaponText.text="Laser / "+player.LaserStatus;
                bool teamMode=MayhemRules.TeamPlay(mission,pvp,Match?.TeamDeathmatch??remote?.match?.teamDeathmatch??false);
                float clock=IsAuthority?Time.unscaledTime:remote.match.clock+Time.unscaledTime-remoteReceivedAt;
                bool protectedSpawn=f.Alive&&clock<f.invulnerableUntil;player.SetLocalTeam(f.team,teamMode,protectedSpawn);
                if(IsFootball)weaponText.text="BEACH BALL PADDLES";
                if(MayhemRules.IsRace(mission))weaponText.text=RaceItemText(f);
                weaponText.color=teamMode?MayhemTeamVisuals.ColorFor(f.team):Color.white;
                if(teamMode)weaponText.text=(f.team==0?"BLUE TEAM":"RED TEAM")+" / "+weaponText.text;
                if(protectedSpawn)weaponText.text+=" / SPAWN PROTECTION";}
            bool intro=phase==Phase.Ready||phase==Phase.Preparing;
            bool compact=intro||ResultsActive&&!RaceActive;
            var background=resultCanvas.transform.Find("Background").GetComponent<RectTransform>();background.sizeDelta=new Vector2(940,compact?190:440);
            resultText.rectTransform.sizeDelta=new Vector2(880,compact?160:ResultsActive?400:310);resultText.rectTransform.anchoredPosition=compact||ResultsActive?Vector2.zero:new Vector2(0,40);resultText.fontSize=compact?38:28;
            resultCanvas.gameObject.SetActive(player.IsVR&&!AtMainMenu&&(phase!=Phase.Fighting||f!=null&&!f.Alive));resultText.text=StatusText();resultText.color=f!=null&&!f.Alive&&pvp?MayhemTeamVisuals.ColorFor(f.team):Color.white;
        }
        int RemoteRemaining()
        {
            var frame=remote?.match;if(frame==null)return 20;var mission=(MayhemMission)frame.mission;
            if(MayhemRules.Arena(mission)){if(frame.mode==0)return 20-frame.destroyed;int best=0;foreach(var f in frame.fighters){int kills=f.kills;if(frame.teamDeathmatch){kills=0;foreach(var other in frame.fighters)if(other.team==f.team)kills+=other.kills;}best=Mathf.Max(best,kills);}return Mathf.Max(0,10-best);}
            if(mission==MayhemMission.Zombies)return Mathf.Max(0,frame.waveSize-frame.waveResolved);if(mission==MayhemMission.Football)return frame.goals!=null?3-Mathf.Max(frame.goals[0],frame.goals[1]):3;
            if(mission==MayhemMission.Convoy)return Mathf.CeilToInt((1-frame.truckProgress)*100);if(mission==MayhemMission.HiddenFlag)return frame.complete?0:1;
            int a=0,b=0;foreach(var prop in frame.props)if(prop.kind==(int)MayhemPropKind.Generator&&prop.health>0){if(prop.team==1)b++;else a++;}return frame.mode==0?a:Mathf.Min(a,b);
        }
        Image HudImage(Transform parent,string name,Vector2 position,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchoredPosition=position;rect.sizeDelta=size;
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }
        void SetShieldHudVisible(bool visible){if(shieldFill!=null)shieldFill.transform.parent.gameObject.SetActive(visible);if(shieldHudIcon!=null)shieldHudIcon.SetActive(visible);if(lifeFill!=null)lifeFill.transform.parent.GetComponent<RectTransform>().anchoredPosition=new Vector2(22,visible?-15:30);if(lifeHudIcon!=null)lifeHudIcon.GetComponent<RectTransform>().anchoredPosition=new Vector2(-147,visible?-15:30);}
        void CreateEnemyBar(Transform parent,float y,Sprite icon,Color color,out Image fill,out Text count)
        {
            HudImage(parent,"Enemy icon",new Vector2(-147,y),new Vector2(36,36),color).sprite=icon;
            var background=HudImage(parent,"Remaining enemies",new Vector2(22,y),new Vector2(270,32),new Color(.025f,.04f,.065f,.85f));
            fill=HudImage(background.transform,"Remaining health",Vector2.zero,new Vector2(266,28),color);
            // A sprite is required for Unity UI's filled-image geometry.
            fill.sprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),Vector2.one*.5f);
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillOrigin=0;
            count=HudText(background.transform,"Number remaining",Vector2.zero,new Vector2(260,32),25,Color.white);
            count.fontStyle=FontStyle.Bold;var outline=count.gameObject.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(1,-1);
        }
        static Texture2D CreateHudIcon(int kind)
        {
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,false);var pixels=new Color[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                bool ink=false;
                if(kind==1)ink=(x>=12&&x<=17&&y>=6&&y<=58)||(x>=17&&x<=55&&y>=35+Mathf.Sin(x*.15f)*3&&y<=55+Mathf.Sin(x*.15f)*3);
                else if(kind==2)ink=(Mathf.Abs(x-32)<9&&y>10&&y<55)||((x>=13&&x<=18||x>=46&&x<=51)&&y>10&&y<52)||(y>=6&&y<=11&&x>=9&&x<=55);
                else if(kind==3)ink=(x>=5&&x<=40&&y>=22&&y<=47)||(x>=42&&x<=58&&y>=22&&y<=39)||Vector2.Distance(new Vector2(x,y),new Vector2(15,16))<7||Vector2.Distance(new Vector2(x,y),new Vector2(46,16))<7;
                else if(kind==4){float width=y<30?(y-7)*.9f:21;ink=y>=8&&y<=55&&Mathf.Abs(x-32)<=width;}
                else if(kind==5)ink=Vector2.Distance(new Vector2(x,y),new Vector2(21,43))<13||Vector2.Distance(new Vector2(x,y),new Vector2(43,43))<13||(y>=8&&y<=43&&Mathf.Abs(x-32)<(y-7)*.85f);
                else if(kind==6){float radius=Vector2.Distance(new Vector2(x,y),new Vector2(32,32));ink=radius<28&&(radius>24||Mathf.Abs(x-32)<2||Mathf.Abs(x-32-Mathf.Sin(y*.06f)*14)<2);}
                else if(kind==7)ink=(x>12&&x<52&&y>10&&y<55)&&!((y>35&&y<43&&(x>19&&x<27||x>37&&x<45))||(y>18&&y<22&&x>22&&x<42));
                pixels[y*64+x]=ink?Color.white:Color.clear;
            }
            texture.SetPixels(pixels);texture.Apply();return texture;
        }
        static Texture2D CreateEnemyIcon(bool ball)
        {
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,false);texture.name=ball?"Flying ball icon":"Snake icon";
            var pixels=new Color[64*64];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                bool ink=false;
                if(ball)
                {
                    float r=Vector2.Distance(new Vector2(x,y),new Vector2(32,32));
                    ink=(Mathf.Pow((x-32)/29f,2)+Mathf.Pow((y-24)/10f,2)<1)||(x>=24&&x<=40&&y>=25&&y<=40)||Vector2.Distance(new Vector2(x,y),new Vector2(32,47))<9;
                }
                else
                {
                    Vector2[] points={new Vector2(12,12),new Vector2(12,27),new Vector2(32,27),new Vector2(32,46),new Vector2(49,46)};
                    for(int i=1;i<points.Length;i++)
                    {var a=points[i-1];var d=points[i]-a;float t=Mathf.Clamp01(Vector2.Dot(new Vector2(x,y)-a,d)/d.sqrMagnitude);if(Vector2.Distance(new Vector2(x,y),a+d*t)<5)ink=true;}
                    if(Vector2.Distance(new Vector2(x,y),new Vector2(50,46))<9)ink=true;
                    if((x==51||x==52)&&y>=48&&y<=50)ink=false;
                }
                pixels[y*64+x]=ink?Color.white:Color.clear;
            }
            texture.SetPixels(pixels);texture.Apply();return texture;
        }
        Text HudText(Transform parent,string name,Vector2 position,Vector2 size,int fontSize,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false); var rect=go.GetComponent<RectTransform>(); rect.anchoredPosition=position; rect.sizeDelta=size;
            var text=go.GetComponent<Text>(); text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize=fontSize; text.color=color; text.alignment=TextAnchor.MiddleCenter; text.raycastTarget=false; return text;
        }
        void OnGUI()
        {
            if(!built||player.IsVR||AtMainMenu)return;if(bannerStyle==null)bannerStyle=new GUIStyle(GUI.skin.label){fontSize=22,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));float width=Screen.width/scale,height=Screen.height/scale;
            if(ResultsActive){Panel(new Rect(width/2-450,height/2-90,900,180));GUI.Label(new Rect(width/2-430,height/2-80,860,160),StatusText(),bannerStyle);GUI.matrix=Matrix4x4.identity;return;}
            GUI.Label(new Rect(15,10,440,30),stageLabel.text,bannerStyle);GUI.Label(new Rect(15,40,440,30),missionLabel.text,bannerStyle);Panel(new Rect(25,75,300,30));GUI.color=gold;GUI.DrawTexture(new Rect(27,77,296*shipFill.fillAmount,26),Texture2D.whiteTexture);GUI.color=Color.black;GUI.Label(new Rect(25,75,300,30),shipCount.text,bannerStyle);GUI.color=Color.white;
            if(LocalFighter==null||LocalFighter.maxShield>0)GUI.Label(new Rect(width-300,15,285,30),"Shield: "+shieldText.text,bannerStyle);GUI.Label(new Rect(width-300,48,285,30),"Life: "+lifeText.text,bannerStyle);GUI.Label(new Rect(width-340,85,330,30),weaponText.text,bannerStyle);
            var f=LocalFighter;if(phase!=Phase.Fighting||f!=null&&!f.Alive){bool intro=phase==Phase.Ready||phase==Phase.Preparing;Panel(new Rect(width/2-450,height/2-(intro?60:180),900,intro?120:360));GUI.Label(new Rect(width/2-430,height/2-(intro?50:170),860,intro?100:290),StatusText(),bannerStyle);}
            DrawDesktopFeedback(width,height);
            if(!string.IsNullOrEmpty(flagStatus.text)){GUI.color=new Color(1,.35f,.2f);GUI.Label(new Rect(15,107,440,30),flagStatus.text,bannerStyle);GUI.color=Color.white;}
            if(Time.unscaledTime<flagAlertUntil){Panel(new Rect(width/2-390,140,780,50));GUI.color=flagAlertColor;GUI.Label(new Rect(width/2-380,145,760,40),flagAlert,bannerStyle);GUI.color=Color.white;}
            if(convoyMap!=null)convoyMap.DrawDesktop(width,height);
            GUI.matrix=Matrix4x4.identity;
        }
        void Panel(Rect rect){GUI.color=new Color(.012f,.025f,.044f,.85f);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;}
        void OnDestroy(){DisposeCourseAudio();DisposeFeedback();Match?.Dispose();if(raiders!=null){raiders.BodyHit-=EnemyHit;raiders.ShipDestroyed-=AlienKilled;}if(shipFill!=null&&shipFill.sprite!=null)MayhemSwarm.DestroyOwned(shipFill.sprite);if(shipSprite!=null)MayhemSwarm.DestroyOwned(shipSprite);if(shipIcon!=null)MayhemSwarm.DestroyOwned(shipIcon);if(shieldSprite!=null)MayhemSwarm.DestroyOwned(shieldSprite);if(lifeSprite!=null)MayhemSwarm.DestroyOwned(lifeSprite);if(shieldIcon!=null)MayhemSwarm.DestroyOwned(shieldIcon);if(lifeIcon!=null)MayhemSwarm.DestroyOwned(lifeIcon);if(shieldFill!=null&&shieldFill.sprite!=null)MayhemSwarm.DestroyOwned(shieldFill.sprite);if(lifeFill!=null&&lifeFill.sprite!=null)MayhemSwarm.DestroyOwned(lifeFill.sprite);if(effectMaterial!=null)MayhemSwarm.DestroyOwned(effectMaterial);if(shotClip!=null)MayhemSwarm.DestroyOwned(shotClip);if(hitClip!=null)MayhemSwarm.DestroyOwned(hitClip);if(rewardClip!=null)MayhemSwarm.DestroyOwned(rewardClip);if(built)SaveProgress();}
    }
}
