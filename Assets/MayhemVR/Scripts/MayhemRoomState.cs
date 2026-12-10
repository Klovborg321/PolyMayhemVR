using System;
using System.Collections.Generic;
namespace MayhemVR
{
    [Serializable]public sealed class MayhemLobbyFrame
    {public int expected=2;public ulong[] joined,ready;public string[] names;public bool listed=true;public int difficulty,course;public bool[] themes,courses;public int[] modes,courseThemes,courseModes,courseOrder;
    // Arcade lobby: the picked game, its way to play and map (0 = random), and who stands on each spot of the board.
    public string arcade;public int variant,map;public ulong[] seats;
    // Host's race laps (0 = track default) and round wins to end the game (0 from an older host = default).
    public int laps,wins;}
    public sealed class MayhemRoomState
    {
        public int Expected=2;
        readonly HashSet<ulong> ready=new HashSet<ulong>();
        readonly Dictionary<ulong,(string,int)> loaded=new Dictionary<ulong,(string,int)>();
        public void SetReady(ulong id,bool value){if(value)ready.Add(id);else ready.Remove(id);}
        public bool IsReady(ulong id)=>ready.Contains(id);
        public void Remove(ulong id){ready.Remove(id);loaded.Remove(id);}
        public bool CanStart(IReadOnlyList<ulong> joined)
        {return joined.Count>0;} // READY no longer exists in the menu: the host starts when they like (arcade rooms check seats instead)
        public void Loaded(ulong id,string scene,int run){loaded[id]=(scene,run);}
        public bool AllLoaded(IReadOnlyList<ulong> joined,string scene,int run)
        {foreach(var id in joined)if(!loaded.TryGetValue(id,out var stamp)||stamp.Item1!=scene||stamp.Item2!=run)return false;return true;}
        public MayhemLobbyFrame Capture(IReadOnlyList<ulong> joined)=>new MayhemLobbyFrame{expected=Expected,joined=new List<ulong>(joined).ToArray(),ready=new List<ulong>(ready).ToArray()};
        public void Clear(){ready.Clear();loaded.Clear();}
    }
}
