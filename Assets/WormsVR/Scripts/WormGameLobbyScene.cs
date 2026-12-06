using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace WormsVR
{
    public sealed partial class WormGame
    {
        public const string LobbyScenePath="Assets/Scenes/Stage_00_lobby.unity";
        public bool InLobbyScene=>SceneManager.GetActiveScene().name.Equals("Stage_00_lobby",System.StringComparison.OrdinalIgnoreCase);
        IEnumerator OpenLobbyScene()
        {
            stageLoading=true;loadingPath=LobbyScenePath;multiplayer.CloseForMatch();
            yield return SceneManager.LoadSceneAsync(LobbyScenePath,LoadSceneMode.Single);
            ConfigureStageEnvironment();stageLoading=false;loadingPath="";phase=Phase.Menu;multiplayer.ShowMenu();
        }
        bool CourseHasTheme(string path,WormMission mission)=>WormSessionSettings.CourseAllows(path,mission)&&((mission!=WormMission.Football&&mission!=WormMission.Zombies)||WormSessionSettings.NamedTheme(path)==mission||(path==ActiveScenePath&&stage!=null&&System.Array.IndexOf(stage.availableMissions,mission)>=0));
        public string RoomStageSummary()
        {
            var text=new System.Text.StringBuilder();if(stages==null)return StageName;
            foreach(var path in stages.scenes){bool compatible=false;for(int theme=0;theme<WormSessionSettings.ThemeCount;theme++)if(Session.enabled[theme]&&CourseHasTheme(path,(WormMission)theme)){compatible=true;break;}if(!compatible)continue;if(text.Length>0)text.Append("\n");text.Append(System.IO.Path.GetFileNameWithoutExtension(path).Replace("Stage_","Stage "));}
            return text.ToString();
        }
        public string RoomThemeSummary()
        {
            var text=new System.Text.StringBuilder();for(int i=0;i<WormSessionSettings.ThemeCount;i++)if(Session.enabled[i]){if(text.Length>0)text.Append("\n");text.Append(WormRules.MissionName((WormMission)i,false)).Append(Session.modes[i]==WormRoomMode.Cooperative?" (Co-op)":" (PvP)");}return text.ToString();
        }
    }
}
