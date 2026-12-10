using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Vivox;
using UnityEngine;

namespace MayhemVR
{
    public static class MayhemVoice
    {
        /// <summary>Off disables room voice.</summary>
        public static bool Enabled = true;
        /// <summary>In a room's Vivox channel right now.</summary>
        public static bool Active { get; private set; }
        /// <summary>A player started / stopped talking (player number in the room).</summary>
        public static event Action<ulong, bool> Talking;
        /// <summary>Is this player muted by me (asked when they come into the channel).</summary>
        public static Func<ulong, bool> IsPlayerMuted;



        static bool initialized, muted, paused;
        // ---- the echo test: Vivox sends your own voice back to you (player settings: TEST MYSELF)
        static string echo; static bool echoLoggedIn;
        /// <summary>Echo test: what is happening (shown on the settings page / your test copy's tag).</summary>
        public static string EchoStatus { get; private set; } = "";
        /// <summary>Echo test: Vivox hears you speaking right now.</summary>
        public static bool EchoTalking { get; private set; }

        /// <summary>Starts the echo test: whatever you say comes back to you from Vivox's servers about a second later.</summary>
        static int echoVersion;
        static bool echoWanted;
        static VivoxParticipant echoParticipant;
        static Action echoSpeech;
        static void ForgetEchoParticipant()
        {
            if (echoParticipant != null && echoSpeech != null) echoParticipant.ParticipantSpeechDetected -= echoSpeech;
            echoParticipant = null; echoSpeech = null;
        }
        public static async void StartEcho()
        {
            if (echoWanted) return;
            echoWanted = true;
            int requested = ++echoVersion;
            EchoStatus = "Connecting to Vivox...";
            await roomLifecycle.WaitAsync();
            string joining = null;
            try
            {
                if (!echoWanted || requested != echoVersion) return;
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                    UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
                await MayhemMultiplayer.SignIn();
                if (!echoWanted || requested != echoVersion) return;
                if (!initialized)
                {
                    await VivoxService.Instance.InitializeAsync();
                    VivoxService.Instance.ParticipantAddedToChannel += Added;
                    VivoxService.Instance.ParticipantRemovedFromChannel += Removed;
                    initialized = true;
                }
                if (!echoWanted || requested != echoVersion) return;
                if (!VivoxService.Instance.IsLoggedIn)
                {
                    await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = "0", EnableTTS = false });
                    echoLoggedIn = true; loggedAs = 0;
                }
                if (!echoWanted || requested != echoVersion) return;
                joining = "worms_echo_" + Clean(Unity.Services.Authentication.AuthenticationService.Instance.PlayerId ?? "me");
                echo = joining;
                await VivoxService.Instance.JoinEchoChannelAsync(joining, ChatCapability.AudioOnly);
                if (!echoWanted || requested != echoVersion)
                {
                    await VivoxService.Instance.LeaveChannelAsync(joining);
                    if (echo == joining) echo = null;
                    ForgetEchoParticipant();
                    return;
                }
                Apply();
                EchoStatus = muted ? "Vivox OK - your mic is OFF (unmute to hear yourself)" : "Vivox OK - speak and you hear yourself";
                MayhemVoiceLog.Line("Vivox", "[Voice] Vivox echo test: on (" + joining + ")");
            }
            catch (Exception error)
            {
                if (joining != null)
                {
                    try { await VivoxService.Instance.LeaveChannelAsync(joining); } catch (Exception) { }
                    if (echo == joining) echo = null;
                }
                ForgetEchoParticipant();
                if (requested == echoVersion) { echoWanted = false; EchoStatus = "Vivox not available: " + error.Message; }
                MayhemVoiceLog.Warn("Vivox", "[Voice] Vivox echo test failed: " + error.GetType().Name + ": " + error.Message);
            }
            finally { roomLifecycle.Release(); }
        }
        /// <summary>Invalidates pending starts before waiting for their SDK work.</summary>
        public static async void StopEcho()
        {
            echoWanted = false; int requested = ++echoVersion;
            EchoTalking = false; EchoStatus = "";
            await roomLifecycle.WaitAsync();
            try
            {
                if (requested != echoVersion && echoWanted) return;
                string name = echo; echo = null; ForgetEchoParticipant();
                if (!initialized) return;
                if (name != null) await VivoxService.Instance.LeaveChannelAsync(name);
                if (echoLoggedIn && channel == null && VivoxService.Instance.IsLoggedIn)
                { await VivoxService.Instance.LogoutAsync(); loggedAs = ulong.MaxValue; }
                echoLoggedIn = false;
                MayhemVoiceLog.Line("Vivox", "[Voice] Vivox echo test: off");
            }
            catch (Exception error) { MayhemVoiceLog.Warn("Vivox", "[Voice] Vivox echo stop: " + error.Message); }
            finally { roomLifecycle.Release(); }
        }
        static string Clean(string s) { var sb = new System.Text.StringBuilder(); foreach (char c in s) if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c); return sb.ToString(); }
        static string channel; static ulong loggedAs = ulong.MaxValue; static int version;
        // A previous room must finish logging out before the next room can log in.
        static readonly System.Threading.SemaphoreSlim roomLifecycle = new System.Threading.SemaphoreSlim(1, 1);
        static readonly Dictionary<ulong, VivoxParticipant> peers = new Dictionary<ulong, VivoxParticipant>();
        static readonly Dictionary<ulong, Action> peerSpeech = new Dictionary<ulong, Action>();
        static readonly Dictionary<ulong, bool> peerDetected = new Dictionary<ulong, bool>();
        // Self speech is telemetry-only: the public Talking event continues to describe remote players.
        static VivoxParticipant selfParticipant;
        static Action selfSpeech;
        static bool selfDetected;
        static void ForgetSelfParticipant()
        {
            if (selfParticipant != null && selfSpeech != null) selfParticipant.ParticipantSpeechDetected -= selfSpeech;
            selfParticipant = null; selfSpeech = null;
            selfDetected = false;
            if (loggedAs != ulong.MaxValue) MayhemVoiceActivity.ForgetSpeaking(loggedAs, true);
        }
        static void ForgetPeer(ulong id)
        {
            if (peers.TryGetValue(id, out var participant) && peerSpeech.TryGetValue(id, out var speech))
                participant.ParticipantSpeechDetected -= speech;
            peerSpeech.Remove(id); peers.Remove(id);
            peerDetected.Remove(id);
            ReportPeerSpeaking(id, null);
        }
        static void ForgetPeers()
        {
            foreach (var id in new List<ulong>(peers.Keys)) ForgetPeer(id);
            ForgetSelfParticipant();
        }

        // Event-cached speech state: mute/pause/sound changes never poll SDK participant getters.
        static void ReportSelfSpeaking()
        {
            if (loggedAs == ulong.MaxValue) return;
            var p = selfParticipant;
            MayhemVoiceActivity.SetSpeaking(loggedAs,
                Active && !muted && !paused && p != null && selfDetected, true);
        }
        static void ReportPeerSpeaking(ulong id, VivoxParticipant p)
        {

            MayhemVoiceActivity.SetSpeaking(id, IsSpeaking(id));
        }
        internal static bool IsSpeaking(ulong id)
        {
            bool blocked = IsPlayerMuted != null && IsPlayerMuted(id);
            return Active && !paused && !blocked && peerDetected.TryGetValue(id, out bool detected) && detected;
        }
        static void ReportSpeaking()
        {
            ReportSelfSpeaking();
            foreach (var pair in peers) ReportPeerSpeaking(pair.Key, pair.Value);
        }

        /// <summary>Vivox state in one line (game log).</summary>
        public static string Describe()
        {
            string s = "init=" + initialized + " active=" + Active + " channel=" + channel + " loggedAs=" + (loggedAs == ulong.MaxValue ? "-" : loggedAs.ToString()) + " peers=[" + string.Join(",", peers.Keys) + "] muted=" + muted + " paused=" + paused;
            try { if (initialized) s += " loggedIn=" + VivoxService.Instance.IsLoggedIn + " channels=" + VivoxService.Instance.ActiveChannels.Count; } catch (Exception e) { s += " (" + e.Message + ")"; }
            return s;
        }
        public static bool IsJoined(string room,ulong me)
        {
            if(!initialized || !Active || string.IsNullOrEmpty(room) || loggedAs!=me || channel!=ChannelName(room))return false;
            try{return VivoxService.Instance.IsLoggedIn && VivoxService.Instance.ActiveChannels.ContainsKey(channel);}
            catch{return false;}
        }

        /// <summary>The Vivox channel this client is in (null when none).</summary>
        public static string CurrentChannel => Active ? channel : null;
        /// <summary>The Vivox channel name used for a room (and team) key.</summary>
        public static string ChannelFor(string room, bool positional) => ChannelName(room) + (positional ? "_3d" : "");
        /// <summary>Re-applies mic and speaker state, e.g. after the game's SOUND setting changed.</summary>
        public static void RefreshOutput() => Apply();
        /// <summary>Voice-chat volume, 0 (muted) to 1 (normal).</summary>
        public static float OutputVolume = 1;
        static bool channelPositional;
        /// <summary>Moves the local listener/speaker in a positional (in-match) channel so voices come from avatars.</summary>
        public static void UpdatePosition(Vector3 position, Vector3 forward, Vector3 up)
        {
            if (!initialized || !Active || !channelPositional || channel == null) return;
            try { VivoxService.Instance.Set3DPosition(position, position, forward, up, channel); }
            catch (Exception e) { MayhemVoiceLog.Warn("Vivox", "[Voice] 3D position: " + e.Message); }
        }

        /// <summary>Joins the room's voice channel as player 'me'. False when Vivox cannot be used.
        /// Positional channels are used during matches: voices are heard from the speaker's avatar.</summary>
        public static async Task<bool> Join(string room, ulong me, bool positional = false)
        {
            if (!Enabled || string.IsNullOrEmpty(room)) return false;
            int v = ++version;
            echoWanted = false; ++echoVersion;
            await roomLifecycle.WaitAsync();
            try
            {
                if (v != version) return false;
                await MayhemMultiplayer.SignIn();
                if (v != version) return false;
                if (!initialized)
                {
                    await VivoxService.Instance.InitializeAsync();
                    VivoxService.Instance.ParticipantAddedToChannel += Added;
                    VivoxService.Instance.ParticipantRemovedFromChannel += Removed;
                    initialized = true;
                }
                // a new player number (another host after the host left): logged in again under the new number
                if (echo != null) { await VivoxService.Instance.LeaveChannelAsync(echo); echo = null; ForgetEchoParticipant(); EchoStatus = ""; EchoTalking = false; }
                if (VivoxService.Instance.IsLoggedIn && loggedAs != me)
                {
                    await VivoxService.Instance.LeaveAllChannelsAsync(); channel = null; ForgetPeers();
                    await VivoxService.Instance.LogoutAsync();
                }
                if (!VivoxService.Instance.IsLoggedIn)
                {
                    await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = me.ToString(), EnableTTS = false });
                    loggedAs = me; echoLoggedIn = false;
                }
                if (v != version) return false;   // (left / joined somewhere else meanwhile)
                Apply();   // apply the mic mute now, before the join: otherwise the first channel briefly hears an open mic
                string name = ChannelFor(room, positional);
                if (channel != null && channel != name) { Active = false; await VivoxService.Instance.LeaveChannelAsync(channel); channel = null; ForgetPeers(); }
                if(channel!=null && !VivoxService.Instance.ActiveChannels.ContainsKey(channel)){channel=null;ForgetPeers();}
                if (channel == null)
                {
                    // Initial participant events arrive before the SDK join task completes.
                    channel = name; channelPositional = positional;
                    try
                    {
                        // Audible to 120 m, full volume within 6 m, gentle fade: team-mates across the map stay faintly audible.
                        if (positional) await VivoxService.Instance.JoinPositionalChannelAsync(name, ChatCapability.AudioOnly, new Channel3DProperties(120, 6, 0.6f, AudioFadeModel.InverseByDistance));
                        else await VivoxService.Instance.JoinGroupChannelAsync(name, ChatCapability.AudioOnly);
                    }
                    catch
                    {
                        if (channel == name) channel = null;
                        ForgetPeers();
                        try { if (VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.LeaveChannelAsync(name); }
                        catch (Exception cleanup) { MayhemVoiceLog.Warn("Vivox", "Partial voice join cleanup failed: " + cleanup.Message); }
                        throw;
                    }
                }
                if (v != version) return false;
                Active = true;
                Apply();
                MayhemVoiceLog.Line("Vivox", "" + ("[Voice] Vivox: in the room's voice channel " + name + " as player " + me));
                return true;
            }
            catch (Exception e)
            {
                MayhemVoiceLog.Warn("Vivox", "" + ("[Voice] Vivox not available (" + e.GetType().Name + ": " + e.Message + ") - voice unavailable"));
                if (v == version) { Active = false; ReportSpeaking(); }
                return false;
            }
            finally { roomLifecycle.Release(); }
        }

        /// <summary>Out of the room's voice (left the room / quit).</summary>
        public static async void Leave()
        {
            version++;
            bool was = Active; Active = false;
            foreach (var id in new List<ulong>(peers.Keys)) Talking?.Invoke(id, false);
            ForgetPeers();
            await roomLifecycle.WaitAsync();
            try
            {
                if (!initialized) return;
                // (the echo test still running: only the room's channel is left, StopEcho logs out later)
                if (echo != null) { if (channel != null) await VivoxService.Instance.LeaveChannelAsync(channel); channel = null; echoLoggedIn = true; }
                else
                {
                    if (channel != null) { await VivoxService.Instance.LeaveAllChannelsAsync(); channel = null; }
                    if (VivoxService.Instance.IsLoggedIn) { await VivoxService.Instance.LogoutAsync(); loggedAs = ulong.MaxValue; }
                }
                if (was) MayhemVoiceLog.Line("Vivox", "" + ("[Voice] Vivox: left the room's voice"));
            }
            catch (Exception e) { MayhemVoiceLog.Warn("Vivox", "" + ("[Voice] Vivox leave: " + e.Message)); }
            finally { roomLifecycle.Release(); }
        }

        /// <summary>My microphone off / on.</summary>
        public static void SetMuted(bool value) { muted = value; Apply(); }
        /// <summary>The app paused (headset off): nothing heard, nothing sent.</summary>
        public static void SetPaused(bool value) { paused = value; Apply(); }
        /// <summary>Somebody muted / unmuted just for me.</summary>
        public static void MutePlayer(ulong who, bool value)
        {
            if (!peers.TryGetValue(who, out var p) || p == null) return;
            try { if (value) p.MutePlayerLocally(); else p.UnmutePlayerLocally(); } catch (Exception) { }
            if (value) { MayhemVoiceActivity.ForgetSpeaking(who); Talking?.Invoke(who, false); }
            else ReportPeerSpeaking(who, p);
        }


        static void Apply()
        {
            // Managed device-control work only; Vivox native capture/encode/mix is outside this scope.
            ReportSpeaking();

            if (!initialized) return;
            try
            {
                if (muted || paused) VivoxService.Instance.MuteInputDevice(); else VivoxService.Instance.UnmuteInputDevice();
                // what I hear: the menu's VOICE volume (sound effects have their own EFFECTS volume)
                float sound = OutputVolume;
                if (paused || sound <= .001f) VivoxService.Instance.MuteOutputDevice();
                else
                {
                    VivoxService.Instance.UnmuteOutputDevice();
                    // Vivox output volume: -50..+50, 0 = normal (dB-like) - full setting = normal, half = -6
                    VivoxService.Instance.SetOutputDeviceVolume(Mathf.Clamp(Mathf.RoundToInt(20f * Mathf.Log10(sound)), -50, 0));
                }
            }
            catch (Exception e) { MayhemVoiceLog.Warn("Vivox", "" + ("[Voice] Vivox mute: " + e.Message)); }
        }

        static void Added(VivoxParticipant p)
        {
            // (the echo test: my own voice detected there lights my test copy's talking sign)
            if (p != null && p.IsSelf && echo != null && p.ChannelName == echo)
            {
                if (echoParticipant != p)
                {
                    ForgetEchoParticipant(); echoParticipant = p;
                    echoSpeech = () => { if (echoWanted && echoParticipant == p && echo == p.ChannelName) EchoTalking = p.SpeechDetected; };
                    p.ParticipantSpeechDetected += echoSpeech;
                }
                return;
            }
            if (p != null && p.IsSelf && p.ChannelName == channel)
            {
                if (selfParticipant != p)
                {
                    ForgetSelfParticipant(); selfParticipant = p; selfDetected = p.SpeechDetected;
                    selfSpeech = () =>
                    {
                        if (selfParticipant == p && p.ChannelName == channel)
                        { selfDetected = p.SpeechDetected; ReportSelfSpeaking(); }
                    };
                    p.ParticipantSpeechDetected += selfSpeech;
                }
                ReportSelfSpeaking();
                return;
            }
            if (p != null && !p.IsSelf && (p.ChannelName != channel || !ulong.TryParse(p.DisplayName, out _))) MayhemVoiceLog.Warn("Vivox", "voice: participant IGNORED - name '" + p.DisplayName + "' channel " + p.ChannelName + " (mine " + channel + ")");
            if (p == null || p.IsSelf || p.ChannelName != channel || !ulong.TryParse(p.DisplayName, out ulong id)) return;
            if (peers.TryGetValue(id, out var existing) && existing == p) return;
            ForgetPeer(id);
            peers[id] = p;
            peerDetected[id] = p.SpeechDetected;
            MayhemVoiceLog.Line("Vivox", "voice: player " + id + " is in my voice channel " + p.ChannelName + " (" + Describe() + ")");
            Action speech = () =>
            {
                if (peers.TryGetValue(id, out var current) && current == p && p.ChannelName == channel)
                { peerDetected[id] = p.SpeechDetected; ReportPeerSpeaking(id, p); Talking?.Invoke(id, IsSpeaking(id)); }
            };
            peerSpeech[id] = speech;
            p.ParticipantSpeechDetected += speech;
            if (IsPlayerMuted != null && IsPlayerMuted(id)) MutePlayer(id, true);
            else ReportPeerSpeaking(id, p);
        }
        static void Removed(VivoxParticipant p)
        {
            if (p != null && p == selfParticipant) { ForgetSelfParticipant(); return; }
            if (p == null || p.IsSelf || !ulong.TryParse(p.DisplayName, out ulong id)) return;
            if (peers.TryGetValue(id, out var known) && known == p) { ForgetPeer(id); Talking?.Invoke(id, false); MayhemVoiceLog.Line("Vivox", "voice: player " + id + " left my voice channel"); }
        }

        // (Vivox channel names: letters, digits and a few signs only)
        static string ChannelName(string room)
        {
            var sb = new System.Text.StringBuilder("worms_");
            foreach (char c in room) if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            return sb.Length > 180 ? sb.ToString(0, 180) : sb.ToString();
        }
    }
}


