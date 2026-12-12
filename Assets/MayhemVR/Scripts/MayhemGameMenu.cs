using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    public sealed partial class MayhemGame
    {
        public readonly MayhemSessionSettings Session=new MayhemSessionSettings();
        public bool AtMainMenu=>phase==Phase.Menu;
        public bool IsFootball=>Match!=null?Match.Mission==MayhemMission.Football:remote?.match!=null&&(MayhemMission)remote.match.mission==MayhemMission.Football;
        public string MenuError {get;private set;}="";
        public void ClearMenuError(){MenuError="";}
        public void ReportMenuError(string message){MenuError=message??"";}
        bool returnMenuRequested;
        float replayUntil;
        public void SetSound(bool enabled){Session.sound=enabled;AudioListener.pause=false;AudioListener.volume=enabled?1:0;MayhemVoice.RefreshOutput();}
        /// <summary>The local player's team while a team-based PvP match is running, else -1 (whole-room voice).</summary>
        public int VoiceTeam
        {
            get
            {
                if(AtMainMenu)return -1;var f=LocalFighter;if(f==null)return -1;
                bool teamMode=Match!=null?Match.TeamMode:remote?.match!=null&&remote.match.mode==(int)MayhemRoomMode.PlayerVersusPlayer&&MayhemRules.TeamPlay((MayhemMission)remote.match.mission,true,remote.match.teamDeathmatch);
                return teamMode?f.team:-1;
            }
        }
        public void ReturnToMenu()
        {
            ResetSeries();StopLobbyPractice();explosives?.Clear();returnMenuRequested=true;++prepareVersion;Match?.Dispose();Match=null;raiders.Clear();missionWorld.Clear();remote=pendingFrame=null;networkClient=false;lastSpawn=-1;
            phase=Phase.Menu;replayUntil=0;readySince=preparingSince=-1;menuClosedFor="";player.MovementEnabled=player.ShootingEnabled=false;player.SetPaddleMode(false);ResetFlagAlerts();
            // The host keeps the room: everyone goes back to the room lobby together (clients follow the Menu frame).
            // A client leaving mid-round, or solo play, closes the connection as before.
            bool party=multiplayer.IsHost;
            if(party){networkClient=false;multiplayer.ReturnRoomToLobby();}else multiplayer.Leave(false);multiplayer.SetResultsPointer(false);
            if(Application.isPlaying&&!InLobbyScene&&Application.CanStreamedLevelBeLoaded(LobbyScenePath)){StartCoroutine(OpenLobbyScene());return;}multiplayer.ShowMenu();
        }
        bool sessionSolo;
        bool PlanSession(bool solo)=>PlanRound(solo,false);
        bool PlanRound(bool solo,bool advance)
        {
            NormalizeSessionRules();var candidates=new List<(MayhemMission,int)>();
            foreach(int course in Session.courseOrder){var selected=Session.CourseTheme(course);foreach(var mission in CourseRule(course).missions){if(selected!=MayhemMission.Random&&selected!=mission)continue;if(selected==MayhemMission.Random&&MayhemCourseRules.FixedMode(mission,out var locked)&&locked!=Session.CourseMode(course))continue;if(solo&&CourseMissionMode(course,mission)!=MayhemRoomMode.Cooperative&&!MayhemRules.IsRace(mission))continue;candidates.Add((mission,course));}}
            if(candidates.Count==0){MenuError=solo?"Select a map with a co-op theme and play mode.":"Add a map to the rotation.";return false;}
            var availableCourses=new List<int>();foreach(var item in candidates)if(!availableCourses.Contains(item.Item2))availableCourses.Add(item.Item2);
            int courseChoice=MayhemCourseRotation.Next(availableCourses,advance?level:Mathf.Max(1,SelectedCourse),advance);
            candidates=candidates.FindAll(c=>c.Item2==courseChoice);
            var themes=new List<MayhemMission>();foreach(var item in candidates)if(!themes.Contains(item.Item1))themes.Add(item.Item1);
            var previous=(MayhemMission)PlayerPrefs.GetInt("Alien.LastMission."+(stages?.SceneForLevel(courseChoice)??ActiveScenePath),-1);if(themes.Count>1)themes.Remove(previous);
            var random=new System.Random(Guid.NewGuid().GetHashCode());var chosen=themes[random.Next(themes.Count)];var choice=(chosen,courseChoice);
            SelectedMission=chosen;SelectedMode=CourseMissionMode(courseChoice,chosen);plannedCourse=choice.Item2;MenuError="";returnMenuRequested=false;return true;
        }
        // Round wins this game (since START). Key: a team, a player, the bots, or (co-op) the squad / the enemy.
        readonly Dictionary<string,int> seriesWins=new Dictionary<string,int>();readonly Dictionary<string,string> seriesNames=new Dictionary<string,string>();int seriesRun=-1;
        void ResetSeries(){seriesWins.Clear();seriesNames.Clear();seriesRun=-1;}
        /// <summary>Called once when a round ends (authority): adds the round's win and puts the standing in the result text.</summary>
        void CountSeriesRound()
        {
            if(Match==null||seriesRun==runId||!(Match.Complete||Match.Failed))return;seriesRun=runId;
            string key,name;int w=Match.Winner;
            if(!Match.Pvp&&!MayhemRules.IsRace(Match.Mission)){if(Match.Complete){key="squad";name="Your squad";}else{key="enemy";name="The enemy";}}
            else if(Match.TeamMode){if(w<0||w>1)return;key="team"+w;name=w==0?"Blue team":"Red team";}
            else if(w==-2){key="bots";name="The bots";}
            else if(w>=0){key="p"+w;name=PlayerName((ulong)w);}
            else return;
            seriesWins[key]=(seriesWins.TryGetValue(key,out int n)?n:0)+1;seriesNames[key]=name;
            var standing=new System.Text.StringBuilder("\nFirst to ").Append(Session.RoundsToWin).Append(": ");
            bool first=true;foreach(var e in seriesWins.OrderByDescending(e=>e.Value)){if(!first)standing.Append(",  ");first=false;standing.Append(seriesNames[e.Key]).Append(' ').Append(e.Value);}
            Match.SeriesNote=standing.ToString();resultMessage+=Match.SeriesNote;
        }
        bool SeriesOver(out string champion){champion="";foreach(var e in seriesWins)if(e.Value>=Session.RoundsToWin){champion=seriesNames[e.Key];return true;}return false;}
        void TickResultFlow(float now)
        {
            if(!ResultsActive)return;
            if(Match?.SwapPending??remote?.match?.swapPending??false)
            {if(IsAuthority&&now>=phaseUntil)ChooseResult(0);return;}
            if(replayUntil<=0)replayUntil=now+MayhemSessionSettings.ReplaySeconds;
            if(IsAuthority&&now>=replayUntil)
            {
                if(Match!=null&&(Match.Complete||Match.Failed))
                {
                    // Someone reached the round wins set for this game: everyone back to the lobby together.
                    if(SeriesOver(out var champion)){ReturnToMenu();multiplayer.ShowStatus(champion+" won the game, first to "+Session.RoundsToWin+".");return;}
                    multiplayer.ArcadeNextRound();if(PlanRound(sessionSolo,true))StartRun(true);else ReturnToMenu();
                }
                else ReturnToMenu();
            }
        }
        /// <summary>Way out of any hole or gap: back to your spawn (in a race: your car back onto the track where you are).
        /// From the pause menu (UNSTUCK), and automatically when the player keeps trying to walk out and can't.</summary>
        public void Unstuck()
        {
            var f=LocalFighter;
            if(RaceActive&&raceDriver!=null&&f!=null){var t=RaceTrack;raceDriver.Place(t.Point(f.racePoint),t.Yaw(f.racePoint));return;}
            if(!AtMainMenu&&f!=null&&f.spawn!=Vector3.zero){player.Teleport(f.spawn,f.spawnYaw);return;}
            if(AtMainMenu&&InLobbyScene){var board=FindAnyObjectByType<MayhemLobbyBillboard>();if(board!=null&&board.playerSpawn!=null)player.Teleport(board.playerSpawn.position,board.playerSpawn.eulerAngles.y);FaceLobbyBoard();}
        }
        public void EnterRoomLobby(bool client)
        {
            readySince=preparingSince=-1;menuClosedFor="";
            if(Match!=null||phase!=Phase.Menu){++prepareVersion;Match?.Dispose();Match=null;raiders.Clear();missionWorld.Clear();remote=pendingFrame=null;multiplayer.ClearMatchState();explosives?.Clear();}
            networkClient=client;returnMenuRequested=false;phase=Phase.Menu;player.MovementEnabled=player.ShootingEnabled=false;
            if(!multiplayer.MenuOpen)multiplayer.ShowMenu();
        }
        int plannedCourse=1;
        public void SubmitPaddles(ulong id,Vector3 left,Vector3 leftForward,Vector3 right,Vector3 rightForward,bool leftVisible,bool press=false)
            =>SubmitPaddles(id,left,Quaternion.LookRotation(leftForward),right,Quaternion.LookRotation(rightForward),leftVisible,press);
        public void SubmitPaddles(ulong id,Vector3 left,Quaternion leftRotation,Vector3 right,Quaternion rightRotation,bool leftVisible,bool press=false)
        {
            if(!IsAuthority||!IsFighting||Match==null)return;
            if(leftVisible)Match.Paddle(id,0,left,leftRotation,Time.unscaledTime);
            Match.Paddle(id,1,right,rightRotation,Time.unscaledTime,press);
        }
        string LocalSpecialHud()
        {
            if(MayhemRules.IsRace(Match.Mission))return RaceStatusLine();
            if(Match.Mission==MayhemMission.Football)return "BLUE "+Match.Goals[0]+" : "+Match.Goals[1]+" RED / FIRST TO 3";
            if(Match.Mission!=MayhemMission.Zombies)return "";
            int team=LocalFighter?.team??0,health=100;
            foreach(var prop in Match.Props)if(prop.kind==(int)MayhemPropKind.DefenceBuilding&&(!Match.Pvp||prop.team==team))health=prop.health;
            return "WAVE "+Match.Wave+" / 5   "+Match.WaveResolved+" / "+Match.WaveSize+"   BUILDING "+health+"%";
        }
        string SpecialHud(MayhemMatchFrame frame)
        {
            if(frame==null)return "";
            if(MayhemRules.IsRace((MayhemMission)frame.mission))return RaceStatusLine();
            if((MayhemMission)frame.mission==MayhemMission.Football)return "BLUE "+(frame.goals?.Length==2?frame.goals[0]:0)+" : "+(frame.goals?.Length==2?frame.goals[1]:0)+" RED / FIRST TO 3";
            if((MayhemMission)frame.mission==MayhemMission.Zombies)
            {
                int team=LocalFighter?.team??0,health=100;
                foreach(var prop in frame.props)if(prop.kind==(int)MayhemPropKind.DefenceBuilding&&(frame.mode==0||prop.team==team))health=prop.health;
                return "WAVE "+frame.wave+" / 5   "+frame.waveResolved+" / "+frame.waveSize+"   BUILDING "+health+"%";
            }
            return "";
        }
    }
}
