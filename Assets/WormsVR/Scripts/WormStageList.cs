using System.Collections.Generic;
using UnityEngine;
namespace WormsVR
{
    [CreateAssetMenu(menuName="Worms VR/Stage List")]
    public sealed class WormStageList : ScriptableObject
    {
        [Tooltip("Full scene asset paths, in campaign order. Register scenes with Worms VR > Stages > Register Open Scene.")]
        public List<string> scenes=new List<string>();
        public string SceneForLevel(int level)=>level>0&&level<=scenes.Count?scenes[level-1]:null;
    }
}
