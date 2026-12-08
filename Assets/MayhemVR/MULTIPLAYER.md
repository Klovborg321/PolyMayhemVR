# Mayhem / Rift - game and course guide

## Countryside terrain stages 06-10

Stage_06 is Rolling Farmland; Stage_07 is Dry Ravine Crossings; Stage_08 is
Terraced Highlands; Stage_09 is Quarry Bowl; Stage_10 is Wooded Valley. All five
are registered campaign/build scenes. Each is an editable 320 x 320 m Unity
Terrain, uses grounded movement, has two authored PvP spawn areas, three main
walking routes, six level 32 x 26 m building plots and a closed convoy loop.
One removable ladder landmark occupies plot 1 in each scene; five plots are empty.
The reusable terrain prefabs leave all six plots empty. Select Mayhem Terrain
Layout for plot outlines and route markers; sculpt the Terrain with Unity tools.

Terrain heightmaps use 257 x 257 samples and three texture layers with instancing.
The game includes Terrain bounds when finding the course area, and validates
pickups against actual terrain height so hills are reachable while prop roofs
still need suitable ladder access. The lobby remains first in Build Settings.
The original stages and lobby scene artwork are preserved. Rebuild every headset
to include the five new scenes. Profile sustained frame rate on the target Quest.

## Two authored PvP spawn locations

Select the Mayhem Stage object and click Create / Select PvP Spawn Locations,
or use Mayhem VR > Stages > Add PvP Spawn Locations. Move PvP Spawn A - Blue and
PvP Spawn B - Red to the two desired starting areas. Rotate each marker so its
forward arrow points into the course. The PvP Spawn A/B fields are also directly
assignable in the stage inspector. Creating them again preserves existing edits.

Each area needs clear space for four players; the host finds nearby separate
slots. Team modes use their own area, free-for-all alternates between both, and
10-second respawns retain the assigned area and facing. Football preserves its
four-player formations relative to these anchors. Convoy uses A for escorts and
B for attackers, then swaps the teams for round two. Co-op keeps Player Spawn.
Courses without both assigned markers retain the existing automatic placement.

## Billboard lobby and open games

The build starts in Assets/Scenes/Stage_00_lobby.unity. Settings are fitted to
Props_BillBoard_large and the player faces it. The scene artwork is preserved;
the lobby is excluded from the campaign rotation. Returning to the menu loads
this scene again. An optional MayhemLobbyBillboard component can override the
screen transform, centre, size and player spawn if the billboard is changed.

HOST and JOIN are separate pages. HOST has difficulty, themes/modes, starting
course, expected party size and room creation. SHOW IN OPEN GAMES advertises the
room; CODE ONLY hides it from search while preserving code joining. JOIN offers
FIND OPEN GAMES and JOIN BY CODE. Select a result to inspect stages, themes,
current course, in-game player names and remaining slots on the other half of
the sign; JOIN SELECTED GAME is a separate action. Results support pages and
manual refresh. Names come from Unity Authentication, with player labels as a
fallback, and are not Meta account identities.

Hosts update their listing every five seconds. Searches require the matching
browser version and free slots, exclude code-only and stale listings, and
recheck capacity through the host's connection approval. Listings use Unity
Lobby to locate the existing Relay connection. Ready state and host selections
are synchronized after joining; the host starts once the expected party is ready.
Live internet discovery still needs testing with the configured Unity Services
project and multiple built headsets.

## Quest frame pacing

Standalone Android requests a supported 72 Hz OpenXR display rate at session
start/resume, with optimized Android frame pacing. Medium fixed foveation is
enabled through the installed OpenXR SRP API. The mobile renderer keeps 4x MSAA
and 0.8 render scale, uses vertex additional lights and a 25 m shadow range.
The profile is reapplied before Android builds. Unsupported refresh rates retain
the runtime's existing rate.

HUD text updates at 10 Hz while tracking, movement, paddle contacts and ball
physics continue every rendered frame. Hidden menus do not rebuild their text.
HUD and feedback no longer create full multiplayer snapshots each frame; world
sync and AI reuse collections, AI sight checks are staggered, and only the nearest
local sniper scope renders. Scene geometry and gameplay collision are preserved.
Round-end logs report sampled late frames and worst frame time after warmup.
These changes target steady 72 FPS; they do not prove sustained performance.
Profile CPU/GPU, dense scrapyard combat, eight-player hosting and thermal load
on the actual Quest before treating the frame rate as verified.

## Current round and lobby flow

Checked themes now continue automatically between compatible courses. After the
five-second replay window, the host advances to the next registered compatible
course, skips unchecked themes, and loops after the last course. A selected
course is the starting point. Per-theme co-op/PvP choices are honoured on each
round. The room and voice connection remain together between courses.

Creating or joining an online room does not launch a match. Set PLAYERS to the
expected party size (2-8), everyone joins and presses READY, then the host presses
START MATCH. Each course also waits until every headset has acknowledged loading
the correct scene and round before the five-second theme countdown begins. A missing party
member keeps the start waiting; the host can adjust PLAYERS in the menu.

Co-op Capture the Flag is now two-sided: the blue player flag can be stolen by
aliens and carried home to their red base. Killing a carrier drops it; touching
your dropped flag returns it. Players must capture the alien flag with their own
flag safely home. Aliens winning that race ends the round. Guarding, attacking,
escorting and intercepting ships still need clear sight to fire.

Paddleball uses two large table-tennis bats with a short handle, wooden rim and
two rubber faces. The blades extend forward from the controller rather than
above it. Gun models, scopes, forearm and knuckle pieces are hidden in bat mode.
Visible bat positions match swept contact positions, including wrist rotation.
Swing sampling works at 30-144 Hz; gentle taps and either hand move the ball,
with contact sound and haptics. Decorative stadium collision is replaced during play by an
open court with proper posts, crossbars and no wall across either goal mouth.
The ball has a 14 m/s strike cap, low rebound, limited lift and rolling friction;
it settles rather than bouncing indefinitely. Both goals were checked across
multiple shot heights and offsets.

Zombie waves scale with the connected party: 8 for solo, 10 for two players,
then approximately 17 / 23 / 30 / 37 / 43 / 50 for three through eight. There are
still five waves. Routes, spawn timing and individual running speeds vary rather
than sending identical groups down each entrance. Forty-two extra houses and
workshops conceal the approaches, with 48 validated origin/route variations.
The progress bar counts the remaining attackers in the current wave.

Hold LEFT stick click for 1.7x movement speed, on the ground or in flight. RIGHT
stick click retains the 180-degree turn. All other movement controls remain.

Feedback now includes shot/kill confirmation, damage edges, pickups, knockouts,
respawns, paddle pops, ball bounces, goals, wave announcements, breach/ambush
alarms and match endings. Controller impulses accompany relevant local actions.
Directional convoy engines, alien thrusters and nearby zombie growls provide
course ambience. Events are replicated so guests receive them too. Sound starts
on; microphone transmission remains a separate setting.

All headsets need this build (network protocol v7). Native checks cover the room
state, loading barriers, actual five-course planning, both goal mouths, ball
settling, co-op alien flag carriers and scaled randomized zombie populations.
Real eight-headset networking, paddle feel and Quest frame rate still need live
testing. No game was installed or launched on the user's headset.

## Main menu

The game opens at the main menu without spawning a mission. Aim the right-hand
selector beam at a button and press the trigger. Desktop uses the mouse.
Left Menu or X (desktop M) opens the menu during play.

- Difficulty: Easy, Normal or Hard. This changes alien flight/projectile speed,
  firing intervals, zombie running speed and the football keeper's return power.
- All six themes start checked. Click a checkbox to exclude a theme.
- Every theme has its own CO-OP / PVP button. Hosting honours the selected theme's
  mode. Solo chooses only enabled co-op themes; it explains incompatible choices.
- START: FIRST COMPATIBLE begins with the first compatible registered scene. Click to choose a specific
  course instead. A random enabled theme is chosen, then a compatible course.
- SOUND defaults ON on every launch. The sound button changes playback volume;
  microphone transmission is a separate, initially muted setting.
- START SOLO plays without an online room. HOST / START creates a room for up to
  eight players, including the host. Enter a custom code or leave it empty to
  receive a generated Relay code. JOIN connects using the host's code.
- During a match, RESUME / CLOSE closes the menu and restores the gun or paddle.
  The startup menu stays open until a match starts.

The lobby lists every joined player, highlights your entry and the host, shows
READY / NOT READY, and leaves empty slots for the expected party. The code keypad
is replaced by the live roster once connected. LEAVE ROOM returns to joining.

Mission starts show a compact objective title and a five-second countdown: Capture the
flag, Zombie Breach, Escort the convoy, Beach-ball football, Destroy the
generators, or Stop the alien invasion / Deathmatch.

Victory and defeat offer REPLAY for five seconds. If the host does not replay,
the room advances together to the next compatible selected course. Convoy's first PvP
round instead advances to the side-swapped second round after five seconds.
Winning still banks the credit reward; replay does not duplicate that reward.

## Themes

| Theme | Co-op | PvP |
| --- | --- | --- |
| Alien invasion | Destroy 20 ships, at most six active. Arrivals are staggered and cycle through sectors of the course perimeter. | Deathmatch: first player to 10 kills. |
| Hidden flag | Find a concealed outskirts flag and bring it home. Ten guards return 20 gameplay seconds after death. | Two teams capture the other flag. Your own must be home. |
| Sabotage | Destroy three guarded generators. | Protect your three generators and destroy the other team's. |
| Convoy | Escort a long truck around a checked road route and back to its starting point. Four ambushes must be cleared. | Escort versus attack, then swap sides. Best distance wins; time breaks ties. |
| Paddle football | Use paddles and a large, colourful inflated beach ball to beat the robot keeper. First to three goals. | Blue versus red, first to three goals; up to four players per team. |
| Zombie defence | Five player-scaled waves of zombies approach from far away along ground routes. Every zombie crossing the defence boundary costs the building 10 of its 100 health. Zero loses. | Two teams defend separate buildings while zombies attack both. Destroy the opposing building; if both survive five waves, remaining building health decides. |

Beach-ball football uses low gravity, air drag and a low, controlled bounce and rolling friction. Swing either
controller paddle into the ball; no firing button is needed. Fly using the normal
sticks. Desktop preview can also tap the left mouse button near the ball to hit
it forward. Football has no gun pickups or gun damage.

Convoy defenders spawn above the truck; alien attacks also spawn above it, never
under the road. Automatic routing prefers a different road home, reversing the
trailer along the checked road where the network has no safe forward loop. Preserve
clearance for the full trailer when editing roads or route markers.

Buildings block alien visibility and bullets. Aliens travel from their entry
sector toward the mission area, but only fire with clear sight. Their shots do
not home, so they can be dodged. Zombie ground routes go around scenery; killed
zombies cannot damage the building. A new zombie wave begins after a 12-second
breather when all 20 attackers have been killed or breached.

## Weapons and survival

Guns are concealed from all potential spawn points. Pickups belong only to their
finder. Each course has 30-60 guns depending on size/player count; a collected gun
returns at a different hidden position after 45 gameplay seconds. Models have
recognisable grips, barrels, stocks, coloured details and display cradles.

| Gun | Behaviour |
| --- | --- |
| Standard blaster | Infinite ammunition, one damage per shot. |
| Scatter blaster | Eleven pellets, 24 shells. |
| Laser | Two-second beam, then two-second recharge. |
| Sniper | One hit eliminates a ship or a player with full shield and life. Spawn protection still applies. Ten rounds, 1.3 seconds between shots. Large square scope monitor: A cycles 2x, 4x, 8x; desktop Z. The headset view itself does not zoom. |
| Paint cannon | Lethal paint stream with lingering damage. 160-unit tank refills in three seconds. |
| Rocket launcher | Six rockets with an explosion radius of four metres. |

Ten shield points and five life points appear at the upper right. Shield
regenerates one point every 20 seconds. Knockouts cost all found guns; the standard
blaster stays. Respawn takes ten seconds and restores shield/life with a short
spawn-protection period. Medical cases restore life. Flag theft/capture alerts
explain when your flag is taken or captured. Team spawn markers and armour show
team colour, including for the host.

Either joystick moves forward/back along the pointing controller, including
up/down; left/right spins on the spot. Holding left stick click boosts speed; right stick click turns 180 degrees.
Flight keeps the horizon level, moves at 12 m/s, and slides along solid obstacles.
B/Y cycles owned usable guns; desktop keys 1-6 choose guns. Desktop WASD moves
along the view, Shift increases speed, mouse/Space fires, Escape releases the
mouse. On results, R replays and Escape returns to the menu.

Convoy alone has a lower-right radar: truck, route, scenery, allies and enemies.
PvP contacts require team line of sight within 65 m; lost contacts disappear.

## Scrapyard movement and towers

Free flying is disabled only on the scrapyard course. Both sticks retain normal
forward/back movement and turning, projected onto the ground. Gravity, ordinary
stair stepping and wall sliding are enabled. Meeting a tower ladder starts an
automatic climb without a button; approaching its top lets you descend. The
ladder follows the actual headset position, including room-scale offsets.

Four steel sniper towers have an 8 m deck, stairs, automatic ladders, an enterable
cabin doorway, solid cover and open firing windows. Gun hiding locations on this
course are restricted to ground level and reachable tower landings; inaccessible
car-stack and house roofs are excluded. Bullets and sight pass through the metal
mesh fence, while bodies must use the six openings. Crossing that fence, rather
than an invisible inner circle, immediately damages the office.

## Courses and naming

The existing authored scenery in Stage_01, Stage_02 and Stage_03 is preserved.
Two editable example courses have been added:

- Assets/Scenes/Stage_04_football.unity: the user-selected stadium prefab, with its scale retained.
  Its pitch was raised 22.37239 m to ground level and the centre aligned to the
  real field. A 60 x 100 m playable court fits inside the roughly 70 x 119 m grass
  area. Eight spawn markers (four per side) have unit scale and correct facing.
  The existing stadium goal meshes are used instead of duplicate runtime frames.
- Assets/Scenes/Stage_05_zombies.unity: Iron Jack Scrapyard, built from the existing vehicle,
  industrial, house, road, wheel and rubbish assets. It contains 1,961 cars in
  392 stacks, each four to six cars high, forming 196 connected maze walls.
  There are buses, haulers, containers, tyres, oil drums, pallets, pipes, a crane
  and crusher, plus a surrounding road network and houses on a 640 m world.
  A 180 x 140 m metal-mesh fence with exactly six openings is the breach line.
  Forty-eight varied ground approaches begin about 150 m outside that fence. The defended
  salvage office is an authored building; no extra procedural bunker or circular
  ring is placed over the scene.

Recognised scene-name suffixes restrict the course to that theme:
`_invasion`, `_flag`, `_sabotage`, `_convoy`, `_football`, `_zombies`.
For example, Stage_02_football is football only. Names are case insensitive.
An unrestricted city scene keeps its authored Available Missions list. The
session planner uses the dedicated football/zombie courses by default; to enable
a new theme on another course, give it the suffix and the required layout/markers.

1. Save a scene in Assets/Scenes and add scenery with accurate colliders.
2. Use Mayhem VR > Stages > Add Stage Markers.
3. Set Stage Name and Player Spawn (about 0.65 m above ground).
4. For football, assign Football Center at ground height; its local Z points
   between goals. Leave a clear pitch roughly 60 m wide and 90 m long, with at
   least 7 m of goal height. The runtime supplies the beach ball and both goals.
5. For a basic circular zombie course, assign Defence Center at ground height with room for an 11 x 9 m
   bunker. Defence Radius defaults to 12 m. Leave ground approaches from at least
   55 m away and concealed places for guns. Default examples offer 20 approaches.
6. Optional Hiding Spots are checked for concealment; optional Convoy Route
   markers are ordered road positions for the long truck. A closed loop ending
   at the first marker is supported. Open routes get a checked return path.
7. Save and use Mayhem VR > Stages > Register Open Scene. This adds the course to
   the stage list and enabled Build Profiles scenes.

Rename registered scenes inside Unity's Project window so their GUIDs remain
stable. The rename watcher updates the path-based MayhemStages list. Register the
scene again if it was moved outside Unity. Reorder MayhemStages to change order.
The example-course creation menu never overwrites an existing example scene.
Use Mayhem VR > Stages > Rebuild Zombie Scrapyard to regenerate the complete car
maze from the existing asset packs. This deliberately replaces Stage_05_zombies.
The authored fence uses Defence Boundary, Defence Half Size, six Zombie Gates,
six Zombie Entry Points and Defence Structure on Mayhem Stage. Grounded Movement
controls the course-specific flight restriction. Original scenes before this
rebuild are backed up under .utmp/backups/scrapyard-rebuild.

## Online setup and validation limits

Internet rooms use Unity Authentication, Relay, Lobby and Netcode. Custom codes
are public Lobby aliases, not passwords. Enable these services for this Unity
project. No one.com storage was changed. All players need the same current build:
the network protocol is now v7, including the updated course geometry and grounded rules.

Voice keeps the existing Minigolf World Builder Vivox adaptation. Use MIC ON / OFF
in a connected room and grant Quest microphone access. Voice starts muted.
There is no host migration. Host departure returns guests to the menu.

Native isolated Unity checks cover main-menu assembly, theme/course choices,
eight-player state, spawns, football physics/goals/replication, zombie waves and
building breaches, existing objectives, movement, weapons and course placement.
Reports are under .utmp/campaign-checks. These do not build, install or launch the
user's headset game. Quest visuals/performance, physical paddle feel, eight real
headsets, internet-room creation, voice and network latency still need live testing.
