using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace MayhemVR
{
    public sealed partial class MayhemGame
    {
        public const string LobbyScenePath="Assets/Scenes/Stage_00_lobby.unity";
        public bool InLobbyScene=>SceneManager.GetActiveScene().name.Equals("Stage_00_lobby",System.StringComparison.OrdinalIgnoreCase);
        IEnumerator OpenLobbyScene()
        {
            stageLoading=true;loadingPath=LobbyScenePath;multiplayer.CloseForMatch();
            yield return SceneManager.LoadSceneAsync(LobbyScenePath,LoadSceneMode.Single);
            ConfigureStageEnvironment();stageLoading=false;loadingPath="";phase=Phase.Menu;multiplayer.ShowMenu();
        }
        bool CourseHasTheme(string path,MayhemMission mission)=>(stages!=null?stages.RuleFor(path):MayhemCourseRules.DefaultFor(path)).Allows(mission);
        public string CourseTitle(int index)=>CourseRule(index).displayName;
        public string RoomStageSummary()
        {
            var text=new System.Text.StringBuilder();if(stages==null)return StageName;Session.EnsureCourses(CourseCount);foreach(int course in Session.courseOrder){if(text.Length>0)text.Append("\n");text.Append(CourseTitle(course));}return text.ToString();
        }
        public string RoomThemeSummary()
        {
            var text=new System.Text.StringBuilder();Session.EnsureCourses(CourseCount);foreach(int course in Session.courseOrder){if(text.Length>0)text.Append("\n");var theme=Session.CourseTheme(course);text.Append(CourseTitle(course)).Append(": ").Append(theme==MayhemMission.Random?"Random theme":MayhemRules.MissionName(theme,false)).Append(Session.CourseMode(course)==MayhemRoomMode.Cooperative?" (Co-op)":" (PvP)");}return text.ToString();
        }
    }
}
