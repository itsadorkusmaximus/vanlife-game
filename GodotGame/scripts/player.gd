extends CharacterBody3D
## First-person walker: WASD move, mouse look, Shift run, Space jump, Esc release mouse.

var speed := 5.2
var sprint := 8.4
var jump := 6.4
var mouse_sens := 0.0022
var pitch := 0.0
var enabled := true
var cam: Camera3D


func _ready() -> void:
	cam = Camera3D.new()
	cam.position = Vector3(0, 0.72, 0)
	cam.fov = 72.0
	cam.far = 700.0
	cam.current = true
	add_child(cam)
	if enabled and DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if not enabled:
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		rotate_y(-event.relative.x * mouse_sens)
		pitch = clampf(pitch - event.relative.y * mouse_sens, -1.45, 1.45)
		cam.rotation.x = pitch
	elif event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED else Input.MOUSE_MODE_CAPTURED


func _physics_process(delta: float) -> void:
	if not enabled:
		return
	if not is_on_floor():
		velocity.y -= 22.0 * delta
	elif Input.is_action_just_pressed("ui_accept"):
		velocity.y = jump
	var dir := Vector3.ZERO
	if Input.is_key_pressed(KEY_W): dir -= Vector3.FORWARD
	if Input.is_key_pressed(KEY_S): dir += Vector3.FORWARD
	if Input.is_key_pressed(KEY_A): dir -= Vector3.RIGHT
	if Input.is_key_pressed(KEY_D): dir += Vector3.RIGHT
	dir = dir.rotated(Vector3.UP, rotation.y).normalized()
	var sp := sprint if Input.is_key_pressed(KEY_SHIFT) else speed
	velocity.x = sp * dir.x
	velocity.z = sp * dir.z
	move_and_slide()
