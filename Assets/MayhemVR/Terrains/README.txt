FIVE POPULATED GROUND COURSES - STAGE 06 TO STAGE 10

Stage_06: Farmland Village - farm compounds, fields, ditches, trees and hedge cover.
Stage_07: Ravine Farmsteads - concealed ravine routes, banks and crossings.
Stage_08: Highland Hamlet - layered slopes and high/low flanking routes.
Stage_09: Construction Site - enterable stacked containers, hollow concrete pipes,
scaffolds, offices, cranes, excavators and construction cover.
Stage_10: Forest Settlement - wooded ridges, buildings and shallow dry gullies.

Each editable Unity terrain is 320 x 320 m, for up to eight players.
Ground movement with A-button jumping and automatic ladders. Two PvP spawn
areas, three graded walking lanes and a closed 13-point convoy road remain clear.
The six 32 x 26 m building plots in each scene are now occupied by buildings.
Terrain prefabs remain useful starting layouts; scenes contain the populated maps.
Scenes and prefabs share their TerrainData assets, including graded foundations.
Duplicate TerrainData for independent edits to duplicated maps.

OPENING AND EDITING
Open Assets/Scenes/Stage_06.unity through Stage_10.unity.
Select the Terrain root's Mayhem Terrain Layout component to see plot outlines
and walking routes. Keep spawn yards, walking lanes, roads, doors and ladders clear.
The original generated sparse cover is disabled as a scene override. The new
"Refreshed map cover - generated" and "Vegetation cover - trees and bushes"
roots can be edited directly. Existing extra authored objects were preserved;
a tractor and hay stack on Stage_06 were moved clear of walking/convoy routes.
Countryside prefabs: Assets/Countryside. Construction: Assets/ConstructionKit.
Large solid trees and bushes: Assets/WorldCover.

257 x 257 heightmaps, 128 x 128 blend maps, three texture layers and instanced
terrain rendering. Shared materials, static collision and LODs keep assets light.
Player movement, spawn positions, hiding spots, ladders and closed convoy routes
were validated in isolated Unity editors. Sustained headset FPS needs device profiling.
Safety fences prevent grounded players from walking off the terrain edges.

The initial terrain builder does not overwrite existing stages from its menu.
Back up or duplicate your scene before custom changes.
