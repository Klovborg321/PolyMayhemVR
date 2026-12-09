using System;using System.IO;using UnityEngine;
namespace MayhemVR {
 [Serializable]public sealed class MayhemCourseDefinition {
  public string scene,displayName;public bool flying,lowFlagAliens;public MayhemMission[] missions=Array.Empty<MayhemMission>();
  public bool Allows(MayhemMission mission)=>Array.IndexOf(missions,mission)>=0;
  public string BoardHint=>Allows(MayhemMission.Race)?"DRIVE / RACE MODES":flying?"FLY / INVASION, CONVOY, GENERATORS":Allows(MayhemMission.Football)?"JUMP / PADDLEBALL ONLY":Allows(MayhemMission.Zombies)?"JUMP / ZOMBIES ONLY":"JUMP / CAPTURE THE FLAG + DEATHMATCH";
 }
 public static class MayhemCourseRules {
  public static int StageNumber(string path){var name=Path.GetFileNameWithoutExtension(path??"");if(name.StartsWith("Stage_",StringComparison.OrdinalIgnoreCase)){var number=name.Substring(6).Split('_')[0];if(int.TryParse(number,out int n))return n;}return name.Equals("MayhemCity",StringComparison.OrdinalIgnoreCase)?1:0;}
  public static MayhemCourseDefinition DefaultFor(string path){int n=StageNumber(path);var names=new[]{"City Centre","Old Town","Desert Outpost","Paddle Stadium","Scrapyard","Farmland Village","Ravine Farmsteads","Highland Hamlet","Construction Site","Forest Settlement","Canyon Rally","Palm Beach","Alpine Pass","Frost Forest","Neon Skyway","Downtown","Summit Switchbacks","Dark Corners"};return new MayhemCourseDefinition{scene=path,displayName=n>=1&&n<=names.Length?names[n-1]:Path.GetFileNameWithoutExtension(path),flying=n==1,lowFlagAliens=n!=1&&n!=4&&n!=5&&(n<11||n>17),missions=n>=11&&n<=17?new[]{MayhemMission.Race,MayhemMission.FastestLap,MayhemMission.Elimination,MayhemMission.BattleRace,MayhemMission.TeamRace,MayhemMission.CheckpointRush}:n==1?new[]{MayhemMission.Invasion,MayhemMission.Convoy,MayhemMission.Sabotage}:n==4?new[]{MayhemMission.Football}:n==5?new[]{MayhemMission.Zombies}:new[]{MayhemMission.HiddenFlag,MayhemMission.Deathmatch}};}
  public static bool FixedMode(MayhemMission mission,out MayhemRoomMode mode){bool race=MayhemRules.IsRace(mission);mode=mission==MayhemMission.Deathmatch||race?MayhemRoomMode.PlayerVersusPlayer:MayhemRoomMode.Cooperative;return mission==MayhemMission.Deathmatch||mission==MayhemMission.Invasion||race;}
 }
 public sealed partial class MayhemGame {
  public MayhemCourseDefinition CurrentCourseRule=>stages!=null?stages.RuleFor(ActiveScenePath):MayhemCourseRules.DefaultFor(ActiveScenePath);
  public MayhemCourseDefinition CourseRule(int course)=>stages!=null?stages.RuleFor(stages.SceneForLevel(course)):MayhemCourseRules.DefaultFor(ActiveScenePath);
  public bool ThemeAvailable(MayhemMission mission){for(int i=1;i<=CourseCount;i++)if(Session.AllowsCourse(i)&&CourseRule(i).Allows(mission))return true;return false;}
  public bool ThemeRequired(MayhemMission mission){for(int i=1;i<=CourseCount;i++){if(!Session.AllowsCourse(i))continue;var rule=CourseRule(i);if(rule.missions.Length==1&&rule.missions[0]==mission)return true;}return false;}
  public MayhemRoomMode CourseMissionMode(int course,MayhemMission mission)=>MayhemCourseRules.FixedMode(mission,out var mode)?mode:Session.CourseMode(course);
  public void NormalizeSessionRules(){Session.EnsureCourses(CourseCount);Array.Fill(Session.enabled,false);for(int course=1;course<=CourseCount;course++){var rule=CourseRule(course);var theme=Session.CourseTheme(course);if(rule.missions.Length==1)theme=rule.missions[0];else if(theme!=MayhemMission.Random&&!rule.Allows(theme))theme=MayhemMission.Random;Session.courseThemes[course-1]=(int)theme;Session.courseModes[course-1]=Mathf.Clamp(Session.courseModes[course-1],0,1);if(MayhemCourseRules.FixedMode(theme,out var mode))Session.courseModes[course-1]=(int)mode;if(Session.AllowsCourse(course))foreach(var mission in rule.missions)if(theme==MayhemMission.Random||theme==mission)Session.enabled[(int)mission]=true;}for(int i=0;i<MayhemSessionSettings.ThemeCount;i++)if(MayhemCourseRules.FixedMode((MayhemMission)i,out var locked))Session.modes[i]=locked;}

 }
}
