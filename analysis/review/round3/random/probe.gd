extends Node

func _ready() -> void:
	call_deferred("_probe")

func _probe() -> void:
	var host := ScriptHost.new()
	var vm := EexVM.new()
	vm.host = host
	if not vm.load_script("R_34"):
		push_error("R_34 unavailable")
		get_tree().quit(1)
		return
	var body: Array = vm.sections(1)[50]["body"]
	var dice: Array = body.slice(98, 100)
	if dice[0].name != "int_var_op" or dice[1].name != "special_func":
		push_error("unexpected die-roll instructions")
		get_tree().quit(1)
		return
	var original := [2, 4, 3, 1, 1, 5, 0, 3, 0, 0, 1, 5]
	var results := []
	Rules.rng.seed = 1
	for i in original.size():
		await vm._run(dice, 1, 50, 0)
		var value := Mem.ev(4088)
		if value < 0 or value >= 6:
			push_error("die out of range")
			get_tree().quit(1)
			return
		results.append(value)
	print("R_34 seed=1 EV[4088]: ", results)
	print("native sequence differs: ", results != original)
	vm.host = null
	host.free()
	get_tree().quit(0 if results != original else 1)
