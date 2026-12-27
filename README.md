# Vanlife — Open-World Survival & Van-Life Game

A first-person 3D survival game for **Unity 6 (6000.7.1f1), URP**.  
The world is generated at runtime from editable, in-project code, free Poly Haven models and free Unity Asset Store models (brick house, fire hydrants, rock formations). No paid assets are used.

GitHub: <https://github.com/itsadorkusmaximus/vanlife-game>

## Current status

- Built and tested with **Unity 6000.7.1f1** (URP, Windows, D3D11). `Build/Vanlife.exe` is included.
- The built-in self-test passes all checks: `SUMMARY passed=228 failed=0`, `SELFTEST_OK`. It covers title/start, world, gathering, crafting, cooking, storage (including the one-at-a-time Take 1 / Store 1 buttons), building, furniture, camper interior, rear door open/close/lock, doorway walk-in clearance, clear camper floor, wheel geometry (flat axle, flush with the body, below the floor, on the ground), workstation power, weather, sleeping, camper driving (enter, drive, steer with steering front wheels and rolling wheels, brake, exit), real ghost placement (foundation on the ground, walls snapping to foundation edges, furniture on the ground, item on the camper floor, placement grid shown on the snap cell and hidden afterwards), menus (title and pause Settings and Controls pages, settings applied to the camera and audio, backpack slot clicks and hotbar selection, hotbar wheel cycling that wraps both ways, tablet app switching), abandoned vehicle restoration (wreck state, restore prompt and panel, refused repairs and upgrades, the three repair steps with their visuals and materials, the rear doorway clearing, the three upgrades with their parts and cabin light, top speed bonus, driving the restored camper, save and load of repair progress and upgrades), furniture inside a rotated vehicle (the ghost and the placed item follow the vehicle's own angle, 45° steps), climbing (onto the camper roof, and up the three-story lookout cabin floor by floor to its roof, then standing on it), wall-mounted items (every wall item hangs on a wall with the real ghost at the set height and facing out of the wall; a wall cabinet hangs on the camper interior wall, aligned with the vehicle), villagers (aim prompt, talk window opens and closes, a trade with materials, refused trade, both requests with their rewards and one-time use, save and load of trades and finished requests), timber stairs (placed with 10 step colliders and the top at 3.24 m, the player walks up the steps with the real controller and stands on the landing; a floor ghost snaps to the landing on the next grid cell, is placed flat with the landing and is held up by the stairs at 82%; a wall and a window build on that floor; X removes the aimed stairs and the aimed wall with a 50% refund), weapons and theft (four weapons with recipes, a spear hit hurts Ben and makes him angry, an angry villager refuses trade and help, two hits knock him out, the steal prompt shows, stealing takes scrap then empties the stock, load keeps the stock empty and wakes him calm), graphics (lamp posts with free Poly Haven bulbs at the camp and the hamlet), a placement sweep of every catalog item (all 49 non-structure items show a valid ghost, appear when placed and are not buried; 42 stand on the ground and 7 hang on walls) and a full save/load round trip.
- Verified in the built game at 1600×900 with screenshots (`00_title.png` … `21_villager_knocked_out.png`): daylight camp, camper exterior and interior, two-story cabin, workstation, living room, backpack/crafting, build catalog, pause menu, settings page, controls page, night camp, after-load view, foundation placement ghost with the snap grid, the abandoned camper wreck, the restore panel, the restored camper with its upgrades, the restored camper from the driving camera, the trader and her stall, the talk window, the view from the camper roof, the three-story lookout cabin and its roof, the restored camper furnished with the new camper-fit and wall items, the timber stairs at the base camp with a floor slab held up by the landing and a leaning wooden ladder on the cabin wall, a knocked-out villager with the steal prompt, the free Asset Store brick market house and a fire hydrant in the hamlet (`22_asset_store_hamlet.png`, `22b_hydrant.png`), close views of the deer, wolf, bear, rabbit, fox and boar (`23_wild_deer.png` … `23e_wild_boar.png`), close views of the camper front and wheel (`24_camper_front.png`, `24b_camper_wheel.png`), the settler villager in the hamlet (`25_villager_settler.png`), a dead deer with the butcher prompt (`26_deer_carcass.png`) and the hunting rifle in first person with the hotbar ammo count (`27_rifle_view.png`). The backpack, build catalog, storage, restore, villager talk, pause menu, settings and controls screens are now all drawn inside the tablet shell, and the title screen Settings and Controls pages use it too. The final set is saved in `Screenshots/` together with `selftest.log`.
- The self-test takes its screenshots into `-captureDir` when run with `-selftest`; it uses a separate save file (`savegame_selftest.json`) and removes it when done, so it does not touch a normal save.

## How to run

1. Sign in to Unity (Unity Hub, or `unity auth login` with the Unity CLI) and activate a license (`unity license activate --personal --accept-eula`).
2. Open this folder in Unity Hub with editor **6000.7.1f1**.
3. In the menu bar choose **Vanlife → Setup Project**, then **Vanlife → Build Windows**.  
   `Setup Project` creates `Assets/Scenes/VanlifeWorld.unity` (the original `SampleScene` is kept) and sets window size 1600×900.
4. Run `Build/Vanlife.exe`.

Command-line alternative:

```bash
"/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe" -batchmode -quit \
  -projectPath "<path to this VanlifeGame folder>" \
  -executeMethod Vanlife.EditorTools.VanlifeProjectSetup.BuildWindows \
  -logFile "<path>/build.log"
```

The built game uses the legacy Input Manager.

## Controls

| Input | Action |
|---|---|
| `W A S D` | Walk |
| Mouse | Look |
| `Left Shift` | Sprint (uses stamina) |
| `Space` | Jump. Walk into a wall, a vehicle side or the edge of a roof or floor and press `Space`: the player climbs up onto it (uses stamina) |
| `1` – `6` | Select hotbar slot directly |
| Mouse wheel | Step through the hotbar slots, both ways (weapons and tools). While placing a piece the wheel rotates the ghost instead |
| `E` | Interact / talk to a villager / gather / loot / open storage / fill water / sleep / use PC, lamp or stove / open or close a door (house doors and the camper/RV rear door) / enter or exit a vehicle when aiming at it / open the repair list of an abandoned camper or RV |
| `U` (aiming at your restored camper or RV) | Open the restore and upgrade list again |
| `L` (aiming at a door) | Lock or unlock the door. A locked door closes and stays shut until you unlock it |
| `W` `S` / `A` `D` / `Space` | While driving: drive or reverse / steer / brake |
| `F` | Use the selected consumable (eat, drink, bandage) |
| Left mouse | Swing the selected melee weapon [1-6] at trees, rocks, plants, animals or villagers, or fire the selected gun [1-6]. Guns use Ammo or Shotgun Shells |
| `E` (aiming at a dead animal) | Butcher the carcass: take raw meat, hide and bone, one at a time |
| `R` (aiming at a knocked-out villager) | Steal one item from the villager's stock. Knock them out first with a weapon |
| `B` | Open or close the tablet **Build** app. After you pick an item you can still look and walk to aim the ghost; left click places it, `R` rotates, right click or `Esc` cancels |
| `Tab` or `I` | Open or close the tablet **Backpack** app. Click a hotbar slot to hold it; click a backpack slot to swap it with the selected hotbar slot |
| `R` / `Q` | Rotate the placement ghost clockwise / counter-clockwise (`Left Shift` = 15° steps) |
| Mouse wheel (in placement) | Rotate the placement ghost |
| Left / Right arrow (in placement) | Rotate the placement ghost |
| Left mouse (in placement) | Place |
| Right mouse | Cancel placement |
| `X` (or `Delete`) | Remove the piece or item you aim at: your own walls, windows, doors, floors, roofs, foundations, or any furniture and item you placed (including the stairs). Gives back 50% of the cost. Also works while placing. Unsupported pieces above collapse (25% refund) |
| `G` (aiming at your furniture) | Move / rotate furniture |
| `F5` / `F9` | Quick save / quick load (includes parked and driven vehicle positions) |
| `Esc` | Close the tablet, cancel placement, step back one page, then resume or open the pause tablet |
| `E` (aiming at a crate, chest, workbench, vehicle or villager) | Open that app on the tablet: Storage, Restore or Villager |

**Tablet menus:** every in-game menu is an app on one tablet screen with a status bar (app name, day, time, weather) and an app tab row.

- **Tab row in the world:** `Backpack`, `Build`, plus the `Storage`, `Villager` or `Restore` tab only while that window is open, and `Close [Esc]`. Click a tab to switch apps without closing the tablet.
- **Backpack app:** 24 slots on the left (hotbar slots are the first 6). On the right is crafting with a filter row: `All`, `Weapons & Ammo`, `Survival`. Hover a recipe to read it in the box below.
- **Build app:** all categories in one row of pills, items in 2–3 columns. Rows you cannot afford are tinted red.
- **Storage, Villager and Restore** are full tablet apps with the same tab row.
- **Pause tablet (`Esc`):** the tablet home screen with big tiles: Resume, Save Game, Load Game, Settings, Controls, Quit to Title and Quit Game. The `Settings` app (mouse sensitivity, field of view, master volume, invert mouse Y, reset to defaults — changes apply at once and are saved) and the `Controls` app (full key list) are shared with the title screen, which also draws them inside the tablet.

## What is in the game

- **World:** 240 m procedural valley with hills, forest, lake, roads, and an abandoned hamlet with three modular houses: two are two-story, one is three-story. A three-story timber lookout cabin stands on the west side of the base camp. Floors have full colliders, so roofs and upper floors can be walked on.
- **Climbing:** walk into a wall, a vehicle side, a roof edge or the edge of an upper floor and press `Space`. The player pulls up onto it (up to about 3.9 m per climb, costs stamina). This gets you onto camper and RV roofs, onto the lookout cabin floor by floor up to its roof, and onto the hamlet roofs. Jump with `Space` in the open as before.
- **Survival:** health, hunger, thirst, stamina, energy, warmth, bleeding damage from wolves/bears, cold at night and in rain, death and respawn at base camp.
- **Gathering and scavenging:** trees, rocks, fiber plants, berry bushes, lake water, toolboxes, boxes, a covered car and house storage loot.
- **Inventory and crafting:** 24-slot backpack, 6-slot hotbar, storage chests; craft four melee weapons, four guns, Ammo, Shotgun Shells, Bandage, Cooked Meal, Cooked Meat and Purified Water. The crafting list has two columns and a filter row (`All`, `Weapons & Ammo`, `Survival`), and shows the hovered recipe's description at the bottom.
- **Weapons and fighting:** select a weapon in the hotbar and left click. Each weapon has its own first-person model:
  - **Stone Axe** — 36 damage, 3.5 m reach; gathers faster (Wood 2, Stone 2)
  - **Stone Spear** — 34 damage, 4.6 m reach, a forward thrust. Good against wolves and bears (Wood 3, Scrap 1)
  - **Scrap Machete** — 46 damage, 3.2 m reach, fastest swing (Scrap 4, Cloth 1)
  - **Stone Club** — 28 damage, 3.0 m reach (Wood 4, Stone 2)
  - **9mm Pistol** — semi-auto gun, 36 damage, 45 m range, fast shots, uses 1 Ammo per shot (Scrap 6, Wood 1, Electronics 1)
  - **Revolver** — 62 damage, 55 m range, slow and hard hitting, uses 1 Ammo per shot (Scrap 8, Wood 1)
  - **Hunting Rifle** — scoped bolt-action, 115 damage, 110 m range, one shot drops a deer, uses 1 Ammo per shot (Scrap 10, Wood 4, Electronics 1)
  - **Pump Shotgun** — fires 9 pellets of 15 damage each with a wide spread, 26 m range, uses 1 Shotgun Shell per shot (Scrap 10, Wood 4, Cloth 1)
  - **Ammo** (craft 8: Scrap 2, Fuel 1) and **Shotgun Shells** (craft 4: Scrap 2, Fuel 1, Cloth 1); scavenged loot boxes sometimes hold ammo or shells.
  A melee swing hits the first animal, villager or gatherable node along the view line. A gun fires a ray along the view line with a muzzle flash and recoil; the shot uses one round and stops at the first animal, villager, wall, vehicle or the ground. **Scrolling weapons and ammo:** roll the mouse wheel to step through the 6 hotbar slots (or press `1`–`6`). Every gun slot on the hotbar shows its ammo count right on the slot (`Ammo N` or `Shells N`, orange when you have rounds, red when empty), and the line above the hotbar shows the held item and its ammo. The backpack slots for guns also show their ammo. A shot at a villager hurts them like a melee hit. Neither a swing nor a shot goes through a wall or a vehicle.
- **Butchering dead animals:** a hunted animal now stays where it fell as a carcass lying on its side. Aim at it and press `E` to take one part at a time: raw meat first, then hide, then bone. Deer and boar give 3 Raw Meat, 1 Hide and 1 Bone; a bear gives 3 Raw Meat, 2 Hide and 1 Bone; a wolf or fox gives 1 Raw Meat, 1 Hide and 1 Bone; a rabbit gives 1 Raw Meat and 1 Hide. Raw Meat can be eaten as it is (small hunger gain, slight sickness) or cooked with Fuel into **Cooked Meat** (52 hunger, 10 health) in the backpack recipe list. Carcasses rot away after 7 minutes.
- **Attack and steal from villagers:** villagers have 60 hp and remember attacks. A hit makes a villager angry: they shove you back when you stay close, and an angry villager will not talk, trade or take help. Two spear hits, or a machete hit plus another, knock a villager out for 25 s: they fall to the ground and the prompt changes to **[R] Steal from …**. Press `R` to take one item from their stock (Mara: 2 Scrap, 1 Cloth, 1 Bandage; Ben: 3 Scrap, 1 Electronics, 1 Fuel; Lena: 1 Clean Water, 1 Bandage, 2 Food). When the stock is empty, `R` says there is nothing left. A knocked-out villager wakes up after the timer, stays angry until the next load, and their remaining stock is saved.
- **Cooking:** campfire, electric stove and camper kitchenette; recipes use Food and Fuel.
- **Building:** 4 m grid, ghost preview, rotation (R / Q, mouse wheel or Left / Right arrows), a visible snap grid with the highlighted cell under the ghost (4 m for structures, 0.25 m for furniture, 1 m for vehicles; red when blocked), foundations, timber walls, doors, windows, floors, roofs, any number of stories (put floors on top of walls, then walls on top of the floors; each story is 3.2 m tall and you can climb from one floor to the next or place **Timber Stairs**), support/stability checks, collapse, demolition refunds. Aim a Floor or Foundation ghost at Timber Stairs and it snaps to the next 4 m cell, flat with the stairs top landing; the stairs hold it up, so walls, windows and doors can then be built on it as usual. All costs are checked against the backpack. While the ghost is active the camera still follows the mouse. Walls, doors and windows aimed at a foundation or floor snap to the nearest cell edge; floors and roofs snap over the cell centre. The colliders of foundations, floors and roofs match their visible top surface, so items placed on them sit on the top instead of sinking in. Dirt roads are part of the ground, so items also sit on the road surface. Furniture snaps to 0.25 m on grounds, floors, desks and the camper floor, and to 0.125 m in a vehicle's own space, so it also snaps cleanly when the vehicle is parked at an angle. Inside a vehicle the rotation turns in 45° steps (15° with `Left Shift`) from the vehicle's own forward direction, and the placement grid shows the vehicle's grid, so furniture lines up with the vehicle walls instead of the world grid. A small wall tolerance lets furniture stand against walls and fit inside the narrow camper interior.
- **Timber Stairs (Structure catalog):** a 1 m wide flight of 9 timber steps (36 cm rise each), 2.9 m deep, 3.24 m high, with a top landing, side boards and handrails (Wood 8, Scrap 2). Place it like furniture on the ground or on a floor. Every step has its own collider, so the player walks up with `W` and stands on the landing. It reaches a second-story floor (3.2 m) or a roof edge, and its footprint blocks other furniture like any placed object. A floor or foundation snaps to its landing (see Building).
- **Furniture and customization:** sofa, armchair (free Poly Haven model), coffee table, sideboard, bookshelf, cabinet, stove, bed, dining chair, potted plant, chest, water barrel, plus the new **Wooden Crate** (storage, 12 stacks, free Poly Haven model), **Tool Chest** (metal storage, 12 stacks, free Poly Haven model), **Garden Bench** (painted timber bench, free Poly Haven model) and **Oil Lamp** (vintage lamp, free Poly Haven model). Press **G** to move/rotate placed furniture and **X** to remove it.
- **Camper Fit catalog:** compact pieces sized for the camper van and RV: bed, desk, kitchenette (cook with `E`), slim storage cabinet, water system, LED lantern, plus the new **Camper Dinette** (two facing benches and a table), **Camper Bench Sofa** (narrow sofa with a storage drawer, `E` opens it), **12V Camper Fridge** (compressor fridge with door, handle and vent grille), **Camper Table** (single-leg table) and **Camper Compost Toilet** (wooden lid and vent pipe). Also new in Camper Fit: **Jerrycan** (metal fuel can, free Poly Haven model). The wall items below also fit a camper wall.
- **Wall Items catalog (hang on walls):** aim at a wall, a vehicle wall or the inside wall of a camper/RV and click. The item hangs flush on that wall face, facing into the room, at a set height above the floor (about 1.1–1.3 m), and slides along the wall in 0.25 m steps (0.125 m in a vehicle's own space) so it lines up with the vehicle even when it is parked at an angle. On a camper or RV wall it turns in 45° steps from the vehicle. Press **G** to move a hung item to another spot. Items:
  - **Wall Cabinet** — cream two-door cupboard with chrome handles; `E` opens 12 storage slots (fits inside a camper, above a table or counter)
  - **Wall Shelf** — timber shelf on steel brackets with books, a jar and a mug
  - **LED Wall Light** — slim warm light bar that switches on and off with `E` (also works under a wall cabinet)
  - **Wall TV** — thin flat-screen TV that switches on and off with `E`
  - **Wall Tool Rack** — timber board with chrome pegs, a tool pouch, a rag and a free Poly Haven wooden axe hanging on it
  - **Camper Curtain** — fabric curtain in two colours on a rod with rings
  - **Coat & Bag Rack** — board with pegs, a hanging jacket and a shoulder bag
  Wall items need a vertical wall: on open ground the ghost stays red and the HUD says to aim at a wall.
- **Modern PC workstations:** computer desk, tempered-glass PC tower, single/dual/triple monitors, laptop, keyboard and mouse, speaker pair, headphones, desk lamp, desk accessories, gaming chair. Press **E** on the PC or a linked monitor to boot the station; monitors glow and show generated desktop screens.
- **Abandoned vehicles (restore and upgrade):** two derelict wrecks wait in the valley: an abandoned camper van beside the base camp and an abandoned RV at the end of the hamlet street. Aim at a wreck and press `E` to open the repair list. Three repair steps bring it back: clear the wreck (tarp, junk and boards, with Poly Haven boxes and a toolbox from the project library), patch the body (rusty paint and broken glass return to clean paint and glass), and fit wheels and the battery (the wheels go on and it drives). A wreck cannot be driven before the last step. After that, three upgrades can be installed once each: a roof rack with a Poly Haven toolbox and a cargo case, a solar roof panel with a warm cabin light, and an off-road kit (bull bar, snorkel, spare wheel on the rear door, +18% top speed). Aim at a restored vehicle and press `U` to open the list for upgrades. Repair progress and upgrades are saved.
- **Camper vans and RVs:** walk-in camper van and RV with a clear, open living space (wide 1.05 m rear doorway, nothing on the floor, plain front wall), windows, steps and interior lighting. The hinged rear door starts open, opens straight back clear of the doorway, and closes, opens and locks with `E` / `L`. The body has a real lower shell: body-coloured rocker panels below the floor, cut-out wheel arches with black arch trims and dark wheel wells, a narrow chassis rail between the wheels, mud flaps, full cab door panels with windows, door seams and handles, and front fenders. The four wheels lie flat with their axle across the vehicle, sit in the arches with the outer tyre face flush with the body side, and stay below the interior floor. Each wheel has a tyre, an alloy rim, a hub cap and five spokes. Place compact camper furniture (bed, desk, kitchenette, cabinet, water system, lantern) inside; it moves with the vehicle. Two extra camper/RV shells can be parked from the Vehicles catalog page. Aim at a vehicle and press `E` to drive it: chase camera, `W`/`S` drive or reverse, `A`/`D` steer, `Space` brake, `E` exit on the driver's side. The vehicle follows the terrain, the wheels roll around their axles and the front pair steers, solid objects and deep water stop it, and its saved position is restored on load.
- **Villagers:** three friendly villagers live in the valley, each with a name, role and a talk window (`E`):
  - **Mara the Trader** stands at the base camp beside her market stall (timber stall with a cloth awning and free Poly Haven goods: toolbox, cardboard box, bandages, water can, scrap). She trades: 8 Wood → 3 Scrap, 6 Stone → 2 Cloth, 5 Fiber → 1 Electronics, 5 Scrap → 1 Bandage. A trade is refused when you lack the materials or your backpack is full.
  - **Ben the Mechanic** stands at the hamlet beside the abandoned RV with a crate of tools (Poly Haven toolbox and a loose tyre). He tells you how to restore the RV and asks for 8 Scrap; the reward is 2 Electronics and 1 Fuel.
  - **Lena the Settler** stands by the hamlet houses with a Poly Haven crate and potted plant. She asks for 3 hot meals; the reward is 2 Bandages and 2 Clean Water. Each request can be done once.
  Villagers walk a few steps around their home spot, stop and face you when you come close, and cannot be walked through. Trades done and finished requests are saved.
- **Realistic human villagers:** the three villagers (Mara the trader, Ben the mechanic, Lena the settler) use rigged human models from the free Unity Asset Store pack "Survivalist character" (Slayver): three different looks with caps, shirts, jeans, gloves, vests and a backpack, real skin, faces, hair and fabric textures. Their 17-bone skeleton is animated by code: legs and arms swing in a walk cycle, the chest breathes when idle, the head turns toward the player, and an angry villager lifts both arms. A knocked-out villager lies still with the arms at the sides. If the model is missing, the old rounded figure stays as a fallback. The pack's built-in materials are converted to URP Lit in the build step, and its textures are capped at 1024 px.
- **Lifelike wildlife, villagers and vehicles:** animals have jointed legs, a fur coat, a neck and head with eyes, ears (and antlers on deer) and a tail. They walk with a real trot or rabbit bound, and calm animals graze and twitch their ears when idle. Foxes have orange fur, a white bib and tail tip, black lower legs and pointed ears; boars have a dark bristly mane, a flat snout disc with nostrils, cloven toes and two curved tusks. The camper and RV have two-tone paint, a rounded roof and corner posts, detailed wheels (tread lugs, alloy spokes, brake disc, lug nuts), chrome grille badge and bezels, lit head and tail lamps, amber indicators, wipers, antenna, mirrors, awning case, hitch, exhaust and inside curtains. Wrecks swap all new paint and lamps for rusted and broken versions and restore them at repair step 2.
- **Animals and enemies:** deer, rabbits, foxes, boars, wolves and bears with wandering, fleeing, chasing and attacking behaviour; hunt with a weapon or a gun, then butcher the carcass for meat, hide and bone.
- **Lifelike forest and land:** two tree kinds grow in the valley: dark conifers with 8 stacked needle tiers, drooping boughs and a spire, and broadleaf trees with spreading limbs, leaf sprays and a rounded crown. Every tree has a flared trunk base and five buttress roots that grip the ground, plus a stump left after chopping. The ground is covered with about 600 grass tufts in natural drifts (taller where the drift is dense), 70 wildflower patches, 46 reed clumps along the lake shore, 90 pebbles and 6 fallen mossy logs. None of the ground cover has a collider, so it never blocks building or driving. The grass and bark textures are larger and more detailed (green and dry straw patches, fine blade streaks; deep bark furrows with moss), and the terrain texture tiles over a larger area to hide repeats.
- **Graphics and realism upgrade:** the game runs with higher quality settings: high-resolution shadows out to 95 m with 4 cascades, 8 pixel lights, 4x anti-aliasing and forced anisotropic texture filtering. Nine more free Poly Haven models are used: the hamlet street lamps are now the `street_lamp_01` model with a warm light that comes on at night (the camp still has its timber post with the `lightbulb_led` bulb); a `barrel_03`, an `old_tyre` and a leaning `wooden_ladder` are placed as props at the camp and along the hamlet street; `wooden_crate_01`, `metal_tool_chest`, `painted_wooden_bench`, `vintage_oil_lamp` and `metal_jerrycan` are new placeable items; `classic_laptop` sits on Mara's stall. All 31 Poly Haven models in the project library are now in use.
- **Free Asset Store models:** the hamlet has a realistic brick market house ("Free House 01 - PBR" pack, free) with a brick albedo and normal map on a URP Lit material and a solid collider, and two fire hydrants from the vrbn studios "Free Buildings URP" pack beside the street. The models are in `Assets/Resources/AssetStore/` and load through `VisualFactory.AS`.
- **Day/night and weather:** sun and moon, sky colour, fog, rain particles, storms with lightning flashes, and a global URP post-processing profile (bloom, ACES tonemapping, colour adjustments, vignette).
- **Save/load:** quick save with `F5`, restore with `F9` or the title menu. Saves player state, inventory, time/weather, structures, placed objects, powered devices, storage contents, camper interior furniture, parked vehicles, vehicle repair progress, villager trades, finished requests and their remaining stock, and resource node states.

## Automated self-test

The game has a built-in check mode that uses the real game systems (no mouse or keyboard input):

```bash
Build/Vanlife.exe -selftest -captureDir "C:/Temp/vanlife_shots"
```

It starts a new game, writes screenshots (`00_title.png` … `19_camper_furnished.png`, including `02b_camper_rear_door.png`, `08b_pause_menu.png`, `08c_settings.png`, `08d_controls.png`, `13_abandoned_wreck.png`, `13b_restore_panel.png`, `14_restored_camper.png`, `15_restored_camper_driving.png`, `16_villager_trader.png`, `16b_villager_talk.png`, `17_on_camper_roof.png`, `18_lookout_cabin.png`, `18b_on_cabin_roof.png`, `19_camper_furnished.png`, `20_timber_stairs.png`, `21_villager_knocked_out.png`, `22_asset_store_hamlet.png`, `22b_hydrant.png`, `23_wild_deer.png`, `23a_wild_wolf.png`, `23b_wild_bear.png`, `23c_wild_rabbit.png`, `23d_wild_fox.png`, `23e_wild_boar.png`, `24_camper_front.png`, `24b_camper_wheel.png`, `25_villager_settler.png`, `26_deer_carcass.png`, `27_rifle_view.png`) and `selftest.log`, then exits with code 0 if all checks pass. Last run: 228 passed, 0 failed. It checks:

- title screen and start flow, title Settings and Controls pages; world, trees, rocks, loot, wildlife, hamlet and starter camper
- gathering (axe bonus, node depletion), water, looting, crafting, eating, cooking, storage, sleeping, weather and fire warmth
- building with support rules (a 2×2-cell cabin with a second story), refused invalid placements, costs and refunds
- camper interior furniture, rear door open/close/lock prompts, a player-sized capsule fits through the open doorway and is blocked by the closed door, underbody stays below the interior floor, modern workstation and powered devices
- camper wheels at rest: all four stand flat with the axle across the vehicle, the outer tyre faces are flush with the body sides, wheel tops stay below the interior floor and all four touch the ground
- house door lock, shut and unlock flow
- camper driving: enter, drive and steer with the chase camera, ground fit, wheels roll while driving (measured turns in 0.25 s), front wheels steer and all wheels keep their axle along the vehicle axle, brake, exit beside the vehicle
- placement through the real ghost code: foundation on open ground, wall snapped to the foundation edge, perpendicular side wall, chair on the ground, water system on the camper floor
- placement grid: visible while the ghost has a surface, highlights the 4 m snap cell for structures and the footprint for furniture, hides when placement ends
- menus: pause tablet home screen, Settings and Controls apps, settings reach the camera field of view and audio volume; backpack slot click swaps with the selected hotbar slot; storage Take 1 and Store 1 move exactly one item
- weapons and tablet: the mouse-wheel hotbar step (`CycleHotbar`) wraps from slot 1 to slot 6 and back and ignores an empty step; `OpenTabletApp` switches the tablet between the Backpack and Build apps, and `CloseAnyOpenPanel` closes it
- abandoned vehicle restoration: two wrecks start abandoned with no wheels, debris and rusted paint; the wreck cannot be driven; the restore prompt and repair panel open and close; repairs and upgrades are refused without materials or before the vehicle is restored; the three repair steps clear the debris and rear doorway, restore clean paint and glass, then fit the wheels; materials are spent as listed; the three upgrades appear on the camper, the solar upgrade lights the cabin light, the off-road kit raises the top speed, and the roof toolbox and rear spare wheel exist; the restored camper drives; save and load bring back the restored camper and its upgrades and keep the untouched RV wreck abandoned
- vehicle interior rotation: inside the restored camper (parked at 28°) the furniture ghost yaw is a multiple of 45° from the vehicle yaw, the placed chair is parented to the vehicle with a straight local yaw, and one rotation step adds exactly 45° in vehicle space
- climbing: the player climbs onto the restored camper roof and stands on it; then climbs the three-story lookout cabin from the ground to the second-story floor, to the third-story floor, to the roof, and stands on the roof
- villagers: three villagers exist; aiming at Mara shows the talk prompt; the talk window opens and closes; a trade takes 8 wood and gives 3 scrap; a trade without materials is refused; Lena's and Ben's requests take their items, pay their rewards and can be done only once; load restores the trade count and both finished requests
- wall items: every wall-mounted catalog item is hung on the camp lookout cabin walls through the real ghost code; each must be valid on the wall, mount at the set height above the floor, face out of the wall, and show a visible model that does not hang below its mount point
- camper interior wall cabinet: the ghost hangs on the inside wall of the restored camper (parked at 28°) facing into the room, aligned with the vehicle, and the placed cabinet is parented to the camper at the set height; the restored camper is then furnished with 12 pieces (dining chair, dinette, bench sofa, fridge, table, wall cabinet, TV, shelf, light, curtain, hooks, tool rack) for screenshot `19_camper_furnished.png`
- timber stairs: a flight is placed at the base camp; its 10 step colliders reach 3.24 m; the player walks up the steps with a real CharacterController move loop and stands on the landing; a Floor ghost aimed at the stairs snaps to the next 4 m cell flat with the landing (y = landing top − floor thickness) and is held up by the stairs (82% stability); a wall and a window then snap onto that floor; X removes the aimed stairs (refunds 4 wood) and the aimed wall (refunds 2 wood); screenshot `20_timber_stairs.png`
- weapons, guns and butchering: four melee weapons and four guns exist, and every weapon, ammo type and cooked meat has a crafting recipe; the hunting rifle fires and uses one round of ammo; a dead deer leaves a 5-part carcass, and butchering it gives 3 raw meat, 1 hide and 1 bone; the spear hits Ben for 34 damage and makes him angry; an angry villager refuses to trade or accept help; the second hit knocks him out; aiming shows the steal prompt; stealing takes 1 scrap, then the rest of his stock, then reports nothing left; after save and load the stock stays empty and he is awake and calm again; screenshot `21_villager_knocked_out.png`
- graphics: at least four night lamp posts with free Poly Haven bulbs exist at the base camp and the hamlet; the free Asset Store brick house stands in the hamlet with a URP Lit material, normal map and collider; two free Asset Store fire hydrants stand beside the street with colliders and textures
- catalog placement sweep: every one of the 49 non-structure items is placed through the real ghost code (42 on open ground, 7 on walls); each must show a valid ghost and a visible model of the right height, not buried and not hanging too tall (this caught 4 Poly Haven models that shrank to about 1 cm)
- save/load round trip of structures, placed objects, camper items, driven camper pose, inventory, chest storage, power states and time

## Project layout

| Path | Purpose |
|---|---|
| `Assets/Scripts/GameBootstrap.cs` | Scene entry point; creates the game and handles `-autostart`, `-continue`, `-selftest` |
| `Assets/Scripts/GameManager.cs` | World setup, time, weather helpers, cooking, sleeping, save/load |
| `Assets/Scripts/GameData.cs` | Items, placeables, costs and recipes |
| `Assets/Scripts/WorldBuilder.cs` | Terrain, roads, lake, vegetation, rocks, camp, hamlet, wildlife |
| `Assets/Scripts/BuildSystem.cs` | Placement, snapping, support, demolition, direct API |
| `Assets/Scripts/VehicleFactory.cs` | Camper van and RV geometry/interiors |
| `Assets/Scripts/VisualFactory.cs` | Poly Haven loading plus editable procedural furniture, devices and animals |
| `Assets/Scripts/WorldInteractables.cs` | Resource nodes, placed objects, devices, vehicles |
| `Assets/Scripts/PlayerController.cs` | First-person controller, survival stats, gathering, combat |
| `Assets/Scripts/AnimalAI.cs` | Deer, rabbit, wolf and bear behaviour |
| `Assets/Scripts/NpcSystem.cs` | Villagers: looks, wandering, talk window data, trades and requests |
| `Assets/Scripts/VehicleRestore.cs` | Repair steps, upgrades and wreck visual parts |
| `Assets/Scripts/WeatherSystem.cs` | Sun/moon, sky, fog, rain, lightning |
| `Assets/Scripts/GameUI.cs` | Title screen, HUD, and the tablet shell with all apps: backpack/crafting, build, storage, restore, villager, pause home, settings and controls |
| `Assets/Scripts/GameSelfTest.cs` | Automated checks and screenshots |
| `Assets/Editor/VanlifeProjectSetup.cs` | Scene creation, player settings, asset import settings, Windows build |
| `Assets/Resources/PolyHaven/` | 31 CC0 FBX models, textures, source metadata |
| `Assets/Resources/AssetStore/` | Free Unity Asset Store models: brick house (House01) and fire hydrant (Hydrant) |
| `Tools/fetch_polyhaven_assets.py` | Script that downloads the Poly Haven assets |
| `Legacy~/OldPrototype/` | Earlier unfinished prototype scripts, kept outside Unity compilation |

## Not included / limitations

- **Asset Store packages** from the original list (Build-A-House Workshop, Furniture Set Free, House Interior Free, Office Pack Free, Realistic Modern Modular Building 1) and the **two Sketchfab models** need a signed-in browser/account. They were not downloaded. Equivalent editable items are built in the project instead.
- From the later Asset Store list, two free models are used: Free House 01 - PBR and fire hydrants from vrbn studios Free Buildings URP Bundle 001. The vrbn city buildings are 0.9–2.6 GB each, so they were not added. First Person + Third Person Controllers, MotionCore Vehicle, Ezereal Car Controller and MS Vehicle System Free are not listed in the Unity Asset Library, so they need a manual import from the Unity Editor. Easy Build System and Dynamic Weather & Day-Night Controller Lite are paid. The game keeps its own player controller, vehicle physics, build system and weather system.
- Models for furniture are Poly Haven CC0 assets; most workstation gear, camper fittings, vehicles, structures, animals and the villagers are generated in code. The villager stalls also use free Poly Haven models (toolbox, cardboard box, potted plant).
- The archived old prototype includes earlier prototypes of a drivable van and NPCs; none of that code is active. The active villagers are new code in `Assets/Scripts/NpcSystem.cs`.
- Climbing is a direct pull-up (about 0.4 s per climb) with no hand animation and no ladder or stair piece in the catalog yet.

## Credits and licenses

See `CREDITS.md`.
