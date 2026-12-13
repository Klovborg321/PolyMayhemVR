using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using XRUsages=UnityEngine.XR.CommonUsages;

namespace MayhemVR
{
    // Host-authoritative co-op. Only the host simulates mayhem, food and damage.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormMultiplayer")]
    public sealed partial class MayhemMultiplayer : MonoBehaviour
    {
        const string Channel="Mayhem.v11";
        const string Protocol="Mayhem.v11";
        [Serializable] public sealed class PoseFrame
        {
            public ulong id; public Vector3 head,left,right; public Quaternion headQ,leftQ,rightQ;
            public int weapon,spawnVersion; public bool leftVisible,controlsActive;
            // True while the sender stands in the room lobby (not in a match), so avatars are only drawn where both are.
            public bool inLobby;
            // Racing: where this player's car is. carModel is -1 when the player is not driving.
            public Vector3 car; public Quaternion carQ=Quaternion.identity; public int carModel=-1; public float carSpeed,carSteer;
        }
        [Serializable] sealed class Message
        {
            public string kind,scene,displayName;public int run;public bool ready;public MayhemLobbyFrame lobby; public ulong actor; public PoseFrame pose;
            public ulong[] playerIds; public string[] playerNames; public MayhemGame.GameFrame world;
            public Vector3 start,direction,end; public int weapon,hand;public bool hit;
            // Client hit claims: what the shooter saw the shot touch. The host checks each one before applying damage.
            public bool claims;public int[] raiders,segments,props;public ulong[] victims;
        }
        readonly Dictionary<ulong,PoseFrame> players=new Dictionary<ulong,PoseFrame>();
        readonly List<ulong> snapshotIds=new List<ulong>();ulong[] snapshotIdArray=Array.Empty<ulong>();string[] snapshotNameArray=Array.Empty<string>();
        readonly Dictionary<(ulong,int),float> nextShot=new Dictionary<(ulong,int),float>();
        readonly Dictionary<(ulong,int),MayhemLaserCycle> lasers=new Dictionary<(ulong,int),MayhemLaserCycle>();
        string lobbyId="";float nextHeartbeat;
        readonly Dictionary<ulong,float> nextPose=new Dictionary<ulong,float>();
        // Recent head positions per player (host only), so a claimed hit on a moving player can be checked against where they were.
        readonly Dictionary<ulong,List<(float time,Vector3 head)>> headHistory=new Dictionary<ulong,List<(float,Vector3)>>();
        const float HeadHistorySeconds=.6f;
        // How far (metres) the host lets a claimed target be from the shot ray, to cover snapshot delay and latency.
        const float ClaimTolerance=2.5f,PlayerClaimTolerance=.45f;
        readonly Dictionary<Collider,Action> buttons=new Dictionary<Collider,Action>();
        MayhemGame game; NetworkManager manager; UnityTransport transport;
        GameObject menu; Text codeText,voiceText;
        readonly Text[] themeNames=new Text[MayhemSessionSettings.ThemeCount],themeModes=new Text[MayhemSessionSettings.ThemeCount];
        bool resultsPointer;
        string enteredCode="",roomCode="",status="Choose themes, difficulty, and a course.",voiceStatus="Voice off";
        float nextSnapshot,nextPoseSend,connectDeadline,nextMenuLabels;
        bool menuOpen,menuHeld,triggerHeld,busy,joining,closing,micMuted=false;
        int operation;
        Collider hover;
        Material pointerMaterial;
        LineRenderer pointer;
        public bool Connected=>manager!=null&&manager.IsListening&&(manager.IsServer||manager.IsConnectedClient);
        public bool IsHost=>Connected&&manager.IsServer;
        public ulong LocalId=>Connected?manager.LocalClientId:0;
        readonly ulong[] singleId=new ulong[1];
        public IReadOnlyList<ulong> ConnectedIds {get{if(Connected&&IsHost)return manager.ConnectedClientsIds;singleId[0]=LocalId;return singleId;}}
        public void RegisterAction(Collider collider,Action action){buttons[collider]=action;var image=collider.GetComponent<Image>();if(image!=null)controlColours[collider]=image.color;}
        public void UnregisterAction(Collider collider){buttons.Remove(collider);controlColours.Remove(collider);}
        public void ShowMenu(){SetMenu(true);}
        public void StopSession(){Leave(false);SetMenu(true);}
        public void SetResultsPointer(bool enabled){resultsPointer=enabled;if(game.Player.SelectorMode!=(enabled||menuOpen))game.Player.SetSelectorMode(enabled||menuOpen);}
        public void RequestEquip(int gun){if(Connected&&!IsHost)Send(0,new Message{kind="equip",weapon=gun});else game.EquipActor(LocalId,gun);}
        public static async Task SignIn()
        {
            if(UnityServices.State!=ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if(!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            if(string.IsNullOrEmpty(AuthenticationService.Instance.PlayerName))try{await AuthenticationService.Instance.GetPlayerNameAsync();}catch(Exception){/* Room play still works if display names are unavailable. */}
        }
        public void Initialize(MayhemGame target)
        {
            game=target;
            var go=new GameObject("Co-op connection");if(Application.isPlaying)DontDestroyOnLoad(go);
            transport=go.AddComponent<UnityTransport>();manager=go.AddComponent<NetworkManager>();
            manager.NetworkConfig=new NetworkConfig { NetworkTransport=transport,EnableSceneManagement=false,ConnectionApproval=true };
            manager.ConnectionApprovalCallback=Approve;
            manager.OnClientConnectedCallback+=ConnectedClient;
            manager.OnClientDisconnectCallback+=DisconnectedClient;
            manager.OnTransportFailure+=TransportFailed;
            game.Player.ShotTraced+=LocalShot;
            game.Player.ShotResolved+=LocalShotResolved;
            MayhemVoice.Talking+=PeerTalking;
            CreateMenu();
            pointerMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=Color.cyan};
            pointer=new GameObject("Menu aim ray").AddComponent<LineRenderer>();pointer.transform.SetParent(transform,false);
            pointer.sharedMaterial=pointerMaterial;pointer.positionCount=2;pointer.widthMultiplier=.014f;pointer.numCapVertices=4;pointer.enabled=false;
        }
        readonly Dictionary<ulong,float> approvedAt=new Dictionary<ulong,float>();
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool scene=Encoding.UTF8.GetString(request.Payload??Array.Empty<byte>())==Protocol;
            // Count approvals still connecting too, so several simultaneous joins can't overfill the lobby.
            float now=Time.unscaledTime;int connecting=0;foreach(var pair in approvedAt)if(now-pair.Value<15&&!manager.ConnectedClients.ContainsKey(pair.Key))connecting++;
            response.Approved=scene&&manager.ConnectedClientsIds.Count+connecting<SpotCount;if(response.Approved)approvedAt[request.ClientNetworkId]=now;
            response.CreatePlayerObject=false;response.Pending=false;
            response.Reason=scene?"Lobby full ("+SpotCount+" spots).":"Install the same game version as the host.";
        }
        async void Host()
        {
            if(busy||joining)return;
            if(Connected){StartRoom();return;}
            busy=true;int version=++operation;status="Creating online room...";
            try
            {
                await SignIn();if(version!=operation)return;
                var allocation=await RelayService.Instance.CreateAllocationAsync(MayhemSessionSettings.MaxPlayers-1);
                if(version!=operation)return;
                string code=await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if(version!=operation)return;
                string chosenCode=string.IsNullOrEmpty(enteredCode)?code:enteredCode;
                if(chosenCode.Length<4)throw new InvalidOperationException("Choose a code of 4 to 12 letters or numbers, or leave it empty.");
                try{
                    string reserved=await MayhemRoomDirectory.Create(chosenCode,code,MayhemRoomDirectory.Metadata(CurrentRoomPreview(chosenCode),publicRoom));
                    if(version!=operation){await MayhemRoomDirectory.Delete(reserved);return;}
                    lobbyId=reserved;code=chosenCode;nextHeartbeat=Time.unscaledTime+15;nextDirectoryUpdate=Time.unscaledTime+5;
                }catch(Exception){if(!string.IsNullOrEmpty(enteredCode))throw;Debug.LogWarning("Public room listing unavailable; generated Relay code still works.");}
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation,"dtls"));
                manager.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(Protocol);ClearSeats();approvedAt.Clear();
                if(!manager.StartHost()) throw new InvalidOperationException("Could not start host.");
                Register();roomCode=code;status="Hosting / code "+code;game.Player.LocalDamageEnabled=true;
                room.Clear();room.Expected=expectedPlayers;
                if(startAfterHost)
                {
                    SelectMenuTab(SetupTab);arcadeDetail=true;status="Wait for "+expectedPlayers+" players (1/"+expectedPlayers+")";SetMenu(true);PublishLobby();
                }
                else
                {
                    game.EnterRoomLobby(false);SelectMenuTab(PlayTab);SetMenu(true);PublishLobby();
                }
                voiceStatus="Connecting room voice...";
            }
            catch(Exception e) { if(version==operation) { startAfterHost=false;Debug.LogWarning("Co-op hosting failed: "+e);status="Host failed: "+e.Message;game.Player.LocalDamageEnabled=true;manager.Shutdown();ReleaseDirectory(); } }
            finally { if(version==operation) busy=false; }
        }
        async void Join()
        {
            if(busy||joining||Connected||enteredCode.Length<4) return;
            busy=true;int version=++operation;status="Joining room...";
            try
            {
                await SignIn();if(version!=operation)return;
                string resolved=await MayhemRoomDirectory.Resolve(enteredCode.Trim().ToUpperInvariant());
                if(version!=operation)return;
                var allocation=await RelayService.Instance.JoinAllocationAsync(resolved);
                if(version!=operation)return;
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation,"dtls"));
                manager.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(Protocol);
                game.EnterRoomLobby(true);game.Player.LocalDamageEnabled=false;
                if(!manager.StartClient()) throw new InvalidOperationException("Could not start client.");
                Register();roomCode=enteredCode.ToUpperInvariant();joining=true;connectDeadline=Time.unscaledTime+25;
            }
            catch(Exception e)
            {
                if(version==operation) { Debug.LogWarning("Co-op joining failed: "+e);status="Join failed: "+e.Message;manager.Shutdown();game.SetNetworkClient(false);game.Player.LocalDamageEnabled=true; }
            }
            finally { if(version==operation) busy=false; }
        }
        void Register()
        {
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel,Receive);
        }
        void ConnectedClient(ulong id)
        {
            if(manager.IsServer){room.SetReady(id,false);NormalizeSeats();game.AddActor(id);PublishLobby();if(startAfterHost)TryAutoStart();}
            if(id==manager.LocalClientId)
            {
                // The host stays on the setup sheet while the room fills. A joining player stays on the room list
                // with a "waiting for the host" status; there is no seat board any more.
                if(manager.IsServer){if(!startAfterHost)SelectMenuTab(PlayTab);}
                else SelectMenuTab(JoinTab);
                joining=false;playerNames[id]=LocalDisplayName;voiceWanted=true;voiceRetryAt=0;
                if(!manager.IsServer)Send(0,new Message{kind="hello",displayName=LocalDisplayName});
                if(!manager.IsServer) { status="Connected / room "+roomCode+". Waiting for the host to start.";SetMenu(true); }
                if(string.IsNullOrEmpty(SavedName))OpenName();
            }
        }
        void DisconnectedClient(ulong id)
        {
            if(closing)return;
            if(!manager.IsServer)
            {
                string reason=manager.DisconnectReason;
                Leave(true);status=string.IsNullOrEmpty(reason)?"Disconnected. The host may have left.":reason;SetMenu(true);
            }
            else { playerNames.Remove(id);room.Remove(id);int seat=SeatOf(id);if(seat>=0)seats[seat]=NoSeat;NormalizeSeats(id);PublishLobby();game.RemoveActor(id);players.Remove(id);headHistory.Remove(id);foreach(var key in new List<(ulong,int)>(nextShot.Keys))if(key.Item1==id)nextShot.Remove(key);foreach(var key in new List<(ulong,int)>(lasers.Keys))if(key.Item1==id)lasers.Remove(key);nextPose.Remove(id);lastPose.Remove(id);game.Player.RemovePeer(id); }
        }
        void TransportFailed() { if(!closing) { Leave(true);status="Connection lost. You are back in solo.";SetMenu(true); } }
        public void Leave(bool resume)
        {
            if(closing)return;closing=true;++operation;busy=joining=false;
            try
            {
                MayhemVoice.SetMuted(true);MayhemVoice.Leave();micMuted=false;voiceWanted=false;voiceStatus="Voice off";
                if(manager!=null) manager.Shutdown();
                room.Clear();ClearSeats();playerNames.Clear();remoteLobby=null;reportedScene="";reportedRun=-1;players.Clear();headHistory.Clear();nextShot.Clear();nextPose.Clear();lasers.Clear();lastPose.Clear();approvedAt.Clear();lastWorldJson=lastLobbyJson=null;lastWorldSent=lastLobbySent=0f;roomCode="";startAfterHost=false;hosting=false;ReleaseDirectory();
                if(game!=null&&game.Player!=null) { game.Player.ClearPeers();game.Player.LocalDamageEnabled=true;if(resume)game.SetNetworkClient(false); }
                status="Solo / room closed";
            }
            finally { closing=false; }
        }
        /// <summary>Drops the previous match's peer/pose/beam state but keeps the room, code, seats, names and voice.</summary>
        public void ClearMatchState()
        {
            players.Clear();headHistory.Clear();nextShot.Clear();nextPose.Clear();lasers.Clear();lastPose.Clear();
            lastWorldJson=null;lastLobbyJson=null;lastWorldSent=lastLobbySent=0f;
            if(game!=null&&game.Player!=null)game.Player.ClearPeers();
        }
        // Voice: everyone in a room joins voice automatically with the mic ON by default (speech first); the
        // MIC button mutes it. In matches the channel is positional (voices come from avatars), and in team PvP
        // each team gets its own channel so the other team cannot hear call-outs.
        bool voiceWanted,voiceJoining;float nextVoiceCheck,nextVoicePosition,voiceRetryAt;
        void ToggleVoice()
        {
            if(!Connected) { voiceStatus="Join a room first";return; }
            if(!micMuted) { micMuted=true;MayhemVoice.SetMuted(true);voiceStatus=MayhemVoice.Active?"Mic muted / you still hear others":"Mic muted";return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                voiceStatus="Allow microphone access, then press MIC again";return;
            }
#endif
            micMuted=false;MayhemVoice.SetMuted(false);voiceWanted=true;voiceRetryAt=0;
            voiceStatus=MayhemVoice.Active?VoiceLabel():"Connecting room voice...";
        }
        string VoiceRoom(){int team=game.VoiceTeam;return team>=0?roomCode+"_T"+team:roomCode;}
        string VoiceLabel()=>(micMuted?"Mic muted":"Mic ON")+(game.VoiceTeam>=0?" / team voice":" / room voice");
        void TickVoice()
        {
            if(!Connected||!voiceWanted||string.IsNullOrEmpty(roomCode))return;
            float now=Time.unscaledTime;
            if(now>=nextVoicePosition){nextVoicePosition=now+.1f;var view=game.Player.View;MayhemVoice.UpdatePosition(view.position,view.forward,view.up);}
            if(voiceJoining||now<nextVoiceCheck)return;nextVoiceCheck=now+.5f;
            string room=VoiceRoom();bool positional=!game.AtMainMenu;
            if(MayhemVoice.CurrentChannel!=MayhemVoice.ChannelFor(room,positional)&&now>=voiceRetryAt)JoinVoice(room,positional);
        }
        async void JoinVoice(string room,bool positional)
        {
            voiceJoining=true;int version=operation;
            try
            {
                if(!MayhemVoice.Active)voiceStatus="Connecting room voice...";
#if UNITY_ANDROID && !UNITY_EDITOR
                if(!micMuted&&!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                    UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
                MayhemVoice.SetMuted(micMuted);
                bool ok=await MayhemVoice.Join(room,manager.LocalClientId,positional);
                if(version!=operation||!Connected)return;
                if(!ok){voiceRetryAt=Time.unscaledTime+15;voiceStatus="Voice unavailable. Check Vivox in Unity Services.";return;}
                MayhemVoice.SetMuted(micMuted);voiceStatus=VoiceLabel();
            }
            finally{voiceJoining=false;}
        }
        void PeerTalking(ulong id,bool talking){if(game!=null&&game.Player!=null)game.Player.SetPeerTalking(id,talking);}
        readonly List<int> claimIds=new List<int>();readonly List<ulong> claimVictims=new List<ulong>();
        // A client traces its own shot against what it sees and reports what it hit; the host checks the claims (ProcessShot).
        void LocalShot(Vector3 start,Vector3 direction,WeaponKind weapon,MayhemBallistics.ShotResult traced)
        {
            if(!Connected||IsHost)return;
            var shot=new Message{kind="shot",actor=manager.LocalClientId,start=start,direction=direction,end=traced.Ends[0],weapon=(int)weapon,claims=true,hand=Vector3.Distance(start,game.Player.LeftAim.position)<Vector3.Distance(start,game.Player.RightAim.position)?0:1};
            claimIds.Clear();if(traced.Pilots!=null)foreach(var pilot in traced.Pilots)if(pilot!=null)claimIds.Add(pilot.Id);shot.raiders=claimIds.ToArray();
            claimIds.Clear();if(traced.Segments!=null)foreach(var segment in traced.Segments)if(segment!=null)claimIds.Add(segment.NetworkId);shot.segments=claimIds.ToArray();
            claimIds.Clear();if(traced.Targets!=null)foreach(var target in traced.Targets)if(target!=null&&!target.isPlayer)claimIds.Add(target.index);shot.props=claimIds.ToArray();
            float reach=0;foreach(var end in traced.Ends)reach=Mathf.Max(reach,Vector3.Distance(start,end));
            claimVictims.Clear();
            // Scatter: one entry per pellet that passed through a player, so each pellet can count as a hit.
            if(weapon==WeaponKind.Scatter)foreach(var end in traced.Ends){var pellet=end-start;if(pellet.sqrMagnitude>.0001f)game.Player.PeersOnRay(start,pellet.normalized,MayhemBallistics.Radius(weapon),pellet.magnitude+.3f,claimVictims);}
            else game.Player.PeersOnRay(start,direction.normalized,MayhemBallistics.Radius(weapon),reach+.3f,claimVictims);
            shot.victims=claimVictims.ToArray();
            Send(0,shot);
        }
        void LocalShotResolved(Vector3 start,Vector3 end,WeaponKind weapon,bool hit)
        {
            if(IsHost&&!game.LobbyPractice)Broadcast(new Message{kind="shotfx",actor=manager.LocalClientId,start=start,end=end,weapon=(int)weapon,hit=hit,hand=Vector3.Distance(start,game.Player.LeftAim.position)<Vector3.Distance(start,game.Player.RightAim.position)?0:1});
        }
        void ProcessShot(ulong from,Message shot)
        {
            if(!game.IsFighting||shot.weapon<0||shot.weapon>=MayhemRules.WeaponCount||!Finite(shot.start)||!Finite(shot.direction)||shot.direction.sqrMagnitude<.8f||shot.direction.sqrMagnitude>1.2f)return;
            if(shot.hand<0||shot.hand>1)return;
            if(nextShot.TryGetValue((from,shot.hand),out float ready)&&Time.unscaledTime<ready)return;
            Vector3 head=from==manager.LocalClientId?game.Player.View.position:players.TryGetValue(from,out var pose)?pose.head:new Vector3(99999,0,0);
            if(Vector3.Distance(head,shot.start)>2.5f)return;
            float now=Time.unscaledTime;
            if(shot.weapon==2)
            {
                var key=(from,shot.hand);if(!lasers.TryGetValue(key,out var cycle)){cycle=new MayhemLaserCycle();lasers[key]=cycle;}
                if(!cycle.Active(now)&&!cycle.TryStart(now))return;
            }
            if(!game.AuthorizeRemoteShot(from,(WeaponKind)shot.weapon))return;
            game.InvestigateShot(shot.start);game.RemoteShotSound(shot.start);
            nextShot[(from,shot.hand)]=now+MayhemRules.Interval((WeaponKind)shot.weapon)*.75f;
            if(MayhemRules.Throwable((WeaponKind)shot.weapon)){if(Finite(shot.end)&&shot.end.magnitude<=24.1f)game.DeployExplosive(from,(WeaponKind)shot.weapon,shot.start,shot.end);return;}
            if(shot.claims){shot.hit=ApplyClaims(from,shot);if(!Finite(shot.end)||Vector3.Distance(shot.start,shot.end)>MayhemBallistics.Range+1)shot.end=shot.start+shot.direction.normalized*MayhemBallistics.Reach((WeaponKind)shot.weapon);}
            else{var result=MayhemBallistics.Fire(shot.start,shot.direction,(WeaponKind)shot.weapon,true,Physics.defaultPhysicsScene,from);shot.end=result.Ends[0];shot.hit=result.Hit;}
            shot.actor=from;shot.raiders=null;shot.segments=null;shot.props=null;shot.victims=null;shot.claims=false;
            if(from!=manager.LocalClientId)game.Player.ShowNetworkShot(shot.start,shot.end,(WeaponKind)shot.weapon,from,shot.hand);
            shot.kind="shotfx";Broadcast(shot);
        }
        /// <summary>
        /// Applies a client's hit claims after checking each one against the host's world: the target must exist and be
        /// alive, lie within reach and close to the shot ray (allowing for snapshot delay and latency), and be in clear
        /// sight of the muzzle. Damage then goes through the same calls as a host shot.
        /// </summary>
        bool ApplyClaims(ulong from,Message shot)
        {
            var weapon=(WeaponKind)shot.weapon;var world=Physics.defaultPhysicsScene;Vector3 direction=shot.direction.normalized;
            float radius=MayhemBallistics.Radius(weapon),reach=MayhemBallistics.Reach(weapon);bool hit=false;
            int budget=weapon==WeaponKind.Scatter?11:weapon==WeaponKind.Rail?8:2;
            var pilots=claimPilots;var targets=claimTargets;var segments=claimSegments;pilots.Clear();targets.Clear();segments.Clear();
            if(shot.raiders!=null&&game.Raiders!=null)foreach(int id in shot.raiders)
            {
                if(budget<=0)break;if(!game.Raiders.TryGet(id,out var ship)||!pilots.Add(ship)||!Plausible(world,shot.start,direction,reach,radius,ship))continue;
                budget--;if(ship.TakeHit(MayhemRules.Damage(weapon,true),from))hit=true;if(weapon==WeaponKind.Paint)ship.Coat(from);
            }
            if(shot.segments!=null&&game.Swarm!=null)foreach(int id in shot.segments)
            {
                if(budget<=0)break;var segment=game.Swarm.Segment(id);if(segment==null||segment.Owner==null||!segments.Add(segment)||!Plausible(world,shot.start,direction,reach,radius,segment))continue;
                budget--;if(segment.Owner.Hit(segment))hit=true;
            }
            if(shot.props!=null)foreach(int id in shot.props)
            {
                if(budget<=0)break;var target=MayhemHitTarget.Find(false,0,id);if(target==null||!targets.Add(target)||!Plausible(world,shot.start,direction,reach,radius,target))continue;
                budget--;if(target.Hit(from,weapon,shot.start))hit=true;
            }
            if(shot.victims!=null)foreach(ulong id in shot.victims)
            {
                if(budget<=0)break;if(id==from)continue;var target=MayhemHitTarget.Find(true,id,0);if(target==null)continue;bool repeat=!targets.Add(target);if(repeat&&!(weapon==WeaponKind.Scatter&&target.CountsEachPellet))continue;
                // Scatter pellets spread up to about 2 degrees from the aim line.
                if(!PlayerWasOnRay(world,id,shot.start,direction,reach,weapon==WeaponKind.Scatter?radius+1.2f:radius))continue;
                budget--;if(target.Hit(from,weapon,shot.start))hit=true;
            }
            // Rocket splash: the client's impact point must lie on the aim ray, within reach, and not beyond the first
            // thing the host's own ray meets (no explosions behind walls or past the end of the range).
            if(weapon==WeaponKind.Rocket&&hit&&Finite(shot.end)&&MayhemBallistics.RayDistance(shot.start,direction,reach,shot.end,out float impact)<1.5f)
            {
                float blocked=world.Raycast(shot.start,direction,out var wall,reach,~4,QueryTriggerInteraction.Ignore)?wall.distance:reach;
                if(impact<=Mathf.Min(reach,blocked+1f))MayhemBallistics.Splash(world,shot.start+direction*Mathf.Min(impact,blocked),weapon,from,shot.start,pilots,targets);
            }
            return hit;
        }
        static bool Plausible(PhysicsScene world,Vector3 start,Vector3 direction,float reach,float radius,Component target)
        {
            var bounds=BoundsOf(target);MayhemBallistics.RayDistance(start,direction,reach,bounds.center,out float along);
            var onRay=start+direction*along;var closest=bounds.ClosestPoint(onRay);
            if(Vector3.Distance(onRay,closest)>radius+ClaimTolerance||Vector3.Distance(start,closest)>reach+ClaimTolerance)return false;
            // Stop just short of the target so its own collider (e.g. a building) does not count as a blocker.
            float distance=Vector3.Distance(start,closest);
            return distance<.7f||MayhemGeometry.ClearSight(world,start,Vector3.MoveTowards(closest,start,.6f));
        }
        static readonly List<Collider> boundsColliders=new List<Collider>(16);
        static Bounds BoundsOf(Component target)
        {
            bool any=false;var bounds=new Bounds(target.transform.position,Vector3.one*.5f);
            target.GetComponentsInChildren(false,boundsColliders);foreach(var collider in boundsColliders)if(collider.enabled&&!collider.isTrigger){if(!any){bounds=collider.bounds;any=true;}else bounds.Encapsulate(collider.bounds);}
            return bounds;
        }
        // Host movement check. Movement is a leaky budget: up to 110 m/s on average (a boosted race car) with at most
        // 12 m banked, so a late burst of poses passes but a warp does not. The only jumps accepted outside the budget are
        // to the host's spawn point after a host-confirmed respawn (or UNSTUCK), a small fall-rescue step, and a
        // back-on-track reset to the current race point. Arbitrary old positions are never accepted.
        sealed class MoveTrack{public Vector3 head;public float time,budget=8,lastRecovery;public int spawn=-1;}
        readonly Dictionary<ulong,MoveTrack> lastPose=new Dictionary<ulong,MoveTrack>();
        const float MaxPoseSpeed=110,MaxPoseBank=8;
        bool PoseMovePlausible(ulong id,PoseFrame pose)
        {
            float now=Time.unscaledTime;
            if(game.Match==null){lastPose.Remove(id);return true;}
            if(!game.Match.Fighters.TryGetValue(id,out var fighter)){lastPose.Remove(id);return false;}
            var b=game.CourseBounds;if(pose.head.x<b.min.x-15||pose.head.x>b.max.x+15||pose.head.z<b.min.z-15||pose.head.z>b.max.z+15||pose.head.y<b.min.y-60||pose.head.y>b.max.y+200)return false;
            if(pose.spawnVersion!=fighter.spawnVersion)return false; // stale or forged: the host's MovePlayer ignores it too
            // The first pose is measured from the host's spawn, not trusted as a baseline: otherwise a client could
            // teleport freely on its first packet after joining or after the checker reset.
            if(!lastPose.TryGetValue(id,out var track)){track=new MoveTrack{head=fighter.spawn,time=now,spawn=fighter.spawnVersion};lastPose[id]=track;}
            float dt=Mathf.Max(0,now-track.time);track.time=now;float maxSpeed=game.RaceActive?MaxPoseSpeed:30f;
            track.budget=Mathf.Min(MaxPoseBank,track.budget+maxSpeed*dt);
            float moved=Vector3.Distance(pose.head,track.head);
            bool respawned=track.spawn!=fighter.spawnVersion;track.spawn=fighter.spawnVersion;
            if(respawned){track.head=fighter.spawn;track.budget=MaxPoseBank;track.lastRecovery=0;moved=Vector3.Distance(pose.head,track.head);}
            bool ok=moved<=track.budget;
            if(!ok&&Vector3.Distance(pose.head,fighter.spawn)<8f)ok=true;
            // A fall rescue may move the player a few metres to the last safe ground. Small and rate-limited, not a
            // general warp: the old "any position stood on in the last 30 s" rule let a client use waypoints.
            if(!ok&&!game.RaceActive&&moved<15f&&now-track.lastRecovery>=5f){ok=true;track.lastRecovery=now;}
            // Back on track after a crash: only from an off-road last position, to a track point level with the host's
            // authoritative race progress (not one further ahead), so this cannot be used to warp up the field.
            if(!ok&&game.RaceActive&&now-track.lastRecovery>=2f){var t=game.RaceTrack;if(t!=null&&t.Valid){t.Nearest(track.head,out float previousOff);if(previousOff>t.roadWidth*.5f+4f){int index=t.Nearest(pose.head,out float off);int along=t.Delta(fighter.racePoint,index);if(off<t.roadWidth*.5f+4f&&along>=-10&&along<=0&&moved<50f){ok=true;track.lastRecovery=now;}}}}
            // A rejected pose is not relayed, but the check still follows the player at the allowed speed. Before, it
            // stayed where the player last passed, so one network stall while running (more than 8 m between poses)
            // rejected every later pose: that player froze for the host and vanished for everyone else.
            if(!ok){track.head=Vector3.MoveTowards(track.head,pose.head,track.budget);track.budget=0;return false;}
            if(moved<=track.budget)track.budget-=moved;else track.budget=0;
            track.head=pose.head;
            return true;
        }
        readonly HashSet<MayhemRaider> claimPilots=new HashSet<MayhemRaider>();readonly HashSet<MayhemHitTarget> claimTargets=new HashSet<MayhemHitTarget>();readonly HashSet<MayhemSegment> claimSegments=new HashSet<MayhemSegment>();
        bool PlayerWasOnRay(PhysicsScene world,ulong id,Vector3 start,Vector3 direction,float reach,float radius)
        {
            // One sight check for the sample closest to the ray, not one per history sample (scatter claims hit ~250 casts).
            if(!headHistory.TryGetValue(id,out var history))return false;float since=Time.unscaledTime-HeadHistorySeconds;
            float best=float.MaxValue,bestAlong=0;
            foreach(var sample in history)
            {
                if(sample.time<since)continue;
                float d=MayhemBallistics.BodyDistance(start,direction,reach,sample.head,out float along);if(d<best){best=d;bestAlong=along;}
            }
            return best<=radius+MayhemBallistics.BodyRadius+PlayerClaimTolerance&&MayhemGeometry.ClearSight(world,start,start+direction*Mathf.Max(0,bestAlong-.3f));
        }
        void RecordHead(ulong id,Vector3 head)
        {
            if(!headHistory.TryGetValue(id,out var history)){history=new List<(float,Vector3)>(16);headHistory[id]=history;}
            float now=Time.unscaledTime;history.Add((now,head));int old=0;while(old<history.Count&&history[old].time<now-HeadHistorySeconds)old++;if(old>0)history.RemoveRange(0,old);
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsNaN(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.x)&&!float.IsInfinity(v.y)&&!float.IsInfinity(v.z);
        PoseFrame LocalPose()
        {
            var p=game.Player;var pose=new PoseFrame { id=manager.LocalClientId,head=p.View.position,headQ=p.View.rotation,left=p.LeftAim.parent.parent.position,leftQ=p.LeftAim.parent.parent.rotation,right=p.RightAim.parent.parent.position,rightQ=p.RightAim.parent.parent.rotation,weapon=(int)p.EquippedWeapon,spawnVersion=game.LocalFighter!=null?game.LocalFighter.spawnVersion:0,leftVisible=p.IsVR,inLobby=game.AtMainMenu,controlsActive=p.MovementEnabled&&!p.InputBlocked&&!p.SelectorMode };game.FillRacePose(pose);return pose;
        }
        public IReadOnlyList<Vector3> CombatTargets()
        {
            var targets=new List<Vector3>{game.Player.BodyPosition};
            if(Connected&&IsHost)foreach(var pair in players)if(pair.Key!=manager.LocalClientId)targets.Add(pair.Value.head-Vector3.up*.45f);
            return targets;
        }
        void Receive(ulong from,FastBufferReader reader)
        {
            try
            {
                if(!Connected||reader.Length-reader.Position<4)return;
                reader.ReadValueSafe(out int length);if(length<1||length>60000||length!=reader.Length-reader.Position)return;
                var bytes=new byte[length];reader.ReadBytesSafe(ref bytes,length);
                var packet=JsonUtility.FromJson<Message>(Unzip(bytes));if(packet==null)return;
                if(IsHost)
                {
                    if(!manager.ConnectedClients.ContainsKey(from))return;
                    if(packet.kind=="hello"){playerNames[from]=MayhemRoomDirectory.Clean(packet.displayName,24);PublishLobby();}
                    else if(packet.kind=="ready"&&game.AtMainMenu){room.SetReady(from,packet.ready);PublishLobby();}
                    else if(packet.kind=="loaded"&&!string.IsNullOrEmpty(packet.scene)&&packet.scene==game.ActiveScenePath){room.Loaded(from,packet.scene,packet.run);}
                    else if(packet.kind=="pose"&&packet.pose!=null)
                    {
                        if(nextPose.TryGetValue(from,out float ready)&&Time.unscaledTime<ready)return;nextPose[from]=Time.unscaledTime+.025f;
                        var pose=packet.pose;if(!Finite(pose.head)||!Finite(pose.left)||!Finite(pose.right)||Vector3.Distance(pose.head,pose.left)>3||Vector3.Distance(pose.head,pose.right)>3)return;
                        var bounds=game.Player.MovementBounds;if(game.Player.RestrictMovementToBounds&&(pose.head.x<bounds.min.x-3||pose.head.x>bounds.max.x+3||pose.head.z<bounds.min.z-3||pose.head.z>bounds.max.z+3))return;
                        if(!PoseMovePlausible(from,pose))return;
                        pose.id=from;pose.weapon=Mathf.Clamp(pose.weapon,0,MayhemRules.WeaponCount-1);game.MoveActor(from,pose.head-Vector3.up*.45f,pose.spawnVersion);players[from]=pose;if(!game.AtMainMenu)RecordHead(from,pose.head);ShowPose(pose);if(pose.controlsActive)game.SubmitPaddles(from,pose.left,pose.leftQ,pose.right,pose.rightQ,pose.leftVisible);
                        // Relay straight away (20 Hz, unreliable) instead of waiting for the 8 Hz world snapshot.
                        Broadcast(new Message{kind="pose",pose=pose},from);
                    }
                    else if(packet.kind=="paddle"&&game.IsFootball&&game.IsFighting&&Finite(packet.start)&&Finite(packet.direction)&&packet.direction.sqrMagnitude>.8f&&packet.direction.sqrMagnitude<1.2f&&players.TryGetValue(from,out var paddlePose)&&paddlePose.controlsActive&&Vector3.Distance(paddlePose.head,packet.start)<2.5f)game.Match?.Paddle(from,1,packet.start,packet.direction,Time.unscaledTime,true);
                    else if(packet.kind=="racefire")game.RaceFire(from,WeaponKind.Rocket);else if(packet.kind=="racemine")game.RaceFire(from,WeaponKind.Mine);
                    else if(packet.kind=="seat")TakeSeat(from,packet.weapon);
                    else if(packet.kind=="shot") ProcessShot(from,packet);
                    else if(packet.kind=="equip")game.EquipActor(from,packet.weapon);
                }
                else
                {
                    if(from!=NetworkManager.ServerClientId)return;
                    if(packet.kind=="lobby"&&packet.lobby!=null&&packet.lobby.joined!=null&&packet.lobby.joined.Length<=8){remoteLobby=packet.lobby;game.EnterRoomLobby(true);ApplyLobbySettings(remoteLobby);nextTabRefresh=0;foreach(var id in new List<ulong>(players.Keys))if(Array.IndexOf(packet.lobby.joined,id)<0){players.Remove(id);game.Player.RemovePeer(id);}}
                    else if(packet.kind=="world"&&packet.world!=null&&packet.world.raiders!=null&&packet.world.raiders.pilots!=null&&packet.world.raiders.pilots.Length<=MayhemRaiders.MaxActiveShips)
                    {
                        game.ApplyNetworkFrame(packet.world);var live=new HashSet<ulong>();
                        // The snapshot only says who is still in the room; movement arrives in the 20 Hz "pose" messages.
                        if(packet.playerIds!=null&&packet.playerIds.Length<=MayhemSessionSettings.MaxPlayers) foreach(var id in packet.playerIds) if(id!=manager.LocalClientId) live.Add(id);
                        if(packet.playerIds!=null&&packet.playerNames!=null&&packet.playerNames.Length==packet.playerIds.Length&&packet.playerIds.Length<=MayhemSessionSettings.MaxPlayers)for(int i=0;i<packet.playerIds.Length;i++)if(packet.playerIds[i]!=manager.LocalClientId&&!string.IsNullOrEmpty(packet.playerNames[i]))playerNames[packet.playerIds[i]]=MayhemRoomDirectory.Clean(packet.playerNames[i],24);
                        if(packet.playerIds!=null&&packet.playerIds.Length<=MayhemSessionSettings.MaxPlayers)foreach(var id in new List<ulong>(players.Keys)) if(!live.Contains(id)) { players.Remove(id);game.Player.RemovePeer(id); }
                    }
                    else if(packet.kind=="pose"&&packet.pose!=null&&packet.pose.id!=manager.LocalClientId&&Finite(packet.pose.head)&&Finite(packet.pose.left)&&Finite(packet.pose.right))
                    {packet.pose.weapon=Mathf.Clamp(packet.pose.weapon,0,MayhemRules.WeaponCount-1);players[packet.pose.id]=packet.pose;ShowPose(packet.pose);}
                    else if(packet.kind=="shotfx"&&!game.AtMainMenu)
                    {
                        if(packet.actor!=manager.LocalClientId){game.RemoteShotSound(packet.start);game.Player.ShowNetworkShot(packet.start,packet.end,(WeaponKind)Mathf.Clamp(packet.weapon,0,MayhemRules.WeaponCount-1),packet.actor,packet.hand);}
                        else if(packet.hit)game.Player.ConfirmNetworkHit(packet.end,packet.hand);
                    }
                }
            }
            catch(Exception error) { if(Time.unscaledTime>=nextBadPacketLog){nextBadPacketLog=Time.unscaledTime+5;Debug.LogWarning("Co-op packet from "+from+" ignored: "+error.Message);} }
        }
        // Other players are drawn in the room lobby as well as in matches, with their name over their head. A player
        // who is somewhere else (still loading, or already back in the lobby) is hidden instead of floating in mid-air.
        void ShowPose(PoseFrame pose)
        {
            if(game==null)return;
            if(pose.inLobby!=game.AtMainMenu){game.Player.RemovePeer(pose.id);return;}
            game.Player.UpdatePeer(pose.id,pose.head,pose.headQ,pose.left,pose.leftQ,pose.right,pose.rightQ,(WeaponKind)pose.weapon,pose.leftVisible);
            game.Player.SetPeerName(pose.id,NameOf(pose.id));
            if(game.AtMainMenu)game.Player.SetPeerState(pose.id,true,true);else game.ShowRacePose(pose);
        }
        const int MaxPacketBytes=60000;float nextOversizeLog,nextBadPacketLog;
        // Serialise and compress a message once, then send the same bytes to every recipient.
        byte[] Pack(Message packet)
        {
            var bytes=Zip(JsonUtility.ToJson(packet));if(bytes.Length<=MaxPacketBytes)return bytes;
            if(Time.unscaledTime>=nextOversizeLog){nextOversizeLog=Time.unscaledTime+5;Debug.LogError("Co-op "+packet.kind+" message is "+bytes.Length+" bytes compressed, over the "+MaxPacketBytes+" byte limit. It was not sent.");}
            return null;
        }
        void SendPacked(ulong to,byte[] bytes,string kind)
        {
            using(var writer=new FastBufferWriter(bytes.Length+4,Allocator.Temp))
            { writer.WriteValueSafe(bytes.Length);writer.WriteBytesSafe(bytes);manager.CustomMessagingManager.SendNamedMessage(Channel,to,writer,kind=="pose"?NetworkDelivery.UnreliableSequenced:NetworkDelivery.ReliableFragmentedSequenced); }
        }
        void Send(ulong to,Message packet)
        {
            if(manager==null||!manager.IsListening)return;
            var bytes=Pack(packet);if(bytes!=null)SendPacked(to,bytes,packet.kind);
        }
        void Broadcast(Message packet,ulong except=ulong.MaxValue)
        {
            if(manager==null||!manager.IsListening)return;byte[] bytes=null;
            foreach(var id in manager.ConnectedClientsIds){if(id==manager.LocalClientId||id==except)continue;if(bytes==null){bytes=Pack(packet);if(bytes==null)return;}SendPacked(id,bytes,packet.kind);}
        }
        /// <summary>Broadcasts only when the message differs from the last one sent (or the keep-alive time has passed).</summary>
        void BroadcastIfChanged(Message packet,ref string last,ref float lastSent,float keepAlive)
        {
            if(manager==null||!manager.IsListening||manager.ConnectedClientsIds.Count<2)return;
            var json=JsonUtility.ToJson(packet);float now=Time.unscaledTime;if(json==last&&now-lastSent<keepAlive)return;last=json;lastSent=now;
            var bytes=Zip(json);if(bytes.Length>MaxPacketBytes)return;
            foreach(var id in manager.ConnectedClientsIds)if(id!=manager.LocalClientId)SendPacked(id,bytes,packet.kind);
        }
        public static byte[] Zip(string value)
        {
            using(var stream=new MemoryStream())
            { using(var gzip=new GZipStream(stream,System.IO.Compression.CompressionLevel.Fastest,true)) { var bytes=Encoding.UTF8.GetBytes(value);gzip.Write(bytes,0,bytes.Length); }return stream.ToArray(); }
        }
        static readonly byte[] unzipChunk=new byte[8192];static readonly MemoryStream unzipOutput=new MemoryStream(16384);
        public static string Unzip(byte[] bytes)
        {
            // Reused buffers: every pose and snapshot goes through here, so avoid a new chunk/stream per packet.
            using(var input=new MemoryStream(bytes)) using(var gzip=new GZipStream(input,CompressionMode.Decompress))
            {
                unzipOutput.SetLength(0);int read;
                while((read=gzip.Read(unzipChunk,0,unzipChunk.Length))>0) { if(unzipOutput.Length+read>400000)throw new InvalidDataException("Packet too large");unzipOutput.Write(unzipChunk,0,read); }
                return Encoding.UTF8.GetString(unzipOutput.GetBuffer(),0,(int)unzipOutput.Length);
            }
        }
        void Update()
        {
            if(game==null)return;
            TickRoomDirectory();UpdateBrowserPage();
            // A failed/disconnected session must never leave solo guns harmless.
            game.Player.LocalDamageEnabled=!Connected||IsHost;
            bool menuButton=Pressed(XRNode.LeftHand,XRUsages.menuButton);
#if ENABLE_INPUT_SYSTEM
            var leftController=UnityEngine.InputSystem.XR.XRController.leftHand;
            if(leftController!=null)
            {
                var appMenu=leftController.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("menu");
                if(appMenu!=null)menuButton|=appMenu.isPressed;
            }
            if(Keyboard.current!=null&&Keyboard.current.mKey.wasPressedThisFrame) SetMenu(game.AtMainMenu||!menuOpen);
#endif
            if(menuButton&&!menuHeld)SetMenu(game.AtMainMenu||!menuOpen);menuHeld=menuButton;
            if(joining&&Time.unscaledTime>connectDeadline) { Leave(true);status="Join timed out. Check the code and connection.";SetMenu(true); }
            if(IsHost&&!string.IsNullOrEmpty(lobbyId)&&Time.unscaledTime>=nextHeartbeat){nextHeartbeat=Time.unscaledTime+15;Heartbeat();}
            TickVoice();
            if(Connected)
            {
#if ENABLE_INPUT_SYSTEM
                if(!IsHost&&game.IsFootball&&game.IsFighting&&!game.Player.IsVR&&!game.Player.InputBlocked&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)Send(0,new Message{kind="paddle",start=game.Player.RightSelector.position,direction=game.Player.RightSelector.forward,hand=1});
#endif
                if(Time.unscaledTime>=nextPoseSend)
                { nextPoseSend=Time.unscaledTime+.05f;var pose=LocalPose();var message=new Message{kind="pose",pose=pose};if(IsHost){players[manager.LocalClientId]=pose;if(!game.AtMainMenu)RecordHead(manager.LocalClientId,pose.head);Broadcast(message);}else Send(0,message); }
                if(IsHost&&Time.unscaledTime>=nextSnapshot)
                { nextSnapshot=Time.unscaledTime+.125f;PublishLobby();if(manager.ConnectedClientsIds.Count>1){
                    snapshotIds.Clear();foreach(var id in players.Keys)snapshotIds.Add(id);int idCount=snapshotIds.Count;
                    if(snapshotIdArray.Length!=idCount)snapshotIdArray=new ulong[idCount];
                    if(snapshotNameArray.Length!=idCount)snapshotNameArray=new string[idCount];
                    for(int i=0;i<idCount;i++){snapshotIdArray[i]=snapshotIds[i];snapshotNameArray[i]=NameOf(snapshotIds[i]);}
                    var world=new Message{kind="world",world=game.CaptureNetworkFrame(),playerIds=snapshotIdArray,playerNames=snapshotNameArray};
                    // In the lobby the world frame barely changes: send it only when it does (or once a second), not 8 times a second.
                    if(game.AtMainMenu)BroadcastIfChanged(world,ref lastWorldJson,ref lastWorldSent,1);else{lastWorldJson=null;Broadcast(world);}} }
            }
            if(menuOpen&&Time.unscaledTime>=nextMenuLabels){nextMenuLabels=Time.unscaledTime+.1f;
            RefreshMenuLabels();}
            // In a race the car keeps moving under the player, so a world-anchored board is left behind (you drive
            // through it). Keep the board floating in front of the view while it is open during a round.
            if(menuOpen&&!game.AtMainMenu&&menu!=null)
            { var view=game.Player.View;if(view!=null){menu.transform.SetPositionAndRotation(view.position+view.forward*3f,view.rotation);menu.transform.localScale=Vector3.one*.0028f;} }
            if(menuOpen||resultsPointer)MenuInput();else pointer.enabled=false;
        }
        void RefreshMenuLabels(){RefreshTabbedLabels();}
        static bool Pressed(XRNode node,InputFeatureUsage<bool> feature) { var device=InputDevices.GetDeviceAtXRNode(node);return device.TryGetFeatureValue(feature,out bool value)&&value; }
        static bool Trigger(XRNode node) { var device=InputDevices.GetDeviceAtXRNode(node);return device.TryGetFeatureValue(XRUsages.trigger,out float value)&&value>.6f; }
        void SetMenu(bool open,bool force=false)
        {
            if(!open&&game.AtMainMenu&&!force)return;
            if(open)game.StopLobbyPractice();
            if(open&&!game.AtMainMenu&&activeMenuTab==SetupTab)activeMenuTab=PlayTab; // RESUME / BACK TO LOBBY live there during a round
            menuOpen=open;menu.SetActive(open);game.Player.InputBlocked=open;game.Player.MenuLocomotion=game.AtMainMenu&&game.InLobbyScene;game.Player.SetSelectorMode(open||resultsPointer);game.RefreshLobbyControls();
            triggerHeld=Trigger(XRNode.RightHand);
            if(!open)pointer.enabled=false;
            if(!game.Player.IsVR) { Cursor.lockState=CursorLockMode.None;Cursor.visible=true; }
            if(open){bool enter=lobbyMenuScene!=SceneManager.GetActiveScene().handle.GetRawData();if(MayhemLobbyBillboard.Place(menu.transform,game.Player,enter))lobbyMenuScene=SceneManager.GetActiveScene().handle.GetRawData();else{menu.transform.localScale=Vector3.one*.0028f;var camera=game.Player.View;menu.transform.SetPositionAndRotation(camera.position+camera.forward*3.0f,camera.rotation);}}
        }
        void MenuInput()
        {
            Ray ray;bool pressed;
            if(game.Player.IsVR)
            {
                var aim=game.Player.RightSelector;
                ray=new Ray(aim.position+aim.forward*.06f,aim.forward);pressed=Trigger(XRNode.RightHand);
            }
            else
            {
                var camera=game.Player.View.GetComponent<Camera>();ray=new Ray(camera.transform.position,camera.transform.forward);pressed=false;
#if ENABLE_INPUT_SYSTEM
                if(Mouse.current!=null) { ray=camera.ScreenPointToRay(Mouse.current.position.ReadValue());pressed=Mouse.current.leftButton.isPressed; }
#endif
            }
            pointer.enabled=game.Player.IsVR;pointer.SetPosition(0,ray.origin);pointer.SetPosition(1,ray.origin+ray.direction*(game.InLobbyScene?25:4));
            Collider found=null;
            if(Physics.Raycast(ray,out var hit,game.InLobbyScene?25:4,~4,QueryTriggerInteraction.Collide)&&buttons.ContainsKey(hit.collider)) { found=hit.collider;pointer.SetPosition(1,hit.point); }
            if(hover!=found)
            {
                if(hover!=null)hover.GetComponent<Image>().color=NormalControlColor(hover);
                hover=found;if(hover!=null&&NormalControlColor(hover).a>0)hover.GetComponent<Image>().color=new Color(.69f,.88f,.91f);
            }
            if(pressed&&!triggerHeld&&found!=null)buttons[found]();triggerHeld=pressed;
        }
        Text Label(Transform parent,string name,string text,Vector2 position,Vector2 size,int fontSize)
        {
            if(parent==menu.transform&&pageParent!=null)parent=pageParent;
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=size;rect.anchoredPosition=position;
            var label=go.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=Mathf.RoundToInt(fontSize*1.15f);label.fontStyle=FontStyle.Bold;label.alignment=TextAnchor.MiddleCenter;label.color=Color.white;label.text=text;label.raycastTarget=false;
            // A soft shadow thickens the strokes just enough to stop thin text shimmering on the lobby board.
            var shadow=go.AddComponent<Shadow>();shadow.effectColor=new Color(0f,0f,0f,.28f);shadow.effectDistance=new Vector2(1.4f,-1.4f);
            return label;
        }
        Text Button(string caption,Vector2 position,Vector2 size,Action action)
        {
            var go=new GameObject(caption,typeof(RectTransform),typeof(Image));go.transform.SetParent(pageParent??menu.transform,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=size;rect.anchoredPosition=position;
            go.GetComponent<Image>().color=new Color(.07f,.16f,.24f);var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(size.x,size.y,3);collider.isTrigger=true;
            buttons.Add(collider,action);return Label(go.transform,"Label",caption,Vector2.zero,size,24);
        }
        void CreateMenu(){CreateTabbedMenu();}
        async void Heartbeat(){try{await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);}catch(Exception e){Debug.LogWarning("Room name heartbeat: "+e.Message);}}
        void ReleaseDirectory(){string old=lobbyId;lobbyId="";if(!string.IsNullOrEmpty(old))_ = MayhemRoomDirectory.Delete(old);}
        void OnApplicationPause(bool paused) { MayhemVoice.SetPaused(paused); }
        void OnDestroy()
        {
            if(game!=null&&game.Player!=null)game.Player.ShotTraced-=LocalShot;
            if(game!=null&&game.Player!=null)game.Player.ShotResolved-=LocalShotResolved;
            MayhemVoice.Talking-=PeerTalking;
            Leave(false);if(manager!=null)MayhemSwarm.DestroyOwned(manager.gameObject);if(pointerMaterial!=null)MayhemSwarm.DestroyOwned(pointerMaterial);
        }
    }
    // Friendly room codes resolve to Relay's generated allocation code through Lobby.
    public static partial class MayhemRoomDirectory
    {
        const int RelayCodeLength=6;
        static string Name(string code)=>"MayhemV10-"+code;
        static Task<QueryResponse> Find(string code)=>Query(new QueryLobbiesOptions{Count=10,Filters=new List<QueryFilter>{new QueryFilter(QueryFilter.FieldOptions.Name,Name(code),QueryFilter.OpOptions.EQ)}});
        public static async Task<string> Create(string code,string relay,Dictionary<string,DataObject> metadata=null)
        {
            var existing=await Find(code);if(existing.Results.Count>0)throw new InvalidOperationException("That room code is in use. Choose another.");
            var roomData=metadata??new Dictionary<string,DataObject>();roomData["relay"]=new DataObject(DataObject.VisibilityOptions.Public,relay);
            var lobby=await LobbyService.Instance.CreateLobbyAsync(Name(code),MayhemSessionSettings.MaxPlayers,new CreateLobbyOptions{IsPrivate=false,Data=roomData});
            try
            {
                var collisions=await Find(code);
                foreach(var other in collisions.Results)if(other.Id!=lobby.Id&&(other.Created<lobby.Created||(other.Created==lobby.Created&&string.CompareOrdinal(other.Id,lobby.Id)<0)))throw new InvalidOperationException("That code was just taken. Choose another.");
                return lobby.Id;
            }
            catch{await Delete(lobby.Id);throw;}
        }
        public static async Task<string> Resolve(string code)
        {
            try
            {
                var found=await Find(code);
                if(found.Results.Count>1)throw new InvalidOperationException("More than one room is using that name. Ask the host for another code.");
                if(found.Results.Count==1&&found.Results[0].Data.TryGetValue("relay",out var relay))return relay.Value;
                // Relay join codes are exactly 6 characters; anything else can only be a custom room name that no longer exists.
                if(code.Length!=RelayCodeLength)throw new InvalidOperationException("No room uses that code. Check it with the host.");
            }
            catch(LobbyServiceException){/* Generated Relay codes still work if Lobby is unavailable. */}
            return code;
        }
        public static async Task Delete(string id){try{await LobbyService.Instance.DeleteLobbyAsync(id);}catch(Exception e){Debug.LogWarning("Room name cleanup: "+e.Message);}}
    }
    // Speaking-state adapter for the voice code reused from Minigolf World Builder.
    public static class MayhemVoiceActivity
    {
        public static readonly Dictionary<ulong,bool> Speaking=new Dictionary<ulong,bool>();
        public static void SetSpeaking(ulong id,bool active,bool self=false) { Speaking[id]=active; }
        public static void ForgetSpeaking(ulong id,bool self=false) { Speaking.Remove(id); }
    }
    static class MayhemVoiceLog
    {
        public static void Line(string category,string message) { Debug.Log("["+category+"] "+message); }
        public static void Warn(string category,string message) { Debug.LogWarning("["+category+"] "+message); }
    }
}


