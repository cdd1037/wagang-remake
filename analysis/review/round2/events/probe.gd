extends Node

class ProbeStage extends BattleStage:
	func refresh_units() -> void:
		pass

var game: Node
var mem: Node
var failures := 0

func _ready() -> void:
	call_deferred("_probe")

func _expect(ok: bool, detail: String) -> void:
	if not ok:
		failures += 1
		push_error(detail)

func _probe() -> void:
	game = get_node("/root/Game")
	mem = get_node("/root/Mem")
	game.new_game_state()
	game.instant = true
	var stage := ProbeStage.new()
	stage.actions = BattleActions.new(stage)
	var unit := BUnit.at(35)
	unit.clear(35)
	unit.pid = 59
	stage.units.append(unit)
	var vm := EexVM.new()
	vm.host = stage
	_expect(vm.load_script("S_41"), "load authored S_41")
	var ins: Dictionary = vm.sections(1)[0]["body"][2593]
	var retreat_gate: Dictionary = vm.sections(1)[44]["conditions"][1]
	_expect(ins["name"] == "set_attr" and stage.arg(ins, 1) == 7 and stage.arg(ins, 2) == 0 and stage.arg(ins, 3) == 0 and int(ins["args"][0]["var"]) == 100, "S_41 opcode")
	print("S_41 scene=1 section=0 body=2593 ", ins)
	mem.set_ev(100, unit.pid)
	for initial_state in [BUnit.STATE_HIDDEN, BUnit.STATE_ON_MAP]:
		unit.state = initial_state
		unit.hp = 20
		mem.set_ev(10, 0)
		await vm._run([ins], 1, 0, 0)
		var eligible := await vm._test(retreat_gate)
		print("state_before=", initial_state, " state_after=", unit.state, " hp=", unit.hp, " EV[10]=", mem.ev(10), " retreat_gate=", eligible)
		_expect(eligible == (0 if initial_state == BUnit.STATE_HIDDEN else 1), "authored retreat condition mirrors EV[10]")
		_expect(unit.hp == 0, "set current HP to zero")
		if initial_state == BUnit.STATE_HIDDEN:
			_expect(unit.state == 1 and mem.ev(10) == 0, "current port misses EV[10] for hidden unit")
		else:
			_expect(unit.state == 3 and mem.ev(10) == 1, "current port flags and removes on-map unit")
	var level: int = game.person(59).level
	var attr_test := {"op": 0x36, "name": "test_attr", "args": [59, 9, level, 2]}
	var result := await vm._test(attr_test)
	print("synthetic test_attr pid=59 attr=9 == ", level, " => ", result)
	_expect(result == 1, "current port accepts an unsupported level comparison")
	vm.host = null
	stage.free()
	print("failures=", failures)
	get_tree().quit(failures)


