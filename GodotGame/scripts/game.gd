extends Node
## Autoload "G": game state for the Godot port - inventory, player stats, clock, weather, save and load.

signal inventory_changed
signal stats_changed
signal toast(text: String)

var world: Node3D
var player: CharacterBody3D
var hud: CanvasLayer
var build: Node3D
var inventory: Dictionary = {}
var stats: Dictionary = {"health": 100.0, "hunger": 100.0, "thirst": 100.0, "stamina": 100.0}
var time_hours: float = 9.0
var day: int = 1
var weather: String = "Clear"
var dead: bool = false

const DAY_MINUTES := 24.0        # one game day lasts 24 real minutes
const SAVE_PATH := "user://vanlife_save.json"
var _weather_left := 80.0
var _drain := 0.0
var _weather_rng := RandomNumberGenerator.new()


func _ready() -> void:
	_weather_rng.seed = 1234
	process_mode = Node.PROCESS_MODE_ALWAYS


func notify(text: String) -> void:
	toast.emit(text)


func count(id: String) -> int:
	return int(inventory.get(id, 0))


func add_item(id: String, n: int = 1) -> void:
	if n <= 0: return
	inventory[id] = count(id) + n
	inventory_changed.emit()


func remove_item(id: String, n: int = 1) -> bool:
	if count(id) < n: return false
	inventory[id] = count(id) - n
	if int(inventory[id]) <= 0: inventory.erase(id)
	inventory_changed.emit()
	return true


func can_afford(cost: Dictionary) -> bool:
	for k in cost:
		if count(k) < int(cost[k]): return false
	return true


func pay(cost: Dictionary) -> bool:
	if not can_afford(cost): return false
	for k in cost:
		remove_item(k, int(cost[k]))
	return true


func damage(amount: float, source: String = "") -> void:
	if dead: return
	stats.health = clampf(float(stats.health) - amount, 0.0, 100.0)
	stats_changed.emit()
	if float(stats.health) <= 0.0:
		_die(source)


func heal(amount: float) -> void:
	stats.health = clampf(float(stats.health) + amount, 0.0, 100.0)
	stats_changed.emit()


func consume(id: String) -> void:
	if count(id) <= 0: return
	var d: Dictionary = {}
	if GameData.ITEMS.has(id): d = GameData.ITEMS[id]
	if not remove_item(id, 1): return
	if d.has("food"): stats.hunger = clampf(float(stats.hunger) + float(d.food), 0.0, 100.0)
	if d.has("water"): stats.thirst = clampf(float(stats.thirst) + float(d.water), 0.0, 100.0)
	if d.has("heal"): stats.health = clampf(float(stats.health) + float(d.heal), 0.0, 100.0)
	stats_changed.emit()
	notify("Used " + str(d.get("name", id)))


func _die(source: String) -> void:
	dead = true
	var keep := {}
	for k in inventory.keys():
		if _weather_rng.randf() >= 0.5: keep[k] = inventory[k]
	inventory = keep
	inventory_changed.emit()
	stats = {"health": 60.0, "hunger": 70.0, "thirst": 70.0, "stamina": 60.0}
	stats_changed.emit()
	notify("You passed out" + (" (" + source + ")" if source != "" else "") + ". You wake at camp.")
	if player != null and world != null:
		player.velocity = Vector3.ZERO
		player.position = Vector3(1.5, world.height_at(1.5, -46.0) + 1.2, -46.0)
	dead = false


func _process(delta: float) -> void:
	if world == null or player == null: return
	# clock
	time_hours += delta * 24.0 / (DAY_MINUTES * 60.0)
	if time_hours >= 24.0:
		time_hours -= 24.0
		day += 1
	# survival drain
	_drain += delta
	if _drain >= 1.0:
		var dt := _drain
		_drain = 0.0
		stats.hunger = clampf(float(stats.hunger) - dt * 0.055, 0.0, 100.0)
		stats.thirst = clampf(float(stats.thirst) - dt * 0.075, 0.0, 100.0)
		var moving: bool = player.velocity.length() > 5.5
		stats.stamina = clampf(float(stats.stamina) + (-dt * 0.5 if moving else dt * 6.0), 0.0, 100.0)
		if float(stats.hunger) <= 0.0 or float(stats.thirst) <= 0.0:
			damage(dt * 0.6, "Exhaustion")
		elif float(stats.health) < 100.0 and float(stats.hunger) > 50.0 and float(stats.thirst) > 50.0:
			heal(dt * 0.25)
		stats_changed.emit()
	# weather changes
	_weather_left -= delta
	if _weather_left <= 0.0:
		_weather_left = _weather_rng.randf_range(70.0, 190.0)
		var r := _weather_rng.randf()
		var next := "Clear"
		if r > 0.86: next = "Storm"
		elif r > 0.66: next = "Rain"
		elif r > 0.46: next = "Fog"
		elif r > 0.24: next = "Cloudy"
		if next != weather:
			weather = next
			notify("Weather: " + weather)


func save_game() -> void:
	var data := {
		"version": 1,
		"time": time_hours, "day": day, "weather": weather,
		"stats": stats, "inventory": inventory,
		"pos": [player.position.x, player.position.y, player.position.z] if player != null else [0, 4, -46],
		"pieces": build.export_state() if build != null and build.has_method("export_state") else [],
	}
	var f := FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	if f == null:
		notify("Save failed")
		return
	f.store_string(JSON.stringify(data))
	f.close()
	notify("Game saved")


func load_game() -> bool:
	if not FileAccess.file_exists(SAVE_PATH):
		notify("No save found")
		return false
	var f := FileAccess.open(SAVE_PATH, FileAccess.READ)
	if f == null: return false
	var parsed = JSON.parse_string(f.get_as_text())
	f.close()
	if typeof(parsed) != TYPE_DICTIONARY: return false
	var data: Dictionary = parsed
	time_hours = float(data.get("time", 9.0))
	day = int(data.get("day", 1))
	weather = str(data.get("weather", "Clear"))
	var st: Dictionary = data.get("stats", {})
	for k in stats.keys():
		if st.has(k): stats[k] = float(st[k])
	inventory = {}
	var inv: Dictionary = data.get("inventory", {})
	for k in inv: inventory[str(k)] = int(inv[k])
	var p: Array = data.get("pos", [1.5, 0, -46])
	if player != null and world != null and p.size() == 3:
		player.velocity = Vector3.ZERO
		player.position = Vector3(float(p[0]), float(p[1]), float(p[2]))
	if build != null and build.has_method("import_state"):
		build.cancel() if build.has_method("cancel") else null
		build.import_state(data.get("pieces", []))
	inventory_changed.emit()
	stats_changed.emit()
	notify("Game loaded")
	return true
