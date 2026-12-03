extends Node

func run() -> void:
	var main: Node = load("res://src/main.tscn").instantiate()
	add_child(main)
	var deadline := Time.get_ticks_msec() + 12000
	while Game.person(0).weapon != 23 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	var p: Person = Game.person(0)
	print("Live new game: scenario=%d member=%s level=%d weapon=%d armor=%d" % [Game.scenario, Game.is_member(0), p.level, p.weapon, p.armor])
	print("armor_flow: PASS" if Game.scenario == 0 and Game.is_member(0) and p.level == 3 and p.weapon == 23 and p.armor == -1 else "armor_flow: FAILED")
