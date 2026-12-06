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

namespace WormsVR
{
    // Host-authoritative co-op. Only the host simulates worms, food and damage.
    public sealed partial class WormMultiplayer : MonoBehaviour
    {
        const string Channel="AlienMissions.v7";
        const string Protocol="AlienMissions.v7";
        [Serializable] public sealed class PoseFrame
        {
            public ulong id; public Vector3 head,left,right; public Quaternion headQ,leftQ,rightQ;
            public int weapon,spawnVersion; public bool leftVisible,controlsActive;
        }
        [Serializable] sealed class Message
        {
            public string kind,scene,displayName;public int run;public bool ready;public WormLobbyFrame lobby; public ulong actor; public PoseFrame pose;
            public ulong[] playerIds; public WormGame.GameFrame world;
            public Vector3 start,direction,end; public int weapon,hand;public bool hit;
            // Client hit claims: what the shooter saw the shot touch. The host checks each one before applying damage.
            public bool claims;public int[] raiders,segments,props;public ulong[] victims;
        }
        readonly Dictionary<ulong,PoseFrame> players=new Dictionary<ulong,PoseFrame>();
        readonly Dictionary<(ulong,int),float> nextShot=new Dictionary<(ulong,int),float>();
        readonly Dictionary<(ulong,int),WormLaserCycle> lasers=new Dictionary<(ulong,int),WormLaserCycle>();
        string lobbyId="";float nextHeartbeat;
        readonly Dictionary<ulong,float> nextPose=new Dictionary<ulong,float>();
        // Recent head positions per player (host only), so a claimed hit on a moving player can be checked against where they were.
        readonly Dictionary<ulong,List<(float time,Vector3 head)>> headHistory=new Dictionary<ulong,List<(float,Vector3)>>();
        const float HeadHistorySeconds=.6f;
        // How far (metres) the host lets a claimed target be from the shot ray, to cover snapshot delay and latency.
        const float ClaimTolerance=2.5f,PlayerClaimTolerance=.45f;
        readonly Dictionary<Collider,Action> buttons=new Dictionary<Collider,Action>();
        WormGame game; NetworkManager manager; UnityTransport transport;
        GameObject menu; Text statusText,codeText,roomText,voiceText,courseText,difficultyText,soundText,voiceVolumeText;
        readonly Text[] themeNames=new Text[6],themeModes=new Text[6];
        bool resultsPointer;
        string enteredCode="",roomCode="",status="Choose themes, difficulty, and a course.",voiceStatus="Voice off";
        float nextSnapshot,nextPoseSend,connectDeadline,nextMenuLabels;
        bool menuOpen,menuHeld,triggerHeld,busy,joining,closing,micMuted=true;
        int operation;
        Collider hover;
        Material pointerMaterial;
        LineRenderer pointer;
        public bool Connected=>manager!=null&&manager.IsListening&&(manager.IsServer||manager.IsConnectedClient);
        public bool IsHost=>Connected&&manager.IsServer;
        public ulong LocalId=>Connected?manager.LocalClientId:0;
        readonly ulong[] singleId=new ulong[1];
        public IReadOnlyList<ulong> ConnectedIds {get{if(Connected&&IsHost)return manager.ConnectedClientsIds;singleId[0]=LocalId;return singleId;}}
        public void RegisterAction(Collider collider,Action action){buttons[collider]=action;}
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
        public void Initialize(WormGame target)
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
            WormVoice.Talking+=PeerTalking;
            CreateMenu();
            pointerMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=Color.cyan};
            pointer=new GameObject("Menu aim ray").AddComponent<LineRenderer>();pointer.transform.SetParent(transform,false);
            pointer.sharedMaterial=pointerMaterial;pointer.positionCount=2;pointer.widthMultiplier=.014f;pointer.numCapVertices=4;pointer.enabled=false;
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool scene=Encoding.UTF8.GetString(request.Payload??Array.Empty<byte>())==Protocol;
            response.Approved=scene&&manager.ConnectedClientsIds.Count<WormSessionSettings.MaxPlayers;
            response.CreatePlayerObject=false;response.Pending=false;
            response.Reason=scene?"Room full (eight players maximum).":"Install the same game version as the host.";
        }
        async void Host()
        {
            if(busy||joining)return;
            if(Connected){StartRoom();return;}
            busy=true;int version=++operation;status="Creating online room...";
            try
            {
                await SignIn();if(version!=operation)return;
                var allocation=await RelayService.Instance.CreateAllocationAsync(WormSessionSettings.MaxPlayers-1);
                if(version!=operation)return;
                string code=await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if(version!=operation)return;
                string chosenCode=string.IsNullOrEmpty(enteredCode)?code:enteredCode;
                if(chosenCode.Length<4)throw new InvalidOperationException("Choose a code of 4 to 12 letters or numbers, or leave it empty.");
                try{
                    string reserved=await WormRoomDirectory.Create(chosenCode,code,WormRoomDirectory.Metadata(CurrentRoomPreview(chosenCode),publicRoom));
                    if(version!=operation){await WormRoomDirectory.Delete(reserved);return;}
                    lobbyId=reserved;code=chosenCode;nextHeartbeat=Time.unscaledTime+15;nextDirectoryUpdate=Time.unscaledTime+5;
                }catch(Exception){if(!string.IsNullOrEmpty(enteredCode))throw;Debug.LogWarning("Public room listing unavailable; generated Relay code still works.");}
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation,"dtls"));
                manager.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(Protocol);
                if(!manager.StartHost()) throw new InvalidOperationException("Could not start host.");
                Register();roomCode=code;status="Hosting / code "+code;game.Player.LocalDamageEnabled=true;
                room.Clear();game.EnterRoomLobby(false);SetMenu(true);PublishLobby();voiceStatus="Connecting room voice...";
            }
            catch(Exception e) { if(version==operation) { Debug.LogWarning("Co-op hosting failed: "+e);status="Host failed: "+e.Message;game.Player.LocalDamageEnabled=true;manager.Shutdown();ReleaseDirectory(); } }
            finally { if(version==operation) busy=false; }
        }
        async void Join()
        {
            if(busy||joining||Connected||enteredCode.Length<4) return;
            busy=true;int version=++operation;status="Joining room...";
            try
            {
                await SignIn();if(version!=operation)return;
                string resolved=await WormRoomDirectory.Resolve(enteredCode.Trim().ToUpperInvariant());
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
            if(manager.IsServer){room.SetReady(id,false);game.AddActor(id);PublishLobby();}
            if(id==manager.LocalClientId)
            {
                joining=false;playerNames[id]=LocalDisplayName;voiceWanted=true;voiceRetryAt=0;
                if(!manager.IsServer)Send(0,new Message{kind="hello",displayName=LocalDisplayName});
                if(!manager.IsServer) { status="Connected / room "+roomCode+". Press READY when everyone has joined.";SetMenu(true); }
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
            else { playerNames.Remove(id);room.Remove(id);PublishLobby();game.RemoveActor(id);players.Remove(id);headHistory.Remove(id);foreach(var key in new List<(ulong,int)>(nextShot.Keys))if(key.Item1==id)nextShot.Remove(key);nextPose.Remove(id);game.Player.RemovePeer(id); }
        }
        void TransportFailed() { if(!closing) { Leave(true);status="Connection lost. You are back in solo.";SetMenu(true); } }
        public void Leave(bool resume)
        {
            if(closing)return;closing=true;++operation;busy=joining=false;
            try
            {
                WormVoice.SetMuted(true);WormVoice.Leave();micMuted=true;voiceWanted=false;voiceStatus="Voice off";
                if(manager!=null) manager.Shutdown();
                room.Clear();playerNames.Clear();remoteLobby=null;reportedScene="";reportedRun=-1;players.Clear();headHistory.Clear();nextShot.Clear();nextPose.Clear();lasers.Clear();roomCode="";ReleaseDirectory();
                if(game!=null&&game.Player!=null) { game.Player.ClearPeers();game.Player.LocalDamageEnabled=true;if(resume)game.SetNetworkClient(false); }
                status="Solo / room closed";
            }
            finally { closing=false; }
        }
        // Voice: everyone in a room joins voice automatically with the mic muted, so they can listen straight away.
        // MIC ON / OFF only toggles the microphone. In matches the channel is positional (voices come from avatars),
        // and in team PvP each team gets its own channel so the other team cannot hear call-outs.
        bool voiceWanted,voiceJoining;float nextVoiceCheck,nextVoicePosition,voiceRetryAt;
        void ToggleVoice()
        {
            if(!Connected) { voiceStatus="Join a room first";return; }
            if(!micMuted) { micMuted=true;WormVoice.SetMuted(true);voiceStatus=WormVoice.Active?"Mic muted / you still hear others":"Mic muted";return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                voiceStatus="Allow microphone access, then press MIC again";return;
            }
#endif
            micMuted=false;WormVoice.SetMuted(false);voiceWanted=true;voiceRetryAt=0;
            voiceStatus=WormVoice.Active?VoiceLabel():"Connecting room voice...";
        }
        string VoiceRoom(){int team=game.VoiceTeam;return team>=0?roomCode+"_T"+team:roomCode;}
        string VoiceLabel()=>(micMuted?"Mic muted":"Mic ON")+(game.VoiceTeam>=0?" / team voice":" / room voice");
        void TickVoice()
        {
            if(!Connected||!voiceWanted||string.IsNullOrEmpty(roomCode))return;
            float now=Time.unscaledTime;
            if(now>=nextVoicePosition){nextVoicePosition=now+.1f;var view=game.Player.View;WormVoice.UpdatePosition(view.position,view.forward,view.up);}
            if(voiceJoining||now<nextVoiceCheck)return;nextVoiceCheck=now+.5f;
            string room=VoiceRoom();bool positional=!game.AtMainMenu;
            if(WormVoice.CurrentChannel!=WormVoice.ChannelFor(room,positional)&&now>=voiceRetryAt)JoinVoice(room,positional);
        }
        async void JoinVoice(string room,bool positional)
        {
            voiceJoining=true;int version=operation;
            try
            {
                if(!WormVoice.Active)voiceStatus="Connecting room voice...";
                WormVoice.SetMuted(micMuted);
                bool ok=await WormVoice.Join(room,manager.LocalClientId,positional);
                if(version!=operation||!Connected)return;
                if(!ok){voiceRetryAt=Time.unscaledTime+15;voiceStatus="Voice unavailable. Check Vivox in Unity Services.";return;}
                WormVoice.SetMuted(micMuted);voiceStatus=VoiceLabel();
            }
            finally{voiceJoining=false;}
        }
        void PeerTalking(ulong id,bool talking){if(game!=null&&game.Player!=null)game.Player.SetPeerTalking(id,talking);}
        readonly List<int> claimIds=new List<int>();readonly List<ulong> claimVictims=new List<ulong>();
        // A client traces its own shot against what it sees and reports what it hit; the host checks the claims (ProcessShot).
        void LocalShot(Vector3 start,Vector3 direction,WeaponKind weapon,WormBallistics.ShotResult traced)
        {
            if(!Connected||IsHost)return;
            var shot=new Message{kind="shot",actor=manager.LocalClientId,start=start,direction=direction,end=traced.Ends[0],weapon=(int)weapon,claims=true,hand=Vector3.Distance(start,game.Player.LeftAim.position)<Vector3.Distance(start,game.Player.RightAim.position)?0:1};
            claimIds.Clear();if(traced.Pilots!=null)foreach(var pilot in traced.Pilots)if(pilot!=null)claimIds.Add(pilot.Id);shot.raiders=claimIds.ToArray();
            claimIds.Clear();if(traced.Segments!=null)foreach(var segment in traced.Segments)if(segment!=null)claimIds.Add(segment.NetworkId);shot.segments=claimIds.ToArray();
            claimIds.Clear();if(traced.Targets!=null)foreach(var target in traced.Targets)if(target!=null&&!target.isPlayer)claimIds.Add(target.index);shot.props=claimIds.ToArray();
            float reach=0;foreach(var end in traced.Ends)reach=Mathf.Max(reach,Vector3.Distance(start,end));
            claimVictims.Clear();game.Player.PeersOnRay(start,direction.normalized,WormBallistics.Radius(weapon),reach+.3f,claimVictims);shot.victims=claimVictims.ToArray();
            Send(0,shot);
        }
        void LocalShotResolved(Vector3 start,Vector3 end,WeaponKind weapon,bool hit)
        {
            if(IsHost)Broadcast(new Message{kind="shotfx",actor=manager.LocalClientId,start=start,end=end,weapon=(int)weapon,hit=hit,hand=Vector3.Distance(start,game.Player.LeftAim.position)<Vector3.Distance(start,game.Player.RightAim.position)?0:1});
        }
        void ProcessShot(ulong from,Message shot)
        {
            if(!game.IsFighting||shot.weapon<0||shot.weapon>=WormRules.WeaponCount||!Finite(shot.start)||!Finite(shot.direction)||shot.direction.sqrMagnitude<.8f||shot.direction.sqrMagnitude>1.2f)return;
            if(shot.hand<0||shot.hand>1)return;
            if(nextShot.TryGetValue((from,shot.hand),out float ready)&&Time.unscaledTime<ready)return;
            Vector3 head=from==manager.LocalClientId?game.Player.View.position:players.TryGetValue(from,out var pose)?pose.head:new Vector3(99999,0,0);
            if(Vector3.Distance(head,shot.start)>2.5f)return;
            float now=Time.unscaledTime;
            if(shot.weapon==2)
            {
                var key=(from,shot.hand);if(!lasers.TryGetValue(key,out var cycle)){cycle=new WormLaserCycle();lasers[key]=cycle;}
                if(!cycle.Active(now)&&!cycle.TryStart(now))return;
            }
            if(!game.AuthorizeRemoteShot(from,(WeaponKind)shot.weapon))return;
            game.InvestigateShot(shot.start);game.RemoteShotSound(shot.start);
            nextShot[(from,shot.hand)]=now+WormRules.Interval((WeaponKind)shot.weapon)*.75f;
            if(shot.claims){shot.hit=ApplyClaims(from,shot);if(!Finite(shot.end)||Vector3.Distance(shot.start,shot.end)>WormBallistics.Range+1)shot.end=shot.start+shot.direction.normalized*WormBallistics.Reach((WeaponKind)shot.weapon);}
            else{var result=WormBallistics.Fire(shot.start,shot.direction,(WeaponKind)shot.weapon,true,Physics.defaultPhysicsScene,from);shot.end=result.Ends[0];shot.hit=result.Hit;}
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
            float radius=WormBallistics.Radius(weapon),reach=WormBallistics.Reach(weapon);bool hit=false;
            int budget=weapon==WeaponKind.Scatter?11:weapon==WeaponKind.Rail?8:2;
            var pilots=new HashSet<WormRaider>();var targets=new HashSet<WormHitTarget>();var segments=new HashSet<WormSegment>();
            if(shot.raiders!=null&&game.Raiders!=null)foreach(int id in shot.raiders)
            {
                if(budget<=0)break;if(!game.Raiders.TryGet(id,out var ship)||!pilots.Add(ship)||!Plausible(world,shot.start,direction,reach,radius,ship))continue;
                budget--;if(ship.TakeHit(WormRules.Damage(weapon,true),from))hit=true;if(weapon==WeaponKind.Paint)ship.Coat(from);
            }
            if(shot.segments!=null&&game.Swarm!=null)foreach(int id in shot.segments)
            {
                if(budget<=0)break;var segment=game.Swarm.Segment(id);if(segment==null||segment.Owner==null||!segments.Add(segment)||!Plausible(world,shot.start,direction,reach,radius,segment))continue;
                budget--;if(segment.Owner.Hit(segment))hit=true;
            }
            if(shot.props!=null)foreach(int id in shot.props)
            {
                if(budget<=0)break;var target=WormHitTarget.Find(false,0,id);if(target==null||!targets.Add(target)||!Plausible(world,shot.start,direction,reach,radius,target))continue;
                budget--;if(target.Hit(from,weapon,shot.start))hit=true;
            }
            if(shot.victims!=null)foreach(ulong id in shot.victims)
            {
                if(budget<=0)break;if(id==from)continue;var target=WormHitTarget.Find(true,id,0);if(target==null||!targets.Add(target)||!PlayerWasOnRay(world,id,shot.start,direction,reach,radius))continue;
                budget--;if(target.Hit(from,weapon,shot.start))hit=true;
            }
            if(weapon==WeaponKind.Rocket&&hit&&Finite(shot.end)&&WormBallistics.RayDistance(shot.start,direction,reach,shot.end,out _)<1.5f)
                WormBallistics.Splash(world,shot.end,weapon,from,shot.start,pilots,targets);
            return hit;
        }
        static bool Plausible(PhysicsScene world,Vector3 start,Vector3 direction,float reach,float radius,Component target)
        {
            var bounds=BoundsOf(target);WormBallistics.RayDistance(start,direction,reach,bounds.center,out float along);
            var onRay=start+direction*along;var closest=bounds.ClosestPoint(onRay);
            if(Vector3.Distance(onRay,closest)>radius+ClaimTolerance||Vector3.Distance(start,closest)>reach+ClaimTolerance)return false;
            // Stop just short of the target so its own collider (e.g. a building) does not count as a blocker.
            float distance=Vector3.Distance(start,closest);
            return distance<.7f||WormGeometry.ClearSight(world,start,Vector3.MoveTowards(closest,start,.6f));
        }
        static Bounds BoundsOf(Component target)
        {
            bool any=false;var bounds=new Bounds(target.transform.position,Vector3.one*.5f);
            foreach(var collider in target.GetComponentsInChildren<Collider>())if(collider.enabled&&!collider.isTrigger){if(!any){bounds=collider.bounds;any=true;}else bounds.Encapsulate(collider.bounds);}
            return bounds;
        }
        bool PlayerWasOnRay(PhysicsScene world,ulong id,Vector3 start,Vector3 direction,float reach,float radius)
        {
            if(!headHistory.TryGetValue(id,out var history))return false;float since=Time.unscaledTime-HeadHistorySeconds;
            foreach(var sample in history)
            {
                if(sample.time<since)continue;
                if(WormBallistics.BodyDistance(start,direction,reach,sample.head,out float along)>radius+WormBallistics.BodyRadius+PlayerClaimTolerance)continue;
                if(WormGeometry.ClearSight(world,start,start+direction*Mathf.Max(0,along-.3f)))return true;
            }
            return false;
        }
        void RecordHead(ulong id,Vector3 head)
        {
            if(!headHistory.TryGetValue(id,out var history)){history=new List<(float,Vector3)>(16);headHistory[id]=history;}
            float now=Time.unscaledTime;history.Add((now,head));int old=0;while(old<history.Count&&history[old].time<now-HeadHistorySeconds)old++;if(old>0)history.RemoveRange(0,old);
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsNaN(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.x)&&!float.IsInfinity(v.y)&&!float.IsInfinity(v.z);
        PoseFrame LocalPose()
        {
            var p=game.Player;return new PoseFrame { id=manager.LocalClientId,head=p.View.position,headQ=p.View.rotation,left=p.LeftAim.parent.parent.position,leftQ=p.LeftAim.parent.parent.rotation,right=p.RightAim.parent.parent.position,rightQ=p.RightAim.parent.parent.rotation,weapon=(int)p.EquippedWeapon,spawnVersion=game.LocalFighter!=null?game.LocalFighter.spawnVersion:0,leftVisible=p.IsVR,controlsActive=p.MovementEnabled&&!p.InputBlocked&&!p.SelectorMode };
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
                    if(packet.kind=="hello"){playerNames[from]=WormRoomDirectory.Clean(packet.displayName,24);PublishLobby();}
                    else if(packet.kind=="ready"&&game.AtMainMenu){room.SetReady(from,packet.ready);PublishLobby();}
                    else if(packet.kind=="loaded"&&!string.IsNullOrEmpty(packet.scene)){room.Loaded(from,packet.scene,packet.run);}
                    else if(packet.kind=="pose"&&packet.pose!=null)
                    {
                        if(nextPose.TryGetValue(from,out float ready)&&Time.unscaledTime<ready)return;nextPose[from]=Time.unscaledTime+.025f;
                        var pose=packet.pose;if(!Finite(pose.head)||!Finite(pose.left)||!Finite(pose.right)||Vector3.Distance(pose.head,pose.left)>3||Vector3.Distance(pose.head,pose.right)>3)return;
                        var bounds=game.Player.MovementBounds;if(game.Player.RestrictMovementToBounds&&(pose.head.x<bounds.min.x-3||pose.head.x>bounds.max.x+3||pose.head.z<bounds.min.z-3||pose.head.z>bounds.max.z+3))return;
                        pose.id=from;pose.weapon=Mathf.Clamp(pose.weapon,0,5);game.MoveActor(from,pose.head-Vector3.up*.45f,pose.spawnVersion);players[from]=pose;RecordHead(from,pose.head);ShowPose(pose);if(pose.controlsActive)game.SubmitPaddles(from,pose.left,pose.leftQ,pose.right,pose.rightQ,pose.leftVisible);
                        // Relay straight away (20 Hz, unreliable) instead of waiting for the 8 Hz world snapshot.
                        Broadcast(new Message{kind="pose",pose=pose},from);
                    }
                    else if(packet.kind=="paddle"&&game.IsFootball&&game.IsFighting&&Finite(packet.start)&&Finite(packet.direction)&&packet.direction.sqrMagnitude>.8f&&packet.direction.sqrMagnitude<1.2f&&players.TryGetValue(from,out var paddlePose)&&paddlePose.controlsActive&&Vector3.Distance(paddlePose.head,packet.start)<2.5f)game.Match?.Paddle(from,1,packet.start,packet.direction,Time.unscaledTime,true);
                    else if(packet.kind=="shot") ProcessShot(from,packet);
                    else if(packet.kind=="equip")game.EquipActor(from,packet.weapon);
                }
                else
                {
                    if(from!=NetworkManager.ServerClientId)return;
                    if(packet.kind=="lobby"&&packet.lobby!=null&&packet.lobby.joined!=null&&packet.lobby.joined.Length<=8){remoteLobby=packet.lobby;game.EnterRoomLobby(true);ApplyLobbySettings(remoteLobby);}
                    else if(packet.kind=="world"&&packet.world!=null&&packet.world.raiders!=null&&packet.world.raiders.pilots!=null&&packet.world.raiders.pilots.Length<=WormRaiders.MaxActiveShips)
                    {
                        game.ApplyNetworkFrame(packet.world);var live=new HashSet<ulong>();
                        // The snapshot only says who is still in the room; movement arrives in the 20 Hz "pose" messages.
                        if(packet.playerIds!=null&&packet.playerIds.Length<=WormSessionSettings.MaxPlayers) foreach(var id in packet.playerIds) if(id!=manager.LocalClientId) live.Add(id);
                        if(packet.playerIds!=null)foreach(var id in new List<ulong>(players.Keys)) if(!live.Contains(id)) { players.Remove(id);game.Player.RemovePeer(id); }
                    }
                    else if(packet.kind=="pose"&&packet.pose!=null&&packet.pose.id!=manager.LocalClientId&&Finite(packet.pose.head)&&Finite(packet.pose.left)&&Finite(packet.pose.right))
                    {packet.pose.weapon=Mathf.Clamp(packet.pose.weapon,0,5);players[packet.pose.id]=packet.pose;ShowPose(packet.pose);}
                    else if(packet.kind=="shotfx")
                    {
                        if(packet.actor!=manager.LocalClientId){game.RemoteShotSound(packet.start);game.Player.ShowNetworkShot(packet.start,packet.end,(WeaponKind)Mathf.Clamp(packet.weapon,0,5),packet.actor,packet.hand);}
                        else if(packet.hit)game.Player.ConfirmNetworkHit(packet.end,packet.hand);
                    }
                }
            }
            catch(Exception error) { Debug.LogWarning("Co-op packet ignored: "+error.Message); }
        }
        void ShowPose(PoseFrame pose) { game.Player.UpdatePeer(pose.id,pose.head,pose.headQ,pose.left,pose.leftQ,pose.right,pose.rightQ,(WeaponKind)pose.weapon,pose.leftVisible); }
        const int MaxPacketBytes=60000;float nextOversizeLog;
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
        public static byte[] Zip(string value)
        {
            using(var stream=new MemoryStream())
            { using(var gzip=new GZipStream(stream,System.IO.Compression.CompressionLevel.Fastest,true)) { var bytes=Encoding.UTF8.GetBytes(value);gzip.Write(bytes,0,bytes.Length); }return stream.ToArray(); }
        }
        public static string Unzip(byte[] bytes)
        {
            using(var input=new MemoryStream(bytes)) using(var gzip=new GZipStream(input,CompressionMode.Decompress)) using(var output=new MemoryStream())
            {
                var chunk=new byte[4096];int read;
                while((read=gzip.Read(chunk,0,chunk.Length))>0) { if(output.Length+read>400000)throw new InvalidDataException("Packet too large");output.Write(chunk,0,read); }
                return Encoding.UTF8.GetString(output.ToArray());
            }
        }
        void Update()
        {
            if(game==null)return;
            TickRoomDirectory();UpdateBrowserPage();
            // A failed/disconnected session must never leave solo guns harmless.
            game.Player.LocalDamageEnabled=!Connected||IsHost;
            bool menuButton=Pressed(XRNode.LeftHand,XRUsages.menuButton)||Pressed(XRNode.LeftHand,XRUsages.primaryButton);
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
                { nextPoseSend=Time.unscaledTime+.05f;var pose=LocalPose();var message=new Message{kind="pose",pose=pose};if(IsHost){players[manager.LocalClientId]=pose;RecordHead(manager.LocalClientId,pose.head);Broadcast(message);}else Send(0,message); }
                if(IsHost&&Time.unscaledTime>=nextSnapshot)
                { nextSnapshot=Time.unscaledTime+.125f;PublishLobby();if(manager.ConnectedClientsIds.Count>1)Broadcast(new Message{kind="world",world=game.CaptureNetworkFrame(),playerIds=new List<ulong>(players.Keys).ToArray()}); }
            }
            if(menuOpen&&Time.unscaledTime>=nextMenuLabels){nextMenuLabels=Time.unscaledTime+.1f;
            RefreshMenuLabels();}
            if(menuOpen||resultsPointer)MenuInput();else pointer.enabled=false;
        }
        void RefreshMenuLabels()
        {
            roomText.text=Connected?"Room: "+roomCode+"   Players: "+(IsHost?manager.ConnectedClientsIds.Count:players.Count+1):"Play with friends";
            statusText.text=status;codeText.text="ROOM CODE: "+(Connected?roomCode:enteredCode);voiceText.text=voiceStatus;
            difficultyText.text="DIFFICULTY: "+game.Session.difficulty.ToString().ToUpperInvariant();
            soundText.text="EFFECTS "+Mathf.RoundToInt(game.EffectsVolume*100)+"%";voiceVolumeText.text="VOICE "+Mathf.RoundToInt(game.VoiceVolume*100)+"%";
            courseText.text=game.SelectedCourse==0?"START: FIRST COMPATIBLE":"START COURSE "+game.SelectedCourse+" / "+game.CourseCount;
            for(int i=0;i<6;i++)
            {
                themeNames[i].text=(game.Session.enabled[i]?"[X] ":"[ ] ")+WormRules.MissionName((WormMission)i,false);
                themeNames[i].color=game.Session.enabled[i]?Color.white:new Color(.5f,.6f,.65f);
                themeModes[i].text=game.Session.modes[i]==WormRoomMode.Cooperative?"CO-OP":"PVP";
            }
            if(!string.IsNullOrEmpty(game.MenuError))statusText.text=game.MenuError;
            UpdateLobbyLabels();
        }
        static bool Pressed(XRNode node,InputFeatureUsage<bool> feature) { var device=InputDevices.GetDeviceAtXRNode(node);return device.TryGetFeatureValue(feature,out bool value)&&value; }
        static bool Trigger(XRNode node) { var device=InputDevices.GetDeviceAtXRNode(node);return device.TryGetFeatureValue(XRUsages.trigger,out float value)&&value>.6f; }
        void SetMenu(bool open,bool force=false)
        {
            if(!open&&game.AtMainMenu&&!force)return;
            menuOpen=open;menu.SetActive(open);game.Player.InputBlocked=open;game.Player.SetSelectorMode(open||resultsPointer);
            triggerHeld=Trigger(XRNode.RightHand);
            if(!open)pointer.enabled=false;
            if(!game.Player.IsVR) { Cursor.lockState=CursorLockMode.None;Cursor.visible=true; }
            if(open){bool enter=lobbyMenuScene!=SceneManager.GetActiveScene().handle.GetRawData();if(WormLobbyBillboard.Place(menu.transform,game.Player,enter))lobbyMenuScene=SceneManager.GetActiveScene().handle.GetRawData();else{menu.transform.localScale=Vector3.one*.0015f;var camera=game.Player.View;menu.transform.SetPositionAndRotation(camera.position+camera.forward*2.6f,camera.rotation);}}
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
                if(hover!=null)hover.GetComponent<Image>().color=new Color(.07f,.16f,.24f);
                hover=found;if(hover!=null)hover.GetComponent<Image>().color=new Color(.15f,.44f,.56f);
            }
            if(pressed&&!triggerHeld&&found!=null)buttons[found]();triggerHeld=pressed;
        }
        Text Label(Transform parent,string name,string text,Vector2 position,Vector2 size,int fontSize)
        {
            if(parent==menu.transform&&pageParent!=null)parent=pageParent;
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=size;rect.anchoredPosition=position;
            var label=go.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=fontSize;label.alignment=TextAnchor.MiddleCenter;label.color=Color.white;label.text=text;label.raycastTarget=false;return label;
        }
        Text Button(string caption,Vector2 position,Vector2 size,Action action)
        {
            var go=new GameObject(caption,typeof(RectTransform),typeof(Image));go.transform.SetParent(pageParent??menu.transform,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=size;rect.anchoredPosition=position;
            go.GetComponent<Image>().color=new Color(.07f,.16f,.24f);var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(size.x,size.y,8);collider.isTrigger=true;
            buttons.Add(collider,action);return Label(go.transform,"Label",caption,Vector2.zero,size,24);
        }
        void CreateMenu()
        {
            menu=new GameObject("Main menu",typeof(RectTransform),typeof(Canvas));menu.transform.SetParent(transform,false);menu.transform.localScale=Vector3.one*.002f;
            menu.GetComponent<RectTransform>().sizeDelta=new Vector2(1200,1000);menu.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var background=new GameObject("Menu background",typeof(RectTransform),typeof(Image));background.transform.SetParent(menu.transform,false);background.GetComponent<RectTransform>().sizeDelta=new Vector2(1220,1000);background.GetComponent<Image>().color=new Color(.018f,.035f,.055f,.98f);background.GetComponent<Image>().raycastTarget=false;
            Label(menu.transform,"Title","WORM / RIFT  -  PLAY YOUR WAY",new Vector2(0,445),new Vector2(1160,55),32);
            statusText=Label(menu.transform,"Status",status,new Vector2(0,390),new Vector2(1150,55),20);
            tabHost=Button("HOST",new Vector2(-300,325),new Vector2(530,50),()=>{joinTab=false;UpdateBrowserPage(true);});tabJoin=Button("JOIN",new Vector2(300,325),new Vector2(530,50),ShowJoinTab);
            hostPage=Page("Host settings and room lobby",menu.transform).gameObject;pageParent=hostPage.transform;
            Button("",new Vector2(-330,270),new Vector2(420,55),()=>{if(!Connected||IsHost)game.Session.difficulty=(WormDifficulty)(((int)game.Session.difficulty+1)%3);});
            difficultyText=Label(menu.transform,"Difficulty","",new Vector2(-330,270),new Vector2(410,50),23);
            Button("",new Vector2(-330,205),new Vector2(420,55),()=>{if(!Connected||IsHost)game.SelectedCourse=(game.SelectedCourse+1)%(game.CourseCount+1);});
            courseText=Label(menu.transform,"Course","",new Vector2(-330,205),new Vector2(410,50),23);
            Label(menu.transform,"Themes heading","THEMES TO PLAY                     MODE",new Vector2(-330,145),new Vector2(470,40),21);
            for(int i=0;i<6;i++)
            {
                int theme=i;float y=90-i*56;
                Button("",new Vector2(-380,y),new Vector2(320,48),()=>{if(!Connected||IsHost)game.Session.enabled[theme]=!game.Session.enabled[theme];});
                themeNames[i]=Label(menu.transform,"Theme "+i,"",new Vector2(-380,y),new Vector2(310,44),22);
                Button("",new Vector2(-150,y),new Vector2(115,48),()=>{if(!Connected||IsHost)game.Session.modes[theme]=game.Session.modes[theme]==WormRoomMode.Cooperative?WormRoomMode.PlayerVersusPlayer:WormRoomMode.Cooperative;});
                themeModes[i]=Label(menu.transform,"Mode "+i,"",new Vector2(-150,y),new Vector2(110,44),21);
            }
            Button("",new Vector2(-436,-275),new Vector2(208,50),game.CycleEffectsVolume);soundText=Label(menu.transform,"Effects volume","EFFECTS 100%",new Vector2(-436,-275),new Vector2(200,45),20);Button("",new Vector2(-224,-275),new Vector2(208,50),game.CycleVoiceVolume);voiceVolumeText=Label(menu.transform,"Voice volume","VOICE 100%",new Vector2(-224,-275),new Vector2(200,45),20);
            Button("START SOLO",new Vector2(-330,-345),new Vector2(420,60),()=>{Leave(false);if(game.StartSelectedSession(true))SetMenu(false);else status=game.MenuError;});
            roomText=Label(menu.transform,"Room","ONLINE ROOM",new Vector2(200,270),new Vector2(360,45),20);
            expectedText=Button("PLAYERS: 2",new Vector2(470,270),new Vector2(180,45),()=>{if(!Connected||IsHost){room.Expected=room.Expected%8+1;if(room.Expected<2)room.Expected=2;PublishLobby();}});
            codeText=Label(menu.transform,"Code","ROOM CODE:",new Vector2(290,210),new Vector2(560,55),25);
            const string keys="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            for(int i=0;i<keys.Length;i++){char key=keys[i];roomKeypad.Add(Button(key.ToString(),new Vector2(65+i%9*56,145-i/9*55),new Vector2(48,46),()=>{if(enteredCode.Length<12)enteredCode+=key;}).transform.parent.gameObject);}
            rosterText=Label(menu.transform,"Lobby players","",new Vector2(290,61),new Vector2(550,236),17);rosterText.alignment=TextAnchor.UpperLeft;rosterText.supportRichText=true;
            readyButtonText=Button("DELETE",new Vector2(145,-85),new Vector2(200,50),ReadyOrDelete);
            Button("MIC ON / OFF",new Vector2(410,-85),new Vector2(230,50),ToggleVoice);
            voiceText=Label(menu.transform,"Voice",voiceStatus,new Vector2(290,-145),new Vector2(560,45),20);
            publicText=Button("[X] SHOW IN OPEN GAMES",new Vector2(290,-195),new Vector2(490,40),()=>{if(!Connected||IsHost){publicRoom=!publicRoom;nextDirectoryUpdate=0;UpdateBrowserPage(true);}});
            roomHint=Label(menu.transform,"Room hint","",new Vector2(290,-240),new Vector2(560,40),16);
            hostButtonText=Button("CREATE ROOM",new Vector2(145,-285),new Vector2(230,60),Host);
            joinButtonText=Button("JOIN",new Vector2(415,-285),new Vector2(200,60),()=>{if(Connected){Leave(false);SetMenu(true);}else ShowJoinTab();});
            resumeButtonText=Button("RESUME / CLOSE",new Vector2(290,-355),new Vector2(490,55),()=>SetMenu(false));
            pageParent=null;CreateBrowserMenu();UpdateBrowserPage(true);RefreshMenuLabels();AdaptWideMenu();menu.SetActive(false);
        }
        async void Heartbeat(){try{await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);}catch(Exception e){Debug.LogWarning("Room name heartbeat: "+e.Message);}}
        void ReleaseDirectory(){string old=lobbyId;lobbyId="";if(!string.IsNullOrEmpty(old))_ = WormRoomDirectory.Delete(old);}
        void OnApplicationPause(bool paused) { WormVoice.SetPaused(paused); }
        void OnDestroy()
        {
            if(game!=null&&game.Player!=null)game.Player.ShotTraced-=LocalShot;
            if(game!=null&&game.Player!=null)game.Player.ShotResolved-=LocalShotResolved;
            WormVoice.Talking-=PeerTalking;
            Leave(false);if(manager!=null)WormSwarm.DestroyOwned(manager.gameObject);if(pointerMaterial!=null)WormSwarm.DestroyOwned(pointerMaterial);
        }
    }
    // Friendly room codes resolve to Relay's generated allocation code through Lobby.
    public static partial class WormRoomDirectory
    {
        const int RelayCodeLength=6;
        static string Name(string code)=>"AlienMissionsV7-"+code;
        static Task<QueryResponse> Find(string code)=>Query(new QueryLobbiesOptions{Count=10,Filters=new List<QueryFilter>{new QueryFilter(QueryFilter.FieldOptions.Name,Name(code),QueryFilter.OpOptions.EQ)}});
        public static async Task<string> Create(string code,string relay,Dictionary<string,DataObject> metadata=null)
        {
            var existing=await Find(code);if(existing.Results.Count>0)throw new InvalidOperationException("That room code is in use. Choose another.");
            var roomData=metadata??new Dictionary<string,DataObject>();roomData["relay"]=new DataObject(DataObject.VisibilityOptions.Public,relay);
            var lobby=await LobbyService.Instance.CreateLobbyAsync(Name(code),WormSessionSettings.MaxPlayers,new CreateLobbyOptions{IsPrivate=false,Data=roomData});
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
    public static class WormVoiceActivity
    {
        public static readonly Dictionary<ulong,bool> Speaking=new Dictionary<ulong,bool>();
        public static void SetSpeaking(ulong id,bool active,bool self=false) { Speaking[id]=active; }
        public static void ForgetSpeaking(ulong id,bool self=false) { Speaking.Remove(id); }
    }
    static class WormVoiceLog
    {
        public static void Line(string category,string message) { Debug.Log("["+category+"] "+message); }
        public static void Warn(string category,string message) { Debug.LogWarning("["+category+"] "+message); }
    }
}


