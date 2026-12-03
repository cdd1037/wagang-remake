extends Node

class ProbeUnitOps extends BattleUnitOps:
	func _removal_animation(_unit: BUnit, _silent: bool, _variant: int) -> void:
		# Retain the suspension of the normal removal animation without requiring a viewport.
		await st.get_tree().process_frame

class ProbeStage extends BattleStage:
	var status_saw_on_map := false
	var dialog_saw_speaker := false

	func _ready() -> void:
		pass

	func refresh_units() -> void:
		pass

	func op_unit_status(ins: Dictionary) -> void:
		status_saw_on_map = unit_by_pid(arg(ins, 0)).state == BUnit.STATE_ON_MAP

	func op_dialog(_ins: Dictionary) -> void:
		dialog_saw_speaker = speaks_now(111)

var mem: Node
var game: Node

func _ready() -> void:
	call_deferred("_probe")

func _probe() -> void:
	mem = get_node("/root/Mem")
	game = get_node("/root/Game")
	game.new_game_state()
	game.instant = false
	mem.w8(Addr.SCENE_MODE, 3)
	var stage := ProbeStage.new()
	add_child(stage)
	stage.actions = BattleActions.new(stage)
	stage.unit_ops = ProbeUnitOps.new(stage)
	for slot in 115:
		var u := BUnit.at(slot)
		u.clear(slot)
		stage.units.append(u)
	var unit: BUnit = stage.units[15]
	unit.pid = 111
	unit.state = BUnit.STATE_ON_MAP
	unit.hp = 20
	unit.node = UnitSprite.new()
	mem.set_ev(6, 0)
	var vm := EexVM.new()
	vm.host = stage
	stage.vm = vm
	var relative := OS.get_cmdline_user_args()[1]
	vm.data = JSON.parse_string(FileAccess.get_file_as_string(relative))
	vm.name = "S_11 local"
	var slice: Array = vm.data["sequence"]
	var names := []
	for ins in slice:
		names.append(ins["name"])
		if ins["name"] == "data_transfer":
			assert(int(ins["args"][2]) == 111 and int(ins["args"][3]) == 33)
	assert(names == ["data_transfer", "unit_status", "dialog"])
	await vm._run(slice, 1, 9, 0)
	print("S_11 1.9 #300-302: ", names, "; state after section slice=",unit.state, "; HP=",unit.hp, "; EV[10]=",mem.ev(10))
	print("following status saw unit on map=",stage.status_saw_on_map,"; following dialogue found its speaker=",stage.dialog_saw_speaker)
	var raced := unit.state == 2 and unit.hp == 0 and stage.status_saw_on_map and stage.dialog_saw_speaker
	await get_tree().process_frame
	await get_tree().process_frame
	print("state after animation resumed=",unit.state)
	var completed := unit.state == 3
	unit.node.free()
	stage.vm = null
	vm.host = null
	print("data_transfer_race=",raced and completed)
	mem.w8(Mem.GS + 6, 3)
	mem.w8(Mem.GS + 7, 12)
	var resource_test := {"op": 0x37, "name": "test_resource", "args": [1, 6, 2]}
	vm.host = stage
	var result := await vm._test(resource_test)
	print("test_resource(1,6,2) with GS+6=3 and GS+7=12: Godot=", result, "; PE-derived=1")
	vm.host = null
	get_tree().quit(0 if raced and completed and result == 0 else 1)
