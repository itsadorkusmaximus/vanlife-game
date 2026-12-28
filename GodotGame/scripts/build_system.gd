extends Node3D
class_name BuildSystem
## Free building on the terrain: pick an item from the build menu (UI calls start(id)), a ghost box
## follows the ground under the screen centre, LMB places it (pays the materials through G.pay),
## R / wheel rotates, RMB or Esc cancels. Placed pieces are StaticBody3D boxes with a BoxShape3D.

const SNAP := 1.0
const ROT_STEP := 15.0
const MIN_PLAYER_DIST := 0.7
const REACH := 16.0

var active: bool = false
var current: Dictionary = {}
var ghost: MeshInstance3D = null
var ghost_mat: StandardMaterial3D = null
var ghost_yaw: float = 0.0
var ghost_pos: Vector3 = Vector3.ZERO
var ghost_valid: bool = false
var pieces: Array = []          # [{ "node": StaticBody3D, "id": String, "pos": Vector3, "yaw": float }]


func _entry(id: String) -> Dictionary:
	for e in GameData.BUILD_ITEMS:
		if str(e.get("id", "")) == id:
			return e
	return {}


func _size_of(e: Dictionary) -> Vector3:
	var s = e.get("size", [1.0, 1.0, 1.0])
	if s is Vector3:
		return s
	if s is Array and (s as Array).size() >= 3:
		return Vector3(float(s[0]), float(s[1]), float(s[2]))
	return Vector3(1.0, 1.0, 1.0)


func _color_of(e: Dictionary) -> Color:
	var c = e.get("color", [0.62, 0.45, 0.28])
	if c is Color:
		return c
	if c is Array and (c as Array).size() >= 3:
		return Color(float(c[0]), float(c[1]), float(c[2]))
	return Color(0.62, 0.45, 0.28)


func _cost_text(need: Dictionary) -> String:
	var parts: Array[String] = []
	for k in need.keys():
		parts.append("%s %d/%d" % [str(k), G.count(str(k)), int(need[k])])
	return ", ".join(parts)


func _prompt_or_clear() -> void:
	if G.hud != null:
		G.hud.set_prompt("")


# ----------------------------------------------------------------------------------------------
# Public API
# ----------------------------------------------------------------------------------------------
func start(id: String) -> void:
	var e := _entry(id)
	if e.is_empty():
		G.notify("Unknown build item: " + id)
		return
	cancel()
	current = e
	active = true
	ghost_yaw = 0.0
	ghost_pos = Vector3.ZERO
	ghost_valid = false
	var sz := _size_of(e)
	ghost = MeshInstance3D.new()
	ghost.name = "BuildGhost_" + id
	var box := BoxMesh.new()
	box.size = sz
	ghost.mesh = box
	ghost_mat = StandardMaterial3D.new()
	ghost_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	ghost_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	ghost_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	ghost_mat.albedo_color = Color(0.25, 0.9, 0.35, 0.5)
	ghost.material_override = ghost_mat
	ghost.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(ghost)


func cancel() -> void:
	if ghost != null:
		ghost.queue_free()
		ghost = null
	ghost_mat = null
	active = false
	current = {}
	ghost_valid = false
	_prompt_or_clear()


func rotate_ghost() -> void:
	if not active:
		return
	ghost_yaw = wrapf(ghost_yaw + deg_to_rad(ROT_STEP), -PI, PI)
	if ghost != null:
		ghost.rotation.y = ghost_yaw


func place_here() -> bool:
	if not active or ghost == null or G.player == null:
		return false
	var need: Dictionary = current.get("need", {})
	if not G.can_afford(need):
		G.notify("Not enough materials for " + str(current.get("name", "this item")))
		return false
	if G.player.position.distance_to(ghost_pos) <= MIN_PLAYER_DIST:
		G.notify("Too close to you")
		return false
	if not G.pay(need):
		G.notify("Not enough materials for " + str(current.get("name", "this item")))
		return false
	_spawn_piece(current, ghost_pos, ghost_yaw)
	return true


func export_state() -> Array:
	var out: Array = []
	for p in pieces:
		if p.node == null or not is_instance_valid(p.node):
			continue
		var pos: Vector3 = p.node.position
		out.append({"id": p.id, "pos": [pos.x, pos.y, pos.z], "yaw": float(p.node.rotation.y)})
	return out


func import_state(list: Array) -> void:
	clear_all()
	for item in list:
		if not (item is Dictionary):
			continue
		var d: Dictionary = item
		var e := _entry(str(d.get("id", "")))
		if e.is_empty():
			continue
		var arr = d.get("pos", [0.0, 0.0, 0.0])
		var pos := Vector3(float(arr[0]), float(arr[1]), float(arr[2])) if arr is Array and (arr as Array).size() >= 3 else Vector3.ZERO
		_spawn_piece(e, pos, float(d.get("yaw", 0.0)))


func clear_all() -> void:
	for p in pieces:
		if p.node != null and is_instance_valid(p.node):
			p.node.queue_free()
	pieces.clear()


# ----------------------------------------------------------------------------------------------
# Placement
# ----------------------------------------------------------------------------------------------
func _spawn_piece(e: Dictionary, pos: Vector3, yaw: float) -> StaticBody3D:
	var sz := _size_of(e)
	var body := StaticBody3D.new()
	var id := str(e.get("id", "piece"))
	body.name = id
	body.position = pos
	body.rotation.y = yaw
	body.set_meta("build_id", id)
	var mi := MeshInstance3D.new()
	mi.name = "Mesh"
	var box := BoxMesh.new()
	box.size = sz
	mi.mesh = box
	var mat := StandardMaterial3D.new()
	var c := _color_of(e)
	mat.albedo_color = c
	mat.roughness = 0.85
	mat.metallic = 0.0
	mi.material_override = mat
	mi.position = Vector3(0.0, sz.y * 0.5, 0.0)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	body.add_child(mi)
	var col := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = sz
	col.shape = shape
	col.position = Vector3(0.0, sz.y * 0.5, 0.0)
	body.add_child(col)
	add_child(body)
	pieces.append({"node": body, "id": id, "pos": pos, "yaw": yaw})
	return body


func _process(_delta: float) -> void:
	if not active or ghost == null or G.player == null:
		return
	var cam: Camera3D = null
	if "cam" in G.player:
		cam = G.player.get("cam")
	if cam == null:
		cam = get_viewport().get_camera_3d()
	if cam == null:
		return
	var from: Vector3 = cam.global_position
	var to: Vector3 = from - cam.global_transform.basis.z * REACH
	var q := PhysicsRayQueryParameters3D.create(from, to)
	if G.player is CollisionObject3D:
		q.exclude = [(G.player as CollisionObject3D).get_rid()]
	q.hit_from_inside = false
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	var sz := _size_of(current)
	var ok := false
	var p: Vector3 = ghost_pos
	if not hit.is_empty():
		var hp: Vector3 = hit.position
		var n: Vector3 = hit.normal
		var kind := str(current.get("kind", "piece"))
		var on_ground: bool = n.y > 0.6 and hit.collider != null and str((hit.collider as Node).name) == "TerrainBody"
		if kind == "station":
			p = hp
			if on_ground and G.world != null:
				p.y = G.world.height_at(p.x, p.z)
			ok = true
		elif on_ground:
			p = Vector3(snappedf(hp.x, SNAP), 0.0, snappedf(hp.z, SNAP))
			p.y = G.world.height_at(p.x, p.z) if G.world != null else hp.y
			ok = true
		else:
			# Piece against a wall or another piece: stand it on the ground at the hit spot.
			p = hp + n * (sz.z * 0.5)
			p.x = snappedf(p.x, SNAP)
			p.z = snappedf(p.z, SNAP)
			p.y = G.world.height_at(p.x, p.z) if G.world != null else hp.y
			ok = true
	ghost_pos = p
	ghost.global_position = p + Vector3.UP * (sz.y * 0.5)
	ghost.rotation.y = ghost_yaw
	var bc := _color_of(current)
	ghost_valid = ok and G.can_afford(current.get("need", {})) and G.player.position.distance_to(p) > MIN_PLAYER_DIST
	if ghost_valid:
		ghost_mat.albedo_color = Color(lerpf(bc.r, 0.22, 0.5), lerpf(bc.g, 0.92, 0.5), lerpf(bc.b, 0.32, 0.5), 0.55)
	else:
		ghost_mat.albedo_color = Color(0.92, 0.2, 0.15, 0.5)
	if G.hud != null:
		G.hud.set_prompt("[LMB] place   [R] rotate   [RMB] cancel   -   %s  (%s)" % [str(current.get("name", "?")), _cost_text(current.get("need", {}))])


func _unhandled_input(event: InputEvent) -> void:
	if not active:
		return
	if G.player != null and bool(G.player.get("input_locked")):
		return
	if event is InputEventKey and event.pressed and not event.echo:
		var key := (event as InputEventKey).keycode
		if key == KEY_R:
			rotate_ghost()
			get_viewport().set_input_as_handled()
		elif key == KEY_ESCAPE:
			cancel()
			get_viewport().set_input_as_handled()
	elif event is InputEventMouseButton and event.pressed:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			place_here()
			get_viewport().set_input_as_handled()
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			cancel()
			get_viewport().set_input_as_handled()
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP:
			rotate_ghost()
			get_viewport().set_input_as_handled()
