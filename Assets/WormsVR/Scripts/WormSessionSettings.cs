using System;
using System.IO;
using UnityEngine;
namespace WormsVR
{
    public enum WormDifficulty {Easy,Normal,Hard}
    [Serializable]public sealed class WormSessionSettings
    {
        public const int ThemeCount=6,MaxPlayers=8,ZombieWaves=5,ZombiesPerWave=20,FootballGoals=3;
        public const float ReplaySeconds=5;
        public WormDifficulty difficulty=WormDifficulty.Normal;
        public bool sound=true;
        public bool[] enabled={true,true,true,true,true,true};
        public WormRoomMode[] modes=new WormRoomMode[ThemeCount];
        public float EnemySpeed=>difficulty==WormDifficulty.Easy?.75f:difficulty==WormDifficulty.Hard?1.25f:1;
        public float FireInterval=>difficulty==WormDifficulty.Easy?1.45f:difficulty==WormDifficulty.Hard?.75f:1;
        public bool AnyEnabled {get{foreach(bool value in enabled)if(value)return true;return false;}}
        public bool Allows(WormMission mission)=>mission>=0&&(int)mission<ThemeCount&&enabled[(int)mission];
        public static WormMission NamedTheme(string path)
        {
            var name=Path.GetFileNameWithoutExtension(path??"").ToLowerInvariant();
            string[] suffixes={"invasion","flag","sabotage","convoy","football","zombies"};
            for(int i=0;i<suffixes.Length;i++)if(name.EndsWith("_"+suffixes[i],StringComparison.Ordinal))return (WormMission)i;
            return WormMission.Random;
        }
        public static bool CourseAllows(string path,WormMission theme)=>NamedTheme(path)==WormMission.Random||NamedTheme(path)==theme;
    }
}
