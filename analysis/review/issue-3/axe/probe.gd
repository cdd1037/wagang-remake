extends Node

class ProbeHost extends ScriptHost:
	var popup_texts: Array[String] = []
	func op_popup(ins: Dictionary) -> void:
		popup_texts.append(sarg(ins, 0))
		print("POPUP ", sarg(ins, 0))
	func op_play_music(_ins: Dictionary) -> void:
		pass

var game: Node
var mem: Node
var host := ProbeHost.new()
var vm := EexVM.new()
var failures := 0

func _ready() -> void:
	call_deferred("_probe")

func _expect(ok: bool, invariant: String) -> void:
	if not ok:
		failures += 1
		push_error(invariant)

func _snapshot(label: String) -> Array:
	var p: Person = game.person(1)
	var raw: Array = []
	for i in range(0x2e, 0x34):
		raw.append(mem.r8(p.base + i))
	var bag_axes := 0
	for entry in game.bag_entries():
		if int(entry["id"]) == 25:
			bag_axes += 1
	print(label, " class=", p.cls, " level=", p.level, " party=", game.is_member(1),
		" valid_axe=", p.can_equip(25), " equipment_bytes=", raw,
		" bag_axes=", bag_axes, " EV4017=", mem.ev(4017))
	return [p.cls, p.level, raw[0], raw[3], bag_axes]

func _run_slice(file: String, scene: int, section: int, start: int, stop: int) -> void:
	if vm.name != file:
		_expect(vm.load_script(file), "Could not load " + file)
	var body: Array = vm.sections(scene)[section]["body"]
	await vm._run(body.slice(0, stop), scene, section, start)

func _route(original_join_class: bool, path_section: int, join_start: int, leave_index: int) -> void:
	game.new_game_state()
	game.join_party(0)
	game.person(0).level = 14
	host.popup_texts.clear()
	await _run_slice("R_06", 0, 0, 22, 24)
	_expect(game.person(1).cls == 10, "R_06 changed class to 10")
	if original_join_class:
		# Control: original 0x40c424 reloads the base person record before computing the tier.
		game.reset_person(1)
	await _run_slice("R_11", 1, path_section, join_start, join_start + 4)
	await _run_slice("R_11", 1, path_section, leave_index, leave_index + 2)
	_snapshot("R_11 before reward")
	await _run_slice("R_11", 1, 15, 317, 324)
	var restored_class := original_join_class or "--fixed" in OS.get_cmdline_user_args()
	var expected := [21 if restored_class else 9, 14, 25 if restored_class else 255, 39, 0]
	_expect(_snapshot("R_11 after reward") == expected, "Unexpected reward snapshot")
	_expect(host.popup_texts == ["得到了八卦宣花斧！"], "Reward popup should appear once")
	await _run_slice("R_13", 1, 18, 298, 322)
	_snapshot("R_13 temporary clear")
	_expect(mem.ev(4017) == expected[2], "EV4017 must preserve weapon id")
	await _run_slice("R_13", 1, 30, 315, 327)
	await _run_slice("R_13", 1, 30, 337, 355)
	_expect(_snapshot("R_13 after 拜寿 restore") == expected, "Unexpected restore snapshot")
	await _run_slice("R_13", 1, 75, 1, 30)
	_expect(_snapshot("R_13 after 出战 restore") == expected, "Unexpected sortie snapshot")

func _probe() -> void:
	game = get_tree().root.get_node("Game")
	mem = get_tree().root.get_node("Mem")
	vm.host = host
	for prior_class_reset in [false, true]:
		for route in [[42, 42, 73], [43, 133, 163]]:
			print("ROUTE R_11 section ", route[0], " reset_before_join=", prior_class_reset)
			await _route(prior_class_reset, route[0], route[1], route[2])
	host.free()
	print("Failures=", failures)
	get_tree().quit(1 if failures else 0)


