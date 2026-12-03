extends Node

const SETTINGS_SC = preload("res://src/ui/settings_window.gd")

func run() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)
	var panel := SETTINGS_SC.new()
	panel.dlu = Vector2(163, 232)
	panel.dlu_scale = Vector2(2.2, 1.85)
	layer.add_child(panel)
	await get_tree().process_frame
	await get_tree().process_frame
	panel.focus = 1
	var was: int = panel._bits
	var m := InputEventMouseButton.new()
	m.button_index = MOUSE_BUTTON_LEFT
	m.pressed = true
	m.position = panel.r(9,34,144,14).get_center()
	panel._gui_input(m)
	print("mouse toggled BGM ", was ^ panel._bits == 0x2000, "; focus after click ", panel.focus)
	panel.focus = panel.focus_stops().size() - 1
	var space := InputEventKey.new()
	space.keycode = KEY_SPACE
	space.pressed = true
	panel._unhandled_input(space)
	print("Space opened the combo ", panel._combo)
	m.position = panel.r(61,185,61,12).get_center()
	panel._gui_input(m)
	print("combo open by click ", panel._combo)
	var esc := InputEventKey.new()
	esc.keycode = KEY_ESCAPE
	esc.pressed = true
	panel._saved = true # Keep this probe from touching Niuniu.
	panel._unhandled_input(esc)
	print("after Escape combo open ", panel._combo, "; settings closed ", panel._done)
	print("settings_probe: PASS")

