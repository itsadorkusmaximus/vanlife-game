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

Notes:

- 22 FBX files and 40 texture JPGs are in `Assets/Resources/PolyHaven/`.
- `modern_arm_chair_01`, `potted_plant_01`, `classic_laptop`, `lightbulb_led` and `wooden_axe` are downloaded but not used by the current item catalog. `modern_arm_chair_01` and `potted_plant_01` use multiple material maps, so they have no single diffuse/normal pair in the `Tex` folder.
- `Tools/fetch_polyhaven_assets.py` can re-download the list; existing files are skipped.

## Original project work

All game scripts, generated meshes, generated textures (terrain grass/rock/sand, wood, fabric, metal, desktop and game UI, sky elements, particles) and procedural furniture, camper fittings, vehicles, animals and structures were written/created for this project.

## Reference repositories (read for ideas only, no code copied)

- **Unity Survival RPG** — https://github.com/miransikay/Unity-Survival-RPG (MIT license as stated in its repository; cloned to a temporary folder for reference only).
- **RustLikeGame** — https://github.com/YanchikFox/RustLikeGame (no license file was present in the clone; used only as a read-only reference, no source copied).
- **Unity Grid Based Placement System** — https://github.com/ahmedAwedni/Unity-Grid-Based-Placement-System (read-only reference, no source copied).

None of these repositories' source files are included in this project.

## Requested but unavailable assets

These items from the original asset list require a signed-in Unity Asset Store account or Sketchfab account and were **not downloaded**:

- Unity Asset Store: Build-A-House Workshop, Furniture Set Free, House Interior Free, Office Pack Free, Realistic Modern Modular Building 1.
- The two requested Sketchfab models.

The project does not redistribute them. Open alternatives are built in-project.

## Engine and packages

- Unity 6 (6000.7.1f1), Universal Render Pipeline 17.7.0, Input System 6.7.0, UGUI 2.7.0, Rider/Visual Studio IDE packages, Collaboration Proxy, Vector Graphics module (from the starter URP project manifest).
- Legacy UI uses Unity IMGUI. No new third-party packages were added.
