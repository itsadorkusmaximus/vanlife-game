extends CharacterBody3D
## First-person survivor: move, look, gather and hit, drink at the lake, drive the camper.

var speed := 4.6
var sprint := 7.4
var jump := 6.4
var mouse_sens := 0.0022
var pitch := 0.0
var input_locked := false
var cam: Camera3D
var hit_cd := 0.0
var vehicle: Node = null
var reach := 3.4
var _prompt := ""


func _ready() -> void:
	cam = Camera3D.new()
	cam.position = Vector3(0, 0.72, 0)
	cam.fov = 72.0
	cam.far = 700.0
	cam.current = true
	add_child(cam)
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode == KEY_F5:
		G.save_game(); return
	if event is InputEventKey and event.pressed and event.keycode == KEY_F9:
		G.load_game(); return
	if vehicle != null or input_locked:
		return
	if event is InputEventMouseButton and G.build != null and G.build.get("active") == true:
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		rotate_y(-event.relative.x * mouse_sens)
		pitch = clampf(pitch - event.relative.y * mouse_sens, -1.45, 1.45)
		cam.rotation.x = pitch
	elif event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		_attack()
	elif event is InputEventKey and event.pressed and event.keycode == KEY_E:
		_interact()
	elif event is InputEventKey and event.pressed and event.keycode == KEY_F:
		_toggle_vehicle()


func _physics_process(delta: float) -> void:
	hit_cd = maxf(0.0, hit_cd - delta)
	if vehicle != null:
		_prompt = ""
		return
	if input_locked:
		velocity.x = 0.0; velocity.z = 0.0
		if not is_on_floor(): velocity.y -= 22.0 * delta
		move_and_slide()
		return
	if not is_on_floor():
		velocity.y -= 22.0 * delta
	elif Input.is_key_pressed(KEY_SPACE):
		velocity.y = jump
	var dir := Vector3.ZERO
	if Input.is_key_pressed(KEY_W): dir -= Vector3.FORWARD
	if Input.is_key_pressed(KEY_S): dir += Vector3.FORWARD
	if Input.is_key_pressed(KEY_A): dir -= Vector3.RIGHT
	if Input.is_key_pressed(KEY_D): dir += Vector3.RIGHT
	dir = dir.rotated(Vector3.UP, rotation.y)
	var running: bool = Input.is_key_pressed(KEY_SHIFT) and float(G.stats.stamina) > 5.0 and dir.length() > 0.1
	var sp: float = sprint if running else speed
	if running: G.stats.stamina = maxf(0.0, float(G.stats.stamina) - delta * 9.0)
	velocity.x = sp * dir.x
	velocity.z = sp * dir.z
	move_and_slide()
	# fell out of the world
	if global_position.y < -30.0 and G.world != null:
		global_position = Vector3(1.5, G.world.height_at(1.5, -46.0) + 1.2, -46.0)
		velocity = Vector3.ZERO
	_update_prompt()


func _ray() -> Dictionary:
	if cam == null: return {}
	var from := cam.global_position
	var to := from - cam.global_transform.basis.z * reach
	var space := get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(from, to)
	q.exclude = [get_rid()]
	q.collision_mask = 3
	q.collide_with_areas = true
	return space.intersect_ray(q)


func _near_vehicle(max_dist: float = 3.4) -> Node:
	var best: Node = null
	var best_d := max_dist
	for v in get_tree().get_nodes_in_group("vehicles"):
		if v is Node3D:
			var d: float = (v as Node3D).global_position.distance_to(global_position)
			if d < best_d:
				best_d = d; best = v
	return best


func _update_prompt() -> void:
	var text := ""
	if vehicle != null:
		text = ""
	else:
		var hit := _ray()
		if not hit.is_empty():
			var col = hit.get("collider")
			if col != null and col is Object and (col as Object).has_meta("res_item"):
				var item: String = str((col as Object).get_meta("res_item"))
				var nm: String = GameData.ITEMS[item]["name"] if GameData.ITEMS.has(item) else item
				text = "[LMB / E] Gather " + nm
			elif col is AnimalAI:
				text = "[LMB] Hit " + (col as AnimalAI).species
		if text == "":
			var v := _near_vehicle()
			if v != null: text = "[F] Drive the camper"
			elif G.world != null and G.world.has_method("drink_at") and G.world.drink_at(global_position):
				text = "[E] Drink lake water"
	if text != _prompt:
		_prompt = text
		if G.hud != null and G.hud.has_method("set_prompt"): G.hud.set_prompt(text)


func _attack() -> void:
	if hit_cd > 0.0: return
	var hit := _ray()
	if hit.is_empty(): return
	var col = hit.get("collider")
	if col is AnimalAI:
		hit_cd = 0.45
		(col as AnimalAI).take_hit(26.0, global_position)
		cam.rotation.x = pitch + 0.03
	elif col != null and col is Object and (col as Object).has_meta("res_item"):
		hit_cd = 0.4
		_gather(col as Object)


func _interact() -> void:
	var hit := _ray()
	if not hit.is_empty():
		var col = hit.get("collider")
		if col != null and col is Object and (col as Object).has_meta("res_item"):
			hit_cd = 0.4
			_gather(col as Object)
			return
	if G.world != null and G.world.has_method("drink_at") and G.world.drink_at(global_position):
		G.stats.thirst = 100.0
		G.stats_changed.emit()
		G.notify("You drink fresh water")
		return


func _gather(col: Object) -> void:
	var item: String = str(col.get_meta("res_item"))
	var n: int = 1
	G.add_item(item, n)
	var nm: String = GameData.ITEMS[item]["name"] if GameData.ITEMS.has(item) else item
	G.notify("+1 " + nm)
	var hp := int(col.get_meta("res_hp", 1)) - 1
	col.set_meta("res_hp", hp)
	if hp <= 0:
		if col is CollisionObject3D:
			(col as CollisionObject3D).set_deferred("collision_layer", 0)
		if G.world != null and G.world.has_method("on_depleted"):
			G.world.on_depleted(col)


func _toggle_vehicle() -> void:
	if vehicle != null:
		vehicle.exit()
		vehicle = null
		cam.current = true
		if G.hud != null and G.hud.has_method("set_prompt"): G.hud.set_prompt("")
		return
	var v := _near_vehicle()
	if v != null and v.has_method("enter") and v.enter(self):
		vehicle = v
