using System;
using System.IO;
using UnityEngine;
namespace MayhemVR
{
    public enum MayhemDifficulty {Easy,Normal,Hard}
    public sealed class MayhemAlienAwareness
    {
        public bool Alerted{get;private set;}public float Exposure{get;private set;}float memory;
        public static int RequiredPlayers(int alive,MayhemDifficulty difficulty)=>difficulty==MayhemDifficulty.Easy?alive:(alive+1)/2;
        public static float Delay(MayhemDifficulty difficulty)=>difficulty==MayhemDifficulty.Hard?1:3;
        /// <summary>Raised by an alarm (a player took the aliens' flag): the alien knows where to search straight away.</summary>
        public void Alert(){Alerted=true;memory=3;}
        public void Tick(float dt,int visible,int alive,MayhemDifficulty difficulty){if(alive<=0){Alerted=false;Exposure=memory=0;return;}if(!Alerted){Exposure=visible>=RequiredPlayers(alive,difficulty)?Exposure+Mathf.Max(0,dt):0;if(Exposure+.00001f>=Delay(difficulty)){Alerted=true;memory=3;}}if(Alerted){memory=visible>0?3:Mathf.Max(0,memory-dt);if(memory<=0){Alerted=false;Exposure=0;}}}
    }
    [Serializable]public sealed class MayhemSessionSettings
    {
        public const int ThemeCount=13,MaxPlayers=8,ZombieWaves=5,ZombiesPerWave=20,FootballGoals=3;
        public const float ReplaySeconds=5;
        public MayhemDifficulty difficulty=MayhemDifficulty.Normal;
        public bool sound=true;
        [Tooltip("Laps per race; 0 uses the track's own number.")]public int raceLaps;
        [Tooltip("Round wins that end the game and take everyone back to the lobby (first to this many).")]public int roundsToWin=3;
        public int RoundsToWin=>roundsToWin>0?roundsToWin:3;
        public bool[] enabled={true,true,true,true,true,true,true,true,true,true,true,true,true};
        public bool[] courses=System.Array.Empty<bool>();
        public int[] courseThemes=Array.Empty<int>(),courseModes=Array.Empty<int>(),courseOrder=Array.Empty<int>();
        public void EnsureCourses(int count){if(courses.Length!=count){var next=new bool[count];for(int i=0;i<count;i++)next[i]=i<courses.Length?courses[i]:true;courses=next;}if(courseThemes.Length!=count){var next=new int[count];for(int i=0;i<count;i++)next[i]=i<courseThemes.Length?courseThemes[i]:-1;courseThemes=next;}if(courseModes.Length!=count)Array.Resize(ref courseModes,count);NormalizeOrder();}
        public void NormalizeOrder(){var ordered=new System.Collections.Generic.List<int>();foreach(int course in courseOrder)if(course>0&&course<=courses.Length&&courses[course-1]&&!ordered.Contains(course))ordered.Add(course);for(int i=1;i<=courses.Length;i++)if(courses[i-1]&&!ordered.Contains(i))ordered.Add(i);courseOrder=ordered.ToArray();}
        public void SetCourse(int course,bool selected){if(course<1||course>courses.Length)return;courses[course-1]=selected;NormalizeOrder();}
        public MayhemMission CourseTheme(int course)=>course>0&&course<=courseThemes.Length?(MayhemMission)courseThemes[course-1]:MayhemMission.Random;
        public MayhemRoomMode CourseMode(int course)=>course>0&&course<=courseModes.Length?(MayhemRoomMode)courseModes[course-1]:MayhemRoomMode.Cooperative;

        public bool AllowsCourse(int course)=>course>0&&(course>courses.Length||courses[course-1]);
        public MayhemRoomMode[] modes=new[]{MayhemRoomMode.Cooperative,MayhemRoomMode.Cooperative,MayhemRoomMode.Cooperative,MayhemRoomMode.Cooperative,MayhemRoomMode.Cooperative,MayhemRoomMode.Cooperative,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer,MayhemRoomMode.PlayerVersusPlayer};
        public float EnemySpeed=>difficulty==MayhemDifficulty.Easy?.75f:difficulty==MayhemDifficulty.Hard?1.25f:1;
        public float FireInterval=>difficulty==MayhemDifficulty.Easy?1.45f:difficulty==MayhemDifficulty.Hard?.75f:1;
        public bool AnyEnabled {get{foreach(bool value in enabled)if(value)return true;return false;}}
        public bool Allows(MayhemMission mission)=>mission>=0&&(int)mission<ThemeCount&&enabled[(int)mission];
        public static MayhemMission NamedTheme(string path)
        {
            var name=Path.GetFileNameWithoutExtension(path??"").ToLowerInvariant();
            string[] suffixes={"invasion","flag","sabotage","convoy","football","zombies","deathmatch","race","fastestlap","elimination","battlerace","teamrace","checkpoints"};
            for(int i=0;i<suffixes.Length;i++)if(name.EndsWith("_"+suffixes[i],StringComparison.Ordinal))return (MayhemMission)i;
            return MayhemMission.Random;
        }
        public static bool CourseAllows(string path,MayhemMission theme)=>MayhemCourseRules.DefaultFor(path).Allows(theme);
    }
}
