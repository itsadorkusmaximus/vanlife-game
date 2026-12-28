extends Node3D
## Vanlife - Godot 4.8 port.
## Builds the 240 m valley from real assets: Poly Haven (CC0) PBR ground textures, HDRI sky and
## photogrammetry tree, shrub, grass and rock models. No flat colours, no low-poly placeholders.

const WORLD_SIZE := 240.0
const WATER_LEVEL := -0.6
const CAMP_CENTER := Vector2(0.0, -38.0)
const CAMP_HEIGHT := 3.0
const TOWN_CENTER := Vector2(42.0, 33.0)
const TOWN_HEIGHT := 3.6
const LAKE_CENTER := Vector2(-48.0, 26.0)

const TEX := "res://assets/terrain/"
const PH := "res://assets/polyhaven/%s/%s.gltf"

var sun: DirectionalLight3D
var terrain_mesh: ArrayMesh
var player: CharacterBody3D
var rng := RandomNumberGenerator.new()
var tree_spots: Array[Vector3] = []
var shot_path := ""
var shot_view := 0
var env: Environment
var moon: DirectionalLight3D
var dict_spots: Dictionary = {}
var rain: CPUParticles3D
var _sky_tick := 0.0


func _ready() -> void:
	rng.seed = 20261228
	var args := OS.get_cmdline_user_args()
	for i in args.size():
		if args[i] == "--shot" and i + 1 < args.size(): shot_path = args[i + 1]
		if args[i] == "--view" and i + 1 < args.size(): shot_view = int(args[i + 1])
	_build_environment()
	_build_terrain()
	_build_shore()
	_build_water()
	_build_road()
	_build_forest()
	_build_rocks_and_deadwood()
	_build_shrubs()
	_build_meadow()
	_build_player()
	_build_resources()
	_build_weather_fx()
	var animals_root := Node3D.new()
	animals_root.name = "Animals"
	add_child(animals_root)
	if not args.has("--noanimals"):
		AnimalAI.spawn_all(animals_root)
	Vehicle.spawn_camper(self, -4.5, -34.0, 24.0)
	_build_game_nodes()
	if args.has("--selftest"):
		await get_tree().process_frame
		var st: Node = load("res://scripts/selftest.gd").new()
		add_child(st)
		await st.run(self)
		get_tree().quit()
	elif shot_path != "":
		await _take_shot()


# ----------------------------------------------------------------------------------------------
# Height field (same layout as the Unity world: flat camp, flat hamlet, lake bowl, high rim)
# ----------------------------------------------------------------------------------------------
func _hash2(x: float, y: float) -> float:
	var h := sin(x * 127.1 + y * 311.7) * 43758.5453
	return h - floorf(h)


func _fade(t: float) -> float:
	return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


func _pn(x: float, y: float) -> float:
	var xi := floorf(x); var yi := floorf(y)
	var xf := x - xi; var yf := y - yi
	var u := _fade(xf); var v := _fade(yf)
	var aa := _hash2(xi, yi); var ba := _hash2(xi + 1.0, yi)
	var ab := _hash2(xi, yi + 1.0); var bb := _hash2(xi + 1.0, yi + 1.0)
	return lerpf(lerpf(aa, ba, u), lerpf(ab, bb, u), v)


func height_at(x: float, z: float) -> float:
	var edge: float = maxf(absf(x), absf(z))
	var hills := _pn(x * 0.018 + 13.1, z * 0.018 + 7.7) * 7.8 + _pn(x * 0.052 + 3.3, z * 0.052 + 9.1) * 1.7 - 1.0
	var h := 2.8 + hills
	var rim := smoothstep(88.0, 142.0, edge)
	h += rim * (20.0 + 10.0 * _pn(x * 0.024 + 1.0, z * 0.024 + 5.0)) + rim * rim * 7.0
	var dc: float = Vector2(x, z).distance_to(CAMP_CENTER)
	h = lerpf(h, CAMP_HEIGHT, 1.0 - smoothstep(19.0, 31.0, dc))
	var dt: float = Vector2(x, z).distance_to(TOWN_CENTER)
	h = lerpf(h, TOWN_HEIGHT, 1.0 - smoothstep(25.0, 39.0, dt))
	var dl: float = Vector2(x, z).distance_to(LAKE_CENTER)
	h = lerpf(h, -2.4, 1.0 - smoothstep(13.0, 32.0, dl))
	return h


func normal_at(x: float, z: float) -> Vector3:
	var e := 0.6
	var hl := height_at(x - e, z); var hr := height_at(x + e, z)
	var hd := height_at(x, z - e); var hu := height_at(x, z + e)
	return Vector3(hl - hr, 2.0 * e, hd - hu).normalized()


# ----------------------------------------------------------------------------------------------
# Sky, sun, post processing
# ----------------------------------------------------------------------------------------------
func _build_environment() -> void:
	var we := WorldEnvironment.new()
	env = Environment.new()
	env.background_mode = Environment.BG_SKY
	var sky := Sky.new()
	var pm := PanoramaSkyMaterial.new()
	pm.panorama = load("res://assets/sky/SkyDay.hdr")
	sky.sky_material = pm
	sky.radiance_size = Sky.RADIANCE_SIZE_256
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 1.0
	env.ambient_light_energy = 0.8
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.tonemap_exposure = 0.9
	env.tonemap_white = 6.0
	env.ssao_enabled = true
	env.ssao_radius = 1.4
	env.ssao_intensity = 1.8
	env.ssao_power = 1.4
	env.ssil_enabled = false
	env.ssil_intensity = 0.6
	env.glow_enabled = true
	env.glow_intensity = 0.3
	env.glow_bloom = 0.04
	env.glow_hdr_threshold = 1.1
	env.fog_enabled = true
	env.fog_light_color = Color(0.62, 0.72, 0.86)
	env.fog_density = 0.0007
	env.fog_aerial_perspective = 0.45
	env.fog_sky_affect = 0.0
	env.adjustment_enabled = true
	env.adjustment_saturation = 1.06
	env.adjustment_contrast = 1.05
	env.adjustment_brightness = 1.0
	we.environment = env
	add_child(we)
	if env.has_method("set") and "sky_rotation" in env:
		env.sky_rotation = Vector3(0.0, deg_to_rad(150.0), 0.0)

	sun = DirectionalLight3D.new()
	sun.name = "Sun"
	sun.rotation_degrees = Vector3(-40.0, -35.0, 0.0)
	sun.light_color = Color(1.0, 0.955, 0.88)
	sun.light_energy = 1.2
	sun.light_angular_distance = 1.2
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 110.0
	sun.directional_shadow_split_1 = 0.14
	sun.directional_shadow_split_2 = 0.22
	sun.directional_shadow_split_3 = 0.5
	sun.directional_shadow_blend_splits = true
	sun.shadow_bias = 0.04
	sun.shadow_normal_bias = 1.6
	sun.shadow_blur = 1.2
	add_child(sun)
	moon = DirectionalLight3D.new()
	moon.name = "Moon"
	moon.rotation_degrees = Vector3(-35.0, 140.0, 0.0)
	moon.light_color = Color(0.55, 0.68, 0.95)
	moon.light_energy = 0.0
	moon.shadow_enabled = false
	add_child(moon)


# ----------------------------------------------------------------------------------------------
# Ground: one triangle mesh, three PBR surfaces (meadow grass, rock, lake sand)
# ----------------------------------------------------------------------------------------------
func _ground_material(key: String, tiling: float, roughness: float, tint: Color = Color.WHITE, triplanar: bool = false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = load(TEX + key + "_diff.jpg")
	m.albedo_color = tint
	var nt: Texture2D = load(TEX + key + "_nor_gl.jpg") if ResourceLoader.exists(TEX + key + "_nor_gl.jpg") else null
	if nt != null:
		m.normal_enabled = true
		m.normal_texture = nt
		m.normal_scale = 1.1
	m.uv1_scale = Vector3(tiling, tiling, tiling)
	m.uv1_world_triplanar = triplanar
	m.uv1_triplanar = triplanar
	m.roughness = roughness
	m.metallic = 0.0
	m.metallic_specular = 0.4
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m


func _build_terrain() -> void:
	const N := 160
	var cell := WORLD_SIZE / float(N)
	var half := WORLD_SIZE * 0.5
	var verts := PackedVector3Array()
	var norms := PackedVector3Array()
	var uvs := PackedVector2Array()
	verts.resize((N + 1) * (N + 1)); norms.resize(verts.size()); uvs.resize(verts.size())
	for z in N + 1:
		for x in N + 1:
			var wx := -half + x * cell
			var wz := -half + z * cell
			var i := z * (N + 1) + x
			verts[i] = Vector3(wx, height_at(wx, wz), wz)
			norms[i] = normal_at(wx, wz)
			uvs[i] = Vector2(wx / 6.2, wz / 6.2)
	var tri_grass := PackedInt32Array()
	var tri_rock := PackedInt32Array()
	for z in N:
		for x in N:
			var v00 := z * (N + 1) + x
			var v10 := v00 + 1
			var v01 := v00 + N + 1
			var v11 := v01 + 1
			var a := verts[v00]; var b := verts[v10]; var c := verts[v01]; var d := verts[v11]
			var cy := (a.y + b.y + c.y + d.y) * 0.25
			var cx := (a.x + b.x + c.x + d.x) * 0.25
			var cz := (a.z + b.z + c.z + d.z) * 0.25
			var dl: float = Vector2(cx, cz).distance_to(LAKE_CENTER)
			var n := Vector3(c.x - a.x, 0, c.z - a.z).cross(Vector3(b.x - a.x, 0, b.z - a.z)).normalized()
			var target: PackedInt32Array
			if dl < 31.5:
				target = tri_grass
			elif (n.y < 0.78 and n != Vector3.ZERO) or cy > 18.5:
				target = tri_rock
			else:
				target = tri_grass
			# Godot front faces wind clockwise, which matches the Unity order below after the Y flip.
			target.append(v00); target.append(v11); target.append(v01)
			target.append(v00); target.append(v10); target.append(v11)
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = norms
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = tri_grass
	terrain_mesh = ArrayMesh.new()
	terrain_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	terrain_mesh.surface_set_material(0, _ground_material("aerial_grass_rock", 0.42, 0.95, Color(0.86, 0.98, 0.8)))
	arrays[Mesh.ARRAY_INDEX] = tri_rock
	terrain_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	terrain_mesh.surface_set_material(1, _ground_material("aerial_rocks_02", 0.09, 0.9, Color.WHITE, true))

	var mi := MeshInstance3D.new()
	mi.name = "Terrain"
	mi.mesh = terrain_mesh
	add_child(mi)
	var body := StaticBody3D.new()
	body.name = "TerrainBody"
	var shape := CollisionShape3D.new()
	shape.shape = terrain_mesh.create_trimesh_shape()
	body.add_child(shape)
	add_child(body)


func _build_shore() -> void:
	# Smooth sand beach ring around the lake bowl. The ring edge is a clean circle, so the shore has no grid steps.
	var st := SurfaceTool.new()
	const SEG := 96
	const RINGS := 22
	var radii: Array[float] = []
	for ri in RINGS + 1:
		radii.append(lerpf(0.4, 26.0, float(ri) / float(RINGS)))
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for ri in RINGS:
		for si in SEG:
			var a0 := TAU * float(si) / float(SEG)
			var a1 := TAU * float(si + 1) / float(SEG)
			var p00 := Vector2(LAKE_CENTER.x + cos(a0) * radii[ri], LAKE_CENTER.y + sin(a0) * radii[ri])
			var p10 := Vector2(LAKE_CENTER.x + cos(a1) * radii[ri], LAKE_CENTER.y + sin(a1) * radii[ri])
			var p01 := Vector2(LAKE_CENTER.x + cos(a0) * radii[ri + 1], LAKE_CENTER.y + sin(a0) * radii[ri + 1])
			var p11 := Vector2(LAKE_CENTER.x + cos(a1) * radii[ri + 1], LAKE_CENTER.y + sin(a1) * radii[ri + 1])
			var quad := [p00, p01, p10, p10, p01, p11]
			for q in quad:
				st.set_uv(Vector2(q.x / 15.0, q.y / 15.0))
				st.add_vertex(Vector3(q.x, height_at(q.x, q.y) + 0.04, q.y))
	st.generate_normals()
	var mesh := st.commit()
	mesh.surface_set_material(0, _ground_material("coast_sand_01", 1.0, 0.86))
	var mi := MeshInstance3D.new()
	mi.name = "SandShore"
	mi.mesh = mesh
	add_child(mi)


func _build_water() -> void:
	var plane := PlaneMesh.new()
	plane.size = Vector2(WORLD_SIZE, WORLD_SIZE)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.06, 0.15, 0.16, 0.8)
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.roughness = 0.04
	mat.metallic = 0.25
	mat.metallic_specular = 0.9
	plane.material = mat
	var mi := MeshInstance3D.new()
	mi.name = "Lake"
	mi.mesh = plane
	mi.position = Vector3(LAKE_CENTER.x, WATER_LEVEL, LAKE_CENTER.y)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)


# ----------------------------------------------------------------------------------------------
# Dirt road from the camp to the hamlet, laid on the terrain
# ----------------------------------------------------------------------------------------------
func _road_points(pts: Array) -> Array:
	var out: Array = []
	for i in pts.size() - 1:
		var a: Vector2 = pts[i]; var b: Vector2 = pts[i + 1]
		var n: int = maxi(1, int(ceil(a.distance_to(b) / 1.4)))
		for k in range(1 if i == 0 else 0, n + 1):
			var p: Vector2 = a.lerp(b, float(k) / float(n))
			out.append(p)
	return out


func _ribbon(pts: Array, width: float, name: String) -> void:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var dist := 0.0
	var verts: Array = []
	var uvs: Array = []
	for i in pts.size():
		var p: Vector2 = pts[i]
		var prev: Vector2 = pts[maxi(i - 1, 0)]
		var next: Vector2 = pts[mini(i + 1, pts.size() - 1)]
		var dir: Vector2 = (next - prev).normalized()
		var side := Vector2(-dir.y, dir.x) * (width * 0.5)
		if i > 0: dist += p.distance_to(pts[i - 1])
		for s in [-1.0, 1.0]:
			var q: Vector2 = p + side * s
			verts.append(Vector3(q.x, height_at(q.x, q.y) + 0.05, q.y))
			uvs.append(Vector2((s + 1.0) * 0.5 * width / 3.0, dist / 3.0))
	for i in pts.size() - 1:
		var v0: int = i * 2; var v1: int = v0 + 1; var v2: int = v0 + 2; var v3: int = v0 + 3
		for idx in [v0, v2, v1, v1, v2, v3]:
			st.set_uv(uvs[idx])
			st.add_vertex(verts[idx])
	st.generate_normals()
	var mesh := st.commit()
	mesh.surface_set_material(0, _ground_material("brown_mud_02", 1.0, 0.93))
	var mi := MeshInstance3D.new()
	mi.name = name
	mi.mesh = mesh
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)


func _build_road() -> void:
	_ribbon(_road_points([Vector2(2, -45), Vector2(2, -28), Vector2(11, -16), Vector2(23, -4), Vector2(31, 9), Vector2(36, 21), Vector2(42, 30)]), 4.8, "CampRoad")
	_ribbon(_road_points([Vector2(29, 33), Vector2(38, 33), Vector2(46, 34.5), Vector2(55, 35.5)]), 4.2, "HamletStreet")
	_ribbon(_road_points([Vector2(2, -43), Vector2(-2, -38), Vector2(-1.8, -34.4)]), 2.2, "CampPath")


# ----------------------------------------------------------------------------------------------
# Real models: load a Poly Haven glTF, take its meshes, draw many copies with one MultiMesh each
# ----------------------------------------------------------------------------------------------
func _collect_parts(node: Node, parent_xf: Transform3D, out: Array) -> void:
	var xf := parent_xf
	if node is Node3D:
		xf = parent_xf * (node as Node3D).transform
	if node is MeshInstance3D and (node as MeshInstance3D).mesh != null:
		out.append({"mesh": (node as MeshInstance3D).mesh, "xf": xf})
	for c in node.get_children():
		_collect_parts(c, xf, out)


func _load_parts(key: String) -> Dictionary:
	var path := PH % [key, key]
	var lite := "res://assets/polyhaven/%s/%s_lite.glb" % [key, key]
	if ResourceLoader.exists(lite):
		path = lite
	if not ResourceLoader.exists(path):
		push_warning("missing model " + key)
		return {"parts": [], "aabb": AABB()}
	var scene: PackedScene = load(path)
	var inst := scene.instantiate()
	var parts: Array = []
	_collect_parts(inst, Transform3D.IDENTITY, parts)
	var box := AABB()
	var first := true
	for p in parts:
		var b: AABB = (p.xf as Transform3D) * (p.mesh as Mesh).get_aabb()
		if first:
			box = b; first = false
		else:
			box = box.merge(b)
	inst.free()
	return {"parts": parts, "aabb": box}


func _scatter(key: String, spots: Array, target_height: float, rand_scale: float, name: String, cast_shadow: bool = true) -> void:
	# spots: Array of Vector3(x, y, z) and optional yaw in a 4th element
	dict_spots[name] = spots
	var data := _load_parts(key)
	var parts: Array = data.parts
	if parts.is_empty():
		return
	var box: AABB = data.aabb
	var k: float = target_height / maxf(box.size.y, 0.001)
	var off := Vector3(-box.get_center().x, -box.position.y, -box.get_center().z)
	var root := Node3D.new()
	root.name = name
	add_child(root)
	for p in parts:
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = p.mesh
		mm.instance_count = spots.size()
		var r := RandomNumberGenerator.new()
		r.seed = hash(key) + 77
		for i in spots.size():
			var s: Vector3 = spots[i]
			var yaw: float = s.y if false else 0.0
			var yaw_ang: float = r.randf_range(0.0, TAU)
			var sc: float = k * r.randf_range(1.0 - rand_scale, 1.0 + rand_scale)
			var basis := Basis(Vector3.UP, yaw_ang).scaled(Vector3(sc, sc, sc))
			var base := Transform3D(basis, Vector3(s.x, s.y, s.z)) * Transform3D(Basis.IDENTITY, off)
			mm.set_instance_transform(i, base * (p.xf as Transform3D))
		var mmi := MultiMeshInstance3D.new()
		mmi.multimesh = mm
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(mmi)


func _free_spot(x: float, z: float, camp: float, town: float, lake: float) -> bool:
	if absf(x) > 104.0 or absf(z) > 104.0: return false
	var h := height_at(x, z)
	if h < 0.3 or h > 16.0: return false
	if Vector2(x, z).distance_to(CAMP_CENTER) < camp: return false
	if Vector2(x, z).distance_to(TOWN_CENTER) < town: return false
	if Vector2(x, z).distance_to(LAKE_CENTER) < lake: return false
	return true


func _near_road(x: float, z: float) -> bool:
	var pts := [Vector2(2, -45), Vector2(2, -28), Vector2(11, -16), Vector2(23, -4), Vector2(31, 9), Vector2(36, 21), Vector2(42, 30), Vector2(42, 30), Vector2(29, 33), Vector2(38, 33), Vector2(46, 34.5), Vector2(55, 35.5)]
	var p := Vector2(x, z)
	for i in pts.size() - 1:
		if i == 7: continue
		var a: Vector2 = pts[i]; var b: Vector2 = pts[i + 1]
		var ab := b - a
		var t := clampf((p - a).dot(ab) / ab.length_squared(), 0.0, 1.0)
		if p.distance_to(a + ab * t) < 4.2: return true
	return false


func _build_forest() -> void:
	var conifers: Array = []
	var pines: Array = []
	var broad: Array = []
	var count := 0
	var attempts := 0
	while count < 120 and attempts < 5000:
		attempts += 1
		var x := rng.randf_range(-102.0, 102.0)
		var z := rng.randf_range(-102.0, 102.0)
		if not _free_spot(x, z, 25.0, 32.0, 30.0): continue
		if _near_road(x, z): continue
		if count >= 14 and _pn(x * 0.03 + 4.2, z * 0.03 + 8.8) > 0.6: continue
		var pos := Vector3(x, height_at(x, z) - 0.08, z)
		var roll := rng.randf()
		if roll < 0.36: conifers.append(pos)
		elif roll < 0.56: pines.append(pos)
		else:
			broad.append(pos)
			if broad.size() <= 6: tree_spots.append(pos)
		count += 1
	_scatter("fir_sapling_medium", conifers, 11.0, 0.22, "Firs")
	_scatter("island_tree_02", broad, 9.0, 0.2, "Broadleaf")
	_scatter("fir_sapling", pines, 4.2, 0.25, "YoungFirs")


func _build_rocks_and_deadwood() -> void:
	var big: Array = []
	var moss: Array = []
	var dead: Array = []
	var stumps: Array = []
	var tries := 0
	while big.size() < 10 and tries < 400:
		tries += 1
		var x := rng.randf_range(-95, 95); var z := rng.randf_range(-95, 95)
		if not _free_spot(x, z, 18.0, 26.0, 24.0) or _near_road(x, z): continue
		big.append(Vector3(x, height_at(x, z) - 0.15, z))
	tries = 0
	while moss.size() < 26 and tries < 900:
		tries += 1
		var x := rng.randf_range(-98, 98); var z := rng.randf_range(-98, 98)
		if not _free_spot(x, z, 15.0, 24.0, 22.0) or _near_road(x, z): continue
		moss.append(Vector3(x, height_at(x, z) - 0.06, z))
	tries = 0
	while dead.size() < 8 and tries < 500:
		tries += 1
		var x := rng.randf_range(-98, 98); var z := rng.randf_range(-98, 98)
		if not _free_spot(x, z, 20.0, 28.0, 26.0) or _near_road(x, z): continue
		dead.append(Vector3(x, height_at(x, z) - 0.04, z))
	tries = 0
	while stumps.size() < 10 and tries < 500:
		tries += 1
		var x := rng.randf_range(-98, 98); var z := rng.randf_range(-98, 98)
		if not _free_spot(x, z, 20.0, 28.0, 26.0) or _near_road(x, z): continue
		stumps.append(Vector3(x, height_at(x, z) - 0.03, z))
	_scatter("boulder_01", big, 2.6, 0.3, "Boulders")
	_scatter("rock_moss_set_01", moss, 1.1, 0.35, "MossyRocks")
	_scatter("dead_tree_trunk", dead, 2.4, 0.3, "DeadTrunks")
	_scatter("tree_stump_01", stumps, 0.7, 0.25, "Stumps")


func _build_shrubs() -> void:
	var keys := ["shrub_01", "shrub_02", "shrub_03", "shrub_04"]
	var heights := [1.3, 1.0, 0.8, 0.9]
	for ki in keys.size():
		var spots: Array = []
		var tries := 0
		while spots.size() < 26 and tries < 600:
			tries += 1
			var ang := rng.randf() * TAU
			var rad := rng.randf_range(9.0, 46.0)
			var x := CAMP_CENTER.x + cos(ang) * rad
			var z := CAMP_CENTER.y + sin(ang) * rad
			if not _free_spot(x, z, 8.0, 24.0, 22.0) or _near_road(x, z): continue
			spots.append(Vector3(x, height_at(x, z) - 0.03, z))
		_scatter(keys[ki], spots, heights[ki], 0.3, "Shrubs_" + keys[ki])


func _build_meadow() -> void:
	# A dense meadow of real grass clumps around the camp, the road and the open valley.
	for key in ["grass_bermuda_01", "grass_medium_01", "fern_02"]:
		var data := _load_parts(key)
		var parts: Array = data.parts
		if parts.is_empty(): continue
		var p: Dictionary = parts[0]
		var mesh: Mesh = p.mesh
		var box: AABB = data.aabb
		var target_h: float = 0.2 if key == "grass_bermuda_01" else (0.3 if key == "grass_medium_01" else 0.42)
		var k: float = target_h / maxf(box.size.y, 0.001)
		var spots: Array = []
		var tries := 0
		var n: int = 7000 if key == "grass_bermuda_01" else (1600 if key == "grass_medium_01" else 500)
		while spots.size() < n and tries < n * 4:
			tries += 1
			var ang := rng.randf() * TAU
			var rad := sqrt(rng.randf()) * 62.0
			var cx := CAMP_CENTER.x + cos(ang) * rad
			var cz := CAMP_CENTER.y + sin(ang) * rad * 0.8
			# push the meadow across the road towards the hamlet as well
			if rng.randf() < 0.45:
				cx = rng.randf_range(0.0, 48.0); cz = rng.randf_range(-46.0, 30.0); rad = Vector2(cx, cz).distance_to(CAMP_CENTER)
			if not _free_spot(cx, cz, 7.5, 24.0, 22.0): continue
			if key == "fern_02" and _pn(cx * 0.08 + 2.0, cz * 0.08 + 8.0) < 0.6: continue
			if _near_road(cx, cz) and key != "fern_02": continue
			var h := height_at(cx, cz)
			if _pn(cx * 0.045 + 3.1, cz * 0.045 + 5.7) < 0.34: continue
			spots.append(Vector3(cx, h - 0.02, cz))
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = mesh
		mm.instance_count = spots.size()
		var r := RandomNumberGenerator.new()
		r.seed = hash(key)
		for i in spots.size():
			var s: Vector3 = spots[i]
			var sc: float = k * r.randf_range(0.6, 1.5)
			var basis := Basis(Vector3.UP, r.randf_range(0.0, TAU)).scaled(Vector3(sc, sc, sc))
			mm.set_instance_transform(i, Transform3D(basis, s) * (p.xf as Transform3D))
		var mmi := MultiMeshInstance3D.new()
		mmi.name = "Meadow_" + key
		mmi.multimesh = mm
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mmi)


# ----------------------------------------------------------------------------------------------
# Player
# ----------------------------------------------------------------------------------------------
func _build_player() -> void:
	player = CharacterBody3D.new()
	player.name = "Player"
	player.set_script(load("res://scripts/player.gd"))
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.36; cap.height = 1.8
	col.shape = cap
	col.position = Vector3(0, 0.9, 0)
	player.add_child(col)
	player.position = Vector3(1.5, height_at(1.5, -46.0) + 1.0, -46.0)
	player.rotation.y = deg_to_rad(190.0)
	add_child(player)
	G.world = self
	G.player = player


func _take_shot() -> void:
	player.input_locked = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var cam: Camera3D = player.cam
	var camp_top := height_at(CAMP_CENTER.x, CAMP_CENTER.y)
	match shot_view:
		1: # lake shore, looking over the water
			var p := Vector3(-20.0, 0.0, 8.0)
			cam.global_position = Vector3(p.x, height_at(p.x, p.z) + 2.0, p.z)
			cam.look_at(Vector3(LAKE_CENTER.x + 6.0, WATER_LEVEL + 1.5, LAKE_CENTER.y - 6.0))
		2: # inside the forest
			var t: Vector3 = tree_spots[0] if tree_spots.size() > 0 else Vector3(20, 3, -8)
			var off := Vector3(13.0, 0.0, -11.0)
			var cp := t + off
			cam.global_position = Vector3(cp.x, height_at(cp.x, cp.z) + 2.4, cp.z)
			cam.look_at(Vector3(t.x, t.y + 4.0, t.z))
		3: # high overview of the whole valley
			cam.global_position = Vector3(72.0, 52.0, -78.0)
			cam.look_at(Vector3(-6.0, 4.0, 6.0))
		4, 5, 6: # animal close-ups: deer, wolf, boar
			var want: String = {4: "Deer", 5: "Wolf", 6: "Boar"}[shot_view]
			for a in get_tree().get_nodes_in_group("animals"):
				if a is AnimalAI and (a as AnimalAI).species == want and (a as AnimalAI).alive:
					(a as AnimalAI).set_physics_process(false)
					(a as AnimalAI).set_process(false)
					var ap: Vector3 = (a as Node3D).global_position
					var fwd: Vector3 = (a as Node3D).global_transform.basis.z.normalized()
					var side: Vector3 = (a as Node3D).global_transform.basis.x.normalized()
					var cp2: Vector3 = ap + fwd * 4.2 + side * 2.2
					cp2.y = height_at(cp2.x, cp2.z) + 1.35
					cam.global_position = cp2
					cam.look_at(ap + Vector3(0, 0.95, 0))
					break
		7, 8: # night and rain, camp and road view
			if shot_view == 7:
				G.time_hours = 22.5
				G.weather = "Clear"
			else:
				G.time_hours = 13.0
				G.weather = "Rain"
			cam.global_position = Vector3(-15.0, camp_top + 5.0, -54.0)
			cam.look_at(Vector3(4.0, camp_top + 1.5, -28.0))
		_: # camp and road view from the ridge
			cam.global_position = Vector3(-15.0, camp_top + 5.0, -54.0)
			cam.look_at(Vector3(4.0, camp_top + 1.5, -28.0))
	var w0 := Time.get_ticks_msec()
	while Time.get_ticks_msec() - w0 < 6000:
		await get_tree().process_frame
	var t0 := Time.get_ticks_msec()
	var frames := 0
	while Time.get_ticks_msec() - t0 < 5000:
		await get_tree().process_frame
		frames += 1
	print("DRAW_CALLS ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " PRIMS ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
	print("FPS_MEASURED ", snappedf(frames * 1000.0 / maxf(1.0, float(Time.get_ticks_msec() - t0)), 0.1))
	var img := get_viewport().get_texture().get_image()
	img.save_png(shot_path)
	print("SHOT_SAVED ", shot_path)
	get_tree().quit()


# ----------------------------------------------------------------------------------------------
# Gathering nodes, game nodes, weather, sky clock
# ----------------------------------------------------------------------------------------------
func _add_res(spots: Array, item: String, hp: int, shape: Shape3D, yoff: float) -> void:
	for sp in spots:
		var pt: Vector3 = sp
		var body := StaticBody3D.new()
		body.position = Vector3(pt.x, pt.y + yoff, pt.z)
		var cs := CollisionShape3D.new()
		cs.shape = shape
		body.add_child(cs)
		body.set_meta("res_item", item)
		body.set_meta("res_hp", hp)
		add_child(body)


func _build_resources() -> void:
	var tree := CylinderShape3D.new(); tree.radius = 0.6; tree.height = 5.0
	for nm in ["Firs", "Broadleaf", "YoungFirs"]:
		if dict_spots.has(nm): _add_res(dict_spots[nm], "wood", 4, tree, 2.4)
	var boulder := BoxShape3D.new(); boulder.size = Vector3(2.0, 1.8, 2.0)
	if dict_spots.has("Boulders"): _add_res(dict_spots["Boulders"], "stone", 4, boulder, 0.8)
	var moss := BoxShape3D.new(); moss.size = Vector3(1.1, 0.9, 1.1)
	if dict_spots.has("MossyRocks"): _add_res(dict_spots["MossyRocks"], "stone", 2, moss, 0.45)
	var dead := BoxShape3D.new(); dead.size = Vector3(2.2, 1.0, 1.2)
	if dict_spots.has("DeadTrunks"): _add_res(dict_spots["DeadTrunks"], "wood", 3, dead, 0.5)
	var bush := SphereShape3D.new(); bush.radius = 1.0
	for nm in ["Shrubs_shrub_01", "Shrubs_shrub_02"]:
		if dict_spots.has(nm): _add_res(dict_spots[nm], "fiber", 2, bush, 0.5)
	for nm in ["Shrubs_shrub_03", "Shrubs_shrub_04"]:
		if dict_spots.has(nm): _add_res(dict_spots[nm], "berry", 2, bush, 0.5)


func on_depleted(col: Object) -> void:
	if col is Node3D:
		(col as Node3D).scale = Vector3(0.45, 0.12, 0.45)


func drink_at(pos: Vector3) -> bool:
	return Vector2(pos.x, pos.z).distance_to(LAKE_CENTER) < 25.0 and pos.y < 0.35


func _build_game_nodes() -> void:
	var b := BuildSystem.new()
	b.name = "BuildSystem"
	add_child(b)
	G.build = b
	var ui := GameUI.new()
	ui.name = "HUD"
	add_child(ui)
	G.hud = ui
	G.inventory = {"wood": 4, "stone": 2, "berry": 3, "water_bottle": 1}
	G.inventory_changed.emit()
	G.stats_changed.emit()
	apply_sky(G.time_hours, G.day, G.weather)


func _build_weather_fx() -> void:
	rain = CPUParticles3D.new()
	rain.name = "Rain"
	var drop := BoxMesh.new()
	drop.size = Vector3(0.018, 0.5, 0.018)
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(0.72, 0.82, 0.95, 0.55)
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	drop.material = m
	rain.mesh = drop
	rain.amount = 5000
	rain.lifetime = 1.0
	rain.preprocess = 1.0
	rain.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	rain.emission_box_extents = Vector3(24.0, 0.5, 24.0)
	rain.direction = Vector3(0.12, -1.0, 0.05)
	rain.spread = 2.0
	rain.initial_velocity_min = 20.0
	rain.initial_velocity_max = 28.0
	rain.gravity = Vector3(0.0, -8.0, 0.0)
	rain.emitting = false
	rain.visible = false
	rain.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(rain)


func apply_sky(hours: float, day_index: int, weather: String) -> void:
	if env == null or sun == null: return
	var ang := (hours - 6.0) / 12.0 * PI
	var se := sin(ang)
	var dl := smoothstep(-0.08, 0.28, se)
	var wf := 1.0
	var sky_wf := 1.0
	var fog_extra := 0.0
	match weather:
		"Cloudy": wf = 0.78; sky_wf = 0.78; fog_extra = 0.0004
		"Fog": wf = 0.6; sky_wf = 0.62; fog_extra = 0.004
		"Rain": wf = 0.45; sky_wf = 0.5; fog_extra = 0.0018
		"Storm": wf = 0.32; sky_wf = 0.32; fog_extra = 0.003
	# sun path: rises in the east (+X), sets in the west (-X)
	var elev := maxf(se, 0.0) * 62.0
	var az := 90.0 + (hours - 6.0) * 15.0
	sun.rotation_degrees = Vector3(-elev, az, 0.0)
	sun.light_energy = 1.25 * dl * wf
	sun.light_color = Color(1.0, 0.62, 0.38).lerp(Color(1.0, 0.955, 0.88), smoothstep(0.0, 0.35, se))
	moon.rotation_degrees = Vector3(-42.0, az + 180.0, 0.0)
	moon.light_energy = 0.5 * (1.0 - dl)
	env.ambient_light_energy = 0.26 + 0.56 * dl * (0.6 + 0.4 * wf)
	env.background_energy_multiplier = (0.085 + 0.915 * dl) * sky_wf
	env.fog_density = 0.0007 + fog_extra
	env.fog_light_color = Color(0.035, 0.05, 0.09).lerp(Color(0.62, 0.72, 0.86), dl) * (0.7 + 0.3 * wf)
	if rain != null:
		var wet: bool = weather == "Rain" or weather == "Storm"
		rain.visible = wet
		rain.emitting = wet
		rain.amount = 7000 if weather == "Storm" else 5000


func _process(delta: float) -> void:
	if player == null: return
	if rain != null and rain.visible:
		rain.position = player.position + Vector3(0, 16.0, 0)
	_sky_tick -= delta
	if _sky_tick <= 0.0:
		_sky_tick = 0.2
		apply_sky(G.time_hours, G.day, G.weather)
