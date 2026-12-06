using System;
using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    public sealed partial class WormGame
    {
        public readonly WormSessionSettings Session=new WormSessionSettings();
        public bool AtMainMenu=>phase==Phase.Menu;
        public bool IsFootball=>Match!=null?Match.Mission==WormMission.Football:remote?.match!=null&&(WormMission)remote.match.mission==WormMission.Football;
        public string MenuError {get;private set;}="";
        bool returnMenuRequested;
        float replayUntil;
        public void SetSound(bool enabled){Session.sound=enabled;AudioListener.pause=false;AudioListener.volume=enabled?1:0;WormVoice.RefreshOutput();}
        /// <summary>The local player's team while a team-based PvP match is running, else -1 (whole-room voice).</summary>
        public int VoiceTeam
        {
            get
            {
                if(AtMainMenu)return -1;var f=LocalFighter;if(f==null)return -1;
                bool teamMode=Match!=null?Match.TeamMode:remote?.match!=null&&remote.match.mode==(int)WormRoomMode.PlayerVersusPlayer&&(remote.match.mission!=(int)WormMission.Invasion||remote.match.teamDeathmatch);
                return teamMode?f.team:-1;
            }
        }
        public void ReturnToMenu()
        {
            returnMenuRequested=true;++prepareVersion;Match?.Dispose();Match=null;raiders.Clear();missionWorld.Clear();remote=pendingFrame=null;networkClient=false;lastSpawn=-1;
            phase=Phase.Menu;replayUntil=0;player.MovementEnabled=player.ShootingEnabled=false;player.SetPaddleMode(false);ResetFlagAlerts();
            multiplayer.Leave(false);multiplayer.SetResultsPointer(false);
            if(Application.isPlaying&&!InLobbyScene&&Application.CanStreamedLevelBeLoaded(LobbyScenePath)){StartCoroutine(OpenLobbyScene());return;}multiplayer.ShowMenu();
        }
        bool sessionSolo;
        bool PlanSession(bool solo)=>PlanRound(solo,false);
        bool PlanRound(bool solo,bool advance)
        {
            var candidates=new List<(WormMission,int)>();
            for(int theme=0;theme<WormSessionSettings.ThemeCount;theme++)
            {
                var mission=(WormMission)theme;if(!Session.Allows(mission)||solo&&Session.modes[theme]!=WormRoomMode.Cooperative)continue;
                for(int course=1;course<=CourseCount;course++)
                {
                    var path=stages?.SceneForLevel(course)??ActiveScenePath;
                    if(!CourseHasTheme(path,mission))continue;
                    candidates.Add((mission,course));
                }
            }
            if(candidates.Count==0){MenuError=solo?"No compatible co-op theme/course selected. Enable a co-op theme.":"No compatible theme/course selected. Enable a theme.";return false;}
            var availableCourses=new List<int>();foreach(var item in candidates)if(!availableCourses.Contains(item.Item2))availableCourses.Add(item.Item2);
            int courseChoice=WormCourseRotation.Next(availableCourses,advance?level:Mathf.Max(1,SelectedCourse),advance);
            candidates=candidates.FindAll(c=>c.Item2==courseChoice);
            var themes=new List<WormMission>();foreach(var item in candidates)if(!themes.Contains(item.Item1))themes.Add(item.Item1);
            var previous=(WormMission)PlayerPrefs.GetInt("Alien.LastMission."+(stages?.SceneForLevel(courseChoice)??ActiveScenePath),-1);if(themes.Count>1)themes.Remove(previous);
            var random=new System.Random(Guid.NewGuid().GetHashCode());var chosen=themes[random.Next(themes.Count)];var choice=(chosen,courseChoice);
            SelectedMission=chosen;SelectedMode=Session.modes[(int)chosen];plannedCourse=choice.Item2;MenuError="";returnMenuRequested=false;return true;
        }
        void TickResultFlow(float now)
        {
            if(!ResultsActive)return;
            if(Match?.SwapPending??remote?.match?.swapPending??false)
            {if(IsAuthority&&now>=phaseUntil)ChooseResult(0);return;}
            if(replayUntil<=0)replayUntil=now+WormSessionSettings.ReplaySeconds;
            if(IsAuthority&&now>=replayUntil)
            {
                if(Match!=null&&(Match.Complete||Match.Failed)&&PlanRound(sessionSolo,true))StartRun(true);
                else ReturnToMenu();
            }
        }
        public void EnterRoomLobby(bool client)
        {
            if(Match!=null||phase!=Phase.Menu){++prepareVersion;Match?.Dispose();Match=null;raiders.Clear();missionWorld.Clear();remote=pendingFrame=null;}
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
            if(Match.Mission==WormMission.Football)return "BLUE "+Match.Goals[0]+" : "+Match.Goals[1]+" RED / FIRST TO 3";
            if(Match.Mission!=WormMission.Zombies)return "";
            int team=LocalFighter?.team??0,health=100;
            foreach(var prop in Match.Props)if(prop.kind==(int)WormPropKind.DefenceBuilding&&(!Match.Pvp||prop.team==team))health=prop.health;
            return "WAVE "+Match.Wave+" / 5   "+Match.WaveResolved+" / "+Match.WaveSize+"   BUILDING "+health+"%";
        }
        string SpecialHud(WormMatchFrame frame)
        {
            if(frame==null)return "";
            if((WormMission)frame.mission==WormMission.Football)return "BLUE "+(frame.goals?.Length==2?frame.goals[0]:0)+" : "+(frame.goals?.Length==2?frame.goals[1]:0)+" RED / FIRST TO 3";
            if((WormMission)frame.mission==WormMission.Zombies)
            {
                int team=LocalFighter?.team??0,health=100;
                foreach(var prop in frame.props)if(prop.kind==(int)WormPropKind.DefenceBuilding&&(frame.mode==0||prop.team==team))health=prop.health;
                return "WAVE "+frame.wave+" / 5   "+frame.waveResolved+" / "+frame.waveSize+"   BUILDING "+health+"%";
            }
            return "";
        }
    }
}
