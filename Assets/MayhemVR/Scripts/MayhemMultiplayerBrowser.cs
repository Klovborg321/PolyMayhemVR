using System;
using System.Collections.Generic;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.UI;
namespace MayhemVR
{
    public sealed partial class MayhemMultiplayer
    {
        readonly Dictionary<ulong,string> playerNames=new Dictionary<ulong,string>();
        readonly List<MayhemRoomPreview> foundRooms=new List<MayhemRoomPreview>();readonly List<Text> roomRows=new List<Text>();
        Transform pageParent;ulong lobbyMenuScene=ulong.MaxValue;
        Text detailsText,browserStatus,publicText;bool searching,publicRoom=true,directoryBusy;int selectedRoom=-1,roomPage;float nextSearch,nextDirectoryUpdate;
        string LocalDisplayName {get{if(!string.IsNullOrEmpty(SavedName))return SavedName;string name=UnityServices.State==ServicesInitializationState.Initialized?AuthenticationService.Instance.PlayerName:null;return MayhemRoomDirectory.Clean(string.IsNullOrEmpty(name)?"Player "+(LocalId+1):name,24);}}
        MayhemLobbyFrame CaptureLobby()
        {
            var frame=room.Capture(ConnectedIds);frame.listed=publicRoom;frame.difficulty=(int)game.Session.difficulty;frame.course=game.SelectedCourse;frame.laps=game.Session.raceLaps;frame.wins=game.Session.RoundsToWin;frame.themes=(bool[])game.Session.enabled.Clone();frame.courses=(bool[])game.Session.courses.Clone();frame.modes=new int[MayhemSessionSettings.ThemeCount];for(int i=0;i<frame.modes.Length;i++)frame.modes[i]=(int)game.Session.modes[i];frame.courseThemes=(int[])game.Session.courseThemes.Clone();frame.courseModes=(int[])game.Session.courseModes.Clone();frame.courseOrder=(int[])game.Session.courseOrder.Clone();frame.arcade=PickedGame?.id;frame.variant=arcadeVariant;frame.map=arcadeMap;frame.seats=(ulong[])seats.Clone();if(PickedGame!=null)frame.expected=SpotCount;frame.names=new string[frame.joined.Length];for(int i=0;i<frame.joined.Length;i++){var id=frame.joined[i];frame.names[i]=id==LocalId?LocalDisplayName:playerNames.TryGetValue(id,out var name)&&!string.IsNullOrEmpty(name)?name:"Player "+(id+1);}return frame;
        }
        MayhemRoomPreview CurrentRoomPreview(string code)
        {
            var state=CaptureLobby();var names=new System.Text.StringBuilder();for(int i=0;i<state.joined.Length;i++){if(i>0)names.Append("\n");names.Append(state.names[i]);if(state.joined[i]==0)names.Append(" [Host]");}
            return new MayhemRoomPreview{code=code,host=LocalDisplayName,free=Mathf.Max(0,SpotCount-state.joined.Length),arcade=PickedGame?.id??"",stages=PickedGame!=null?MapLabel():game.RoomStageSummary(),themes=PickedGame!=null?PickedGame.title+" / "+PickedVariant.label:game.RoomThemeSummary(),players=names.ToString(),current=game.StageName,difficulty=game.Session.difficulty.ToString(),playing=!game.AtMainMenu};
        }
        async void TickRoomDirectory()
        {
            if(!IsHost||string.IsNullOrEmpty(lobbyId)||directoryBusy||Time.unscaledTime<nextDirectoryUpdate)return;
            nextDirectoryUpdate=Time.unscaledTime+5;directoryBusy=true;string id=lobbyId;
            try{await MayhemRoomDirectory.Update(id,MayhemRoomDirectory.Metadata(CurrentRoomPreview(roomCode),publicRoom));}catch(Exception e){Debug.LogWarning("Room listing update: "+e.Message);}finally{directoryBusy=false;}
        }
        public void ShowJoinTab(){if(Connected)return;SelectMenuTab(JoinTab);SearchRooms();}
        async void SearchRooms()
        {
            if(searching||busy||joining||Connected||Time.unscaledTime<nextSearch)return;searching=true;nextSearch=Time.unscaledTime+3;int version=operation;status="Looking for open games...";browserStatus.text=status;bool autoHost=false;
            try
            {
                await SignIn();var rooms=await MayhemRoomDirectory.Browse();if(version!=operation||Connected)return;
                // Choosing PLAY ONLINE for a game shows everyone already playing it. If nobody has a room, the player
                // becomes the host instead of having to press a separate HOST A NEW LOBBY button.
                if(!string.IsNullOrEmpty(joinFilter))rooms.RemoveAll(r=>r.arcade!=joinFilter);
                foundRooms.Clear();foundRooms.AddRange(rooms);selectedRoom=rooms.Count>0?0:-1;roomPage=0;
                if(rooms.Count==0&&!string.IsNullOrEmpty(joinFilter)){autoHost=true;status="No room yet - creating one for "+PickedGame.title+"...";}
                else status=rooms.Count==0?"No rooms yet. Pick a game on PLAY to host one.":rooms.Count+" rooms open - tap one, then JOIN.";
            }
            catch(Exception e){if(version==operation)status="Search failed: "+e.Message;}
            finally{searching=false;UpdateBrowserPage(true);}
            if(autoHost&&version==operation&&!Connected&&activeMenuTab==JoinTab)OpenArcadeLobby();
        }
        public void SelectOpenRoom(int index){if(index<0||index>=foundRooms.Count)return;selectedRoom=index;UpdateBrowserPage(true);}
        void ApplyLobbySettings(MayhemLobbyFrame frame)
        {
            if(frame.courses!=null&&frame.courses.Length==game.CourseCount)game.Session.courses=(bool[])frame.courses.Clone();
            game.Session.EnsureCourses(game.CourseCount);if(frame.courseThemes!=null&&frame.courseThemes.Length==game.CourseCount)game.Session.courseThemes=(int[])frame.courseThemes.Clone();if(frame.courseModes!=null&&frame.courseModes.Length==game.CourseCount)game.Session.courseModes=(int[])frame.courseModes.Clone();if(frame.courseOrder!=null&&frame.courseOrder.Length<=game.CourseCount)game.Session.courseOrder=(int[])frame.courseOrder.Clone();game.NormalizeSessionRules();
            if(string.IsNullOrEmpty(frame.arcade)||MayhemArcade.IndexOf(frame.arcade)<0){arcadePick=-1;arcadeDetail=false;}else{int pick=MayhemArcade.IndexOf(frame.arcade);{arcadePick=pick;arcadeVariant=Mathf.Clamp(frame.variant,0,MayhemArcade.Games[pick].variants.Length-1);arcadeMap=Mathf.Max(0,frame.map);game.TeamDeathmatch=PickedVariant.teamDeathmatch;}}
            publicRoom=frame.listed;game.Session.difficulty=(MayhemDifficulty)Mathf.Clamp(frame.difficulty,0,2);game.Session.raceLaps=Mathf.Max(0,frame.laps);game.Session.roundsToWin=frame.wins>0?frame.wins:3;game.SelectedCourse=Mathf.Clamp(frame.course,0,game.CourseCount);
            if(frame.themes!=null&&frame.themes.Length==MayhemSessionSettings.ThemeCount)Array.Copy(frame.themes,game.Session.enabled,frame.themes.Length);
            if(frame.modes!=null&&frame.modes.Length==MayhemSessionSettings.ThemeCount)for(int i=0;i<frame.modes.Length;i++)game.Session.modes[i]=(MayhemRoomMode)Mathf.Clamp(frame.modes[i],0,1);
        }
        void JoinSelectedRoom(){if(selectedRoom<0||selectedRoom>=foundRooms.Count){status="Select a game first.";return;}enteredCode=foundRooms[selectedRoom].code;Join();}
        void UpdateBrowserPage(bool force=false){RefreshTabbedLabels(force);}
        Transform Page(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return go.transform;}
    }
}
