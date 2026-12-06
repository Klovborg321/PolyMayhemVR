using System;
using UnityEngine;
using UnityEngine.UI;
namespace WormsVR
{
    public sealed partial class WormMultiplayer
    {
        readonly WormRoomState room=new WormRoomState();WormLobbyFrame remoteLobby;
        Text readyButtonText,hostButtonText,expectedText,rosterText,roomHint,joinButtonText;
        readonly System.Collections.Generic.List<GameObject> roomKeypad=new System.Collections.Generic.List<GameObject>();
        string reportedScene="";int reportedRun=-1;
        public bool MenuOpen=>menuOpen;
        public void CloseForMatch(){SetMenu(false,true);}
        // The expected party size only gates the first START MATCH (StartRoom/CanStart). Later rounds wait for whoever
        // is still connected, so a player leaving mid-session can no longer freeze replay, next course or round 2.
        public bool AllPlayersInStage(string scene,int run)=>!Connected||!IsHost||room.AllLoaded(ConnectedIds,scene,run);
        public void ReportStageReady(string scene,int run)
        {
            if(!Connected)return;
            if(IsHost){room.Loaded(LocalId,scene,run);return;}
            if(reportedScene==scene&&reportedRun==run)return;reportedScene=scene;reportedRun=run;
            Send(0,new Message{kind="loaded",scene=scene,run=run});
        }
        void ReadyOrDelete()
        {
            if(!Connected){if(enteredCode.Length>0)enteredCode=enteredCode.Substring(0,enteredCode.Length-1);return;}
            if(!game.AtMainMenu)return;
            bool ready=IsHost?!room.IsReady(LocalId):remoteLobby?.ready==null||Array.IndexOf(remoteLobby.ready,LocalId)<0;
            if(IsHost){room.SetReady(LocalId,ready);PublishLobby();}else Send(0,new Message{kind="ready",ready=ready});
        }
        void PublishLobby()
        {if(IsHost&&game.AtMainMenu)Broadcast(new Message{kind="lobby",lobby=CaptureLobby()});}
        bool StartRoom()
        {
            if(!IsHost||!game.AtMainMenu)return false;
            if(!room.CanStart(ConnectedIds)){status="Wait for "+room.Expected+" players. Everyone must press READY.";PublishLobby();return false;}
            if(!game.StartSelectedSession()){status=game.MenuError;return false;}SetMenu(false);return true;
        }
        public static string LobbyRoster(WormLobbyFrame state,ulong local)
        {
            if(state?.joined==null)return "Waiting for room details...";
            var text=new System.Text.StringBuilder("PLAYERS IN LOBBY\n");
            for(int index=0;index<state.joined.Length;index++){var id=state.joined[index];bool ready=state.ready!=null&&Array.IndexOf(state.ready,id)>=0;text.Append(state.names!=null&&state.names.Length==state.joined.Length?state.names[index]:id==0?"HOST":"PLAYER "+(id+1));if(id==0&&state.names!=null)text.Append(" [HOST]");if(id==local)text.Append(" (YOU)");text.Append(ready?"   <color=#66FF99>READY</color>\n":"   <color=#FFCC77>NOT READY</color>\n");}
            for(int i=state.joined.Length;i<state.expected;i++)text.Append("Waiting for player...\n");return text.ToString().TrimEnd('\n');
        }
        void UpdateLobbyLabels()
        {
            var state=IsHost?CaptureLobby():remoteLobby;
            bool ready=Connected&&(IsHost?room.IsReady(LocalId):state?.ready!=null&&Array.IndexOf(state.ready,LocalId)>=0);
            readyButtonText.text=Connected?(ready?"NOT READY":"READY"):"DELETE";
            hostButtonText.text=Connected?(IsHost?"START MATCH":"HOST STARTS"):"CREATE ROOM";
            expectedText.text="PLAYERS: "+(Connected&&!IsHost?state?.expected??2:room.Expected);
            foreach(var key in roomKeypad)key.SetActive(!Connected);rosterText.gameObject.SetActive(Connected);joinButtonText.text=Connected?"LEAVE ROOM":"JOIN";joinButtonText.transform.parent.gameObject.SetActive(Connected);
            roomHint.text=Connected?"Everyone presses READY. Host starts when all are ready.":"Empty code: random room. Or enter your own code.\nHost chooses themes and difficulty for everyone.";
            if(Connected){rosterText.text=LobbyRoster(state,LocalId);hostButtonText.color=IsHost&&room.CanStart(ConnectedIds)?new Color(.3f,1,.6f):new Color(.65f,.7f,.75f);}
            else{roomText.text="ONLINE ROOM";hostButtonText.color=Color.white;}
            if(Connected&&game.AtMainMenu)roomText.text="JOINED "+(state?.joined?.Length??ConnectedIds.Count)+" / "+(state?.expected??room.Expected)+"    READY "+(state?.ready?.Length??0);
        }
    }
}
