using System;
using System.Collections.Generic;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.UI;
namespace WormsVR
{
    public sealed partial class WormMultiplayer
    {
        readonly Dictionary<ulong,string> playerNames=new Dictionary<ulong,string>();
        readonly List<WormRoomPreview> foundRooms=new List<WormRoomPreview>();readonly List<Text> roomRows=new List<Text>();
        Transform pageParent;GameObject hostPage,joinPage,browsePage,knownCodePage;Text stageDetails,playerDetails,themeDetails,resumeButtonText;ulong lobbyMenuScene=ulong.MaxValue;
        Text tabHost,tabJoin,detailsText,browserStatus,joinKnownCodeText,publicText;bool joinTab,knownCode,searching,publicRoom=true,directoryBusy;int selectedRoom=-1,roomPage;float nextSearch,nextDirectoryUpdate,nextBrowserText;
        string LocalDisplayName {get{string name=UnityServices.State==ServicesInitializationState.Initialized?AuthenticationService.Instance.PlayerName:null;return WormRoomDirectory.Clean(string.IsNullOrEmpty(name)?"Player "+(LocalId+1):name,24);}}
        WormLobbyFrame CaptureLobby()
        {
            var frame=room.Capture(ConnectedIds);frame.listed=publicRoom;frame.difficulty=(int)game.Session.difficulty;frame.course=game.SelectedCourse;frame.themes=(bool[])game.Session.enabled.Clone();frame.modes=new int[WormSessionSettings.ThemeCount];for(int i=0;i<frame.modes.Length;i++)frame.modes[i]=(int)game.Session.modes[i];frame.names=new string[frame.joined.Length];for(int i=0;i<frame.joined.Length;i++){var id=frame.joined[i];frame.names[i]=id==LocalId?LocalDisplayName:playerNames.TryGetValue(id,out var name)&&!string.IsNullOrEmpty(name)?name:"Player "+(id+1);}return frame;
        }
        WormRoomPreview CurrentRoomPreview(string code)
        {
            var state=CaptureLobby();var names=new System.Text.StringBuilder();for(int i=0;i<state.joined.Length;i++){if(i>0)names.Append("\n");names.Append(state.names[i]);if(state.joined[i]==0)names.Append(" [Host]");}
            return new WormRoomPreview{code=code,host=LocalDisplayName,free=Mathf.Max(0,8-state.joined.Length),stages=game.RoomStageSummary(),themes=game.RoomThemeSummary(),players=names.ToString(),current=game.StageName,difficulty=game.Session.difficulty.ToString(),playing=!game.AtMainMenu};
        }
        async void TickRoomDirectory()
        {
            if(!IsHost||string.IsNullOrEmpty(lobbyId)||directoryBusy||Time.unscaledTime<nextDirectoryUpdate)return;
            nextDirectoryUpdate=Time.unscaledTime+5;directoryBusy=true;string id=lobbyId;
            try{await WormRoomDirectory.Update(id,WormRoomDirectory.Metadata(CurrentRoomPreview(roomCode),publicRoom));}catch(Exception e){Debug.LogWarning("Room listing update: "+e.Message);}finally{directoryBusy=false;}
        }
        public void ShowJoinTab(){if(Connected)return;joinTab=true;knownCode=false;UpdateBrowserPage(true);SearchRooms();}
        async void SearchRooms()
        {
            if(searching||busy||joining||Connected||Time.unscaledTime<nextSearch)return;searching=true;nextSearch=Time.unscaledTime+3;int version=operation;status="Looking for open games...";browserStatus.text=status;
            try{await SignIn();var rooms=await WormRoomDirectory.Browse();if(version!=operation||Connected)return;foundRooms.Clear();foundRooms.AddRange(rooms);selectedRoom=-1;roomPage=0;status=rooms.Count==0?"No open games found. Refresh or join by code.":rooms.Count+" open games - select one to see details.";}
            catch(Exception e){if(version==operation)status="Search failed: "+e.Message;}
            finally{searching=false;UpdateBrowserPage(true);}
        }
        public void SelectOpenRoom(int index){if(index<0||index>=foundRooms.Count)return;selectedRoom=index;UpdateBrowserPage(true);}
        void ApplyLobbySettings(WormLobbyFrame frame)
        {
            publicRoom=frame.listed;game.Session.difficulty=(WormDifficulty)Mathf.Clamp(frame.difficulty,0,2);game.SelectedCourse=Mathf.Clamp(frame.course,0,game.CourseCount);
            if(frame.themes!=null&&frame.themes.Length==WormSessionSettings.ThemeCount)Array.Copy(frame.themes,game.Session.enabled,frame.themes.Length);
            if(frame.modes!=null&&frame.modes.Length==WormSessionSettings.ThemeCount)for(int i=0;i<frame.modes.Length;i++)game.Session.modes[i]=(WormRoomMode)Mathf.Clamp(frame.modes[i],0,1);
        }
        void JoinSelectedRoom(){if(selectedRoom<0||selectedRoom>=foundRooms.Count){status="Select a game first.";return;}enteredCode=foundRooms[selectedRoom].code;Join();}
        void UpdateBrowserPage(bool force=false)
        {
            if(hostPage==null)return;var solo=hostPage.transform.Find("START SOLO");if(solo!=null)solo.gameObject.SetActive(!Connected);if(resumeButtonText!=null)resumeButtonText.transform.parent.gameObject.SetActive(!game.AtMainMenu);tabHost.color=joinTab?Color.white:Color.cyan;tabJoin.color=joinTab?Color.cyan:Color.white;hostPage.SetActive(Connected||!joinTab);joinPage.SetActive(!Connected&&joinTab);tabHost.transform.parent.gameObject.SetActive(!Connected);tabJoin.transform.parent.gameObject.SetActive(!Connected);
            if(!force&&Time.unscaledTime<nextBrowserText)return;nextBrowserText=Time.unscaledTime+.1f;
            publicText.text=publicRoom?"[X] SHOW IN OPEN GAMES":"[ ] CODE ONLY";
            if(!joinTab||Connected)return;browsePage.SetActive(!knownCode);knownCodePage.SetActive(knownCode);joinKnownCodeText.text="ROOM CODE: "+enteredCode;browserStatus.text=status;
            for(int i=0;i<roomRows.Count;i++){int index=roomPage*roomRows.Count+i;var row=roomRows[i];row.transform.parent.gameObject.SetActive(index<foundRooms.Count);if(index<foundRooms.Count){var entry=foundRooms[index];row.text=entry.host+"  /  "+entry.free+" FREE\n"+(entry.playing?entry.current:"In lobby");row.color=index==selectedRoom?new Color(.3f,1,.6f):Color.white;}}
            bool selected=selectedRoom>=0&&selectedRoom<foundRooms.Count;var room=selected?foundRooms[selectedRoom]:null;
            detailsText.text=selected?room.host+" / "+room.free+" FREE / "+room.difficulty+"\n"+(room.playing?"Playing: "+room.current:"Waiting in lobby"):"SELECT A GAME TO SEE ITS DETAILS";
            stageDetails.text=selected?"STAGES\n"+room.stages:"";playerDetails.text=selected?"PLAYERS\n"+room.players:"";themeDetails.text=selected?"THEMES: "+room.themes.Replace("\n",", "):"";
        }
        Transform Page(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return go.transform;}
        void AdaptWideMenu()
        {
            foreach(var rect in menu.GetComponentsInChildren<RectTransform>(true)){
                if(rect==menu.transform)continue;rect.anchoredPosition=new Vector2(rect.anchoredPosition.x*1.9f,rect.anchoredPosition.y*.65f);rect.sizeDelta=new Vector2(rect.sizeDelta.x*1.9f,rect.sizeDelta.y*.65f);
                var text=rect.GetComponent<Text>();if(text!=null)text.fontSize=Mathf.RoundToInt(text.fontSize*.85f);var collider=rect.GetComponent<BoxCollider>();if(collider!=null)collider.size=new Vector3(rect.sizeDelta.x,rect.sizeDelta.y,8);
            }
            menu.GetComponent<RectTransform>().sizeDelta=new Vector2(2320,650);
        }
        void CreateBrowserMenu()
        {
            joinPage=Page("Join page",menu.transform).gameObject;pageParent=joinPage.transform;
            Button("FIND OPEN GAMES",new Vector2(-300,270),new Vector2(530,50),()=>{knownCode=false;SearchRooms();UpdateBrowserPage(true);});
            Button("JOIN BY CODE",new Vector2(300,270),new Vector2(530,50),()=>{knownCode=true;UpdateBrowserPage(true);});
            browsePage=Page("Open games",joinPage.transform).gameObject;pageParent=browsePage.transform;
            for(int i=0;i<5;i++){int row=i;roomRows.Add(Button("",new Vector2(-300,195-i*75),new Vector2(530,65),()=>SelectOpenRoom(roomPage*5+row)));roomRows[i].fontSize=19;}
            detailsText=Label(menu.transform,"Selected game details","",new Vector2(300,190),new Vector2(540,90),19);
            stageDetails=Label(menu.transform,"Selected game stages","",new Vector2(155,15),new Vector2(250,250),18);playerDetails=Label(menu.transform,"Selected game players","",new Vector2(445,15),new Vector2(250,250),18);themeDetails=Label(menu.transform,"Selected game themes","",new Vector2(300,-160),new Vector2(540,95),18);
            foreach(var text in new[]{detailsText,stageDetails,playerDetails,themeDetails}){text.alignment=TextAnchor.UpperLeft;text.supportRichText=false;}
            Button("PREVIOUS",new Vector2(-435,-215),new Vector2(240,45),()=>{roomPage=Mathf.Max(0,roomPage-1);UpdateBrowserPage(true);});Button("NEXT",new Vector2(-165,-215),new Vector2(240,45),()=>{roomPage=Mathf.Min(Mathf.Max(0,(foundRooms.Count-1)/5),roomPage+1);UpdateBrowserPage(true);});
            Button("REFRESH",new Vector2(-300,-280),new Vector2(530,55),SearchRooms);Button("JOIN SELECTED GAME",new Vector2(300,-280),new Vector2(530,55),JoinSelectedRoom);
            browserStatus=Label(menu.transform,"Game search status","Select Find open games.",new Vector2(0,-360),new Vector2(1140,65),19);
            knownCodePage=Page("Known game code",joinPage.transform).gameObject;pageParent=knownCodePage.transform;
            joinKnownCodeText=Label(menu.transform,"Known room code","ROOM CODE:",new Vector2(0,190),new Vector2(1100,60),30);
            const string keys="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";for(int i=0;i<keys.Length;i++){char key=keys[i];Button(key.ToString(),new Vector2(-240+i%9*60,100-i/9*58),new Vector2(52,48),()=>{if(enteredCode.Length<12)enteredCode+=key;nextBrowserText=0;});}
            Button("DELETE",new Vector2(-240,-220),new Vector2(400,55),()=>{if(enteredCode.Length>0)enteredCode=enteredCode.Substring(0,enteredCode.Length-1);nextBrowserText=0;});Button("JOIN GAME",new Vector2(240,-220),new Vector2(400,55),Join);pageParent=null;
        }
    }
}
