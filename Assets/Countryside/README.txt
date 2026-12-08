COUNTRYSIDE PVP PREFAB KIT

31 ready-to-place prefabs. Drag them into your own course from this folder.
All pivots are at ground level. Start at scale (1,1,1), place at ground height,
and rotate around Y. Doorways and ladder routes need free space around them.
Do not wrap the entire building in a box collider: the separate wall, roof and
floor colliders already preserve the openings.

ENTERABLE BUILDINGS (8)
Barn_Red_Loft, Barn_Timber_Loft, Farmhouse_Enterable, Farm_Store_Enterable,
Workshop_DriveThrough, Machine_Shed_Enterable, Granary_Mezzanine, Windmill_Loft.
Barns, granary and windmill have usable upper floors and automatic ladders.
Barns and workshop have front/rear routes; the houses also have rear exits.
Doors are already open. Window openings are real and can be used to peek/shoot.

TALL COVER AND STRUCTURES
Grain_Silo_Ladder, Water_Tower_Ladder, Fuel_Tank. The silo has an inspection
platform; the water tower has a walkable tank platform with railings and ladder.

FARM MACHINERY
Tractor, Combine_Harvester, Farm_Trailer. These are parked cover props, not
vehicles to drive. The trailer's high sides offer protection and flanking space.

SMALLER COVER
Hay_Bales_High_Stack (3 m), Hay_Bales_Round_Pair (2.3 m), Timber_Log_Pile,
Supply_Crates_Stack, Feed_Sacks_Stack, Stone_Wall_Low (about 1.4 m),
Stone_Wall_High_Corner (about 2.2 m), Timber_Fence, Farm_Gate_Closed,
Hedgerow_Dense (2.4 m), Field_Boulder_Cluster, Timber_Barricade (2.3 m+).
Mix low cover with full-height cover. Fence rails leave genuine shooting gaps.
Solid trunks, rocks, tanks, wall pieces and hedge cores block shots and movement.
Cover is static and is not destructible. Decorative trim and foliage have no
extra collision; tree trunks provide solid cover, leaves provide concealment.

LANDSCAPE
Oak_Tree, Pine_Tree, Stone_Well, Water_Trough.

LADDERS
Use the existing MayhemLadder behaviour. In grounded stages, walk towards the
bottom to climb automatically, then approach the upper endpoint to descend.
The tested routes support room-scale headset offsets. Flying courses retain
flight; you can also fly directly to the platforms.
Ladder_4m is a standalone ladder: align its top with a solid upper floor.
Its Bottom and Top child transforms are the approach and landing markers.

BROWSING
Open Countryside_Catalogue.unity to inspect every prefab in an editor display
yard. This catalogue is not a registered gameplay stage and adds no objectives,
spawns, guns or flags. Use your existing course markers for those.
Entrance / Interior / Upper floor child markers are placement helpers.

PERFORMANCE
Two distance LODs, meshes combined by shared material, simple static collision,
and no per-frame prop scripts or dynamic rigid bodies. Rendering objects are on
Ignore Raycast so the game does not add duplicate mesh colliders; the real
collision objects remain on Default. Keep that separation when editing.
Every high-detail prefab is below 3,000 triangles; reuse materials when tinting.

REBUILDING
Mayhem VR > Assets > Create Countryside Prefab Kit recreates this generated kit.
It preserves existing asset GUIDs but overwrites the generated art and prefabs;
make your own prefab variants for changes you want to keep.
