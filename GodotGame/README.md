# Vanlife - Godot 4.8 port

Godot 4.8 (Forward+) rebuild of the Vanlife valley. Everything visible is a real asset: Poly Haven (CC0) PBR ground textures, an HDRI sky and photogrammetry tree, shrub, grass and rock models. There are no flat colours and no low-poly placeholders.

## Run

Open the folder in Godot 4.8, or from a terminal:

    Godot_v4.8-stable_win64.exe --path VanlifeGame/GodotGame

Controls: WASD move, mouse look, Shift run, Space jump, Esc free the mouse.

Screenshots for the README are made in the engine without playing:

    Godot_v4.8-stable_win64.exe --path VanlifeGame/GodotGame -- --shot C:/temp/shot.png --view 0

View 0 = camp and road, 1 = lake, 2 = forest, 3 = overview.

## What is in this first milestone

- `scripts/world.gd`: builds the 240 m valley at start: height field (camp flat, hamlet flat, lake bowl, high rim), terrain mesh with grass and triplanar rock surfaces, smooth sand beach ring, water plane, dirt road, forest, rocks, dead trunks, stumps, shrubs and a dense grass meadow.
- `scripts/player.gd`: first-person walker with a capsule body.
- Lighting: HDRI sky (panorama), DirectionalLight3D with 4-split soft shadows, SSAO, SSIL, glow, fog, ACES tonemapping.
- `assets/terrain`: ground textures (diffuse + normal), `assets/sky/SkyDay.hdr`, `assets/polyhaven/<key>/<key>.gltf` models.

## Assets and license

All assets come from Poly Haven (https://polyhaven.com) and are CC0. Source list: see the `polyhaven_sources.json` file in the Unity project resources.

## Not ported yet

Only the environment and the player exist in Godot. The Unity game logic is not moved yet: animals, vehicles, building, inventory, crafting, NPCs, resources, weather, audio and UI. Those come next. The Unity project in the parent folder is unchanged and still runs.
