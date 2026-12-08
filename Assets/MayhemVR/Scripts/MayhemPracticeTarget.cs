using System.Collections.Generic;using UnityEngine;
namespace MayhemVR {
 [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormPracticeTarget")]
    public sealed class MayhemPracticeTarget:MonoBehaviour {
  public static readonly List<MayhemPracticeTarget> Active=new List<MayhemPracticeTarget>();public int health=10;public TextMesh counter;float resetAt;
  void OnEnable(){if(!Active.Contains(this))Active.Add(this);}void OnDisable(){Active.Remove(this);}
  public bool Hit(int units){if(health<=0)return false;health=Mathf.Max(0,health-units);if(health==0)resetAt=Time.unscaledTime+2;if(counter!=null)counter.text=health>0?health+" / 10":"NICE SHOT!";return true;}
  void Update(){if(health==0&&Time.unscaledTime>=resetAt){health=10;if(counter!=null)counter.text="10 / 10";}}
 }
}
