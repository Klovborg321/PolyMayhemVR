using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    [CreateAssetMenu(menuName="Mayhem VR/Stage List")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormStageList")]
    public sealed class MayhemStageList : ScriptableObject
    {
        [Tooltip("Full scene asset paths, in campaign order. Register scenes with Mayhem VR > Stages > Register Open Scene.")]
        public List<string> scenes=new List<string>();
        public List<MayhemCourseDefinition> rules=new List<MayhemCourseDefinition>();
        public MayhemCourseDefinition RuleFor(string path){foreach(var rule in rules)if(rule.scene==path)return rule;return MayhemCourseRules.DefaultFor(path);}
        public string SceneForLevel(int level)=>level>0&&level<=scenes.Count?scenes[level-1]:null;
    }
}
