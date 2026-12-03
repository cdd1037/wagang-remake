extends Node

class ProbeStage extends BattleStage:
	func refresh_units() -> void:
		pass
	func op_scroll_to(_ins: Dictionary) -> void:
		pass
	func op_play_sound(_ins: Dictionary) -> void:
		pass
	func op_play_music(_ins: Dictionary) -> void:
		pass
	func op_delay(_ins: Dictionary) -> void:
		pass
	func op_dialog(_ins: Dictionary) -> void:
		pass
	func op_popup(_ins: Dictionary) -> void:
		pass
	func op_op_6b(_ins: Dictionary) -> void:
		pass
	func op_op_5b(ins: Dictionary) -> void:
		print("marked_area=", ins["args"])
	func op_test_random(ins: Dictionary) -> bool:
		return arg(ins, 0) == 50

var failures := 0

func _ready() -> void:
	call_deferred("_probe")

func _expect(ok: bool, detail: String) -> void:
	if not ok:
		failures += 1
		push_error(detail)

func _unit(stage: BattleStage, slot: int, pid: int, colour: int, cell: Vector2i) -> BUnit:
	var u := BUnit.at(slot)
	u.clear(slot)
	u.pid = pid
	u.state = BUnit.STATE_ON_MAP
	u.colour = colour
	u.pos = cell
	u.hp = 20
	for i in 6:
		u.set_buff(i, 3)
	stage.units.append(u)
	return u

func _buffs(u: BUnit) -> Array:
	var numbers := []
	for i in 6:
		numbers.append(u.buff(i))
	return numbers

func _probe() -> void:
	get_node("/root/Game").new_game_state()
	get_node("/root/Game").instant = true
	get_node("/root/Mem").w8(Addr.SCENE_MODE, 3)
	get_node("/root/Mem").set_flag(91, true)
	var stage := ProbeStage.new()
	stage.field_ready = true
	stage.turn = 6
	stage.phase = BattleStage.PH_ENEMY
	stage.unit_ops = BattleUnitOps.new(stage)
	var vm := EexVM.new()
	vm.host = stage
	stage.vm = vm
	vm.handlers = [stage.unit_ops]
	_expect(vm.load_script("S_44"), "load S_44")
	vm.scene = 1
	var a := _unit(stage, 0, 0, 0, Vector2i(16, 13))
	var b := _unit(stage, 1, 1, 0, Vector2i(17, 13))
	var c := _unit(stage, 2, 2, 0, Vector2i(18, 14))
	var friend := _unit(stage, 15, 20, 1, Vector2i(18, 15))
	var enemy := _unit(stage, 35, 91, 2, Vector2i(18, 16))
	var sec: Dictionary = vm.sections(1)[2]
	_expect(await vm.check_conditions(sec), "S_44 turn-6 enemy phase is eligible")
	_expect(Array(sec["body"][84]["args"]).map(func(v: Variant) -> int: return int(v)) == [2, 65535, 0, 14, 16, 22, 14, 4, 0, 0, 65535, 0, 0], "first reversed authored debuff")
	await vm.run_section(2)
	for u in [a, b, c, friend, enemy]:
		print("slot=", u.slot, " side=", u.colour, " cell=", u.pos, " buffs=", _buffs(u))
	var neutral := [3, 3, 3, 3, 3, 3]
	var reduced := [0, 0, 0, 0, 0, 3]
	_expect(_buffs(a) == neutral and _buffs(b) == neutral and _buffs(enemy) == neutral, "controls unchanged")
	_expect(_buffs(c) == reduced and _buffs(friend) == reduced, "current port applies five reductions")
	_expect(get_node("/root/Mem").flag(11), "authored section ran")
	vm.host = null
	vm.handlers.clear()
	stage.free()
	if failures == 0:
		print("battle_probe: PASS")
	get_tree().quit(failures)

