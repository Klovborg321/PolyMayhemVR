using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace WormsVR
{
    [DefaultExecutionOrder(-50)]public sealed partial class WormGame:MonoBehaviour
    {
        enum Phase{Menu,Preparing,Ready,Fighting,Cleared,Won,GameOver,Stopped}
        public enum EnvironmentSource{Automatic,Scene,Generated}
        [SerializeField]EnvironmentSource environmentSource=EnvironmentSource.Automatic;
        [SerializeField]bool addMissingCityColliders=true;
        public const int ShipsPerStage=20;
        const string CreditsKey="WormsRift.LifetimeCredits.v1",BestKey="WormsRift.BestScore.v1",UnlockKey="AlienInvasion.UnlockedCourse";
        readonly Color gold=new Color(1,.70f,.16f);
        WormPlayer player;WormRaiders raiders;WormMultiplayer multiplayer;WormSwarm swarm;
        WormStageList stages;WormStage stage;CityEnvironment environment;WormMissionWorld missionWorld;WormConvoyMap convoyMap;
        public WormMatch Match {get;private set;}
        public WormRoomMode SelectedMode=WormRoomMode.Cooperative;
        public WormMission SelectedMission=WormMission.Random;
        public bool TeamDeathmatch;public int SelectedCourse=0;
        Bounds cityBounds=new Bounds(new Vector3(0,0,2),new Vector3(30,18,30));Color stageBackground;CameraClearFlags stageClearFlags;
        bool built,useSceneEnvironment,networkClient,stageLoading,paidReward;int prepareVersion,lastSpawn=-1;
        int level=1,score,credits,best,runId,earnedCredits,stagePrize;float phaseUntil,remoteReceivedAt;
        Phase phase;string resultMessage="",loadingPath="";GameFrame remote,pendingFrame;
        Canvas hudCanvas,resultCanvas,vitalsCanvas,flagAlertCanvas;Text stageLabel,missionLabel,shipCount,resultText,shieldText,lifeText,weaponText,flagAlertText,flagStatus;
        int flagCursor;float flagAlertUntil;string flagAlert="";Color flagAlertColor=Color.white;
        Image shipFill,shieldFill,lifeFill,missionIcon;Texture2D shipIcon,shieldIcon,lifeIcon;Sprite shipSprite,shieldSprite,lifeSprite;WormMission iconMission=(WormMission)(-99);GUIStyle bannerStyle;
        readonly List<GameObject> resultButtons=new List<GameObject>();
        AudioClip shotClip,hitClip,rewardClip;Material effectMaterial;
        GameObject[] sparks;Vector3[] sparkVelocity;float[] sparkLife;int nextSpark;
        public WormPlayer Player=>player;public WormSwarm Swarm=>swarm;public WormRaiders Raiders=>raiders;
        public WormMultiplayer Multiplayer=>multiplayer;
        public int CurrentLevel=>level;public int Score=>score;public int LifetimeCredits=>credits;
        public int SuppliesRemaining=>0;public string CurrentEnvironment=>StageName;
        public string StageName=>stage!=null?stage.stageName:SceneManager.GetActiveScene().name.Replace("Stage_","Stage ");
        public string CurrentPhase=>phase.ToString();public string ActiveScenePath=>SceneManager.GetActiveScene().path;
        public int CourseCount=>stages!=null?stages.scenes.Count:1;
        public int UnlockedCourses=>Mathf.Clamp(PlayerPrefs.GetInt(UnlockKey,1),1,CourseCount);
        public ulong LocalId=>multiplayer!=null?multiplayer.LocalId:0;
        public bool IsAuthority=>!networkClient;
        public bool ResultsActive=>phase==Phase.Cleared||phase==Phase.Won||phase==Phase.GameOver||phase==Phase.Stopped;
        public bool IsFighting=>phase==Phase.Fighting&&!stageLoading&&(networkClient||Match!=null&&Match.CanSimulate);
        public int ActiveShips=>raiders!=null?raiders.Count:0;
        public int ShipsRemaining=>Match!=null?Mathf.Max(0,20-Match.Destroyed):remote?.match!=null?Mathf.Max(0,20-remote.match.destroyed):20;
        public bool IsConvoyMission=>networkClient?remote?.match!=null&&(WormMission)remote.match.mission==WormMission.Convoy:Match!=null&&Match.Mission==WormMission.Convoy;
        public WormMatchFrame ConvoyMapState=>networkClient?remote?.match:Match!=null&&Match.Mission==WormMission.Convoy?Match.Capture(Time.unscaledTime):null;
        public WormRaiders.Frame ConvoyMapEnemies=>networkClient?remote?.raiders:raiders?.CaptureNetworkFrame();
        public WormFighter LocalFighter
        {
            get{if(!networkClient&&Match!=null&&Match.Fighters.TryGetValue(LocalId,out var p))return p;if(remote?.match?.fighters!=null)foreach(var f in remote.match.fighters)if(f.id==LocalId)return f;return null;}
        }
        [Serializable]public sealed class GameFrame
        {
            public int level,score,run,earned,prize;public string phase,scene,result;public bool loading;public float replayRemaining, countdownRemaining;public bool waitingForPlayers;
            public WormMatchFrame match;public WormRaiders.Frame raiders;
            public WormSwarm.SegmentFrame[] worms;public Vector3Int[] food; // Legacy editor codec checks.
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Bootstrap()
        {
            var scene=SceneManager.GetActiveScene();var list=Resources.Load<WormStageList>("WormStages");
            if((scene.name=="Stage_00_lobby"||scene.name=="SampleScene"||scene.name=="WormsCity"||(list!=null&&list.scenes.Contains(scene.path))||FindAnyObjectByType<WormStage>()!=null)&&FindAnyObjectByType<WormGame>()==null)new GameObject("Alien Missions").AddComponent<WormGame>();
        }
        void Start(){BuildGame();}
        public void BuildGame()
        {
            if(built)return;built=true;if(Application.isPlaying)DontDestroyOnLoad(gameObject);stages=Resources.Load<WormStageList>("WormStages");ConfigureStageEnvironment();
            swarm=Child("Legacy swarm (inactive)").AddComponent<WormSwarm>();swarm.Running=false;
            player=Child("Player Rig").AddComponent<WormPlayer>();player.Initialize(swarm,OnShot);player.WeaponRequested+=RequestWeapon;player.AuthorizeShot=AuthorizeLocalShot;
            player.GroundedOnly=stage!=null&&stage.groundedMovement;if(stage!=null&&stage.playerSpawn!=null)player.Teleport(stage.playerSpawn.position,stage.playerSpawn.eulerAngles.y);
            player.RestrictMovementToBounds=false;player.MovementBounds=cityBounds;player.View.GetComponent<Camera>().backgroundColor=stageBackground;player.View.GetComponent<Camera>().clearFlags=stageClearFlags;
            raiders=Child("Alien spaceships").AddComponent<WormRaiders>();raiders.Initialize(this);raiders.BodyHit+=EnemyHit;raiders.ShipDestroyed+=AlienKilled;
            missionWorld=Child("Mission world").AddComponent<WormMissionWorld>();missionWorld.Initialize(this);missionWorld.ReadDefenceLayout(stage);
            credits=Mathf.Max(0,PlayerPrefs.GetInt(CreditsKey,0));best=PlayerPrefs.GetInt(BestKey,0);
            CreateAudioPools();
            shotClip=Tone("Blaster",420,.10f,730);hitClip=Tone("Hit",720,.07f,130);rewardClip=Tone("Victory",880,.45f,-660);effectMaterial=Material("Explosion sparks",gold);
            ConfigureFramePacing();CreateEffects();CreateVRHud();CreateFeedback();CreateCourseAudio();multiplayer=gameObject.AddComponent<WormMultiplayer>();multiplayer.Initialize(this);CreateResultButtons();convoyMap=Child("Convoy HUD map").AddComponent<WormConvoyMap>();convoyMap.Initialize(this);SetSound(true);player.MovementEnabled=player.ShootingEnabled=false;phase=Phase.Menu;multiplayer.ShowMenu();
        }
        GameObject Child(string name){var go=new GameObject(name);go.transform.SetParent(transform,false);return go;}
        // Network snapshot cursors: each event is broadcast once, the static convoy route every 16th snapshot (2 s).
        WormMatch sentMatch;int sentRun=-1,sentFeedback,sentFlags,routeCountdown;
        public GameFrame CaptureNetworkFrame()
        {
            WormMatchFrame match=null;
            if(Match!=null)
            {
                if(Match!=sentMatch||runId!=sentRun){sentMatch=Match;sentRun=runId;sentFeedback=sentFlags=0;routeCountdown=0;}
                if(Match.LastFeedbackSerial<sentFeedback||Match.LastFlagSerial<sentFlags)sentFeedback=sentFlags=0; // Begin() restarted the serials.
                bool route=--routeCountdown<=0;if(route)routeCountdown=16;
                match=Match.CaptureNetwork(Time.unscaledTime,sentFeedback,sentFlags,route);
                sentFeedback=Match.LastFeedbackSerial;sentFlags=Match.LastFlagSerial;
            }
            return new GameFrame{level=level,score=score,run=runId,earned=earnedCredits,prize=stagePrize,phase=phase.ToString(),scene=stageLoading?loadingPath:ActiveScenePath,result=resultMessage,loading=stageLoading,replayRemaining=Mathf.Max(0,replayUntil-Time.unscaledTime),countdownRemaining=phase==Phase.Ready?Mathf.Max(0,phaseUntil-Time.unscaledTime):0,waitingForPlayers=phase==Phase.Ready&&((Match!=null&&Match.Pvp&&Match.Fighters.Count<2)||!multiplayer.AllPlayersInStage(ActiveScenePath,runId)),match=match,raiders=raiders.CaptureNetworkFrame()};
        }
        // Client side: events from every snapshot are kept here, so none are lost when two snapshots arrive in one frame.
        readonly List<WormFeedbackEvent> clientFeedback=new List<WormFeedbackEvent>();
        readonly List<WormFlagEvent> clientFlagEvents=new List<WormFlagEvent>();
        Vector3[] clientRoute;
        void AccumulateNetworkEvents(WormMatchFrame match)
        {
            if(match.feedback!=null){clientFeedback.AddRange(match.feedback);if(clientFeedback.Count>96)clientFeedback.RemoveRange(0,clientFeedback.Count-96);}
            if(match.flagEvents!=null){clientFlagEvents.AddRange(match.flagEvents);if(clientFlagEvents.Count>16)clientFlagEvents.RemoveRange(0,clientFlagEvents.Count-16);}
            if(match.route!=null&&match.route.Length>0)clientRoute=match.route;else match.route=clientRoute;
        }
        public void SetNetworkClient(bool value)
        {
            networkClient=value;lastSpawn=-1;Match?.Dispose();Match=null;
            if(value){returnMenuRequested=false;++prepareVersion;raiders.Clear();clientFeedback.Clear();clientFlagEvents.Clear();clientRoute=null;player.ShootingEnabled=false;phase=Phase.Preparing;}else{ReturnToMenu();}
        }
        public void ApplyNetworkFrame(GameFrame frame)
        {
            if(!networkClient||frame==null)return;
            if(frame.phase=="Menu"){EnterRoomLobby(true);return;}
            pendingFrame=frame;if(stageLoading)return;
            if(!string.IsNullOrEmpty(frame.scene)&&frame.scene!=ActiveScenePath){phase=Phase.Preparing;multiplayer.CloseForMatch();StartCoroutine(LoadStage(frame.scene,true));return;}
            if(frame.loading||frame.match==null){player.ShootingEnabled=false;phase=Phase.Preparing;multiplayer.CloseForMatch();return;}
            if(frame.match.fighters==null||frame.match.fighters.Length>WormSessionSettings.MaxPlayers||frame.match.props==null||frame.match.props.Length>160||frame.raiders==null)return;
            multiplayer.CloseForMatch();
            if(level!=frame.level||remote?.run!=frame.run){missionWorld.Clear();raiders.Clear();lastSpawn=-1;paidReward=false;stagePrize=0;ResetFlagAlerts();clientFeedback.Clear();clientFlagEvents.Clear();clientRoute=null;}
            AccumulateNetworkEvents(frame.match);
            replayUntil=frame.replayRemaining>0?Time.unscaledTime+frame.replayRemaining:0;remote=frame;remoteReceivedAt=Time.unscaledTime;level=frame.level;Session.difficulty=(WormDifficulty)Mathf.Clamp(frame.match.difficulty,0,2);score=frame.score;resultMessage=frame.match.complete?(frame.match.result??""):(frame.result??"");
            if(Enum.TryParse(frame.phase,out Phase state))phase=state;SelectedMode=(WormRoomMode)frame.match.mode;
            multiplayer.ReportStageReady(ActiveScenePath,frame.run);
            if((WormMission)frame.match.mission==WormMission.Football&&(remote?.run!=frame.run||missionWorld.transform.Find("Open football playfield collision")==null)){missionWorld.FootballCenter=stage.footballCenter.position;missionWorld.FootballRotation=stage.footballCenter.rotation;missionWorld.FootballHalfSize=stage.footballHalfSize;missionWorld.BuildFootballCourt(stage);}
            raiders.ApplyNetworkFrame(frame.raiders);missionWorld.SetReplicaBallVelocity(frame.match.ballVelocity);missionWorld.Synchronize(frame.match.props,true);
            bool alreadyPaid=paidReward;PayRewardIfNeeded(frame.match.complete,frame.match.winner,frame.match.teamDeathmatch,(WormMission)frame.match.mission);
            if(alreadyPaid&&frame.match.complete)resultMessage+="\nYour reward: +"+stagePrize+" credits\nThe host can replay before the countdown ends.";
        }
        public void RestartCoopRun(){if(!networkClient)StartRun(true);}
        public bool StartSelectedSession(bool solo=false){if(stageLoading){MenuError="Please wait for the course to finish loading.";return false;}if(!PlanSession(solo))return false;sessionSolo=solo;networkClient=false;StartRun(true);return true;}
        void StartRun(bool fromFirstStage=false)
        {
            runId++;earnedCredits=score=0;level=1;paidReward=false;lastSpawn=-1;remote=null;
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
            int seed=Guid.NewGuid().GetHashCode();var chosen=SelectedMission==WormMission.Random?(stage!=null?stage.mission:WormMission.Random):SelectedMission;
            yield return missionWorld.Prepare(cityBounds,stage,player.transform.position,seed,chosen==WormMission.Random||chosen==WormMission.Convoy);
            if(version!=prepareVersion||networkClient||returnMenuRequested)yield break;
            if(chosen==WormMission.Zombies){yield return missionWorld.PrepareZombieRoutes();if(missionWorld.ZombieRoutes.Count<4){phase=Phase.GameOver;resultMessage="This course needs ground routes from the outskirts to the defence building.";yield break;}}
            if(version!=prepareVersion||networkClient||returnMenuRequested)yield break;
            if(chosen!=WormMission.Football&&missionWorld.HidingSpots.Count<10){phase=Phase.GameOver;resultMessage="This course needs more concealed weapon locations.\nAdd hiding spot markers on Worm Stage, then replay.";yield break;}
            var available=new List<WormMission>(stage!=null?stage.availableMissions:new[]{WormMission.Invasion,WormMission.HiddenFlag,WormMission.Sabotage,WormMission.Convoy});
            if(missionWorld.OuterSpots.Count<(SelectedMode==WormRoomMode.PlayerVersusPlayer?2:1))available.Remove(WormMission.HiddenFlag);
            if(missionWorld.Route.Count<2)available.Remove(WormMission.Convoy);
            if(chosen==WormMission.Random)
            {var previous=(WormMission)PlayerPrefs.GetInt("Alien.LastMission."+ActiveScenePath,-1);chosen=WormRules.ChooseMission(seed,previous,available.ToArray());}
            if((chosen==WormMission.Football||chosen==WormMission.Zombies)&&WormSessionSettings.NamedTheme(ActiveScenePath)==chosen&&!available.Contains(chosen))available.Add(chosen);
            if(!Session.Allows(chosen)||!WormSessionSettings.CourseAllows(ActiveScenePath,chosen))available.Remove(chosen);
            if(!available.Contains(chosen)){phase=Phase.GameOver;resultMessage="This course needs "+(chosen==WormMission.Convoy?"a clear truck route":"hidden outskirts flag locations")+". Add markers on Worm Stage, then replay.";yield break;}
            if(chosen==WormMission.Football)missionWorld.BuildFootballCourt(stage);
            PlayerPrefs.SetInt("Alien.LastMission."+ActiveScenePath,(int)chosen);
            Match=new WormMatch(this,missionWorld,raiders,chosen,SelectedMode,TeamDeathmatch,seed);Match.SetDifficulty(Session.difficulty);Match.Explosion+=Burst;
            foreach(var id in multiplayer.ConnectedIds)Match.AddPlayer(id);Match.AddPlayer(LocalId);Match.Begin();multiplayer.ReportStageReady(ActiveScenePath,runId);
            phase=Phase.Ready;phaseUntil=Time.unscaledTime+5;resultMessage=Briefing(chosen,SelectedMode==WormRoomMode.PlayerVersusPlayer);missionWorld.Synchronize(Match.Props,false);
        }
        string Briefing(WormMission mission,bool pvp)=>mission==WormMission.HiddenFlag?"Capture the flag":mission==WormMission.Zombies?"Zombie Breach":mission==WormMission.Convoy?"Escort the convoy":mission==WormMission.Football?"Beach-ball football":mission==WormMission.Sabotage?"Destroy the generators":pvp?"Deathmatch":"Stop the alien invasion";
        public void AddActor(ulong id){if(IsAuthority&&Match!=null)Match.AddPlayer(id);}
        public void RemoveActor(ulong id){if(IsAuthority)Match?.RemovePlayer(id);}
        public void MoveActor(ulong id,Vector3 position,int version){if(IsAuthority)Match?.MovePlayer(id,position,version);}
        public bool EquipActor(ulong id,int weapon)
        {if(Match==null||!Match.Fighters.TryGetValue(id,out var f)||!f.Owns(weapon))return false;f.equipped=weapon;return true;}
        public bool AuthorizeRemoteShot(ulong id,WeaponKind weapon)=>IsFighting&&!IsFootball&&Match!=null&&Match.AuthorizeShot(id,weapon,Time.unscaledTime);
        bool AuthorizeLocalShot(WeaponKind kind)
        {
            if(!IsFighting||IsFootball)return false;
            if(!networkClient)return Match!=null&&Match.AuthorizeShot(LocalId,kind,Time.unscaledTime);
            var f=LocalFighter;return f!=null&&f.Consume(kind,Time.unscaledTime);
        }
        public bool ResolveHit(WormHitTarget target,ulong shooter,WeaponKind kind,Vector3 origin)=>IsAuthority&&IsFighting&&Match!=null&&Match.Hit(target,shooter,kind);
        public IReadOnlyList<Vector3> CombatTargets()=>Match!=null?Match.Targets():Array.Empty<Vector3>();
        void EnemyHit(Vector3 point,int units){if(IsAuthority&&IsFighting){Match?.EnemyHit(point,units);PlayAt(hitClip,point,.55f);}}
        void AlienKilled(WormRaider alien){if(IsAuthority&&Match!=null){Match.AlienKilled(alien);score+=100;}}
        void RequestWeapon(int requested)
        {
            var f=LocalFighter;if(f==null||!f.Alive)return;
            for(int i=0;i<6;i++){int index=(requested+i)%6;if(f.Owns(index)&&(f.ammo[index]!=0||index==(int)WeaponKind.Paint)){f.equipped=index;player.EquippedWeapon=(WeaponKind)index;multiplayer.RequestEquip(index);break;}}
        }
        void Update()
        {
            if(!built)return;
            player.ShooterId=LocalId;
            if(IsAuthority&&Match!=null&&!stageLoading)
            {
                var local=Match.AddPlayer(LocalId);if(lastSpawn==local.spawnVersion)Match.MovePlayer(LocalId,player.BodyPosition,lastSpawn);
                if(phase==Phase.Fighting&&Match.Pvp&&Match.Fighters.Count<2){phase=Phase.Ready;phaseUntil=Time.unscaledTime+5;resultMessage=Briefing(Match.Mission,true);}
                if(phase==Phase.Ready){Match.TickFighters(Time.unscaledTime);if((Match.Pvp&&Match.Fighters.Count<2)||!multiplayer.AllPlayersInStage(ActiveScenePath,runId))phaseUntil=Time.unscaledTime+5;}
                if(phase==Phase.Ready&&Time.unscaledTime>=phaseUntil&&(!Match.Pvp||Match.Fighters.Count>=2)&&multiplayer.AllPlayersInStage(ActiveScenePath,runId)){phase=Phase.Fighting;Match.Cue(WormFeedbackKind.Start,player.BodyPosition);}
                if(phase==Phase.Fighting)
                {
                    Match.Tick(Time.deltaTime,Time.unscaledTime);
                    if(Match.Complete||Match.Failed||Match.SwapPending)
                    {
                        phase=Match.Failed?Phase.GameOver:Phase.Cleared;phaseUntil=Time.unscaledTime+5;resultMessage=Match.Result;replayUntil=Match.SwapPending?0:Time.unscaledTime+WormSessionSettings.ReplaySeconds;
                        PayRewardIfNeeded(Match.Complete,Match.Winner,Match.TeamDeathmatch,Match.Mission);
                    }
                }
                missionWorld.Synchronize(Match.Props,false);
            }
            TickResultFlow(Time.unscaledTime);
            player.GroundedOnly=stage!=null&&stage.groundedMovement;
            player.SetPaddleMode(IsFootball);
            var fighter=LocalFighter;
            if(fighter!=null)
            {
                if(lastSpawn!=fighter.spawnVersion){player.Teleport(fighter.spawn,IsFootball?(stage!=null&&stage.footballCenter!=null?stage.footballCenter.eulerAngles.y:0)+(SelectedMode==WormRoomMode.PlayerVersusPlayer&&fighter.team==1?180:0):stage!=null&&stage.playerSpawn!=null?stage.playerSpawn.eulerAngles.y:0);player.SetFlightFloor(cityBounds.min.y+.65f);lastSpawn=fighter.spawnVersion;}
                if(fighter.ammo[fighter.equipped]==0&&fighter.equipped!=(int)WeaponKind.Paint){fighter.equipped=0;multiplayer.RequestEquip(0);}
                player.EquippedWeapon=(WeaponKind)Mathf.Clamp(fighter.equipped,0,5);
            }
            player.MovementEnabled=phase==Phase.Fighting&&fighter!=null&&fighter.Alive;
            player.ShootingEnabled=!IsFootball&&IsFighting&&fighter!=null&&fighter.Alive;
            if(IsFootball&&IsAuthority&&IsFighting&&!player.InputBlocked&&!player.SelectorMode)
            {
                bool press=false;
#if ENABLE_INPUT_SYSTEM
                press=!player.IsVR&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame;
#endif
                SubmitPaddles(LocalId,player.LeftSelector.position,player.LeftSelector.rotation,player.RightSelector.position,player.RightSelector.rotation,player.IsVR,press);
            }
            bool results=ResultsActive;multiplayer.SetResultsPointer(results);
            for(int b=0;b<resultButtons.Count;b++)resultButtons[b].SetActive(results&&(b!=0||Match!=null&&Match.SwapPending));
            for(int i=0;i<sparks.Length;i++){if(sparkLife[i]<=0)continue;sparkLife[i]-=Time.deltaTime;sparks[i].SetActive(sparkLife[i]>0);if(sparkLife[i]<=0)continue;sparks[i].transform.position+=sparkVelocity[i]*Time.deltaTime;sparkVelocity[i]+=Vector3.down*Time.deltaTime*3;sparks[i].transform.localScale=Vector3.one*Mathf.Max(.015f,sparkLife[i]*.18f);}
            if(Match!=null){foreach(var other in Match.Fighters.Values)if(other.id!=LocalId)player.SetPeerState(other.id,other.Alive,Match.Friendly(LocalId,other.id));}
            else if(remote?.match?.fighters!=null&&fighter!=null)foreach(var other in remote.match.fighters)if(other.id!=LocalId)player.SetPeerState(other.id,other.Alive,remote.match.mode==0||(remote.match.mission!=0||remote.match.teamDeathmatch)&&other.team==fighter.team);
            ProcessFeedback();UpdateCourseAudio();ProcessFlagAlerts(fighter);
            UpdateHud(fighter);
#if ENABLE_INPUT_SYSTEM
            if(ResultsActive&&Keyboard.current!=null){if(Keyboard.current.nKey.wasPressedThisFrame)ChooseResult(0);if(Keyboard.current.rKey.wasPressedThisFrame)ChooseResult(1);if(Keyboard.current.escapeKey.wasPressedThisFrame)ChooseResult(2);}
#endif
        }
        void PayRewardIfNeeded(bool complete,int winner,bool teamDM,WormMission mission)
        {
            if(!complete||paidReward)return;paidReward=true;var f=LocalFighter;
            bool pvp=SelectedMode==WormRoomMode.PlayerVersusPlayer;bool team=pvp&&(mission!=WormMission.Invasion||teamDM);
            bool won=!pvp||winner>=0&&f!=null&&(team?f.team==winner:(int)f.id==winner);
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
            if(environment!=null){WormSwarm.DestroyOwned(environment.gameObject);environment=null;}var oldSun=transform.Find("Evening Sun");if(oldSun!=null)WormSwarm.DestroyOwned(oldSun.gameObject);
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
                (environmentSource == EnvironmentSource.Automatic && SceneManager.GetActiveScene().name != "WormsCity");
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
            stage=FindAnyObjectByType<WormStage>();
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
            var collider=go.GetComponent<Collider>(); collider.enabled=false; WormSwarm.DestroyOwned(collider); go.GetComponent<Renderer>().sharedMaterial=material; return go;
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
            CreateEnemyBar(vital.transform,30,shieldSprite,new Color(.1f,.75f,1),out shieldFill,out shieldText);CreateEnemyBar(vital.transform,-15,lifeSprite,new Color(.2f,1,.35f),out lifeFill,out lifeText);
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
            if(ResultsActive&&(Match?.SwapPending??remote?.match?.swapPending??false))return resultMessage+"\nRound 2 starts shortly.";
            if(ResultsActive&&replayUntil>0)return resultMessage+"\nReplay? "+Mathf.CeilToInt(Mathf.Max(0,replayUntil-Time.unscaledTime))+"s - then next selected course";
            var f=LocalFighter;if(f!=null&&!f.Alive&&!ResultsActive){float clock=networkClient&&remote?.match!=null?remote.match.clock+Time.unscaledTime-remoteReceivedAt:Time.unscaledTime;return "Knocked out\nRespawn in "+Mathf.CeilToInt(Mathf.Max(0,f.respawnAt-clock))+" seconds\nCollected weapons lost. Standard gun retained.";}
            if(phase==Phase.Ready&&IsAuthority&&multiplayer.Connected&&!multiplayer.AllPlayersInStage(ActiveScenePath,runId))return resultMessage+"\nWaiting for all players to join / load";
            if(phase==Phase.Ready){if(networkClient&&remote!=null&&remote.waitingForPlayers)return resultMessage+"\nWaiting for all players to join / load";float seconds=networkClient&&remote!=null?remote.countdownRemaining-(Time.unscaledTime-remoteReceivedAt):phaseUntil-Time.unscaledTime;return resultMessage+"\n"+Mathf.Clamp(Mathf.CeilToInt(seconds),1,5);}
            return resultMessage;
        }
        void ResetFlagAlerts(){feedbackCursor=0;flagCursor=0;flagAlertUntil=0;flagAlert="";if(flagAlertCanvas!=null)flagAlertCanvas.gameObject.SetActive(false);}
        void ProcessFlagAlerts(WormFighter fighter)
        {
            if(fighter==null)return;IReadOnlyList<WormFlagEvent> entries=Match!=null?Match.FlagEvents:networkClient?clientFlagEvents:null;if(entries==null)return;
            float clock=IsAuthority?Time.unscaledTime:remote?.match?.clock??Time.unscaledTime;bool pvp=SelectedMode==WormRoomMode.PlayerVersusPlayer;
            foreach(var entry in entries)
            {
                if(entry.serial<=flagCursor)continue;flagCursor=entry.serial;if(clock-entry.time>8)continue;
                flagAlert=WormTeamVisuals.FlagMessage(entry,LocalId,fighter.team,pvp);flagAlertUntil=Time.unscaledTime+4;
                bool danger=entry.flagTeam==fighter.team&&(entry.action==(int)WormFlagAction.Taken||entry.action==(int)WormFlagAction.Captured);
                flagAlertColor=danger?new Color(1,.25f,.18f):entry.actorTeam==fighter.team?new Color(.3f,1,.65f):Color.white;Play(danger?alarmClip:pickupClip,1);if(danger)player.PulseHand(-1,.3f,.10f);
            }
        }
        float nextHudUpdate;
        void UpdateHud(WormFighter f)
        {
            if(Time.unscaledTime<nextHudUpdate)return;nextHudUpdate=Time.unscaledTime+.1f;
            hudCanvas.gameObject.SetActive(player.IsVR&&!AtMainMenu);vitalsCanvas.gameObject.SetActive(player.IsVR&&!AtMainMenu);stageLabel.text="STAGE "+level+" / "+StageName;
            var mission=Match!=null?Match.Mission:remote?.match!=null?(WormMission)remote.match.mission:SelectedMission;bool pvp=SelectedMode==WormRoomMode.PlayerVersusPlayer;
            missionLabel.text=WormRules.MissionName(mission,pvp);
            if(iconMission!=mission){iconMission=mission;if(shipSprite!=null)WormSwarm.DestroyOwned(shipSprite);if(shipIcon!=null)WormSwarm.DestroyOwned(shipIcon);shipIcon=mission==WormMission.Invasion?CreateEnemyIcon(true):CreateHudIcon(mission==WormMission.Football?6:mission==WormMission.Zombies?7:(int)mission);shipSprite=Sprite.Create(shipIcon,new Rect(0,0,64,64),Vector2.one*.5f);missionIcon.sprite=shipSprite;}
            int remaining=Match!=null?Match.Remaining:RemoteRemaining();int goal=mission==WormMission.Invasion?(pvp?10:20):mission==WormMission.Sabotage?3:mission==WormMission.Zombies?(Match?.Goal??remote?.match?.goalCount??100):mission==WormMission.Convoy?100:mission==WormMission.Football?3:1;
            shipCount.text=remaining.ToString()+(mission==WormMission.Convoy?"% to go":"");shipFill.fillAmount=Mathf.Clamp01((float)remaining/Mathf.Max(1,goal));
            flagStatus.text=Match!=null?LocalSpecialHud():SpecialHud(remote?.match);
            if(f!=null&&mission==WormMission.HiddenFlag&&!ResultsActive)
            {
                IReadOnlyList<WormPropFrame> props=Match!=null?(IReadOnlyList<WormPropFrame>)Match.Props:remote?.match?.props;
                if(props!=null)foreach(var prop in props)if(prop.kind==(int)WormPropKind.Flag)
                {
                    if(prop.team==f.team&&(prop.carrier!=ulong.MaxValue||prop.alienCarrier>=0)){flagStatus.text="YOUR FLAG IS TAKEN!";break;}
                    if(prop.team==f.team&&prop.alienCarrier<0&&Vector3.Distance(prop.position,prop.home)>.1f){flagStatus.text="YOUR FLAG IS DROPPED!";break;}
                    if(prop.carrier==f.id)flagStatus.text="RETURN FLAG TO SPAWN";
                }
            }
            flagAlertCanvas.gameObject.SetActive(player.IsVR&&Time.unscaledTime<flagAlertUntil);flagAlertText.text=flagAlert;flagAlertText.color=flagAlertColor;
            if(f!=null){shieldFill.fillAmount=f.shield/10f;lifeFill.fillAmount=f.life/5f;shieldText.text=f.shield+" / 10";lifeText.text=f.life+" / 5";weaponText.text=WormRules.WeaponName((WeaponKind)f.equipped)+(f.ammo[f.equipped]>=0?"  "+f.ammo[f.equipped]:"");
                if(f.equipped==(int)WeaponKind.Paint&&f.ammo[f.equipped]==0)weaponText.text="Paint tank refilling...";
                if(f.equipped==(int)WeaponKind.Rail)weaponText.text="Laser / "+player.LaserStatus;
                bool teamMode=pvp&&(mission!=WormMission.Invasion||(Match?.TeamDeathmatch??remote?.match?.teamDeathmatch??false));
                float clock=IsAuthority?Time.unscaledTime:remote.match.clock+Time.unscaledTime-remoteReceivedAt;
                bool protectedSpawn=f.Alive&&clock<f.invulnerableUntil;player.SetLocalTeam(f.team,teamMode,protectedSpawn);
                if(IsFootball)weaponText.text="BEACH BALL PADDLES";
                weaponText.color=teamMode?WormTeamVisuals.ColorFor(f.team):Color.white;
                if(teamMode)weaponText.text="TEAM "+(f.team+1)+" / "+weaponText.text;
                if(protectedSpawn)weaponText.text+=" / SPAWN SHIELD";}
            bool intro=phase==Phase.Ready||phase==Phase.Preparing;
            var background=resultCanvas.transform.Find("Background").GetComponent<RectTransform>();background.sizeDelta=new Vector2(940,intro?150:440);
            resultText.rectTransform.sizeDelta=new Vector2(880,intro?120:310);resultText.rectTransform.anchoredPosition=intro?Vector2.zero:new Vector2(0,40);resultText.fontSize=intro?38:28;
            resultCanvas.gameObject.SetActive(player.IsVR&&!AtMainMenu&&(phase!=Phase.Fighting||f!=null&&!f.Alive));resultText.text=StatusText();resultText.color=f!=null&&!f.Alive&&pvp?WormTeamVisuals.ColorFor(f.team):Color.white;
        }
        int RemoteRemaining()
        {
            var frame=remote?.match;if(frame==null)return 20;var mission=(WormMission)frame.mission;
            if(mission==WormMission.Invasion){if(frame.mode==0)return 20-frame.destroyed;int best=0;foreach(var f in frame.fighters){int kills=f.kills;if(frame.teamDeathmatch){kills=0;foreach(var other in frame.fighters)if(other.team==f.team)kills+=other.kills;}best=Mathf.Max(best,kills);}return Mathf.Max(0,10-best);}
            if(mission==WormMission.Zombies)return Mathf.Max(0,frame.waveSize-frame.waveResolved);if(mission==WormMission.Football)return frame.goals!=null?3-Mathf.Max(frame.goals[0],frame.goals[1]):3;
            if(mission==WormMission.Convoy)return Mathf.CeilToInt((1-frame.truckProgress)*100);if(mission==WormMission.HiddenFlag)return frame.complete?0:1;
            int a=0,b=0;foreach(var prop in frame.props)if(prop.kind==(int)WormPropKind.Generator&&prop.health>0){if(prop.team==1)b++;else a++;}return frame.mode==0?a:Mathf.Min(a,b);
        }
        Image HudImage(Transform parent,string name,Vector2 position,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchoredPosition=position;rect.sizeDelta=size;
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }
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
            GUI.Label(new Rect(15,10,440,30),stageLabel.text,bannerStyle);GUI.Label(new Rect(15,40,440,30),missionLabel.text,bannerStyle);Panel(new Rect(25,75,300,30));GUI.color=gold;GUI.DrawTexture(new Rect(27,77,296*shipFill.fillAmount,26),Texture2D.whiteTexture);GUI.color=Color.black;GUI.Label(new Rect(25,75,300,30),shipCount.text,bannerStyle);GUI.color=Color.white;
            GUI.Label(new Rect(width-300,15,285,30),"Shield: "+shieldText.text,bannerStyle);GUI.Label(new Rect(width-300,48,285,30),"Life: "+lifeText.text,bannerStyle);GUI.Label(new Rect(width-340,85,330,30),weaponText.text,bannerStyle);
            var f=LocalFighter;if(phase!=Phase.Fighting||f!=null&&!f.Alive){bool intro=phase==Phase.Ready||phase==Phase.Preparing;Panel(new Rect(width/2-450,height/2-(intro?60:180),900,intro?120:360));GUI.Label(new Rect(width/2-430,height/2-(intro?50:170),860,intro?100:290),StatusText(),bannerStyle);}
            DrawDesktopFeedback(width,height);
            if(!string.IsNullOrEmpty(flagStatus.text)){GUI.color=new Color(1,.35f,.2f);GUI.Label(new Rect(15,107,440,30),flagStatus.text,bannerStyle);GUI.color=Color.white;}
            if(Time.unscaledTime<flagAlertUntil){Panel(new Rect(width/2-390,140,780,50));GUI.color=flagAlertColor;GUI.Label(new Rect(width/2-380,145,760,40),flagAlert,bannerStyle);GUI.color=Color.white;}
            if(convoyMap!=null)convoyMap.DrawDesktop(width,height);
            GUI.matrix=Matrix4x4.identity;
        }
        void Panel(Rect rect){GUI.color=new Color(.012f,.025f,.044f,.85f);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;}
        void OnDestroy(){DisposeCourseAudio();DisposeFeedback();Match?.Dispose();if(raiders!=null){raiders.BodyHit-=EnemyHit;raiders.ShipDestroyed-=AlienKilled;}if(shipFill!=null&&shipFill.sprite!=null)WormSwarm.DestroyOwned(shipFill.sprite);if(shipSprite!=null)WormSwarm.DestroyOwned(shipSprite);if(shipIcon!=null)WormSwarm.DestroyOwned(shipIcon);if(shieldSprite!=null)WormSwarm.DestroyOwned(shieldSprite);if(lifeSprite!=null)WormSwarm.DestroyOwned(lifeSprite);if(shieldIcon!=null)WormSwarm.DestroyOwned(shieldIcon);if(lifeIcon!=null)WormSwarm.DestroyOwned(lifeIcon);if(shieldFill!=null&&shieldFill.sprite!=null)WormSwarm.DestroyOwned(shieldFill.sprite);if(lifeFill!=null&&lifeFill.sprite!=null)WormSwarm.DestroyOwned(lifeFill.sprite);if(effectMaterial!=null)WormSwarm.DestroyOwned(effectMaterial);if(shotClip!=null)WormSwarm.DestroyOwned(shotClip);if(hitClip!=null)WormSwarm.DestroyOwned(hitClip);if(rewardClip!=null)WormSwarm.DestroyOwned(rewardClip);if(built)SaveProgress();}
    }
}
