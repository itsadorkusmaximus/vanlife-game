class_name GameData
extends RefCounted
## Game content for the Godot port: items, crafting recipes, build catalog and help text.
## Compact set chosen from the Unity Vanlife data (items, recipes, build catalog).

const STAT_NAMES := ["health", "hunger", "thirst", "stamina"]
const WEATHER_NAMES := ["Clear", "Cloudy", "Rain", "Fog", "Storm"]

const ITEMS: Dictionary = {
	"wood": {"name": "Wood", "desc": "Dry logs and branches. The base of every build.", "icon": "W"},
	"stone": {"name": "Stone", "desc": "Hard rocks, good for tools and a fire ring.", "icon": "S"},
	"fiber": {"name": "Fiber", "desc": "Plant fibers for cloth and cord.", "icon": "F"},
	"cloth": {"name": "Cloth", "desc": "Woven strips for bandages and bottles.", "icon": "C"},
	"berry": {"name": "Berries", "desc": "Sweet forest berries. A small snack.", "icon": "B", "food": 12.0, "water": 6.0},
	"water_bottle": {"name": "Water Bottle", "desc": "Clean lake water in a cloth flask.", "icon": "V", "water": 60.0},
	"raw_meat": {"name": "Raw Meat", "desc": "Fresh meat. Cook it before eating.", "icon": "M", "food": 35.0, "heal": -5.0},
	"cooked_meat": {"name": "Cooked Meat", "desc": "Hot meat from the fire. Restores health.", "icon": "K", "food": 60.0, "heal": 10.0},
	"hide": {"name": "Hide", "desc": "Tough animal hide. Trade goods.", "icon": "H"},
	"bandage": {"name": "Bandage", "desc": "Clean cloth wrap. Heals wounds.", "icon": "D", "heal": 35.0},
	"torch": {"name": "Torch", "desc": "Burning torch that lights the night.", "icon": "T"},
	"axe": {"name": "Stone Axe", "desc": "Cuts trees much faster.", "icon": "A"},
	"pickaxe": {"name": "Pickaxe", "desc": "Breaks rocks much faster.", "icon": "P"},
	"campfire_kit": {"name": "Campfire Kit", "desc": "Ready to place as a campfire.", "icon": "C"},
	"scrap": {"name": "Scrap", "desc": "Old metal parts. Useful trade goods.", "icon": "R"},
}

const RECIPES: Array = [
	{"id": "axe", "name": "Stone Axe", "out": "axe", "n": 1, "need": {"wood": 3, "stone": 2}},
	{"id": "pickaxe", "name": "Pickaxe", "out": "pickaxe", "n": 1, "need": {"wood": 3, "stone": 3}},
	{"id": "torch", "name": "Torch", "out": "torch", "n": 1, "need": {"wood": 2, "fiber": 2}},
	{"id": "bandage", "name": "Bandage", "out": "bandage", "n": 1, "need": {"cloth": 2}},
	{"id": "cloth", "name": "Cloth", "out": "cloth", "n": 1, "need": {"fiber": 3}},
	{"id": "water_bottle", "name": "Water Bottle", "out": "water_bottle", "n": 1, "need": {"cloth": 1, "fiber": 1}},
	{"id": "cooked_meat", "name": "Cooked Meat", "out": "cooked_meat", "n": 1, "need": {"raw_meat": 1, "wood": 1}},
	{"id": "campfire_kit", "name": "Campfire Kit", "out": "campfire_kit", "n": 1, "need": {"wood": 5, "stone": 3}},
]

## size = [x, y, z] in meters, color = [r, g, b], kind = "piece" (structure) or "station" (usable)
const BUILD_ITEMS: Array = [
	{"id": "wall_wood", "name": "Timber Wall (2 x 2.4 m)", "need": {"wood": 4}, "size": [2.0, 2.4, 0.16], "kind": "piece", "color": [0.42, 0.29, 0.17]},
	{"id": "floor_wood", "name": "Timber Floor (2 x 2 m)", "need": {"wood": 4}, "size": [2.0, 0.16, 2.0], "kind": "piece", "color": [0.5, 0.36, 0.22]},
	{"id": "roof_wood", "name": "Roof Panel (2 x 2 m)", "need": {"wood": 5}, "size": [2.2, 0.14, 2.2], "kind": "piece", "color": [0.3, 0.24, 0.2]},
	{"id": "door_wood", "name": "Wooden Door (2.4 m)", "need": {"wood": 5}, "size": [1.0, 2.1, 0.12], "kind": "piece", "color": [0.36, 0.24, 0.14]},
	{"id": "fence_wood", "name": "Wooden Fence", "need": {"wood": 3}, "size": [2.0, 1.1, 0.1], "kind": "piece", "color": [0.4, 0.3, 0.2]},
	{"id": "campfire", "name": "Campfire", "need": {"wood": 5, "stone": 3}, "size": [0.9, 0.4, 0.9], "kind": "station", "color": [0.5, 0.28, 0.12]},
	{"id": "chest", "name": "Storage Chest", "need": {"wood": 6}, "size": [0.8, 0.55, 0.5], "kind": "station", "color": [0.45, 0.3, 0.16]},
	{"id": "bed", "name": "Bed", "need": {"wood": 6, "cloth": 3}, "size": [0.9, 0.5, 2.0], "kind": "station", "color": [0.35, 0.4, 0.45]},
	{"id": "torch_post", "name": "Torch Post", "need": {"wood": 2, "fiber": 2}, "size": [0.16, 1.8, 0.16], "kind": "station", "color": [0.4, 0.28, 0.15]},
]

const HELP_TEXT := """CONTROLS

W A S D          move
Mouse            look around
Shift            run (uses stamina)
Space            jump
E  or Left click gather wood, stone, berries or fiber; hit an animal
F                enter or leave the camper
C                drink at the lake when you stand at the shore
Tab              inventory and crafting
B                build menu (place walls, floors, campfire, bed, chest ...)
H                this help
F5 / F9          save / load the game
Esc              close a window, or open the pause menu

SURVIVAL

Watch the bars: health, hunger, thirst, stamina.
Eat berries and cooked meat, drink water at the lake or from a bottle.
Bandages heal wounds. A campfire cooks meat. A bed lets you sleep until morning.
Wolves, bears and boars attack you. Deer, rabbits and foxes run away.
Cooked meat, hide and scrap are good trade goods at the hamlet."""
