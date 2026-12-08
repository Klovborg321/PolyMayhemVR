using UnityEngine;
namespace MayhemVR {
 [ExecuteAlways,RequireComponent(typeof(TextMesh))][UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormWorldLabel")]
    public sealed class MayhemWorldLabel:MonoBehaviour {
  public Material textMaterial;static Material shared;static int users;bool registered;
  void OnEnable(){if(!registered){registered=true;users++;}Refresh();Font.textureRebuilt-=Rebuilt;Font.textureRebuilt+=Rebuilt;}
  public void Refresh(){var text=GetComponent<TextMesh>();if(text.font==null)return;text.font.RequestCharactersInTexture(text.text,text.fontSize,text.fontStyle);if(shared==null){var shader=textMaterial!=null?textMaterial.shader:Shader.Find("MayhemVR/WorldText");if(shader==null)return;shared=new Material(shader){name="Depth tested world text",hideFlags=HideFlags.HideAndDontSave};}shared.mainTexture=text.font.material.mainTexture;GetComponent<MeshRenderer>().sharedMaterial=shared;}
  void Rebuilt(Font font){var text=GetComponent<TextMesh>();if(shared!=null&&font==text.font)shared.mainTexture=font.material.mainTexture;}
  void OnDisable(){Font.textureRebuilt-=Rebuilt;if(registered){registered=false;users--;}if(users<=0&&shared!=null){MayhemSwarm.DestroyOwned(shared);shared=null;}}
 }
}
