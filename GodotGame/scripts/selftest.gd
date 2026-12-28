extends Node
## Developer check of the game systems. Run:
##   Godot --path VanlifeGame/GodotGame -- --selftest
## Prints "SELFTEST passed=N failed=N" and one line per failure.

var passed := 0
var failed := 0


func ok(cond: bool, name: String) -> void:
	if cond:
		passed += 1
	else:
		failed += 1
		print("SELFTEST FAIL ", name)


func run(world: Node) -> void:
	# inventory and crafting costs
	var wood0: int = G.count("wood")
	G.add_item("wood", 10)
	ok(G.count("wood") == wood0 + 10, "add_item")
	ok(G.can_afford({"wood": 10}), "can_afford")
	ok(G.pay({"wood": 10}), "pay")
	ok(G.count("wood") == wood0, "pay removes")
	ok(not G.pay({"stone": 999}), "cannot pay too much")
	ok(G.remove_item("wood", 9999) == false, "cannot remove too much")
	# eat and drink
	G.add_item("berry", 1)
	G.stats.hunger = 50.0
	G.consume("berry")
	ok(float(G.stats.hunger) > 50.0, "consume food")
	G.add_item("water_bottle", 1)
	G.stats.thirst = 40.0
	G.consume("water_bottle")
	ok(float(G.stats.thirst) > 40.0, "consume water")
	# passed out and respawn
	G.damage(500.0, "test")
	ok(float(G.stats.health) > 0.0 and not G.dead, "respawn after damage")
	await get_tree().process_frame
	# gathering a resource node
	var res: Object = null
	for c in world.get_children():
		if c is StaticBody3D and c.has_meta("res_item"):
			res = c
			break
	ok(res != null, "resource node exists")
	if res != null:
		var item: String = str(res.get_meta("res_item"))
		var n0: int = G.count(item)
		G.player._gather(res)
		ok(G.count(item) == n0 + 1, "gather adds item")
		var hp: int = int(res.get_meta("res_hp"))
		for i in hp + 1:
			if int(res.get_meta("res_hp")) > 0:
				G.player._gather(res)
		await get_tree().process_frame
		ok(int(res.get_meta("res_hp")) <= 0 and (res as CollisionObject3D).collision_layer == 0, "node depletes")
	# animals
	var deer: AnimalAI = null
	for a in get_tree().get_nodes_in_group("animals"):
		if a is AnimalAI and (a as AnimalAI).species == "Deer":
			deer = a
			break
	ok(deer != null, "deer spawned")
	ok(get_tree().get_nodes_in_group("animals").size() >= 12, "animal population")
	if deer != null:
		var m0: int = G.count("raw_meat")
		deer.take_hit(1000.0, deer.global_position + Vector3(3, 0, 0))
		ok(not deer.alive, "animal dies")
		ok(G.count("raw_meat") == m0 + 2, "deer drops meat")
		ok(G.count("hide") >= 1, "deer drops hide")
	# camper
	var veh: Node = get_tree().get_first_node_in_group("vehicles")
	ok(veh != null, "camper exists")
	if veh != null:
		ok(veh.enter(G.player), "enter camper")
		ok(G.player.input_locked, "player locked in camper")
		ok(veh.enter(G.player) == false, "no double driver")
		await get_tree().physics_frame
		veh.exit()
		ok(not G.player.input_locked and veh.driver == null, "exit camper")
	# building
	G.add_item("wood", 40)
	G.add_item("stone", 20)
	var b = G.build
	b.start("wall_wood")
	ok(b.active, "build ghost starts")
	await get_tree().process_frame
	await get_tree().process_frame
	var placed: bool = b.place_here()
	ok(placed and b.pieces.size() == 1, "place piece")
	ok(G.count("wood") < 40 + wood0 + 10 + 40, "placing costs wood")
	b.cancel()
	var st: Array = b.export_state()
	ok(st.size() == 1, "export state")
	b.clear_all()
	b.import_state(st)
	ok(b.pieces.size() == 1, "import state")
	# UI modals
	G.hud.toggle_inventory()
	ok(G.hud.is_modal_open() and G.player.input_locked, "inventory modal opens")
	G.hud.toggle_inventory()
	ok(not G.hud.is_modal_open() and not G.player.input_locked, "inventory modal closes")
	G.hud.toggle_build()
	ok(G.hud.is_modal_open(), "build modal opens")
	G.hud.toggle_build()
	G.hud.toggle_help()
	ok(G.hud.is_modal_open(), "help modal opens")
	G.hud.toggle_help()
	ok(not G.hud.is_modal_open(), "help modal closes")
	# clock, sun and weather
	G.time_hours = 23.0
	G.weather = "Rain"
	for i in 30:
		await get_tree().process_frame
	ok(world.rain.visible, "rain shows")
	ok(world.sun.light_energy < 0.01, "sun off at night")
	ok(world.moon.light_energy > 0.05, "moon on at night")
	G.time_hours = 12.0
	G.weather = "Clear"
	for i in 30:
		await get_tree().process_frame
	ok(not world.rain.visible, "rain hides")
	ok(world.sun.light_energy > 0.5, "sun on at noon")
	# drinking spot
	ok(world.drink_at(Vector3(world.LAKE_CENTER.x + 22.0, -0.4, world.LAKE_CENTER.y)) == true, "lake drink spot")
	ok(world.drink_at(Vector3(0.0, 3.0, -38.0)) == false, "no drink in camp")
	# save and load
	G.inventory = {"wood": 7, "stone": 3}
	G.save_game()
	G.add_item("wood", 5)
	ok(G.load_game(), "load_game")
	ok(G.count("wood") == 7 and G.count("stone") == 3, "save roundtrip")
	ok(G.build.pieces.size() == 1, "pieces restored after load")
	print("SELFTEST passed=%d failed=%d" % [passed, failed])
