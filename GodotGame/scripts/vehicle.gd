class_name Vehicle
extends CharacterBody3D
## Drivable camper van for the Godot port.
## Visuals are built in code: a smooth lofted two-tone body (teal lower, cream upper), glass, bumpers,
## lights, roof rack, mirrors and four wheels. Arcade driving: forward -Z, terrain following from G.world.height_at.
## Keys while driving: W/S throttle and reverse, A/D steer, Space handbrake. F (in player.gd) enters and exits.

const WHEEL_R := 0.37
const WHEELBASE := 3.2
const TOP_SPEED := 14.0
const REVERSE_SPEED := 5.0

var driver: CharacterBody3D = null
var speed := 0.0
var steer := 0.0
var yaw := 0.0
var tilt := Vector2.ZERO          # smoothed terrain pitch and roll
var cam_yaw := 0.0
var cam: Camera3D
var wheels: Array = []            # each: {"steer": Node3D, "spin": Node3D, "front": bool}
var inputs_enabled := true


# ----------------------------------------------------------------------------------------------
# Creation
# ----------------------------------------------------------------------------------------------
static func spawn_camper(parent: Node3D, x: float, z: float, yaw_deg: float = 0.0) -> Vehicle:
	var v := Vehicle.new()
	v.name = "Camper"
	v.yaw = deg_to_rad(yaw_deg)
	parent.add_child(v)
	var gy := 0.0
	if G.world != null and G.world.has_method("height_at"):
		gy = G.world.height_at(x, z)
	v.global_position = Vector3(x, gy + 0.02, z)
	v.rotation.y = v.yaw
	return v


func _ready() -> void:
	add_to_group("vehicles")
	collision_layer = 1
	collision_mask = 1
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(2.0, 1.6, 4.8)
	shape.shape = box
	shape.position = Vector3(0, 1.1, 0)
	add_child(shape)
	_build_visual()
	cam = Camera3D.new()
	cam.name = "VehicleCamera"
	cam.fov = 68.0
	cam.far = 700.0
	cam.near = 0.1
	add_child(cam)
	cam.current = false


# ----------------------------------------------------------------------------------------------
# Driver control
# ----------------------------------------------------------------------------------------------
func enter(p: CharacterBody3D) -> bool:
	if driver != null or p == null:
		return false
	driver = p
	driver.set("input_locked", true)
	speed = 0.0
	steer = 0.0
	yaw = rotation.y
	cam_yaw = yaw
	collision_mask = 0
	if cam != null:
		cam.current = true
	_update_cam(1.0, true)
	return true


func exit() -> void:
	if driver == null:
		return
	var p := driver
	driver = null
	speed = 0.0
	steer = 0.0
	collision_mask = 1
	if cam != null:
		cam.current = false
	if p != null and is_instance_valid(p):
		var side: Vector3 = -global_transform.basis.x * 2.1
		var px := global_position.x + side.x
		var pz := global_position.z + side.z
		var py: float = global_position.y
		if G.world != null and G.world.has_method("height_at"):
			py = G.world.height_at(px, pz)
		p.global_position = Vector3(px, py + 0.25, pz)
		p.set("velocity", Vector3.ZERO)
		p.set("input_locked", false)
		var pc: Camera3D = p.get("cam")
		if pc != null:
			pc.current = true


func _h(x: float, z: float) -> float:
	if G.world != null and G.world.has_method("height_at"):
		return G.world.height_at(x, z)
	return global_position.y


func _physics_process(delta: float) -> void:
	if driver == null:
		return
	if not is_instance_valid(driver):
		driver = null
		collision_mask = 1
		if cam != null:
			cam.current = false
		return
	var throttle := 0.0
	var steer_in := 0.0
	var brake := false
	if inputs_enabled and DisplayServer.get_name() != "headless":
		if Input.is_key_pressed(KEY_W): throttle += 1.0
		if Input.is_key_pressed(KEY_S): throttle -= 1.0
		if Input.is_key_pressed(KEY_A): steer_in += 1.0
		if Input.is_key_pressed(KEY_D): steer_in -= 1.0
		brake = Input.is_key_pressed(KEY_SPACE)

	# Longitudinal: accelerate to the top speed, brake against the current direction, coast to a stop.
	if brake:
		speed = move_toward(speed, 0.0, 14.0 * delta)
	elif throttle != 0.0:
		var top: float = TOP_SPEED if throttle > 0.0 else REVERSE_SPEED
		var acc: float = 6.0 if throttle * speed >= 0.0 else 12.0
		speed = clampf(speed + throttle * acc * delta, -REVERSE_SPEED, TOP_SPEED)
	else:
		speed = move_toward(speed, 0.0, 3.0 * delta)

	# Steering: bicycle model, less turn at high speed, reversed when backing up.
	steer = lerpf(steer, steer_in * deg_to_rad(32.0), clampf(delta * 6.0, 0.0, 1.0))
	var grip := clampf(absf(speed) / 2.0, 0.0, 1.0)
	yaw += steer * (speed / WHEELBASE) * delta * grip / (1.0 + absf(speed) * 0.05)

	# Move along the heading, keep inside the valley, follow the ground and its slope.
	var fwd := Vector3(-sin(yaw), 0.0, -cos(yaw))
	var right := Vector3(cos(yaw), 0.0, -sin(yaw))
	var pos := global_position + fwd * speed * delta
	pos.x = clampf(pos.x, -103.0, 103.0)
	pos.z = clampf(pos.z, -103.0, 103.0)
	pos.y = _h(pos.x, pos.z) + 0.02
	var pitch := atan2(_h(pos.x + fwd.x * 1.6, pos.z + fwd.z * 1.6) - _h(pos.x - fwd.x * 1.6, pos.z - fwd.z * 1.6), 3.2)
	var roll := atan2(_h(pos.x + right.x * 1.0, pos.z + right.z * 1.0) - _h(pos.x - right.x * 1.0, pos.z - right.z * 1.0), 2.0)
	tilt = tilt.lerp(Vector2(pitch, roll), clampf(delta * 5.0, 0.0, 1.0))
	global_transform = Transform3D(Basis(Vector3.RIGHT, tilt.x) * Basis(Vector3.BACK, tilt.y) * Basis(Vector3.UP, yaw), pos)
	velocity = Vector3.ZERO

	# Wheels: front pair steers, all four spin with the road speed.
	for w in wheels:
		var steer_node: Node3D = w.steer
		var spin_node: Node3D = w.spin
		steer_node.rotation.y = steer if w.front else 0.0
		spin_node.rotate_x(-speed * delta / WHEEL_R)

	# Keep the player node with the vehicle while it drives, so its physics stays valid.
	driver.global_position = global_position + Vector3(0, 0.4, 0)
	driver.set("velocity", Vector3.ZERO)
	_update_cam(delta, false)


func _update_cam(delta: float, snap: bool) -> void:
	if cam == null:
		return
	cam_yaw = yaw if snap else lerp_angle(cam_yaw, yaw, clampf(delta * 2.5, 0.0, 1.0))
	var back := Vector3(sin(cam_yaw), 0.0, cos(cam_yaw))
	var target := global_position + back * 7.5 + Vector3(0, 3.2, 0)
	var ty := _h(target.x, target.z) + 3.2
	target.y = maxf(target.y, ty)
	if snap:
		cam.global_position = target
	else:
		cam.global_position = cam.global_position.lerp(target, clampf(delta * 4.0, 0.0, 1.0))
	var look := global_position + Vector3(0, 1.3, 0)
	if cam.global_position.distance_to(look) > 0.3:
		cam.look_at(look, Vector3.UP)


# ----------------------------------------------------------------------------------------------
# Visuals
# ----------------------------------------------------------------------------------------------
func _mat(color: Color, metallic: float, roughness: float, emission: Color = Color.BLACK, emission_energy: float = 0.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.metallic = metallic
	m.roughness = roughness
	if emission_energy > 0.0:
		m.emission_enabled = true
		m.emission = emission
		m.emission_energy_multiplier = emission_energy
	return m


func _add(parent: Node3D, mesh: Mesh, mi_name: String, pos: Vector3, mat: Material, rot_deg: Vector3 = Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.name = mi_name
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	mi.rotation_degrees = rot_deg
	parent.add_child(mi)
	return mi


func _box(parent: Node3D, mi_name: String, size: Vector3, pos: Vector3, mat: Material, rot_deg: Vector3 = Vector3.ZERO) -> MeshInstance3D:
	var bm := BoxMesh.new()
	bm.size = size
	return _add(parent, bm, mi_name, pos, mat, rot_deg)


## One cross-section of the body: a superellipse, so the sides are round and the shape reads as a real van.
func _ring(z: float, hw: float, hh: float, yc: float, power: float, segs: int) -> Array:
	var pts: Array = []
	for i in segs:
		var a := TAU * float(i) / float(segs)
		var c := cos(a)
		var s := sin(a)
		var x := signf(c) * pow(absf(c), 2.0 / power) * hw
		var y := signf(s) * pow(absf(s), 2.0 / power) * hh
		pts.append(Vector3(x, yc + y, z))
	return pts


## Lofted body skin between the profile rings. Quads are split into a lower (below split_y) and an upper skin.
func _loft_half(prof: Array, segs: int, power: float, split_y: float, low: bool) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var added := false
	var rings: Array = []
	for p in prof:
		rings.append(_ring(p[0], p[1], p[2], p[3], power, segs))
	for r in rings.size() - 1:
		var a: Array = rings[r]
		var b: Array = rings[r + 1]
		for i in segs:
			var j := (i + 1) % segs
			var va: Vector3 = a[i]
			var vb: Vector3 = a[j]
			var vc: Vector3 = b[j]
			var vd: Vector3 = b[i]
			var midy := (va.y + vb.y + vc.y + vd.y) * 0.25
			if (midy < split_y) != low:
				continue
			added = true
			# Clockwise seen from outside: front-facing in Godot.
			for v in [va, vb, vc, va, vc, vd]:
				st.add_vertex(v)
	# End caps close the body. Rear cap (lower), front cap (upper nose is below the split too, so both go to 'low').
	if low:
		added = true
		var r0: Array = rings[0]
		var c0 := Vector3(0.0, prof[0][3], prof[0][0])
		for i in segs:
			var j := (i + 1) % segs
			for v in [c0, r0[i], r0[j]]:
				st.add_vertex(v)
		var rn: Array = rings[rings.size() - 1]
		var cn := Vector3(0.0, prof[prof.size() - 1][3], prof[prof.size() - 1][0])
		for i in segs:
			var j := (i + 1) % segs
			for v in [cn, rn[j], rn[i]]:
				st.add_vertex(v)
	if not added:
		return null
	st.generate_normals()
	return st.commit()


func _build_visual() -> void:
	var root := Node3D.new()
	root.name = "Visual"
	add_child(root)

	var teal := _mat(Color(0.07, 0.3, 0.33), 0.35, 0.3)
	var cream := _mat(Color(0.86, 0.83, 0.75), 0.15, 0.34)
	var glass := _mat(Color(0.025, 0.04, 0.05), 0.45, 0.04)
	var rubber := _mat(Color(0.028, 0.028, 0.032), 0.0, 0.9)
	var metal := _mat(Color(0.56, 0.58, 0.61), 0.85, 0.32)
	var dark := _mat(Color(0.075, 0.08, 0.085), 0.1, 0.6)
	var stripe := _mat(Color(0.48, 0.14, 0.1), 0.2, 0.38)
	var head := _mat(Color(1.0, 0.95, 0.85), 0.0, 0.2, Color(1.0, 0.92, 0.75), 1.1)
	var tail := _mat(Color(0.7, 0.05, 0.04), 0.0, 0.25, Color(1.0, 0.08, 0.04), 0.8)

	# Body profile: (z, halfWidth, halfHeight, centreY). Bottom sits at 0.36 m, roof at 2.36 m, 2.04 m wide, 5 m long.
	var prof := [
		[-2.5, 0.9, 0.82, 1.3],
		[-2.35, 0.99, 0.94, 1.34],
		[-1.2, 1.02, 1.0, 1.36],
		[0.9, 1.02, 1.0, 1.36],
		[1.6, 1.0, 0.92, 1.3],
		[2.2, 0.95, 0.78, 1.18],
		[2.48, 0.86, 0.6, 1.05],
	]
	const SEG := 40
	const SPLIT := 1.42
	var low_mesh := _loft_half(prof, SEG, 3.6, SPLIT, true)
	var high_mesh := _loft_half(prof, SEG, 3.6, SPLIT, false)
	if low_mesh != null:
		_add(root, low_mesh, "BodyLower", Vector3.ZERO, teal)
	if high_mesh != null:
		_add(root, high_mesh, "BodyUpper", Vector3.ZERO, cream)

	# Windscreen on the sloped nose.
	_box(root, "Windscreen", Vector3(1.72, 0.72, 0.04), Vector3(0, 2.02, 1.62), glass, Vector3(-25.0, 0, 0))
	_box(root, "WindscreenFrameTop", Vector3(1.82, 0.07, 0.07), Vector3(0, 2.36, 1.24), dark, Vector3(-25.0, 0, 0))
	# Cab side windows, living area windows and the rear door window.
	for sx in [-1.0, 1.0]:
		_box(root, "CabWindow", Vector3(0.035, 0.46, 0.9), Vector3(sx * 0.995, 1.9, 0.9), glass, Vector3(0, sx * -3.0, 0))
		_box(root, "LivingWindow", Vector3(0.035, 0.42, 1.25), Vector3(sx * 1.005, 1.9, -0.95), glass)
		_box(root, "SideStripe", Vector3(0.03, 0.13, 4.5), Vector3(sx * 1.01, 1.18, -0.05), stripe)
		_box(root, "Mirror", Vector3(0.16, 0.11, 0.07), Vector3(sx * 1.12, 1.72, 1.6), dark)
	_box(root, "RearWindow", Vector3(1.3, 0.46, 0.04), Vector3(0, 1.88, -2.47), glass)

	# Bumpers, grille and lamps.
	_box(root, "FrontBumper", Vector3(1.86, 0.22, 0.18), Vector3(0, 0.55, 2.46), dark)
	_box(root, "RearBumper", Vector3(1.82, 0.22, 0.16), Vector3(0, 0.58, -2.5), dark)
	_box(root, "Grille", Vector3(1.0, 0.2, 0.06), Vector3(0, 0.86, 2.5), dark)
	for sx in [-1.0, 1.0]:
		var hl := CylinderMesh.new()
		hl.top_radius = 0.11; hl.bottom_radius = 0.11; hl.height = 0.06; hl.radial_segments = 20
		_add(root, hl, "Headlight", Vector3(sx * 0.72, 0.9, 2.48), head, Vector3(90.0, 0, 0))
		_box(root, "Taillight", Vector3(0.16, 0.32, 0.06), Vector3(sx * 0.8, 0.95, -2.49), tail)
		_box(root, "Indicator", Vector3(0.1, 0.1, 0.06), Vector3(sx * 0.72, 0.68, 2.49), tail)

	# Roof rack: two rails and four cross bars.
	for sx in [-0.74, 0.74]:
		_box(root, "RackRail", Vector3(0.05, 0.05, 2.7), Vector3(sx, 2.45, -0.45), dark)
	for rz in [-1.65, -0.8, 0.05, 0.85]:
		_box(root, "RackBar", Vector3(1.56, 0.04, 0.05), Vector3(0, 2.45, rz), dark)
	# Door handles and a small roof vent.
	for sx in [-1.0, 1.0]:
		_box(root, "Handle", Vector3(0.03, 0.04, 0.16), Vector3(sx * 1.025, 1.5, 0.35), dark)
	_box(root, "RoofVent", Vector3(0.42, 0.07, 0.42), Vector3(0, 2.39, -0.9), cream)

	# Wheels: tyre and hub on a spin node, inside a steering node.
	for w in [[-0.95, -1.62, false], [0.95, -1.62, false], [-0.95, 1.62, true], [0.95, 1.62, true]]:
		var wheel := Node3D.new()
		wheel.name = "Wheel"
		wheel.position = Vector3(w[0], WHEEL_R, w[1])
		root.add_child(wheel)
		var spin := Node3D.new()
		spin.name = "Spin"
		wheel.add_child(spin)
		var tm := CylinderMesh.new()
		tm.top_radius = WHEEL_R; tm.bottom_radius = WHEEL_R; tm.height = 0.26; tm.radial_segments = 28
		var tyre := _add(spin, tm, "Tyre", Vector3.ZERO, rubber, Vector3(0, 0, 90))
		tyre.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
		var hm := CylinderMesh.new()
		hm.top_radius = 0.21; hm.bottom_radius = 0.21; hm.height = 0.28; hm.radial_segments = 20
		_add(spin, hm, "Hub", Vector3.ZERO, metal, Vector3(0, 0, 90))
		# A dark wheel arch skin just above each tyre, so the wheel sits in the body.
		_box(root, "Arch", Vector3(0.06, 0.2, 0.92), Vector3(signf(w[0]) * 1.0, 0.7, w[1]), dark)
		wheels.append({"steer": wheel, "spin": spin, "front": w[2]})
