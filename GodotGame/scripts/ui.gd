class_name GameUI
extends CanvasLayer
## All game UI, built in code: stat bars, clock, weather, prompts, toasts, crosshair,
## inventory + crafting, build menu, help and pause menu.

var _root: Control
var _bars: Dictionary = {}
var _clock: Label
var _weather: Label
var _prompt: Label
var _toast: Label
var _toast_t := 0.0
var _modal: Control = null
var _modal_kind := ""
var _inv_list: VBoxContainer
var _recipe_list: VBoxContainer
var _inv_count: Label
var _build_list: VBoxContainer


func _ready() -> void:
	layer = 10
	_build_hud()
	_build_modal_layer()
	if G != null:
		if not G.inventory_changed.is_connected(refresh): G.inventory_changed.connect(refresh)
		if not G.stats_changed.is_connected(_on_stats): G.stats_changed.connect(_on_stats)
		if not G.toast.is_connected(toast): G.toast.connect(toast)
	refresh()


func _panel_box(bg: Color = Color(0.05, 0.06, 0.08, 0.9), border: Color = Color(1, 1, 1, 0.12), pad: int = 16) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = bg
	sb.border_color = border
	sb.set_border_width_all(1)
	sb.set_corner_radius_all(8)
	sb.set_content_margin_all(pad)
	return sb


func _label(text: String, size: int = 16, color: Color = Color(0.95, 0.95, 0.92)) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	return l


func _button(text: String, on_press: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_size_override("font_size", 15)
	b.pressed.connect(on_press)
	return b


func _build_hud() -> void:
	_root = Control.new()
	_root.name = "Hud"
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)

	# stat bars, top left
	var bars_box := VBoxContainer.new()
	bars_box.position = Vector2(18, 14)
	bars_box.add_theme_constant_override("separation", 4)
	bars_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(bars_box)
	var colors := {"health": Color(0.85, 0.22, 0.2), "hunger": Color(0.9, 0.55, 0.18), "thirst": Color(0.25, 0.55, 0.9), "stamina": Color(0.9, 0.82, 0.25)}
	for st in GameData.STAT_NAMES:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		var name_l := _label(st.capitalize(), 14, Color(0.95, 0.95, 0.92, 0.9))
		name_l.custom_minimum_size = Vector2(70, 0)
		row.add_child(name_l)
		var bar := ProgressBar.new()
		bar.custom_minimum_size = Vector2(170, 14)
		bar.min_value = 0.0
		bar.max_value = 100.0
		bar.value = 100.0
		bar.show_percentage = false
		var fill := StyleBoxFlat.new()
		fill.bg_color = colors[st]
		fill.set_corner_radius_all(3)
		bar.add_theme_stylebox_override("fill", fill)
		var back := StyleBoxFlat.new()
		back.bg_color = Color(0, 0, 0, 0.55)
		back.set_corner_radius_all(3)
		bar.add_theme_stylebox_override("background", back)
		row.add_child(bar)
		bars_box.add_child(row)
		_bars[st] = bar

	# clock and weather, top right
	var info := VBoxContainer.new()
	info.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	info.position = Vector2(-220, 14)
	info.custom_minimum_size = Vector2(200, 0)
	info.alignment = BoxContainer.ALIGNMENT_END
	info.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(info)
	_clock = _label("Day 1  09:00", 20)
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	info.add_child(_clock)
	_weather = _label("Clear", 15, Color(0.8, 0.86, 0.95))
	_weather.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	info.add_child(_weather)

	# crosshair
	var dot := ColorRect.new()
	dot.color = Color(1, 1, 1, 0.8)
	dot.custom_minimum_size = Vector2(4, 4)
	dot.size = Vector2(4, 4)
	dot.set_anchors_preset(Control.PRESET_CENTER)
	dot.position = Vector2(-2, -2)
	dot.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(dot)

	# prompt, bottom center
	_prompt = _label("", 19)
	_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_prompt.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	_prompt.position = Vector2(-400, -70)
	_prompt.custom_minimum_size = Vector2(800, 0)
	_prompt.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.8))
	_prompt.add_theme_constant_override("shadow_offset_x", 2)
	_prompt.add_theme_constant_override("shadow_offset_y", 2)
	_prompt.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_prompt)

	# toast, top center
	_toast = _label("", 22, Color(1, 0.95, 0.75))
	_toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_toast.set_anchors_preset(Control.PRESET_CENTER_TOP)
	_toast.position = Vector2(-400, 22)
	_toast.custom_minimum_size = Vector2(800, 0)
	_toast.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.85))
	_toast.add_theme_constant_override("shadow_offset_x", 2)
	_toast.add_theme_constant_override("shadow_offset_y", 2)
	_toast.modulate.a = 0.0
	_toast.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_toast)

	# key hint, bottom left
	var hint := _label("Tab inventory   B build   H help", 13, Color(0.92, 0.92, 0.88, 0.75))
	hint.set_anchors_preset(Control.PRESET_BOTTOM_LEFT)
	hint.position = Vector2(18, -30)
	hint.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(hint)


func _build_modal_layer() -> void:
	var layer := CanvasLayer.new()
	layer.layer = 11
	layer.name = "ModalLayer"
	add_child(layer)


func _modal_parent() -> Node:
	return get_node("ModalLayer")


# ---------------------------------------------------------------------------------------------
# HUD updates
# ---------------------------------------------------------------------------------------------
func _on_stats() -> void:
	pass


func _process(delta: float) -> void:
	if _toast_t > 0.0:
		_toast_t -= delta
		_toast.modulate.a = clampf(_toast_t / 0.6, 0.0, 1.0)
	if G == null:
		return
	for st in GameData.STAT_NAMES:
		if _bars.has(st):
			(_bars[st] as ProgressBar).value = float(G.stats.get(st, 0.0))
	var hh := int(floor(fposmod(G.time_hours, 24.0)))
	var mm := int(floor(fposmod(G.time_hours, 1.0) * 60.0))
	_clock.text = "Day %d   %02d:%02d" % [G.day, hh, mm]
	_weather.text = "Weather: " + str(G.weather)


func toast(text: String) -> void:
	_toast.text = text
	_toast.modulate.a = 1.0
	_toast_t = 2.8


func set_prompt(text: String) -> void:
	if _prompt.text != text:
		_prompt.text = text


# ---------------------------------------------------------------------------------------------
# Modal handling
# ---------------------------------------------------------------------------------------------
func is_modal_open() -> bool:
	return _modal != null


func _apply_lock() -> void:
	var open := _modal != null
	if G != null and G.player != null:
		G.player.input_locked = open
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if open else Input.MOUSE_MODE_CAPTURED


func _close_modal() -> void:
	if _modal != null:
		_modal.queue_free()
		_modal = null
	_modal_kind = ""
	_apply_lock()


func _open_modal(kind: String, panel: Control) -> void:
	if _modal != null:
		_modal.queue_free()
		_modal = null
	_modal = panel
	_modal_kind = kind
	_modal_parent().add_child(panel)
	_apply_lock()


func _dim_panel(title: String, width: float = 760.0, height: float = 560.0) -> Array:
	# Returns [dim, panel, body VBox]: a full-screen dim layer plus a centered panel with a title and a body VBox.
	var holder := Control.new()
	holder.set_anchors_preset(Control.PRESET_FULL_RECT)
	holder.mouse_filter = Control.MOUSE_FILTER_STOP
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_STOP
	holder.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_IGNORE
	holder.add_child(center)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", _panel_box())
	panel.custom_minimum_size = Vector2(width, height)
	panel.mouse_filter = Control.MOUSE_FILTER_STOP
	center.add_child(panel)
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", 10)
	panel.add_child(body)
	var title_l := _label(title, 24, Color(1, 0.95, 0.8))
	body.add_child(title_l)
	var sep := HSeparator.new()
	body.add_child(sep)
	return [holder, body]


func _close_hint(body: VBoxContainer, text: String) -> void:
	var hint := _label(text, 13, Color(0.8, 0.8, 0.78, 0.8))
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	body.add_child(hint)


# ---------------------------------------------------------------------------------------------
# Inventory and crafting
# ---------------------------------------------------------------------------------------------
func toggle_inventory() -> void:
	if _modal_kind == "inventory":
		_close_modal()
		return
	var res := _dim_panel("Inventory and Crafting", 860.0, 600.0)
	var body: VBoxContainer = res[1]
	var cols := HBoxContainer.new()
	cols.add_theme_constant_override("separation", 24)
	cols.size_flags_vertical = Control.SIZE_EXPAND_FILL
	body.add_child(cols)

	var left := VBoxContainer.new()
	left.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	left.custom_minimum_size = Vector2(380, 0)
	cols.add_child(left)
	left.add_child(_label("Backpack", 18, Color(0.95, 0.9, 0.75)))
	var sc1 := ScrollContainer.new()
	sc1.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sc1.custom_minimum_size = Vector2(380, 420)
	left.add_child(sc1)
	_inv_list = VBoxContainer.new()
	_inv_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_inv_list.add_theme_constant_override("separation", 6)
	sc1.add_child(_inv_list)

	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right.custom_minimum_size = Vector2(380, 0)
	cols.add_child(right)
	right.add_child(_label("Crafting", 18, Color(0.95, 0.9, 0.75)))
	var sc2 := ScrollContainer.new()
	sc2.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sc2.custom_minimum_size = Vector2(380, 420)
	right.add_child(sc2)
	_recipe_list = VBoxContainer.new()
	_recipe_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_recipe_list.add_theme_constant_override("separation", 6)
	sc2.add_child(_recipe_list)

	_close_hint(body, "Tab or Esc to close")
	_open_modal("inventory", res[0])
	refresh()


func refresh() -> void:
	if _inv_list == null or not is_instance_valid(_inv_list):
		return
	for c in _inv_list.get_children():
		c.queue_free()
	for c in _recipe_list.get_children():
		c.queue_free()
	if G == null:
		return
	var any := false
	for id in G.inventory.keys():
		var n: int = int(G.inventory[id])
		if n <= 0:
			continue
		any = true
		var def: Dictionary = GameData.ITEMS.get(id, {"name": str(id), "desc": "", "icon": "?"})
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		var icon := _label(str(def.get("icon", "?")), 16, Color(0.9, 0.85, 0.6))
		icon.custom_minimum_size = Vector2(22, 0)
		row.add_child(icon)
		var name_l := _label(str(def.get("name", id)), 15)
		name_l.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(name_l)
		row.add_child(_label("x%d" % n, 15, Color(0.85, 0.9, 0.75)))
		if def.has("food") or def.has("water") or def.has("heal"):
			row.add_child(_button("Use", func(): if G != null: G.consume(id); refresh()))
		_inv_list.add_child(row)
	if not any:
		_inv_list.add_child(_label("Your backpack is empty. Gather wood, stone, berries and fiber in the valley.", 14, Color(0.8, 0.8, 0.78)))
	for r in GameData.RECIPES:
		_recipe_list.add_child(_recipe_row(r))


func _recipe_row(r: Dictionary) -> Control:
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", _panel_box(Color(1, 1, 1, 0.04), Color(1, 1, 1, 0.08), 8))
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	panel.add_child(row)
	var v := VBoxContainer.new()
	v.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	v.add_theme_constant_override("separation", 2)
	row.add_child(v)
	v.add_child(_label(str(r.name), 15, Color(1, 0.95, 0.82)))
	var need: Dictionary = r.need
	var parts: Array = []
	for k in need.keys():
		parts.append("%s %d/%d" % [str(GameData.ITEMS.get(k, {}).get("name", k)), G.count(k), int(need[k])])
	v.add_child(_label("   ".join(parts), 12, Color(0.85, 0.85, 0.8, 0.9)))
	var can: bool = G.can_afford(need)
	var btn := _button("Craft", func():
		if G != null and G.pay(need):
			G.add_item(str(r.out), int(r.n))
			G.notify("Crafted " + str(r.name))
			refresh())
	btn.disabled = not can
	row.add_child(btn)
	return panel


# ---------------------------------------------------------------------------------------------
# Build menu, help, pause
# ---------------------------------------------------------------------------------------------
func toggle_build() -> void:
	if _modal_kind == "build":
		_close_modal()
		return
	var res := _dim_panel("Build Menu", 560.0, 600.0)
	var body: VBoxContainer = res[1]
	body.add_child(_label("Pick a piece, then aim at the ground and left click to place it. R turns it, right click cancels.", 13, Color(0.82, 0.82, 0.8)))
	var sc := ScrollContainer.new()
	sc.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sc.custom_minimum_size = Vector2(500, 430)
	body.add_child(sc)
	_build_list = VBoxContainer.new()
	_build_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_build_list.add_theme_constant_override("separation", 6)
	sc.add_child(_build_list)
	for item in GameData.BUILD_ITEMS:
		var panel := PanelContainer.new()
		panel.add_theme_stylebox_override("panel", _panel_box(Color(1, 1, 1, 0.04), Color(1, 1, 1, 0.08), 8))
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		panel.add_child(row)
		var v := VBoxContainer.new()
		v.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		v.add_theme_constant_override("separation", 2)
		row.add_child(v)
		v.add_child(_label(str(item.name), 15, Color(1, 0.95, 0.82)))
		var parts: Array = []
		var need: Dictionary = item.need
		for k in need.keys():
			parts.append("%s %d/%d" % [str(GameData.ITEMS.get(k, {}).get("name", k)), G.count(k), int(need[k])])
		v.add_child(_label("   ".join(parts), 12, Color(0.85, 0.85, 0.8, 0.9)))
		var bid := str(item.id)
		var btn := _button("Select", func():
			var bs = G.build if G != null else null
			_close_modal()
			if bs != null: bs.start(bid))
		btn.disabled = not G.can_afford(need)
		row.add_child(btn)
		_build_list.add_child(panel)
	_close_hint(body, "B or Esc to close")
	_open_modal("build", res[0])


func toggle_help() -> void:
	if _modal_kind == "help":
		_close_modal()
		return
	var res := _dim_panel("Help", 720.0, 640.0)
	var body: VBoxContainer = res[1]
	var sc := ScrollContainer.new()
	sc.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sc.custom_minimum_size = Vector2(680, 500)
	body.add_child(sc)
	var text := _label(GameData.HELP_TEXT, 15)
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.custom_minimum_size = Vector2(650, 0)
	sc.add_child(text)
	_close_hint(body, "H or Esc to close")
	_open_modal("help", res[0])


func toggle_pause() -> void:
	if _modal_kind == "pause":
		_close_modal()
		return
	var res := _dim_panel("Paused", 380.0, 340.0)
	var body: VBoxContainer = res[1]
	body.add_theme_constant_override("separation", 10)
	body.add_child(_button("Resume", func(): _close_modal()))
	body.add_child(_button("Save Game (F5)", func():
		if G != null: G.save_game()
		_close_modal()))
	body.add_child(_button("Load Game (F9)", func():
		_close_modal()
		if G != null: G.load_game()))
	body.add_child(_button("Quit to Desktop", func(): get_tree().quit()))
	_open_modal("pause", res[0])


func _unhandled_input(event: InputEvent) -> void:
	if not (event is InputEventKey) or not event.pressed or event.echo:
		return
	match (event as InputEventKey).keycode:
		KEY_TAB:
			toggle_inventory(); get_viewport().set_input_as_handled()
		KEY_B:
			toggle_build(); get_viewport().set_input_as_handled()
		KEY_H:
			toggle_help(); get_viewport().set_input_as_handled()
		KEY_ESCAPE:
			if _modal != null:
				_close_modal()
			else:
				toggle_pause()
			get_viewport().set_input_as_handled()
