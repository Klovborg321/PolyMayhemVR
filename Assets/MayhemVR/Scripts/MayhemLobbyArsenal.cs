using System;using System.Linq;using System.Collections.Generic;using UnityEngine;using UnityEngine.UI;
namespace MayhemVR {
 [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormLobbyArsenal")]
    public sealed class MayhemLobbyArsenal:MonoBehaviour {
  public Transform practiceSpawn;public Transform[] displays=Array.Empty<Transform>();public MayhemPracticeTarget[] targets=Array.Empty<MayhemPracticeTarget>();MayhemWeaponPickupModels models;bool initialized;MayhemMultiplayer connection;readonly List<Collider> registered=new List<Collider>();
  public void Initialize(MayhemGame game){if(initialized)return;initialized=true;connection=game.Multiplayer;TidySigns();models=new MayhemWeaponPickupModels();for(int i=0;i<Mathf.Min(displays.Length,MayhemRules.WeaponCount);i++){int weapon=i;models.Build(displays[i],(WeaponKind)i);models.BakeDisplay(displays[i]);var go=new GameObject("Try "+MayhemRules.WeaponName((WeaponKind)i),typeof(RectTransform),typeof(Canvas),typeof(Image));go.transform.SetParent(displays[i],false);go.transform.localPosition=new Vector3(0,-.55f,-.5f);go.transform.localScale=Vector3.one*.004f;go.GetComponent<RectTransform>().sizeDelta=new Vector2(500,95);go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;go.GetComponent<Image>().color=new Color(.9f,.96f,.96f);var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(500,95,5);collider.isTrigger=true;registered.Add(collider);game.Multiplayer.RegisterAction(collider,()=>game.BeginLobbyPractice((WeaponKind)weapon));var textGo=new GameObject("Weapon label",typeof(RectTransform),typeof(Text));textGo.transform.SetParent(go.transform,false);textGo.GetComponent<RectTransform>().sizeDelta=new Vector2(480,90);var text=textGo.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=32;text.alignment=TextAnchor.MiddleCenter;text.color=new Color(.05f,.14f,.2f);text.text=MayhemRules.WeaponName((WeaponKind)i);}}
  // Clean range signage: short title, one hint line, small target counters that don't overlap the title.
  void TidySigns(){foreach(var text in FindObjectsByType<TextMesh>(FindObjectsInactive.Include)){if(text.text=="PRACTICE RANGE"){var p=text.transform.position;text.transform.position=new Vector3(p.x,4.35f,p.z);text.characterSize=.15f;}else if(text.text.StartsWith("LEFT MENU")){var p=text.transform.position;text.transform.position=new Vector3(p.x,3.75f,p.z);text.text="B / Y  NEXT WEAPON";text.characterSize=.055f;}else continue;text.GetComponent<MayhemWorldLabel>()?.Refresh();}
   foreach(var target in targets)if(target!=null&&target.counter!=null){target.counter.transform.localPosition=new Vector3(0,1.15f,0);target.counter.characterSize=.08f;}}
  void OnDestroy(){if(connection!=null)foreach(var collider in registered)connection.UnregisterAction(collider);models?.Dispose();}
 }
 public sealed partial class MayhemGame {
  bool lobbyPractice;MayhemLobbyArsenal lobbyArsenal;public bool LobbyPractice=>lobbyPractice&&InLobbyScene;
  void SetupLobbyArsenal(){lobbyArsenal=InLobbyScene?UnityEngine.Object.FindAnyObjectByType<MayhemLobbyArsenal>():null;if(lobbyArsenal!=null)lobbyArsenal.Initialize(this);}
  public void BeginLobbyPractice(WeaponKind weapon){if(!InLobbyScene)return;if(lobbyArsenal==null)SetupLobbyArsenal();if(lobbyArsenal==null||lobbyArsenal.practiceSpawn==null)return;lobbyPractice=true;player.PracticeMode=true;player.EquippedWeapon=weapon;player.SetPaddleMode(false);multiplayer.CloseForMatch();practiceSince=Time.unscaledTime;
   // Picking a weapon (board or counter) always puts the player inside the range; walking back out ends practice.
   if(!RangeContains(0))player.Teleport(lobbyArsenal.practiceSpawn.position,lobbyArsenal.practiceSpawn.eulerAngles.y);
   player.MovementEnabled=true;player.MovementBounds=cityBounds;player.RestrictMovementToBounds=false;RefreshLobbyControls();}
  // The weapon only fires past the counter, between the range walls.
  public bool InPracticeRange=>RangeContains(0);
  float practiceSince;
  bool RangeContains(float margin){if(player==null)return false;var p=player.transform.position;if(lobbyArsenal!=null&&lobbyArsenal.practiceSpawn!=null)p+=new Vector3(21,0,6)-lobbyArsenal.practiceSpawn.position;return p.x>12.9f-margin&&p.x<29.1f+margin&&p.z>2.8f-margin&&p.z<23.8f+margin;}
  public void StopLobbyPractice(){if(!lobbyPractice)return;lobbyPractice=false;player.PracticeMode=false;explosives?.Clear();player.MovementBounds=cityBounds;player.RestrictMovementToBounds=false;player.MovementEnabled=InLobbyScene;player.ShootingEnabled=false;player.MenuLocomotion=AtMainMenu&&InLobbyScene;var board=UnityEngine.Object.FindAnyObjectByType<MayhemLobbyBillboard>();if(board!=null&&board.playerSpawn!=null)player.Teleport(board.playerSpawn.position,board.playerSpawn.eulerAngles.y);}
  public void RefreshLobbyControls(){if(player==null)return;player.MenuLocomotion=AtMainMenu&&InLobbyScene;if(AtMainMenu){player.MovementEnabled=InLobbyScene;player.ShootingEnabled=LobbyPractice&&multiplayer!=null&&!multiplayer.MenuOpen&&InPracticeRange;if(InLobbyScene)player.GroundedOnly=true;}}
  void TickLobbyPractice(){UpdateCourseAudio();if(lobbyArsenal==null&&InLobbyScene)SetupLobbyArsenal();hudCanvas.gameObject.SetActive(false);vitalsCanvas.gameObject.SetActive(false);resultCanvas.gameObject.SetActive(false);flagAlertCanvas.gameObject.SetActive(false);feedbackCanvas.gameObject.SetActive(false);bool active=LobbyPractice&&!multiplayer.MenuOpen;
   // Left the range (1.5 m past the counter or a wall): practice ends, back at the board with the menu showing.
   if(active&&Time.unscaledTime-practiceSince>1.5f&&!RangeContains(1.5f)){StopLobbyPractice();if(AtMainMenu&&!multiplayer.MenuOpen)multiplayer.ShowMenu();return;}
   RefreshLobbyControls();if(active){player.GroundedOnly=true;explosives.Tick(Time.deltaTime);}}
 }
}
