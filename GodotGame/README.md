# Vanlife - Godot 4.8 port

Open valley survival game. Realistic environment and animals made from real
scanned and photogrammetry assets (CC0). No low-poly models.

Engine: Godot 4.8 stable, Forward+. GDScript only. No plugins.

## Run

Open `VanlifeGame/GodotGame/project.godot` in Godot 4.8 and press F5.
Or from a terminal:

    Godot_v4.8-stable_win64.exe --path VanlifeGame/GodotGame

## Controls

| Key | Action |
| --- | --- |
| W A S D | Move |
| Mouse | Look |
| Shift | Run (uses stamina) |
| Space | Jump |
| Left click | Hit animal, or gather what you look at |
| E | Gather, or drink at the lake shore |
| F | Enter or leave the camper (near it) |
| Tab | Inventory and crafting |
| B | Build menu |
| H | Help |
| F5 / F9 | Save / load |
| Esc | Close window, or pause menu |

While you drive: W / S = throttle and brake, A / D = steer, Space = handbrake.
In build mode: left click places, R rotates, right click or Esc cancels.

## What is in the game

- **World** (built in code, `scripts/world.gd`): 240 m valley with a camp, a dirt
  road, a lake with a sand shore, forest, meadow and rock rim.
  PBR ground: real grass and rock textures, triplanar rock on slopes, sand beach.
- **Sky and light**: HDRI panorama sky, sun with soft shadows, SSAO, glow, fog.
  Full day and night cycle (24 real minutes per day) with a moon at night.
- **Weather**: Clear, Cloudy, Fog, Rain and Storm. Rain shows streaks and fog
  thickens.
- **Nature**: real Poly Haven models: firs, young firs, broadleaf trees, shrubs,
  ferns, grass clumps, boulders, mossy rocks, dead trunks and stumps. Meadow
  grass is drawn with MultiMesh. Big meshes are simplified with meshoptimizer
  (`*_lite.glb`) so the game runs on integrated graphics.
- **Animals** (`scripts/animals.gd`): real scanned CC0 models from grab3d.com.
  Deer (red stag), wolf, bear and boar have walk/run/idle animation clips. Fox
  and rabbit are static scans moved with a lope and hop.
  - Deer, boar, fox and rabbit flee when you come close or hit them.
  - Wolf and bear hunt the player, more often at night (wolf 8, bear 18 damage).
  - A hurt boar charges back.
  - Dead animals give raw meat and hide.
- **Survival** (`scripts/game.gd`, autoload `G`): health, hunger, thirst, stamina.
  Eat and drink from the inventory. At zero health you pass out and wake at
  camp. Water comes from the lake shore.
- **Gathering**: trees and dead trunks give wood, boulders and rocks give stone,
  shrubs give fiber or berries. Each node has a small number of uses.
- **Inventory and crafting** (`scripts/data.gd`, `scripts/ui.gd`): 15 items,
  8 recipes (axe, pickaxe, torch, bandage, cloth, water bottle, cooked meat,
  campfire kit) and Use buttons for food, water and bandages.
- **Building** (`scripts/build_system.gd`): 9 build items (walls, floor, roof,
  door, fence, campfire, chest, bed, torch post). Ghost preview with cost,
  1 m grid snap, rotation, saved with the game.
- **Camper** (`scripts/vehicle.gd`): drivable van built from smooth meshes with
  a chase camera. It follows the terrain and tilts on slopes.
- **Save and load**: inventory, stats, clock, weather, player position and all
  placed building pieces go to `user://vanlife_save.json`.

## Not ported yet

Villagers and the trader, hamlet buildings, camp structures, campfire and bed
functions, animal sounds, weapons other than the bare hand, swimming, and the
old Unity self-test.

## Checks

- Developer self-test of the game systems (42 checks):

      Godot_v4.8-stable_win64.exe --path VanlifeGame/GodotGame -- --selftest

  Prints `SELFTEST passed=N failed=N`.
- Screenshots in `screenshots/` come from the running game (shot mode):

      Godot_v4.8-stable_win64.exe --path VanlifeGame/GodotGame -- --shot C:/tmp/g.png --view 0

  Views: 0 camp, 1 lake, 2 forest, 3 overview, 4 deer, 5 wolf, 6 boar, 7 night,
  8 rain. Add `--noanimals` to skip spawning animals.
- Speed on the developer laptop (Intel Iris Xe integrated graphics, 1600x900):
  about 14-25 frames per second. A dedicated graphics card will be faster.

## Assets (all CC0)

- Poly Haven (polyhaven.com): textures, HDRI sky and nature models.
- grab3d.com: animal scans. Sources are listed in `assets/animals/SOURCES.txt`.
