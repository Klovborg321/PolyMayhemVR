using System;using System.Collections.Generic;using UnityEngine;using UnityEngine.UI;
namespace MayhemVR {
 public sealed partial class MayhemMultiplayer {
  static readonly Color Ink=new Color(.07f,.14f,.22f),Paper=new Color(.94f,.965f,.98f),Selected=new Color(.63f,.88f,.86f);
  readonly List<GameObject> tabPages=new List<GameObject>();readonly Dictionary<Collider,Color> controlColours=new Dictionary<Collider,Color>();
  readonly List<Text> mapCards=new List<Text>();readonly List<Text> partyCards=new List<Text>();
  Text[] navLabels;Text mapPageLabel,footer,partyHeading,codeEntry,volumeEffects,volumeVoice,volumeMusic;
  GameObject offlinePanel,onlinePanel,keyPage;Text onlineStart,soloButtonText,voiceStatusLabel,nameButton,partyNameButton;int activeMenuTab,mapPage,detailTab;float nextTabRefresh;bool editingHostCode,editingName;string enteredName="";
  const int SetupTab=0,PlayTab=1,JoinTab=2,SoundTab=3,ArsenalTab=4;
  readonly List<GameObject> selectedRows=new List<GameObject>();readonly List<Text> selectedNames=new List<Text>(),courseThemeLabels=new List<Text>(),courseModeLabels=new List<Text>(),removeCourseLabels=new List<Text>();
  readonly int[] rowCourses=new int[10];Text setupDifficulty,emptyRotation,emptyAvailable,availableHeading;int selectedPage;GameObject selectedPrevious,selectedNext,availablePrevious,availableNext;
  GameObject themePopup;readonly List<Text> themeOptions=new List<Text>();int popupCourse;
  public int MenuTab=>activeMenuTab;
  Sprite controlSprite;
  Sprite RoundedControl(){if(controlSprite!=null)return controlSprite;var texture=new Texture2D(48,48,TextureFormat.RGBA32,false);texture.name="Lobby rounded controls";for(int y=0;y<48;y++)for(int x=0;x<48;x++){float dx=Mathf.Max(0,Mathf.Abs(x-23.5f)-13.5f),dy=Mathf.Max(0,Mathf.Abs(y-23.5f)-13.5f);texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(10.5f-Mathf.Sqrt(dx*dx+dy*dy))));}texture.Apply();controlSprite=Sprite.Create(texture,new Rect(0,0,48,48),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));return controlSprite;}
  Color NormalControlColor(Collider collider)=>controlColours.TryGetValue(collider,out var c)?c:Color.white;
  Text Caption(string name,string text,float x,float y,float w,float h,int font=30){var t=Label(menu.transform,name,text,new Vector2(x,y),new Vector2(w,h),font);t.color=Ink;t.supportRichText=false;return t;}
  Text Control(string caption,float x,float y,float w,float h,Action action,int font=30){var text=Button(caption,new Vector2(x,y),new Vector2(w,h),()=>{action();nextTabRefresh=0;RefreshTabbedLabels(true);});text.fontSize=font;text.color=Ink;text.supportRichText=false;var image=text.transform.parent.GetComponent<Image>();image.sprite=RoundedControl();image.type=Image.Type.Sliced;image.color=Color.white;controlColours[image.GetComponent<Collider>()]=Color.white;return text;}
  void Tint(Text text,bool selected){if(text==null)return;var image=text.transform.parent.GetComponent<Image>();if(image==null)return;var colour=selected?Selected:Color.white;controlColours[image.GetComponent<Collider>()]=colour;if(image.GetComponent<Collider>()!=hover)image.color=colour;}
  bool CanConfigure=>!Connected||IsHost;
  void Changed(){game.NormalizeSessionRules();game.ClearMenuError();if(IsHost)PublishLobby();}
  void SelectMenuTab(int tab){activeMenuTab=Mathf.Clamp(tab,0,4);CloseThemePopup();if(keyPage!=null)keyPage.SetActive(false);nextTabRefresh=0;RefreshTabbedLabels(true);}
  GameObject NewPanel(string name){return Page(name,pageParent??menu.transform).gameObject;}
  void CreateTabbedMenu(){
   game.Session.EnsureCourses(game.CourseCount);game.NormalizeSessionRules();
   menu=new GameObject("Arcade lobby - tabbed board",typeof(RectTransform),typeof(Canvas),typeof(Image));menu.transform.SetParent(transform,false);menu.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;menu.GetComponent<RectTransform>().sizeDelta=new Vector2(1280,800);menu.GetComponent<Image>().color=Paper;menu.transform.localScale=Vector3.one*.0028f;
   Caption("Title","POLY MAYHEM",0,352,1180,66,44);
   navLabels=new Text[5];string[] tabs={"GAMES","MY LOBBY","ONLINE","SOUND","PRACTICE"};
   for(int i=0;i<tabs.Length;i++){int index=i;navLabels[i]=Control(tabs[i],-492+i*246,263,232,76,()=>{if(index==JoinTab)joinFilter=null;SelectMenuTab(index);},28);tabPages.Add(Page(tabs[i]+" page",menu.transform).gameObject);}
   // The old map-rotation setup is kept (hidden) because the round logic still reads the session it edits; the
   // GAMES tab now shows the arcade board, which fills that session for the picked game.
   var setupHolder=Page("Map rotation setup (hidden)",menu.transform);setupHolder.gameObject.SetActive(false);CreateArcadeBoard(tabPages[SetupTab].transform);
   pageParent=setupHolder;mapPageLabel=Caption("Selected maps heading","SELECTED MAPS",-440,168,300,46,24);Caption("Theme heading","THEME",-155,168,250,46,24);Caption("Mode heading","PLAY MODE",70,168,170,46,24);availableHeading=Caption("Available maps heading","AVAILABLE MAPS",452,168,294,46,24);
   for(int i=0;i<10;i++){int slot=i;pageParent=Page("Selected map row "+i,setupHolder);selectedRows.Add(pageParent.gameObject);float y=111-i*44;var name=Caption("Map name","",-440,y,300,40,22);name.alignment=TextAnchor.MiddleLeft;selectedNames.Add(name);courseThemeLabels.Add(Control("",-155,y,250,40,()=>OpenCourseTheme(rowCourses[slot]),22));courseModeLabels.Add(Control("",70,y,170,40,()=>ToggleCourseMode(rowCourses[slot]),22));removeCourseLabels.Add(Control("X",202,y,64,40,()=>RemoveCourse(rowCourses[slot]),22));}
   pageParent=setupHolder;
   for(int i=0;i<10;i++){int slot=i;mapCards.Add(Control("",452,111-i*44,294,40,()=>AddAvailableCourse(slot),22));}
   emptyRotation=Caption("Empty rotation","Click a map on the right to add it",-200,90,790,60,25);emptyAvailable=Caption("All maps selected","All maps are in your rotation",452,60,294,95,24);
   Control("CLEAR ROTATION",-440,-348,300,52,()=>{if(CanConfigure){Array.Fill(game.Session.courses,false);selectedPage=mapPage=0;Changed();}},24);
   setupDifficulty=Control("",-85,-348,330,52,()=>{if(CanConfigure){game.Session.difficulty=(MayhemDifficulty)(((int)game.Session.difficulty+1)%3);Changed();}},24);
   selectedPrevious=Control("<",125,-348,55,52,()=>{selectedPage=Mathf.Max(0,selectedPage-1);},28).transform.parent.gameObject;selectedNext=Control(">",202,-348,55,52,()=>{selectedPage++;},28).transform.parent.gameObject;
   Control("ADD ALL",452,-348,294,52,()=>{if(CanConfigure){for(int course=1;course<=game.CourseCount;course++)game.Session.SetCourse(course,true);Changed();}},24);
   availablePrevious=Control("<",365,-296,115,40,()=>{mapPage=Mathf.Max(0,mapPage-1);},26).transform.parent.gameObject;availableNext=Control(">",537,-296,115,40,()=>{mapPage++;},26).transform.parent.gameObject;
   pageParent=tabPages[PlayTab].transform;offlinePanel=NewPanel("Solo or host");pageParent=offlinePanel.transform;
   soloButtonText=Control("PLAY SOLO",-310,115,560,104,()=>{if(!game.AtMainMenu){CloseForMatch();return;}if(game.StartSelectedSession(true))SetMenu(false);else status=game.MenuError;},36);hostButtonText=Control("CREATE ROOM",310,115,560,104,()=>{if(!game.AtMainMenu)game.ReturnToMenu();else Host();},36);
   unstuckSolo=Control("UNSTUCK",0,-10,560,80,Unstuck,30).transform.parent.gameObject;
   expectedText=Caption("Expected","",0,0,10,10,10);expectedText.gameObject.SetActive(false);
   lobbyNoRoom=NewPanel("No lobby yet");pageParent=lobbyNoRoom.transform;Caption("No lobby","You are not in an online lobby yet.",0,150,1160,60,34);Caption("No lobby hint","Pick a game on GAMES, then OPEN ONLINE LOBBY to host one,\nor FIND LOBBIES to join friends playing it.",0,55,1160,110,28);pageParent=offlinePanel.transform;
   publicText=Control("",-310,-130,560,82,()=>{if(CanConfigure){publicRoom=!publicRoom;PublishLobby();}});Control("SET ROOM CODE",310,-130,560,82,()=>OpenCode(true));
   codeText=Caption("Room code","",-310,-246,560,72,28);nameButton=Control("",310,-246,560,72,OpenName,28);
   pageParent=tabPages[PlayTab].transform;onlinePanel=NewPanel("Joined party");pageParent=onlinePanel.transform;
   partyHeading=Caption("Party","",0,180,1160,56,30);
   unstuckOnline=Control("UNSTUCK",0,-205,370,52,Unstuck,24).transform.parent.gameObject;
   CreateArcadeLobby(onlinePanel.transform);pageParent=onlinePanel.transform;
   readyButtonText=Control("CHANGE GAME",-400,-263,350,76,()=>{if(IsHost&&!game.AtMainMenu){game.ReturnToMenu();return;}if(IsHost&&game.AtMainMenu){arcadeDetail=PickedGame!=null;SelectMenuTab(SetupTab);}},30);onlineStart=Control("START MATCH",0,-263,390,76,()=>{if(game.AtMainMenu)StartRoom();else CloseForMatch();},32);Control("LEAVE",420,-263,310,76,()=>Leave(true));
   pageParent=tabPages[JoinTab].transform;joinHeading=Caption("Online heading","",0,196,1160,50,30);
   Caption("Open lobbies heading","OPEN LOBBIES",-300,140,560,40,24);
   for(int i=0;i<3;i++){int row=i;roomRows.Add(Control("",-300,70-i*100,560,88,()=>{SelectOpenRoom(roomPage*3+row);},26));}
   Control("<",-490,-236,100,56,()=>roomPage=Mathf.Max(0,roomPage-1),30);Control(">",-110,-236,100,56,()=>roomPage=Mathf.Min(Mathf.Max(0,(foundRooms.Count-1)/3),roomPage+1),30);
   detailsText=Caption("Selected lobby","",-300,-236,260,56,20);
   joinHost=Control("HOST A NEW LOBBY",330,120,520,96,OpenArcadeLobby,32);
   Control("JOIN SELECTED LOBBY",330,10,520,84,JoinSelectedRoom,28);
   Control("JOIN BY CODE",330,-90,520,76,()=>OpenCode(false),26);
   Control("REFRESH",200,-185,260,64,SearchRooms,24);Control("BACK",460,-185,260,64,()=>{arcadeDetail=PickedGame!=null;SelectMenuTab(SetupTab);},24);
   browserStatus=Caption("Search status","",0,-300,1160,46,24);
   pageParent=tabPages[SoundTab].transform;Caption("Music title","MUSIC",-330,150,480,72,32);Control("-",40,150,110,82,()=>game.AdjustMusicVolume(-.25f),38);volumeMusic=Caption("Music value","",270,150,240,82,36);Control("+",490,150,110,82,()=>game.AdjustMusicVolume(.25f),38);
   Caption("Effects title","GAME SOUND",-330,50,480,72,32);Control("-",40,50,110,82,()=>game.AdjustEffectsVolume(-.25f),38);volumeEffects=Caption("Effects value","",270,50,240,82,36);Control("+",490,50,110,82,()=>game.AdjustEffectsVolume(.25f),38);
   Caption("Voice title","VOICE VOLUME",-330,-65,480,72,32);Control("-",40,-65,110,82,()=>game.AdjustVoiceVolume(-.25f),38);volumeVoice=Caption("Voice value","",270,-65,240,82,36);Control("+",490,-65,110,82,()=>game.AdjustVoiceVolume(.25f),38);
   voiceText=Control("MIC MUTED",0,-214,850,90,ToggleVoice,32);voiceStatusLabel=Caption("Voice connection status","",0,-315,1160,76,25);
   pageParent=tabPages[ArsenalTab].transform;Caption("Arsenal heading","GUN VENDOR / FREE PRACTICE RANGE",0,168,1160,65,33);
   for(int i=0;i<MayhemRules.WeaponCount;i++){var weapon=(WeaponKind)i;Control(MayhemRules.WeaponName(weapon),-310+i%2*620,81-i/2*99,560,82,()=>game.BeginLobbyPractice(weapon),29);}
   Caption("Practice hint","Unlimited practice ammo. Left menu button returns here.",0,-304,1160,52,26);
   pageParent=null;footer=Caption("Status","",0,-348,1160,62,26);
   keyPage=Page("Room code keyboard",menu.transform).gameObject;pageParent=keyPage.transform;codeEntry=Caption("Enter code","",0,165,1160,65,36);
   const string keys="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";for(int i=0;i<keys.Length;i++){char key=keys[i];Control(key.ToString(),-480+i%9*120,70-i/9*83,104,70,()=>{if(editingName){if(enteredName.Length<16)enteredName+=key;}else if(enteredCode.Length<12)enteredCode+=key;},34);}
   Control("DELETE",-440,-293,240,72,()=>{if(editingName){if(enteredName.Length>0)enteredName=enteredName.Substring(0,enteredName.Length-1);}else if(enteredCode.Length>0)enteredCode=enteredCode.Substring(0,enteredCode.Length-1);});Control("SPACE",-160,-293,260,72,()=>{if(editingName&&enteredName.Length>0&&enteredName.Length<16&&!enteredName.EndsWith(" "))enteredName+=" ";});Control("BACK",140,-293,240,72,()=>keyPage.SetActive(false));Control("DONE",440,-293,240,72,()=>{keyPage.SetActive(false);if(editingName){SaveName();return;}if(!editingHostCode)Join();});pageParent=null;keyPage.SetActive(false);CreateThemePopup();RefreshTabbedLabels(true);menu.SetActive(false);
  }
  /// <summary>Shows only the tabs that make sense now, centred: GAMES, MY LOBBY (when in one), ONLINE (not in a
  /// lobby), SOUND, PRACTICE (lobby room only). During a round: MY LOBBY and SOUND.</summary>
  void LayoutNav(bool keyboard)
  {
   bool menuTime=game.AtMainMenu;var show=new bool[navLabels.Length];
   show[SetupTab]=menuTime;show[PlayTab]=Connected||!menuTime;show[JoinTab]=menuTime&&!Connected;show[SoundTab]=true;show[ArsenalTab]=menuTime&&game.InLobbyScene;
   if(!show[activeMenuTab]){activeMenuTab=menuTime?SetupTab:PlayTab;for(int i=0;i<navLabels.Length;i++)tabPages[i].SetActive(!keyboard&&activeMenuTab==i);}
   int count=0;foreach(bool b in show)if(b)count++;int slot=0;
   for(int i=0;i<navLabels.Length;i++){var button=navLabels[i].transform.parent;button.gameObject.SetActive(show[i]&&!keyboard);if(!show[i])continue;button.GetComponent<RectTransform>().anchoredPosition=new Vector2((slot-(count-1)*.5f)*246,263);slot++;Tint(navLabels[i],activeMenuTab==i);}
  }
  static string ThemeTitle(MayhemMission theme){string[] titles={"Alien Invasion","Capture the Flag","Generators","Convoy","Paddleball","Zombie Breach","Deathmatch","Race","Fastest Lap","Elimination","Battle Race","Team Race","Checkpoint Rush"};return theme==MayhemMission.Random?"Random theme":titles[Mathf.Clamp((int)theme,0,titles.Length-1)];}
  List<int> AvailableCourses(){var result=new List<int>();for(int course=1;course<=game.CourseCount;course++)if(!game.Session.AllowsCourse(course))result.Add(course);return result;}
  void AddAvailableCourse(int slot){if(!CanConfigure)return;var available=AvailableCourses();int index=mapPage*10+slot;if(index>=available.Count)return;game.Session.SetCourse(available[index],true);CloseThemePopup();Changed();}
  void RemoveCourse(int course){if(!CanConfigure||course<1)return;game.Session.SetCourse(course,false);CloseThemePopup();Changed();}
  void ToggleCourseMode(int course){if(!CanConfigure||course<1||MayhemCourseRules.FixedMode(game.Session.CourseTheme(course),out _))return;game.Session.courseModes[course-1]=1-game.Session.courseModes[course-1];Changed();}
  void RefreshCourseSetup(){var selected=game.Session.courseOrder;var available=AvailableCourses();selectedPage=Mathf.Clamp(selectedPage,0,Mathf.Max(0,(selected.Length-1)/10));mapPage=Mathf.Clamp(mapPage,0,Mathf.Max(0,(available.Count-1)/10));for(int row=0;row<10;row++){int index=selectedPage*10+row;bool exists=index<selected.Length;selectedRows[row].SetActive(exists);rowCourses[row]=exists?selected[index]:0;if(exists){int course=selected[index];selectedNames[row].text=course.ToString("00")+"  "+game.CourseTitle(course);var rule=game.CourseRule(course);var theme=game.Session.CourseTheme(course);courseThemeLabels[row].text=ThemeTitle(theme)+(rule.missions.Length>1?"  v":"");courseThemeLabels[row].transform.parent.GetComponent<BoxCollider>().enabled=CanConfigure&&rule.missions.Length>1;bool locked=MayhemCourseRules.FixedMode(theme,out _);courseModeLabels[row].text=game.Session.CourseMode(course)==MayhemRoomMode.Cooperative?"CO-OP":"PVP";courseModeLabels[row].transform.parent.GetComponent<BoxCollider>().enabled=CanConfigure&&!locked;courseModeLabels[row].color=locked?new Color(.38f,.46f,.5f):Ink;removeCourseLabels[row].transform.parent.GetComponent<BoxCollider>().enabled=CanConfigure;}index=mapPage*10+row;mapCards[row].transform.parent.gameObject.SetActive(index<available.Count);if(index<available.Count){int course=available[index];mapCards[row].text=course.ToString("00")+"  "+game.CourseTitle(course)+"  +";mapCards[row].transform.parent.GetComponent<BoxCollider>().enabled=CanConfigure;}}
   emptyRotation.gameObject.SetActive(selected.Length==0);emptyAvailable.gameObject.SetActive(available.Count==0);mapPageLabel.text="SELECTED MAPS / "+selected.Length;availableHeading.text="AVAILABLE MAPS / "+available.Count;selectedPrevious.SetActive(selected.Length>10);selectedNext.SetActive(selected.Length>10);availablePrevious.SetActive(available.Count>10);availableNext.SetActive(available.Count>10);setupDifficulty.text="DIFFICULTY: "+game.Session.difficulty.ToString().ToUpperInvariant();
  }
  void CreateThemePopup(){themePopup=Page("Theme dropdown",menu.transform).gameObject;pageParent=themePopup.transform;var dismiss=Control("",0,-65,1240,550,CloseThemePopup);dismiss.transform.parent.localPosition+=Vector3.back*20;dismiss.transform.parent.GetComponent<Image>().color=new Color(0,0,0,0);controlColours[dismiss.transform.parent.GetComponent<Collider>()]=new Color(0,0,0,0);for(int i=0;i<8;i++){int option=i;var label=Control("",0,0,290,50,()=>ChooseCourseTheme(option),24);label.transform.parent.localPosition+=Vector3.back*40;themeOptions.Add(label);}pageParent=null;themePopup.SetActive(false);}
  void OpenCourseTheme(int course){if(!CanConfigure||course<1||game.CourseRule(course).missions.Length<2)return;popupCourse=course;var choices=game.CourseRule(course).missions;int count=choices.Length+1;int row=Array.IndexOf(rowCourses,course);float height=count*54;float centre=Mathf.Clamp(111-row*44-height*.5f-25,-315+height*.5f,150-height*.5f);for(int i=0;i<themeOptions.Count;i++){bool exists=i<count;themeOptions[i].transform.parent.gameObject.SetActive(exists);if(exists){var rect=themeOptions[i].transform.parent.GetComponent<RectTransform>();rect.anchoredPosition=new Vector2(-155,centre+height*.5f-27-i*54);var theme=i==0?MayhemMission.Random:choices[i-1];themeOptions[i].text=ThemeTitle(theme);Tint(themeOptions[i],theme==game.Session.CourseTheme(course));}}themePopup.SetActive(true);}
  void ChooseCourseTheme(int option){if(!CanConfigure||popupCourse<1)return;var choices=game.CourseRule(popupCourse).missions;if(option<0||option>choices.Length)return;game.Session.courseThemes[popupCourse-1]=(int)(option==0?MayhemMission.Random:choices[option-1]);CloseThemePopup();Changed();}
  void CloseThemePopup(){popupCourse=0;if(themePopup!=null)themePopup.SetActive(false);}
  void OpenCode(bool host){CloseThemePopup();editingName=false;editingHostCode=host;keyPage.SetActive(true);nextTabRefresh=0;}
  void OpenName(){CloseThemePopup();editingName=true;enteredName=SavedName;keyPage.SetActive(true);nextTabRefresh=0;}
  const string NameKey="Mayhem.PlayerName";
  static string SavedName=>MayhemRoomDirectory.Clean(PlayerPrefs.GetString(NameKey,""),16).Trim();
  /// <summary>Stores the name typed in the lobby and tells the room, so the party list and race results use it.</summary>
  void SaveName(){string name=MayhemRoomDirectory.Clean(enteredName,16).Trim();PlayerPrefs.SetString(NameKey,name);PlayerPrefs.Save();editingName=false;if(Connected){playerNames[LocalId]=LocalDisplayName;if(IsHost)PublishLobby();else Send(0,new Message{kind="hello",displayName=LocalDisplayName});}nextTabRefresh=0;}
  void RefreshTabbedLabels(bool force=false){
   if(menu==null||navLabels==null||!force&&Time.unscaledTime<nextTabRefresh)return;nextTabRefresh=Time.unscaledTime+.3f;bool keyboard=keyPage!=null&&keyPage.activeSelf;
   for(int i=0;i<navLabels.Length;i++){tabPages[i].SetActive(!keyboard&&activeMenuTab==i);Tint(navLabels[i],activeMenuTab==i);}
   footer.gameObject.SetActive(!keyboard&&activeMenuTab!=JoinTab);footer.text=busy||joining||status.Contains("failed:")||status.StartsWith("Wait for ")||status.StartsWith("Disconnected")||status.StartsWith("Connection lost")||status.StartsWith("Join timed out")||!string.IsNullOrEmpty(game.MenuError)?(string.IsNullOrEmpty(game.MenuError)?status:game.MenuError):"";footer.gameObject.SetActive(footer.gameObject.activeSelf&&footer.text.Length>0);LayoutNav(keyboard);
   RefreshCourseSetup();RefreshArcade(keyboard);
   unstuckSolo.SetActive(!game.AtMainMenu);unstuckOnline.SetActive(!game.AtMainMenu);soloButtonText.text=game.AtMainMenu?"PLAY SOLO":"RESUME";hostButtonText.text=game.AtMainMenu?"CREATE ROOM":"BACK TO LOBBY";offlinePanel.SetActive(!Connected);onlinePanel.SetActive(Connected);expectedText.text=room.Expected+" / 8";publicText.text=publicRoom?"PUBLIC ROOM":"PRIVATE ROOM";codeText.text="ROOM CODE: "+(enteredCode.Length>0?enteredCode:"AUTOMATIC");nameButton.text="YOUR NAME: "+LocalDisplayName;
   if(Connected)onlineStart.text=!game.AtMainMenu?"RESUME":IsHost?"START ROUND":"HOST STARTS";
   for(int i=0;i<roomRows.Count;i++){int n=roomPage*3+i;roomRows[i].transform.parent.gameObject.SetActive(n<foundRooms.Count||i==0);roomRows[i].text=n<foundRooms.Count?foundRooms[n].host+"'s lobby\n"+(string.IsNullOrEmpty(foundRooms[n].arcade)||!string.IsNullOrEmpty(joinFilter)?"":MayhemArcade.Title(foundRooms[n].arcade)+"  /  ")+foundRooms[n].free+" spots free":searching?"Looking...":"No open lobbies yet";Tint(roomRows[i],n==selectedRoom);}
   browserStatus.text=searching?"Looking for games...":status;
   detailsText.text=foundRooms.Count>3?"page "+(roomPage+1)+" / "+((foundRooms.Count+2)/3):"";
   joinHeading.text=PickedGame!=null&&!string.IsNullOrEmpty(joinFilter)?"PLAY "+PickedGame.title+" ONLINE":"PLAY ONLINE";joinHost.text=PickedGame!=null?"HOST A NEW LOBBY":"PICK A GAME FIRST";
   voiceStatusLabel.text=Connected?voiceStatus:"Join a room to use voice chat.";volumeEffects.text=Mathf.RoundToInt(game.EffectsVolume*100)+"%";volumeMusic.text=Mathf.RoundToInt(game.MusicVolume*100)+"%";volumeVoice.text=Mathf.RoundToInt(game.VoiceVolume*100)+"%";voiceText.text=micMuted?"MIC MUTED":"MIC ON";if(keyboard)codeEntry.text=editingName?"YOUR NAME: "+enteredName+"_":(editingHostCode?"YOUR ROOM CODE: ":"JOIN CODE: ")+enteredCode;
  }
 }
}
