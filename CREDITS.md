# Credits, Sources and Licenses

## Poly Haven models and textures (CC0 1.0 Universal)

All models below are from [Poly Haven](https://polyhaven.com) and are licensed **CC0 1.0 Universal** (public domain dedication). They were downloaded as 1k FBX files with matching diffuse and OpenGL normal JPG maps through the Poly Haven public API. Exact author and source URL per model are stored in `Assets/Resources/PolyHaven/polyhaven_sources.json`.

| Model key | Model | Author | Source |
|---|---|---|---|
| `metal_office_desk` | Metal Office Desk | Ulan Cabanilla | https://polyhaven.com/a/metal_office_desk |
| `desk_lamp_arm_01` | Desk Lamp Arm 01 | Yann Kervran, Kuutti Siitonen | https://polyhaven.com/a/desk_lamp_arm_01 |
| `sofa_02` | Sofa 02 | Kirill Sannikov | https://polyhaven.com/a/sofa_02 |
| `modern_arm_chair_01` | Modern Arm Chair 01 | Vibrant Nordic | https://polyhaven.com/a/modern_arm_chair_01 |
| `dining_chair_02` | Dining Chair 02 | James Ray Cock | https://polyhaven.com/a/dining_chair_02 |
| `drawer_cabinet` | Drawer Cabinet | Ulan Cabanilla | https://polyhaven.com/a/drawer_cabinet |
| `electric_stove` | Electric Stove | Kuutti Siitonen | https://polyhaven.com/a/electric_stove |
| `old_bed_frame` | Old Bed Frame | Luca B | https://polyhaven.com/a/old_bed_frame |
| `modern_wooden_cabinet` | Modern Wooden Cabinet | Patrik Pangerl | https://polyhaven.com/a/modern_wooden_cabinet |
| `coffee_table_round_01` | Coffee Table Round 01 | Ulan Cabanilla | https://polyhaven.com/a/coffee_table_round_01 |
| `wooden_bookshelf_worn` | Wooden Bookshelf Worn | Ulan Cabanilla | https://polyhaven.com/a/wooden_bookshelf_worn |
| `potted_plant_01` | Potted Plant 01 | Rico Cilliers | https://polyhaven.com/a/potted_plant_01 |
| `classic_laptop` | Classic Laptop | Arrangemonk | https://polyhaven.com/a/classic_laptop |
| `lightbulb_led` | Lightbulb Led | Josh Dean | https://polyhaven.com/a/lightbulb_led |
| `office_notepads` | Office Notepads | Ulan Cabanilla | https://polyhaven.com/a/office_notepads |
| `wooden_axe` | Wooden Axe | Ulan Cabanilla | https://polyhaven.com/a/wooden_axe |
| `rock_07` | Rock 07 | Jenelle van Heerden | https://polyhaven.com/a/rock_07 |
| `rock_09` | Rock 09 | Jenelle van Heerden | https://polyhaven.com/a/rock_09 |
| `covered_car` | Covered Car | MP | https://polyhaven.com/a/covered_car |
| `metal_toolbox` | Metal Toolbox | Mateusz Sadek | https://polyhaven.com/a/metal_toolbox |
| `cardboard_box_01` | Cardboard Box 01 | Rahul Chaudhary | https://polyhaven.com/a/cardboard_box_01 |
| `stone_fire_pit` | Stone Fire Pit | Sebastian Platen | https://polyhaven.com/a/stone_fire_pit |
| `wooden_crate_01` | Wooden Crate 01 | James Ray Cock | https://polyhaven.com/a/wooden_crate_01 |
| `metal_tool_chest` | Metal Tool Chest | Yann Kervran, John Hutcheson | https://polyhaven.com/a/metal_tool_chest |
| `painted_wooden_bench` | Painted Wooden Bench | Kirill Sannikov | https://polyhaven.com/a/painted_wooden_bench |
| `metal_jerrycan` | Metal Jerrycan | Sean Buckley | https://polyhaven.com/a/metal_jerrycan |
| `vintage_oil_lamp` | Vintage Oil Lamp | Monsta3D | https://polyhaven.com/a/vintage_oil_lamp |
| `barrel_03` | Barrel 03 | Serhii Khromov | https://polyhaven.com/a/barrel_03 |
| `wooden_ladder` | Wooden Ladder | Miroslav Turura | https://polyhaven.com/a/wooden_ladder |
| `old_tyre` | Old Tyre | MP | https://polyhaven.com/a/old_tyre |
| `street_lamp_01` | Street Lamp 01 | Josh Dean | https://polyhaven.com/a/street_lamp_01 |

Notes:

- 31 FBX files and 58 texture JPGs are in `Assets/Resources/PolyHaven/`.
- Every model in the library is used in the game (catalog items, wall items, stalls, props, street lamps and decor). `modern_arm_chair_01` and `potted_plant_01` use multiple material maps, so they have no single diffuse/normal pair in the `Tex` folder; the game gives them a plain tinted material.
- `Tools/fetch_polyhaven_assets.py` can re-download the list; existing files are skipped.

## Unity Asset Store models (free packs)

These models come from free Unity Asset Store packs. They were downloaded into the project with the Unity CLI (`unity assetlibrary import`) under the Unity account that owns them. They are covered by the **Standard Unity Asset Store EULA**: they may be used inside Unity projects but may not be redistributed or resold as standalone assets.

| Folder in `Assets/Resources/AssetStore/` | Model | Pack | Publisher | Pack URL |
|---|---|---|---|---|
| `House01` | Building (brick market house) | Free House 01 - PBR | Unrealistic Arts | https://assetstore.unity.com/packages/slug/181353 |
| `Hydrant` | hydrant_001 (LOD 0) | vrbn Studios Free Buildings URP Bundle 001 | vrbn studios | https://assetstore.unity.com/packages/slug/264015 |
| `Assets/Resources/Survivalist/` | Survivalist (1), (2), (3): rigged human characters (villagers) | Survivalist character | Slayver | https://assetstore.unity.com/packages/slug/181470 |

Notes:

- Only the used model files and their albedo and normal PNGs are kept. The game gives them a URP Lit material at runtime (`AssetLibrary.GetAssetStoreMaterial`) and places them with `VisualFactory.AS`.
- The LOD 1 and LOD 2 meshes, prefabs, shaders and extra maps of the vrbn studio pack were removed after the import.
- Survivalist: three of the four looks are imported with their prefabs, FBX, materials and textures. The first-person arm meshes are switched off. The pack ships with built-in Standard materials; the build step converts them in place to URP Lit (`VanlifeProjectSetup.ConvertSurvivalistMaterials`). Textures are capped at 1024 px by the asset postprocessor. The villagers play a code-driven skeleton animation (no animation clips come with the pack). The fourth look and the fourth-item FPS extras are not imported.
- The Conifers [BOTD] pack was removed from the project on request (2026-12-27). No file of that pack remains.
- Rock formations use the original Poly Haven rocks (`rock_07`, `rock_09`). The trees are the original code-built trees.

## Original project work

All game scripts, generated meshes, generated textures (terrain grass/rock/sand, wood, fabric, metal, desktop and game UI, sky elements, particles) and procedural furniture, camper fittings, vehicles, animals and structures were written/created for this project.

## Reference repositories (read for ideas only, no code copied)

- **Unity Survival RPG** — https://github.com/miransikay/Unity-Survival-RPG (MIT license as stated in its repository; cloned to a temporary folder for reference only).
- **RustLikeGame** — https://github.com/YanchikFox/RustLikeGame (no license file was present in the clone; used only as a read-only reference, no source copied).
- **Unity Grid Based Placement System** — https://github.com/ahmedAwedni/Unity-Grid-Based-Placement-System (read-only reference, no source copied).

None of these repositories' source files are included in this project.

## Requested but unavailable assets

These items from the requested asset lists were **not** added:

- Unity Asset Store: Build-A-House Workshop, Furniture Set Free, House Interior Free, Office Pack Free, Realistic Modern Modular Building 1 (need a signed-in browser/account).
- The two requested Sketchfab models.
- First Person + Third Person Controllers, MotionCore Vehicle, Ezereal Car Controller, MS Vehicle System Free: free packs, but the Unity Asset Library does not list their script files, so they need a manual import in the Unity Editor.
- Easy Build System (Build System) and Dynamic Weather & Day-Night Controller (Lite): paid packs ($14.99 each when checked).

Nothing is redistributed from these packs. Open alternatives are built in-project.

## Engine and packages

- Unity 6 (6000.7.1f1), Universal Render Pipeline 17.7.0, Input System 6.7.0, UGUI 2.7.0, Rider/Visual Studio IDE packages, Collaboration Proxy, Vector Graphics module (from the starter URP project manifest).
- Legacy UI uses Unity IMGUI. No new third-party packages were added.
