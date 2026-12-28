class_name AnimalAI
extends CharacterBody3D
## Wild animals for the Godot port. Real scanned models (grab3d.com, CC0).
## Deer, Wolf, Bear and Boar are rigged and play their walk / run / idle clips.
## Fox and Rabbit are static scanned meshes; they are moved with a hop / lope motion on the model pivot.
## Animals use physics layer 2 (bit value 2) and never block the player on layer 1.

enum State { IDLE, WANDER, FLEE, CHASE, DEAD }

const SPECIES := {
	"Deer": {"file": "deer", "hp": 55.0, "walk": 1.6, "run": 7.0, "turn": 150.0, "prey": true, "predator": false,
		"dmg": 0.0, "sc_min": 0.9, "sc_max": 1.05, "radius": 0.42, "height": 1.5, "radius2": 0.0,
		"drops": {"raw_meat": 2, "hide": 1}},
	"Wolf": {"file": "wolf", "hp": 45.0, "walk": 1.5, "run": 8.0, "turn": 190.0, "prey": false, "predator": true,
		"dmg": 8.0, "sc_min": 0.92, "sc_max": 1.05, "radius": 0.3, "height": 0.8, "radius2": 0.0,
		"drops": {"raw_meat": 1, "hide": 1}},
	"Bear": {"file": "bear", "hp": 130.0, "walk": 1.2, "run": 6.4, "turn": 100.0, "prey": false, "predator": true,
		"dmg": 18.0, "sc_min": 0.92, "sc_max": 1.04, "radius": 0.5, "height": 1.15, "radius2": 0.0,
		"drops": {"raw_meat": 3, "hide": 2}},
	"Boar": {"file": "boar", "hp": 70.0, "walk": 1.3, "run": 7.0, "turn": 170.0, "prey": true, "predator": false,
		"dmg": 12.0, "sc_min": 0.9, "sc_max": 1.06, "radius": 0.3, "height": 0.55, "radius2": 0.0,
		"drops": {"raw_meat": 2, "hide": 1}},
	"Fox": {"file": "fox", "hp": 22.0, "walk": 1.4, "run": 6.4, "turn": 210.0, "prey": true, "predator": false,
		"dmg": 0.0, "sc_min": 0.62, "sc_max": 0.72, "radius": 0.2, "height": 0.34, "radius2": 0.0,
		"drops": {"raw_meat": 1, "hide": 1}},
	"Rabbit": {"file": "rabbit", "hp": 9.0, "walk": 1.0, "run": 4.8, "turn": 260.0, "prey": true, "predator": false,
		"dmg": 0.0, "sc_min": 0.85, "sc_max": 1.0, "radius": 0.11, "height": 0.24, "radius2": 0.0,
		"drops": {"raw_meat": 1}},
}

## Static meshes that have no rig. The fox mesh is long along its X axis, so it is turned to face +Z.
const STATIC_YAW := {"Fox": 90.0, "Rabbit": 0.0}
const STATIC_SCALE := {"Fox": 1.0, "Rabbit": 1.0}

static var _scenes: Dictionary = {}

var species: String = "Deer"
var health: float = 50.0
var alive: bool = true
var state: int = State.IDLE
var yaw: float = 0.0
var speed: float = 0.0
var aggro: bool = false
var hurt_once: bool = false

var _cfg: Dictionary = {}
var _is_static: bool = false
var _pivot: Node3D
var _model: Node3D
var _anim: AnimationPlayer
var _clip: String = ""
var _state_t: float = 0.0
var _attack_cd: float = 0.0
var _hunt_t: float = 0.0
var _ground_t: float = 0.0
var _ground_y: float = 0.0
var _dead_t: float = 0.0
var _phase: float = 0.0
var _idle_t: float = 0.0
var _wander_dir: Vector3 = Vector3.ZERO
var _step_t: float = 0.0
var _fall: float = 0.0
var _fleed: bool = false
var _turn_penalty: float = 0.0


# ---------------------------------------------------------------------------------------------
# Spawning
# ---------------------------------------------------------------------------------------------
static func spawn(parent: Node3D, sp: String, pos: Vector3) -> AnimalAI:
	var cfg: Dictionary = SPECIES[sp]
	var a := AnimalAI.new()
	a.name = sp
	a.species = sp
	a._cfg = cfg
	a.health = cfg.hp
	a.collision_layer = 2
	a.collision_mask = 0
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = cfg.radius
	cap.height = maxf(cfg.height, cfg.radius * 2.0 + 0.05)
	cs.shape = cap
	cs.position.y = cap.height * 0.5
	a.add_child(cs)
	a.add_to_group("animals")
	parent.add_child(a)
	a._build_model()
	a.yaw = randf() * TAU
	a.rotation.y = a.yaw
	a._ground_y = _ground_height(pos.x, pos.z)
	a.position = Vector3(pos.x, a._ground_y, pos.z)
	a.state = State.IDLE
	a._state_t = randf_range(1.0, 4.0)
	a._hunt_t = randf_range(6.0, 20.0)
	return a


static func spawn_all(parent: Node3D) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 77123
	var plan := {"Deer": 5, "Wolf": 3, "Bear": 1, "Boar": 3, "Fox": 3, "Rabbit": 5}
	var used: Array[Vector3] = []
	var camp := Vector2(0.0, -38.0)
	var lake := Vector2(-48.0, 26.0)
	var town := Vector2(42.0, 33.0)
	for sp in plan:
		var want: int = plan[sp]
		var placed := 0
		var tries := 0
		var pack := Vector3.ZERO
		while placed < want and tries < 600:
			tries += 1
			var p := Vector3(rng.randf_range(-92.0, 92.0), 0.0, rng.randf_range(-92.0, 92.0))
			if sp == "Wolf" and placed > 0 and placed < 2:
				p = pack + Vector3(rng.randf_range(-10.0, 10.0), 0.0, rng.randf_range(-10.0, 10.0))
			var h := _ground_height(p.x, p.z)
			if h < 1.0 or h > 14.0:
				continue
			if Vector2(p.x, p.z).distance_to(camp) < 28.0:
				continue
			if Vector2(p.x, p.z).distance_to(lake) < 26.0:
				continue
			if Vector2(p.x, p.z).distance_to(town) < 30.0:
				continue
			var ok := true
			for u in used:
				if u.distance_to(p) < (12.0 if sp == "Wolf" else 7.0):
					ok = false
					break
			if not ok:
				continue
			if sp == "Wolf" and (placed == 0 or placed == 2):
				pack = p
			elif to_center_clear(p) == false:
				continue
			used.append(p)
			spawn(parent, sp, p)
			placed += 1


static func to_center_clear(_p: Vector3) -> bool:
	return true


## The game state node is the autoload "G" (res://scripts/game.gd). It is looked up at runtime so this
## script also parses (and can be tested) before the autoload is registered.
static func game() -> Node:
	var loop := Engine.get_main_loop()
	if loop is SceneTree:
		return (loop as SceneTree).root.get_node_or_null("G")
	return null


static func _world_node() -> Node:
	var g := game()
	if g != null:
		return g.get("world") as Node
	return null


static func _ground_height(x: float, z: float) -> float:
	var w := _world_node()
	if w != null and w.has_method("height_at"):
		return float(w.call("height_at", x, z))
	return 3.0


static func _find_anim(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n as AnimationPlayer
	for c in n.get_children():
		var r := _find_anim(c)
		if r != null:
			return r
	return null


func _build_model() -> void:
	var file: String = _cfg.file
	var sc: PackedScene = _scenes.get(file)
	if sc == null:
		sc = load("res://assets/animals/%s/%s.glb" % [file, file])
		_scenes[file] = sc
	_pivot = Node3D.new()
	_pivot.name = "Pivot"
	add_child(_pivot)
	if sc == null:
		push_warning("AnimalAI: missing model " + file)
		return
	_model = sc.instantiate() as Node3D
	_model.name = "Model"
	_pivot.add_child(_model)
	_anim = _find_anim(_model)
	_is_static = _anim == null
	var sc_v := randf_range(_cfg.sc_min, _cfg.sc_max)
	if _is_static:
		var yaw_fix: float = STATIC_YAW.get(species, 0.0)
		_model.rotation_degrees.y = yaw_fix
		sc_v *= float(STATIC_SCALE.get(species, 1.0))
		_pivot.scale = Vector3(sc_v, sc_v, sc_v) * _static_stretch()
	else:
		_pivot.scale = Vector3(sc_v, sc_v, sc_v)
		_model.rotation_degrees.y = 0.0
		if _anim != null:
			# glTF clips import without looping; the calm clips must loop.
			for clip in ["idle", "walk", "run", "howl", "sniff", "look-around"]:
				if _anim.has_animation(clip):
					var anim := _anim.get_animation(clip)
					if anim != null:
						anim.loop_mode = Animation.LOOP_LINEAR
			_anim.playback_default_blend_time = 0.25
			_clip = ""
			_play(_idle_clip())
			if _anim.has_animation("idle"):
				_anim.seek(randf() * 1.0, true)


func _static_stretch() -> Vector3:
	if species == "Rabbit":
		return Vector3(1.15, 1.0, 1.1)
	return Vector3.ONE


func _idle_clip() -> String:
	if _anim == null:
		return ""
	if species == "Boar" and _anim.has_animation("sniff"):
		return "sniff"
	if species == "Deer" and _anim.has_animation("look-around"):
		return "look-around"
	if _anim.has_animation("idle"):
		return "idle"
	return _anim.get_animation_list()[0]


func _play(clip: String, blend: float = 0.25, rate: float = 1.0) -> void:
	if _anim == null or clip == "":
		return
	if not _anim.has_animation(clip):
		return
	if _clip != clip:
		_clip = clip
		_anim.play(clip, blend, rate)
	else:
		_anim.speed_scale = rate


func _set_move_clip(spd: float) -> void:
	if _anim == null:
		return
	var walk_clip := "walk"
	var run_clip := "run"
	if spd < 0.15:
		_play(_idle_clip(), 0.3, 1.0)
	elif spd <= _cfg.walk * 1.35 or not _anim.has_animation(run_clip):
		_play(walk_clip, 0.25, clampf(spd / maxf(_cfg.walk, 0.3), 0.5, 2.2))
	else:
		_play(run_clip, 0.22, clampf(spd / maxf(_cfg.run, 0.5), 0.55, 1.6))


# ---------------------------------------------------------------------------------------------
# Frame update
# ---------------------------------------------------------------------------------------------
func _physics_process(delta: float) -> void:
	if not alive:
		_dead_update(delta)
		return
	_attack_cd = maxf(0.0, _attack_cd - delta)
	_ground_t -= delta
	if _ground_t <= 0.0:
		_ground_t = 0.12
		_ground_y = _ground_height(position.x, position.z)
	var g := game()
	var player: CharacterBody3D = null
	if g != null:
		var pv: Variant = g.get("player")
		if pv != null and is_instance_valid(pv) and pv is CharacterBody3D:
			player = pv as CharacterBody3D
	var dist := 999.0
	if player != null:
		dist = Vector2(player.position.x - position.x, player.position.z - position.z).length()

	var cfg := _cfg
	var prey: bool = cfg.prey
	var predator: bool = cfg.predator

	# Predators decide to hunt now and then, more often at night.
	if predator and player != null and not aggro:
		_hunt_t -= delta
		if _hunt_t <= 0.0:
			_hunt_t = randf_range(14.0, 24.0)
			var hrs: float = float(g.get("time_hours")) if g != null else 12.0
			var night: bool = hrs < 6.0 or hrs > 19.0
			if dist < 26.0 and (night or randf() < 0.4):
				aggro = true
				state = State.CHASE
				_state_t = 20.0

	# Boar that has been hurt charges for a short while.
	if species == "Boar" and aggro:
		if _state_t > 0.0:
			_state_t -= delta
		else:
			aggro = false

	# Prey runs from a close player.
	if prey and not aggro and player != null and dist < 14.0 and state != State.FLEE:
		state = State.FLEE
		_state_t = 6.0

	if state == State.CHASE and (player == null or (predator and dist > 30.0) or _state_t <= 0.0) and not (species == "Boar" and aggro):
		aggro = false
		state = State.WANDER
		_state_t = randf_range(3.0, 6.0)
		_wander_dir = Vector3(sin(randf() * TAU), 0.0, cos(randf() * TAU))

	var move_dir := Vector3.ZERO
	var want_speed := 0.0
	match state:
		State.IDLE:
			_state_t -= delta
			if _state_t <= 0.0:
				state = State.WANDER
				_state_t = randf_range(3.0, 8.0)
				_wander_dir = Vector3(sin(randf() * TAU), 0.0, cos(randf() * TAU))
				speed = cfg.walk * randf_range(0.8, 1.1)
			elif player != null and dist < 9.0 and prey and species != "Deer":
				# small prey gets nervous when it is watched from close by
				_idle_t += delta
				if _idle_t > 2.0:
					state = State.FLEE
					_state_t = 5.0
					_idle_t = 0.0
		State.WANDER:
			_state_t -= delta
			move_dir = _wander_dir
			want_speed = speed
			if _state_t <= 0.0:
				state = State.IDLE
				_state_t = randf_range(2.0, 6.0)
				_idle_t = 0.0
		State.FLEE:
			_state_t -= delta
			if player != null:
				var away := Vector3(position.x - player.position.x, 0.0, position.z - player.position.z)
				if away.length() > 0.01:
					move_dir = away.normalized()
			want_speed = cfg.run
			if _state_t <= 0.0 or dist > 30.0:
				state = State.WANDER
				_state_t = randf_range(3.0, 6.0)
				_wander_dir = Vector3(sin(randf() * TAU), 0.0, cos(randf() * TAU))
				speed = cfg.walk
		State.CHASE:
			_state_t -= delta
			if player != null:
				var to := Vector3(player.position.x - position.x, 0.0, player.position.z - position.z)
				if to.length() > 0.01:
					move_dir = to.normalized()
				want_speed = cfg.run * (1.0 if predator else 0.92)
				if dist < 2.4 and _attack_cd <= 0.0:
					_attack_cd = 1.7
					var dmg: float = cfg.dmg if predator else maxf(cfg.dmg, 10.0)
					if g != null and g.has_method("damage"):
						g.call("damage", dmg, species)
					if player.has_method("on_bitten"):
						player.on_bitten()
					if _anim != null and predator and species == "Bear" and _anim.has_animation("roar") and randf() < 0.4:
						_anim.play("roar", 0.2, 1.0)
						_clip = "roar"
			else:
				aggro = false
				state = State.WANDER

	# Steer toward the wanted direction.
	if move_dir.length() > 0.01:
		var want_yaw := atan2(move_dir.x, move_dir.z)
		if _turn_penalty > 0.0:
			_turn_penalty -= delta
			want_yaw += PI * 0.85
		var turn: float = deg_to_rad(cfg.turn) * delta
		yaw = rotate_toward(yaw, want_yaw, turn)
		rotation.y = yaw
		var fwd := Vector3(sin(yaw), 0.0, cos(yaw))
		var step := want_speed * delta
		if step > 0.0001:
			var np := position + fwd * step
			if absf(np.x) > 98.0 or absf(np.z) > 98.0 or _ground_height(np.x, np.z) < 0.7:
				_turn_penalty = 0.8
			else:
				position.x = np.x
				position.z = np.z
		speed = want_speed
	else:
		speed = 0.0

	# Follow the ground and keep the body upright on slopes.
	var gy := _ground_y
	position.y = lerpf(position.y, gy, clampf(delta * 8.0, 0.0, 1.0))
	var wn := _world_node()
	if wn != null and wn.has_method("normal_at") and move_dir.length() > 0.01:
		var n: Vector3 = wn.call("normal_at", position.x, position.z)
		var pitch := atan2(n.z, n.y)
		var roll := -atan2(n.x, n.y)
		_pivot.rotation.x = lerpf(_pivot.rotation.x, clampf(pitch, -0.4, 0.4), clampf(delta * 4.0, 0.0, 1.0)) * 0.6
		_pivot.rotation.z = lerpf(_pivot.rotation.z, clampf(roll, -0.4, 0.4), clampf(delta * 4.0, 0.0, 1.0)) * 0.6
	else:
		_pivot.rotation.x = lerpf(_pivot.rotation.x, 0.0, clampf(delta * 4.0, 0.0, 1.0))
		_pivot.rotation.z = lerpf(_pivot.rotation.z, 0.0, clampf(delta * 4.0, 0.0, 1.0))

	if _is_static:
		_animate_static(delta)
	else:
		_set_move_clip(speed)


func _animate_static(delta: float) -> void:
	# No skeleton: move the whole model so it still reads as a living animal.
	_phase += delta * (2.0 + speed * 1.35)
	if species == "Rabbit":
		var hop: float = clampf(speed / 4.0, 0.0, 1.0)
		var up := absf(sin(_phase * 2.6))
		_pivot.position.y = up * 0.2 * hop + (0.0 if hop > 0.05 else sin(_phase * 0.7) * 0.004)
		_pivot.rotation.x = -0.28 * cos(_phase * 2.6) * hop
		var squash := 1.0 + 0.14 * (1.0 - up) * hop
		_pivot.scale = Vector3(squash, 2.0 - squash, squash) * _pivot.scale.x
	else:
		# Fox: a light bounding lope with a small body bob and a tail-side sway.
		var run: float = clampf(speed / 6.0, 0.0, 1.0)
		var bound := sin(_phase * 2.2)
		_pivot.position.y = absf(bound) * 0.09 * run + (0.0 if run > 0.05 else sin(_phase * 0.8) * 0.004)
		_pivot.rotation.x = -0.1 * bound * run
		_model.rotation.z = sin(_phase * 1.1) * 0.06 * run


# ---------------------------------------------------------------------------------------------
# Damage and death
# ---------------------------------------------------------------------------------------------
func take_hit(dmg: float, from: Vector3) -> void:
	if not alive:
		return
	health -= dmg
	hurt_once = true
	if health <= 0.0:
		_die()
		return
	var cfg := _cfg
	if cfg.prey and species != "Boar" or species == "Fox" or species == "Rabbit":
		state = State.FLEE
		_state_t = 6.0
	elif species == "Boar":
		aggro = true
		state = State.CHASE
		_state_t = 9.0
	else:
		# predator turns on the attacker
		aggro = true
		state = State.CHASE
		_state_t = 22.0
	# turn the head toward the hit for a moment
	var away := Vector3(position.x - from.x, 0.0, position.z - from.z)
	if away.length() > 0.01 and state != State.CHASE:
		yaw = atan2(away.x, away.z)
		rotation.y = yaw


func _die() -> void:
	alive = false
	state = State.DEAD
	_dead_t = 0.0
	_fall = 0.0
	speed = 0.0
	_collider_off()
	var g := game()
	var drops: Dictionary = _cfg.drops
	var parts: Array[String] = []
	for id in drops:
		if g != null and g.has_method("add_item"):
			g.call("add_item", id, int(drops[id]))
		parts.append(str(drops[id]) + " " + str(id))
	if g != null and g.has_method("notify"):
		g.call("notify", species + " down: " + ", ".join(parts))
	if _anim != null:
		if _anim.has_animation("death"):
			_anim.play("death", 0.2, 1.0)
			_clip = "death"
		elif _anim.has_animation("lie-down"):
			_anim.play("lie-down", 0.2, 1.0)
			_clip = "lie-down"
		elif _clip != "":
			_anim.pause()


func _collider_off() -> void:
	for c in get_children():
		if c is CollisionShape3D:
			(c as CollisionShape3D).set_deferred("disabled", true)


func _dead_update(delta: float) -> void:
	_dead_t += delta
	# Fall onto the side (rigged animals with no death clip, and the static meshes).
	var has_clip: bool = _anim != null and (_anim.has_animation("death") or _anim.has_animation("lie-down"))
	if not has_clip:
		_fall = clampf(_fall + delta * 2.4, 0.0, 1.0)
		_pivot.rotation.z = deg_to_rad(82.0) * _fall
		_pivot.position.y = lerpf(_pivot.position.y, 0.02, clampf(delta * 4.0, 0.0, 1.0))
	else:
		_fall = 1.0
	if _dead_t > 8.0:
		queue_free()
