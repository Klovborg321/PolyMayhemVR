using System;using System.Collections.Generic;using UnityEngine;using UnityEngine.UI;
namespace MayhemVR {
 /// <summary>One way to play a game on the arcade board, such as "Destroy generators" or "Team race 2v2".</summary>
 public sealed class MayhemArcadeVariant {
  public string label;public MayhemMission mission;public MayhemRoomMode mode;public bool teamDeathmatch;
  public bool Pvp=>mode==MayhemRoomMode.PlayerVersusPlayer;
  public bool Teams=>MayhemRules.TeamPlay(mission,Pvp,teamDeathmatch);
  public bool Solo=>!Pvp||MayhemRules.IsRace(mission);
  public int MinPlayers=>Pvp&&!MayhemRules.IsRace(mission)?2:1;
  public MayhemArcadeVariant(string label,MayhemMission mission,MayhemRoomMode mode,bool teamDeathmatch=false){this.label=label;this.mission=mission;this.mode=mode;this.teamDeathmatch=teamDeathmatch;}
 }
 /// <summary>A tile on the arcade board: a picture, a name and the ways to play it.</summary>
 public sealed class MayhemArcadeGame {
  public string id,title,blurb;public Color colour;public int spots=8;public string pictureScene;public MayhemArcadeVariant[] variants;
 }
 /// <summary>
 /// The games on the arcade board, in board order. To add a game, add one entry here; its picture is
 /// Resources/ArcadeTiles/&lt;id&gt;.png (Mayhem VR > Arcade > Capture Tile Pictures makes one from pictureScene).
 /// A game's maps are every registered map whose rules allow the variant's mission.
 /// </summary>
 public static class MayhemArcade {
  const MayhemRoomMode Coop=MayhemRoomMode.Cooperative,Pvp=MayhemRoomMode.PlayerVersusPlayer;
  public static readonly MayhemArcadeGame[] Games={
   // Solo cockpit campaign: the arcade tile opens the dedicated Apache Strike scene and its five island briefings.
   new MayhemArcadeGame{id="apache",title="APACHE STRIKE",blurb="Pilot an Apache gunship into five fortified island bases. Clear the ridge towers, dodge radar-guided flak and destroy the hidden fuel silos.",colour=new Color(.42f,.72f,.35f),spots=1,pictureScene=ApacheStrikeLauncher.ApacheScenePath,
    variants=new[]{new MayhemArcadeVariant("Solo campaign",MayhemMission.Invasion,Coop)}},
   // Paintball: any walking map except the City and the Scrapyard (the maps whose rules allow Deathmatch).
   new MayhemArcadeGame{id="paintball",title="PAINTBALL",blurb="Two teams, one map, no mercy. Pick any of the countryside and town maps and splat the other side.",colour=new Color(.93f,.45f,.16f),pictureScene="Assets/Scenes/Stage_07.unity",
    variants=new[]{new MayhemArcadeVariant("Team vs team",MayhemMission.Deathmatch,Pvp,true),new MayhemArcadeVariant("Free for all",MayhemMission.Deathmatch,Pvp)}},
   new MayhemArcadeGame{id="aliens",title="ALIEN ATTACK",blurb="Fly over the city and shoot down every alien ship, or find and blow up their generators.",colour=new Color(.35f,.78f,.32f),pictureScene="Assets/Scenes/Stage_01.unity",
    variants=new[]{new MayhemArcadeVariant("Shoot all aliens",MayhemMission.Invasion,Coop),new MayhemArcadeVariant("Destroy generators",MayhemMission.Sabotage,Coop),new MayhemArcadeVariant("Generator battle",MayhemMission.Sabotage,Pvp)}},
   new MayhemArcadeGame{id="flag",title="CAPTURE THE FLAG",blurb="Sneak in, grab the flag and run it home. Play together against the aliens or team against team.",colour=new Color(.25f,.52f,.92f),pictureScene="Assets/Scenes/Stage_06.unity",
    variants=new[]{new MayhemArcadeVariant("Co-op vs aliens",MayhemMission.HiddenFlag,Coop),new MayhemArcadeVariant("Team vs team",MayhemMission.HiddenFlag,Pvp)}},
   new MayhemArcadeGame{id="racing",title="RACING",blurb="Race up to eight cars through the canyon, with boost pads, rockets and mines.",colour=new Color(.92f,.22f,.2f),spots=MayhemRace.MaxCars,pictureScene="Assets/Scenes/Stage_11.unity",
    variants=new[]{new MayhemArcadeVariant("Race",MayhemMission.Race,Pvp),new MayhemArcadeVariant("Fastest lap",MayhemMission.FastestLap,Pvp),new MayhemArcadeVariant("Elimination",MayhemMission.Elimination,Pvp),new MayhemArcadeVariant("Battle race",MayhemMission.BattleRace,Pvp),new MayhemArcadeVariant("Team race",MayhemMission.TeamRace,Pvp),new MayhemArcadeVariant("Checkpoint rush",MayhemMission.CheckpointRush,Pvp)}},
   new MayhemArcadeGame{id="paddle",title="PADDLE BALL",blurb="Smash the giant ball into the other team's goal with your paddle. First to three wins.",colour=new Color(.98f,.78f,.18f),pictureScene="Assets/Scenes/Stage_04_football.unity",
    variants=new[]{new MayhemArcadeVariant("Team vs team",MayhemMission.Football,Pvp),new MayhemArcadeVariant("Co-op",MayhemMission.Football,Coop)}},
   new MayhemArcadeGame{id="deathmatch",title="DEATHMATCH",blurb="Every player for themselves, or two teams. First to ten kills wins.",colour=new Color(.62f,.3f,.85f),pictureScene="Assets/Scenes/Stage_08.unity",
    variants=new[]{new MayhemArcadeVariant("Free for all",MayhemMission.Deathmatch,Pvp),new MayhemArcadeVariant("Team deathmatch",MayhemMission.Deathmatch,Pvp,true)}},
  };
  public static int IndexOf(string id){for(int i=0;i<Games.Length;i++)if(Games[i].id==id)return i;return -1;}
  public static string Title(string id){int i=IndexOf(id);return i>=0?Games[i].title:"";}
  static readonly Dictionary<string,Texture2D> pictures=new Dictionary<string,Texture2D>();
  /// <summary>The tile picture, or a plain colour panel when the picture has not been captured yet.</summary>
  public static Texture2D Picture(MayhemArcadeGame g)
  {
   if(pictures.TryGetValue(g.id,out var tex)&&tex!=null)return tex;
   tex=Resources.Load<Texture2D>("ArcadeTiles/"+g.id);
   if(tex==null){tex=new Texture2D(64,36,TextureFormat.RGBA32,false){name="Tile "+g.id,wrapMode=TextureWrapMode.Clamp};for(int y=0;y<36;y++)for(int x=0;x<64;x++){float t=y/35f,stripe=((x+y)/6)%2==0?1:.9f;tex.SetPixel(x,y,Color.Lerp(g.colour*.55f,g.colour,t)*stripe);}tex.Apply();}
   pictures[g.id]=tex;return tex;
  }
  /// <summary>The picture of a map (Resources/ArcadeTiles/map_SCENE), or a plain panel in the game's colour.</summary>
  public static Texture2D MapPicture(string scenePath,Color colour)
  {
   string id="map_"+System.IO.Path.GetFileNameWithoutExtension(scenePath??"");
   if(pictures.TryGetValue(id,out var tex)&&tex!=null)return tex;tex=Resources.Load<Texture2D>("ArcadeTiles/"+id);
   if(tex==null){tex=new Texture2D(64,36,TextureFormat.RGBA32,false){name="Tile "+id,wrapMode=TextureWrapMode.Clamp};for(int y=0;y<36;y++)for(int x=0;x<64;x++)tex.SetPixel(x,y,Color.Lerp(colour*.4f,colour*.8f,y/35f));tex.Apply();}
   pictures[id]=tex;return tex;
  }
 }
 public sealed partial class MayhemMultiplayer {
  // ---------------------------------------------------------------- arcade choice (what the next round plays)
  int arcadePick=-1,arcadeVariant,arcadeMap;bool arcadeDetail,arcadeMapBoard,askedName;string joinFilter;
  const ulong NoSeat=ulong.MaxValue;readonly ulong[] seats=new ulong[MayhemSessionSettings.MaxPlayers];
  MayhemArcadeGame PickedGame=>arcadePick>=0&&arcadePick<MayhemArcade.Games.Length?MayhemArcade.Games[arcadePick]:null;
  MayhemArcadeVariant PickedVariant{get{var g=PickedGame;return g==null?null:g.variants[Mathf.Clamp(arcadeVariant,0,g.variants.Length-1)];}}
  int SpotCount=>PickedGame?.spots??MayhemSessionSettings.MaxPlayers;
  static bool IsApache(MayhemArcadeGame g)=>g!=null&&g.id=="apache";
  List<int> ArcadeMaps(MayhemArcadeVariant v){var list=new List<int>();if(v==null||IsApache(PickedGame))return list;for(int course=1;course<=game.CourseCount;course++)if(game.CourseRule(course).Allows(v.mission))list.Add(course);return list;}
  string MapLabel(){if(IsApache(PickedGame))return "5 island operations";var maps=ArcadeMaps(PickedVariant);if(maps.Count<=1)return maps.Count==1?game.CourseTitle(maps[0]):"No map";return arcadeMap<=0||arcadeMap>maps.Count?"Random map":game.CourseTitle(maps[arcadeMap-1]);}
  /// <summary>Puts the picked game, way to play and map into the session, so the existing round logic plays it.
  /// With a random map, <paramref name="final"/> picks one now (at the start of a round).</summary>
  bool ApplyArcadeChoice(bool final)
  {
   var v=PickedVariant;if(v==null){game.ReportMenuError("Pick a game first.");return false;}
   var maps=ArcadeMaps(v);if(maps.Count==0){game.ReportMenuError("No map is set up for "+PickedGame.title+" yet.");return false;}
   int course=arcadeMap>0&&arcadeMap<=maps.Count?maps[arcadeMap-1]:final?maps[UnityEngine.Random.Range(0,maps.Count)]:maps[0];
   var s=game.Session;s.EnsureCourses(game.CourseCount);Array.Fill(s.courses,false);s.courses[course-1]=true;s.courseThemes[course-1]=(int)v.mission;s.courseModes[course-1]=(int)v.mode;s.courseOrder=new[]{course};
   game.SelectedCourse=course;game.TeamDeathmatch=v.teamDeathmatch;game.NormalizeSessionRules();return true;
  }
  /// <summary>Between rounds: a game set to "Random map" rolls a new map for the next round.</summary>
  public void ArcadeNextRound(){if(PickedGame!=null&&arcadeMap<=0&&(!Connected||IsHost))ApplyArcadeChoice(true);}
  // The board only selects a game; SOLO / MULTIPLAYER at the bottom of the board go on to the next screen.
  public void PickGame(int index){if(index<0||index>=MayhemArcade.Games.Length)return;if(Connected&&!IsHost)return;if(Connected&&MayhemArcade.Games[index].id=="apache"){status="Apache Strike is a solo mission. Leave the room to fly it.";return;}if(Connected&&MayhemArcade.Games[index].spots<ConnectedIds.Count){status=MayhemArcade.Games[index].title+" has "+MayhemArcade.Games[index].spots+" spots; "+ConnectedIds.Count+" players are in this lobby.";return;}if(arcadePick!=index){arcadePick=index;arcadeVariant=0;arcadeMap=0;}arcadeDetail=false;arcadeMapBoard=false;mapBoardPage=0;ArcadeChanged();}
  /// <summary>SOLO goes straight to the setup sheet with only the ways this game can be played alone.
  /// MULTIPLAYER opens the room list; NEW/HOST there opens the same setup sheet for a room.</summary>
  public void EnterGame(bool online)
  {
   if(PickedGame==null){game.ReportMenuError("Pick a game first.");return;}
   if(online&&IsApache(PickedGame)){game.ReportMenuError("Apache Strike is solo only. Choose SOLO.");return;}
   if(online){hosting=false;joinFilter=null;SelectMenuTab(JoinTab);SearchRooms();return;}
   bool hasSolo=false;foreach(var candidate in PickedGame.variants)if(candidate.Solo){hasSolo=true;break;}
   if(!hasSolo){game.ReportMenuError(PickedGame.title+" has no solo mode. Choose MULTIPLAYER.");return;}
   hosting=false;arcadeVariant=FirstSoloVariant();arcadeDetail=true;arcadeMapBoard=false;SelectMenuTab(SetupTab);
  }
  int FirstSoloVariant(){var g=PickedGame;if(g==null)return 0;for(int i=0;i<g.variants.Length;i++)if(g.variants[i].Solo)return i;return 0;}
  List<int> EligibleVariants(){var g=PickedGame;var list=new List<int>();if(g==null)return list;for(int i=0;i<g.variants.Length;i++)if(hosting||g.variants[i].Solo)list.Add(i);return list;}
  /// <summary>The NEW/HOST button on the room list: the setup sheet will open a room and wait for its players.</summary>
  public void OpenMultiplayerHost()
  {
   if(PickedGame==null){game.ReportMenuError("Pick a game first.");return;}
   if(IsApache(PickedGame)){game.ReportMenuError("Apache Strike is solo only.");return;}
   hosting=true;arcadeVariant=0;arcadeDetail=true;arcadeMapBoard=false;SelectMenuTab(SetupTab);
  }
  /// <summary>START on the setup sheet: starts the solo round, or opens the room and waits for the chosen players.</summary>
  public void StartFromSetup()
  {
   if(!hosting){PlayArcadeSolo();return;}
   if(PickedGame==null){game.ReportMenuError("Pick a game first.");return;}
   if(Connected){if(!StartRoom())status=game.MenuError;return;}
   expectedPlayers=Mathf.Clamp(expectedPlayers,2,Mathf.Min(MayhemSessionSettings.MaxPlayers,8));
   room.Expected=expectedPlayers;startAfterHost=true;status="Wait for "+expectedPlayers+" players (1/"+expectedPlayers+")";Host();
  }
  public void BackFromSetup()
  {
   if(hosting&&(Connected||busy||joining))Leave(true);
   hosting=false;startAfterHost=false;arcadeDetail=false;arcadeMapBoard=false;SelectMenuTab(SetupTab);
  }
  void CycleExpectedPlayers(){if(!CanConfigure)return;int max=Mathf.Min(MayhemSessionSettings.MaxPlayers,8);expectedPlayers=expectedPlayers>=max?2:expectedPlayers+1;room.Expected=expectedPlayers;if(Connected&&IsHost){status="Wait for "+expectedPlayers+" players ("+ConnectedIds.Count+"/"+expectedPlayers+")";PublishLobby();}}
  void PickMap(int choice){if(!CanConfigure)return;int count=ArcadeMaps(PickedVariant).Count;arcadeMap=choice>=0&&choice<=count?choice:0;arcadeMapBoard=false;ArcadeChanged();}
  void OpenMapBoard(){if(!CanConfigure||IsApache(PickedGame)||ArcadeMaps(PickedVariant).Count<2)return;arcadeMapBoard=true;mapBoardPage=Mathf.Max(0,arcadeMap-1)/MapsPerPage;}
  void CycleVariant(){if(!CanConfigure||PickedGame==null)return;arcadeVariant=(arcadeVariant+1)%PickedGame.variants.Length;arcadeMap=0;ArcadeChanged();}
  void CycleMode(){if(!CanConfigure||PickedGame==null)return;var eligible=EligibleVariants();if(eligible.Count<2)return;int index=eligible.IndexOf(arcadeVariant);arcadeVariant=eligible[(index+1)%eligible.Count];arcadeMap=0;ArcadeChanged();}
  void CycleMap(){if(!CanConfigure||IsApache(PickedGame))return;int count=ArcadeMaps(PickedVariant).Count;if(count<2)return;arcadeMap=(arcadeMap+1)%(count+1);ArcadeChanged();}
  static readonly int[] LapChoices={0,1,2,3,4,5,7,10};
  static bool LapRace(MayhemArcadeVariant v)=>v!=null&&MayhemRules.IsRace(v.mission)&&v.mission!=MayhemMission.FastestLap&&v.mission!=MayhemMission.CheckpointRush;
  void CycleLaps(){if(!CanConfigure)return;int i=System.Array.IndexOf(LapChoices,game.Session.raceLaps);game.Session.raceLaps=LapChoices[(i+1)%LapChoices.Length];ArcadeChanged();}
  static readonly int[] WinChoices={1,2,3,4,5,7,10};
  // Round wins that end the game (everyone back to the lobby); every game has it, like laps for races.
  void CycleWins(){if(!CanConfigure)return;int i=System.Array.IndexOf(WinChoices,game.Session.RoundsToWin);game.Session.roundsToWin=WinChoices[(i+1)%WinChoices.Length];ArcadeChanged();}
  void CycleDifficulty(){if(!CanConfigure)return;game.Session.difficulty=(MayhemDifficulty)(((int)game.Session.difficulty+1)%3);ArcadeChanged();}
  void ArcadeChanged(){if(PickedGame!=null&&!IsApache(PickedGame))ApplyArcadeChoice(false);game.ClearMenuError();if(IsHost){NormalizeSeats();PublishLobby();}nextTabRefresh=0;}
  void PlayArcadeSolo()
  {
   if(Connected)return;var v=PickedVariant;if(v==null)return;
   if(!game.AtMainMenu){game.ReportMenuError("Finish or leave the current round first (LOBBY tab).");return;}
   if(IsApache(PickedGame)){SetMenu(false);ApacheStrikeLauncher.Launch(game);return;}
   if(!v.Solo){game.ReportMenuError(v.label+" needs other players: open an online lobby.");return;}
   if(!ApplyArcadeChoice(true)){status=game.MenuError;return;}
   if(game.StartSelectedSession(true))SetMenu(false);else status=game.MenuError;
  }
  void OpenArcadeLobby(){if(PickedGame==null)return;if(Connected){if(IsHost){ArcadeChanged();SelectMenuTab(PlayTab);}return;}if(!ApplyArcadeChoice(false)){status=game.MenuError;return;}room.Expected=1;Host();}
  /// <summary>PLAY ONLINE: in a lobby already, put this game in it; otherwise show this game's open lobbies, with HOST A NEW LOBBY.</summary>
  void PlayArcadeOnline(){if(PickedGame==null)return;if(IsApache(PickedGame)){status="Apache Strike is a solo mission. Choose PLAY SOLO.";return;}if(Connected){OpenArcadeLobby();return;}FindArcadeLobbies();}
  void FindArcadeLobbies(){if(Connected||PickedGame==null)return;joinFilter=PickedGame.id;SelectMenuTab(JoinTab);SearchRooms();}
  // ---------------------------------------------------------------- spots (host owns them; everyone sees them in the lobby frame)
  public bool SpotTeams=>PickedVariant?.Teams??false;
  int SpotTeam(int spot)=>SpotTeams?(spot<SpotCount/2?0:1):-1;
  int SeatOf(ulong id){for(int i=0;i<SpotCount;i++)if(seats[i]==id)return i;return -1;}
  /// <summary>The team a player picked on the board for this round, or -1 (the match then balances teams itself).</summary>
  public int SeatTeam(ulong id){if(!IsHost||PickedGame==null)return -1;int seat=SeatOf(id);return seat>=0?SpotTeam(seat):-1;}
  void ClearSeats(){for(int i=0;i<seats.Length;i++)seats[i]=NoSeat;}
  void AutoSeat(ulong id)
  {
   if(SeatOf(id)>=0)return;int count=SpotCount;
   if(SpotTeams){int blue=0,red=0;for(int i=0;i<count;i++)if(seats[i]!=NoSeat){if(SpotTeam(i)==0)blue++;else red++;}int team=blue<=red?0:1;for(int pass=0;pass<2;pass++,team=1-team)for(int i=0;i<count;i++)if(seats[i]==NoSeat&&SpotTeam(i)==team){seats[i]=id;return;}return;}
   for(int i=0;i<count;i++)if(seats[i]==NoSeat){seats[i]=id;return;}
  }
  /// <summary>Drops spots of players who left or past the game's spot count, then seats everyone without a spot.</summary>
  void NormalizeSeats(ulong gone=NoSeat)
  {
   if(!IsHost)return;var present=new HashSet<ulong>(ConnectedIds);present.Remove(gone);
   for(int i=0;i<seats.Length;i++)if(seats[i]!=NoSeat&&(i>=SpotCount||!present.Contains(seats[i])))seats[i]=NoSeat;
   foreach(var id in present)AutoSeat(id);
  }
  void TakeSeat(ulong id,int spot)
  {
   if(!IsHost||!game.AtMainMenu||spot<0||spot>=SpotCount||seats[spot]!=NoSeat)return;
   int old=SeatOf(id);if(old>=0)seats[old]=NoSeat;seats[spot]=id;PublishLobby();
  }
  void RequestSeat(int spot){if(!Connected||!game.AtMainMenu)return;if(IsHost)TakeSeat(LocalId,spot);else Send(0,new Message{kind="seat",weapon=spot});}
  ulong[] LobbySeats(MayhemLobbyFrame state)=>IsHost?seats:state?.seats??Array.Empty<ulong>();
  /// <summary>A round can start when everyone has a spot, and the board is full or (for team games) the teams are even.</summary>
  bool ArcadeCanStart(out string why)
  {
   why="";var v=PickedVariant;if(v==null){why="Pick a game first.";return false;}
   int seated=0,blue=0,red=0;for(int i=0;i<SpotCount;i++)if(seats[i]!=NoSeat){seated++;if(SpotTeam(i)==0)blue++;else if(SpotTeam(i)==1)red++;}
   foreach(var id in ConnectedIds)if(SeatOf(id)<0){why=ConnectedIds.Count>SpotCount?"Too many players: "+PickedGame.title+" has "+SpotCount+" spots.":"Everyone needs a spot on the board.";return false;}
   if(seated==SpotCount)return true;
   if(v.Teams){if(blue!=red||blue==0){why="Teams must be even to start early (blue "+blue+", red "+red+").";return false;}return true;}
   if(seated<v.MinPlayers){why=v.label+" needs at least "+v.MinPlayers+" players.";return false;}
   return true;
  }
  // ---------------------------------------------------------------- board UI
  GameObject boardPanel,detailPanel,lobbyNoRoom,boardSoloButton,boardOnlineButton,boardActionGroup;readonly List<Text> tileLabels=new List<Text>();readonly List<RawImage> tilePictures=new List<RawImage>();int boardPage;GameObject boardPrevious,boardNext;
  RawImage detailPicture;GameObject mapPanel,mapPrevious,mapNext;Text mapHeading;readonly List<Text> mapLabels=new List<Text>();readonly List<RawImage> mapPictures=new List<RawImage>();int mapBoardPage;const int MapsPerPage=6;
  Text joinHeading,detailModeHeading,detailTitle,detailBlurb,detailMap,detailMode,detailDifficulty,detailLaps,detailWins,detailSolo,detailOnline,detailFind,boardName;readonly List<Text> variantButtons=new List<Text>();
  readonly List<Text> spotButtons=new List<Text>();Text lobbyBench,lobbyMode,lobbyMap,lobbyDifficulty;
  const int TilesPerPage=8;
  RawImage Picture(Text button,float inset,float bottom)
  {
   var go=new GameObject("Picture",typeof(RectTransform),typeof(RawImage));var parent=button.transform.parent;go.transform.SetParent(parent,false);go.transform.SetSiblingIndex(0);
   var rect=go.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(inset,bottom);rect.offsetMax=new Vector2(-inset,-inset);
   var image=go.GetComponent<RawImage>();image.raycastTarget=false;return image;
  }
  void CreateArcadeBoard(Transform page)
  {
   pageParent=page;boardPanel=NewPanel("Game board");pageParent=boardPanel.transform;
   Group("Name group",0,288,1160,96,new Color(.08f,.24f,.34f,.55f));
   Group("Games group",0,-40,1200,440,new Color(.10f,.30f,.42f,.45f));
   boardActionGroup=Group("Action group",0,-330,940,120,new Color(.08f,.24f,.34f,.55f));boardActionGroup.SetActive(false);
   for(int i=0;i<TilesPerPage;i++)
   {
    int slot=i;float x=-435+i%4*290,y=70-i/4*200;
    var label=Control("",x,y,276,180,()=>PickGame(boardPage*TilesPerPage+slot),25);
    var rect=label.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.sizeDelta=new Vector2(260,38);rect.anchoredPosition=new Vector2(0,4);
    tilePictures.Add(Picture(label,6,4));
    var strip=new GameObject("Name strip",typeof(RectTransform),typeof(Image));strip.transform.SetParent(label.transform.parent,false);strip.transform.SetSiblingIndex(1);var sr=strip.GetComponent<RectTransform>();sr.anchorMin=new Vector2(0,0);sr.anchorMax=new Vector2(1,0);sr.pivot=new Vector2(.5f,0);sr.offsetMin=new Vector2(6,4);sr.offsetMax=new Vector2(-6,42);var si=strip.GetComponent<Image>();si.color=new Color(.07f,.14f,.22f,.82f);si.raycastTarget=false;
    label.color=Color.white;label.fontStyle=FontStyle.Bold;label.transform.SetAsLastSibling();tileLabels.Add(label);
   }
   boardPrevious=Control("<",-570,-330,80,56,()=>boardPage=Mathf.Max(0,boardPage-1),30).transform.parent.gameObject;boardNext=Control(">",570,-330,80,56,()=>boardPage++,30).transform.parent.gameObject;boardPrevious.SetActive(false);boardNext.SetActive(false);
   boardName=Control("",0,288,760,56,OpenName,26);var nameImage=boardName.transform.parent.GetComponent<Image>();nameImage.sprite=null;nameImage.type=Image.Type.Simple;
   // The small black circle next to the name: the settings menu (sound and voice) lives behind it.
   var gear=Control("",560,288,64,64,()=>SelectMenuTab(SoundTab),26);var gearImage=gear.transform.parent.GetComponent<Image>();gearImage.sprite=CircleControl();gearImage.color=Color.black;controlColours[gearImage.GetComponent<Collider>()]=Color.black;
   boardSoloButton=Control("SOLO",-240,-330,440,90,()=>EnterGame(false),34).transform.parent.gameObject;
   boardOnlineButton=Control("MULTIPLAYER",240,-330,440,90,()=>EnterGame(true),30).transform.parent.gameObject;
   boardSoloButton.SetActive(false);boardOnlineButton.SetActive(false);
   pageParent=page;detailPanel=NewPanel("Game details");pageParent=detailPanel.transform;
   Group("Settings group",330,0,640,400,new Color(.10f,.30f,.42f,.45f));
   Group("Actions group",0,-270,940,120,new Color(.08f,.24f,.34f,.55f));
   var holder=new GameObject("Big picture",typeof(RectTransform),typeof(RawImage));holder.transform.SetParent(detailPanel.transform,false);var hr=holder.GetComponent<RectTransform>();hr.sizeDelta=new Vector2(572,322);hr.anchoredPosition=new Vector2(-300,52);detailPicture=holder.GetComponent<RawImage>();detailPicture.raycastTarget=false;
   detailTitle=Caption("Game title","",330,196,580,60,44);detailTitle.fontStyle=FontStyle.Bold;
   detailBlurb=Caption("Game blurb","",330,124,580,84,24);
   detailModeHeading=Caption("Ways heading","HOW TO PLAY",330,56,580,34,22);
   for(int i=0;i<6;i++){int option=i;variantButtons.Add(Secondary("",190+i%2*285,-4-i/2*58,275,50,()=>{if(!CanConfigure||PickedGame==null)return;var eligible=EligibleVariants();if(option>=eligible.Count)return;int before=arcadeMap>0?ArcadeMaps(PickedVariant)[Mathf.Min(arcadeMap,ArcadeMaps(PickedVariant).Count)-1]:0;arcadeVariant=eligible[option];int keep=ArcadeMaps(PickedVariant).IndexOf(before);arcadeMap=keep>=0?keep+1:0;ArcadeChanged();},22));}
   detailMap=Secondary("",330,120,580,58,OpenMapBoard,24);
   detailMode=Secondary("",330,40,580,58,CycleMode,24);
   detailDifficulty=Secondary("",330,-40,580,58,CycleDifficulty,22);
   // The room's player count (the drawing's "Qty players") sits where solo shows difficulty.
   detailPlayers=Secondary("",330,-40,580,58,CycleExpectedPlayers,22);
   detailWins=Secondary("",475,-176,275,50,CycleWins,22);
   detailLaps=Secondary("",330,-120,580,50,CycleLaps,22);
   detailSolo=Control("START",-240,-270,440,100,StartFromSetup,34);detailOnline=Secondary("BACK",240,-270,440,100,BackFromSetup,30);detailFind=detailOnline;
   // Map board: one picture tile per map the chosen game can be played on, plus a random pick.
   pageParent=page;mapPanel=NewPanel("Map board");pageParent=mapPanel.transform;
   mapHeading=Caption("Map heading","PICK A MAP",0,196,1160,50,30);
   for(int i=0;i<MapsPerPage;i++)
   {
    int slot=i;float x=-400+i%3*400,y=60-i/3*230;
    var label=Control("",x,y,384,220,()=>PickMap(mapBoardPage*MapsPerPage+slot+1),24);
    var rect=label.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.sizeDelta=new Vector2(368,44);rect.anchoredPosition=new Vector2(0,6);
    mapPictures.Add(Picture(label,8,6));
    var strip=new GameObject("Name strip",typeof(RectTransform),typeof(Image));strip.transform.SetParent(label.transform.parent,false);strip.transform.SetSiblingIndex(1);var sr=strip.GetComponent<RectTransform>();sr.anchorMin=new Vector2(0,0);sr.anchorMax=new Vector2(1,0);sr.pivot=new Vector2(.5f,0);sr.offsetMin=new Vector2(8,6);sr.offsetMax=new Vector2(-8,50);var si=strip.GetComponent<Image>();si.color=new Color(.07f,.14f,.22f,.82f);si.raycastTarget=false;
    label.color=Color.white;label.fontStyle=FontStyle.Bold;label.transform.SetAsLastSibling();mapLabels.Add(label);
   }
   mapPrevious=Control("<",-560,-306,90,56,()=>mapBoardPage=Mathf.Max(0,mapBoardPage-1),30).transform.parent.gameObject;mapNext=Control(">",560,-306,90,56,()=>mapBoardPage++,30).transform.parent.gameObject;
   Control("RANDOM MAP",0,-306,360,60,()=>PickMap(0),26);
   Control("< BACK",-400,-306,170,60,()=>{arcadeMapBoard=false;},24);
   pageParent=null;
  }
  void CreateArcadeLobby(Transform panel)
  {
   pageParent=panel;
   for(int i=0;i<MayhemSessionSettings.MaxPlayers;i++){int spot=i;spotButtons.Add(Control("",-310+i/4*620,112-i%4*66,560,58,()=>RequestSeat(spot),26));}
   lobbyBench=Caption("Bench","",0,-150,1160,40,22);
   lobbyMode=Control("",-395,-205,370,52,CycleVariant,22);lobbyMap=Control("",0,-205,370,52,CycleMap,22);lobbyDifficulty=Control("",395,-205,370,52,CycleDifficulty,22);
   pageParent=null;
  }
  static readonly Color BlueSpot=new Color(.72f,.84f,1f),RedSpot=new Color(1f,.78f,.74f);
  void SpotColour(Text text,Color colour){var image=text.transform.parent.GetComponent<Image>();var collider=image.GetComponent<Collider>();controlColours[collider]=colour;if(collider!=hover)image.color=colour;}
  void RefreshArcade(bool keyboard)
  {
   if(!askedName&&string.IsNullOrEmpty(SavedName)&&keyPage!=null&&menu.activeSelf){askedName=true;OpenName();}
   var g=PickedGame;var v=PickedVariant;bool show=!keyboard&&activeMenuTab==SetupTab;
   var mapList=ArcadeMaps(v);if(arcadeMapBoard&&(g==null||mapList.Count<2||!arcadeDetail))arcadeMapBoard=false;
   boardPanel.SetActive(show&&(!arcadeDetail||g==null));detailPanel.SetActive(show&&arcadeDetail&&g!=null&&!arcadeMapBoard);mapPanel.SetActive(show&&arcadeDetail&&g!=null&&arcadeMapBoard);
   if(arcadeMapBoard)
   {
    int mapPages=Mathf.Max(1,(mapList.Count+MapsPerPage-1)/MapsPerPage);mapBoardPage=Mathf.Clamp(mapBoardPage,0,mapPages-1);mapPrevious.SetActive(mapPages>1);mapNext.SetActive(mapPages>1);mapHeading.text=g.title.ToUpperInvariant()+"  -  PICK A MAP";
    for(int i=0;i<MapsPerPage;i++){int index=mapBoardPage*MapsPerPage+i;bool exists=index<mapList.Count;mapLabels[i].transform.parent.gameObject.SetActive(exists);if(!exists)continue;int course=mapList[index];mapLabels[i].text=game.CourseTitle(course);mapPictures[i].texture=MayhemArcade.MapPicture(game.CourseScene(course),g.colour);Tint(mapLabels[i],arcadeMap==index+1);mapLabels[i].color=arcadeMap==index+1?new Color(1f,.86f,.25f):Color.white;}
   }
   int pages=Mathf.Max(1,(MayhemArcade.Games.Length+TilesPerPage-1)/TilesPerPage);boardPage=Mathf.Clamp(boardPage,0,pages-1);boardPrevious.SetActive(false);boardNext.SetActive(false);
   for(int i=0;i<TilesPerPage;i++){int index=boardPage*TilesPerPage+i;bool exists=index<MayhemArcade.Games.Length;tileLabels[i].transform.parent.gameObject.SetActive(exists);if(!exists)continue;var tile=MayhemArcade.Games[index];tileLabels[i].text=tile.title;tilePictures[i].texture=MayhemArcade.Picture(tile);Tint(tileLabels[i],index==arcadePick);tileLabels[i].color=index==arcadePick?new Color(1f,.86f,.25f):Color.white;}
   boardName.text=LocalDisplayName;
   bool picked=PickedGame!=null;boardSoloButton.SetActive(picked);boardOnlineButton.SetActive(picked);if(boardActionGroup!=null)boardActionGroup.SetActive(picked);
   if(g!=null)
   {
    bool apache=IsApache(g);
    int shownMap=apache?-1:mapList.Count==1?mapList[0]:arcadeMap>0&&arcadeMap<=mapList.Count?mapList[arcadeMap-1]:-1;detailPicture.texture=shownMap>0?MayhemArcade.MapPicture(game.CourseScene(shownMap),g.colour):MayhemArcade.Picture(g);
    detailTitle.gameObject.SetActive(false);detailBlurb.gameObject.SetActive(false);
    // SOLO only offers the ways that can be played alone; hosting offers every way (co-op and PvP).
    var eligible=EligibleVariants();if(eligible.Count>0&&!eligible.Contains(arcadeVariant))arcadeVariant=eligible[0];
    detailModeHeading.gameObject.SetActive(false);
    for(int i=0;i<variantButtons.Count;i++)variantButtons[i].transform.parent.gameObject.SetActive(false);
    bool hasMode=!apache&&eligible.Count>0;detailMode.transform.parent.gameObject.SetActive(hasMode);
    if(hasMode){detailMode.text=(hosting?"PVP: ":"MODE: ")+g.variants[arcadeVariant].label;detailMode.transform.parent.GetComponent<BoxCollider>().enabled=CanConfigure&&eligible.Count>1;}
    detailMap.text=apache?"5 ISLAND OPERATIONS":"THEME: "+MapLabel();detailMap.transform.parent.GetComponent<BoxCollider>().enabled=!apache&&ArcadeMaps(v).Count>1;
    detailDifficulty.transform.parent.gameObject.SetActive(!apache&&!hosting&&v!=null&&!v.Pvp);detailPlayers.transform.parent.gameObject.SetActive(!apache&&hosting);detailPlayers.text="QTY PLAYERS: "+expectedPlayers;
    detailLaps.transform.parent.gameObject.SetActive(!apache&&LapRace(v));detailLaps.text="LAPS: "+(game.Session.raceLaps>0?game.Session.raceLaps.ToString():"DEFAULT");detailDifficulty.text="DIFFICULTY: "+game.Session.difficulty.ToString().ToUpperInvariant();detailWins.transform.parent.gameObject.SetActive(false);
    detailSolo.text=apache?"START MISSION":hosting?(Connected?"START NOW":"OPEN ROOM"):"START";
    detailSolo.transform.parent.gameObject.SetActive(true);
    detailOnline.text="BACK";detailOnline.transform.parent.gameObject.SetActive(true);
    detailSolo.transform.parent.GetComponent<RectTransform>().anchoredPosition=new Vector2(-240,-270);
    detailOnline.transform.parent.GetComponent<RectTransform>().anchoredPosition=new Vector2(240,-270);
   }
   // Lobby tab
   lobbyNoRoom.SetActive(!Connected&&game.AtMainMenu);soloButtonText.transform.parent.gameObject.SetActive(!game.AtMainMenu);
   if(!Connected)return;
   var state=IsHost?null:remoteLobby;var ids=IsHost?new List<ulong>(ConnectedIds).ToArray():state?.joined??Array.Empty<ulong>();var names=new Dictionary<ulong,string>();
   if(IsHost)foreach(var id in ids)names[id]=id==LocalId?LocalDisplayName:playerNames.TryGetValue(id,out var n)&&!string.IsNullOrEmpty(n)?n:"Player "+(id+1);
   else if(state?.names!=null)for(int i=0;i<ids.Length&&i<state.names.Length;i++)names[ids[i]]=state.names[i];
   var board=LobbySeats(state);int count=SpotCount;
   partyHeading.text=(g!=null?g.title+"  -  "+(v?.label??""):"GAME LOBBY")+"     code "+roomCode;
   for(int i=0;i<spotButtons.Count;i++)
   {
    // No seat/team board any more: teams are balanced automatically when the room fills.
    bool exists=false;spotButtons[i].transform.parent.gameObject.SetActive(exists);if(!exists)continue;
    ulong who=i<board.Length?board[i]:NoSeat;int team=SpotTeam(i);string tag=team==0?"BLUE ":team==1?"RED ":"";int number=team==1?i-count/2+1:team==0?i+1:i+1;
    spotButtons[i].text=tag+number+".  "+(who==NoSeat?"OPEN - take this spot":(names.TryGetValue(who,out var name)?name:"Player")+(who==LocalId?"  (you)":""));
    var colour=team==0?BlueSpot:team==1?RedSpot:Color.white;if(who==LocalId)colour=Color.Lerp(colour,Selected,.6f);SpotColour(spotButtons[i],colour);
    var rect=spotButtons[i].transform.parent.GetComponent<RectTransform>();rect.anchoredPosition=team>=0?new Vector2(team==0?-310:310,112-(team==0?i:i-count/2)*66):new Vector2(-310+i/4*620,112-i%4*66);
   }
   var bench=new List<string>();foreach(var id in ids)if(Array.IndexOf(board,id)<0||Array.IndexOf(board,id)>=count)bench.Add(names.TryGetValue(id,out var name)?name:"Player");
   lobbyBench.text=bench.Count>0?"Without a spot: "+string.Join(", ",bench):SpotTeams?"Tap a spot to switch team":"Tap an open spot to move";lobbyBench.gameObject.SetActive(false);
   lobbyMode.text="MODE: "+(v?.label??"-");lobbyMap.text="MAP: "+MapLabel();lobbyDifficulty.text="DIFFICULTY: "+game.Session.difficulty.ToString().ToUpperInvariant();
   foreach(var t in new[]{lobbyMode,lobbyMap,lobbyDifficulty})t.transform.parent.GetComponent<BoxCollider>().enabled=IsHost&&game.AtMainMenu;
   lobbyDifficulty.transform.parent.gameObject.SetActive(v!=null&&!v.Pvp&&game.AtMainMenu);lobbyMode.transform.parent.gameObject.SetActive(game.AtMainMenu);lobbyMap.transform.parent.gameObject.SetActive(game.AtMainMenu); // UNSTUCK sits in this row during a round
   readyButtonText.text=!game.AtMainMenu?(IsHost?"BACK TO LOBBY":"HOST DECIDES"):IsHost?"CHANGE GAME":"HOST PICKS";Tint(readyButtonText,false);
   if(IsHost&&game.AtMainMenu){onlineStart.text=ArcadeCanStart(out _)?"START GAME":"NEED MORE PLAYERS";}
  }
 }
}

