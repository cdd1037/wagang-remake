extends Node

var host := ScriptHost.new()

func instruction(file: String, scene: int, section: int, opcode: int, args: Array) -> Dictionary:
	var data: Dictionary = Assets.json("scripts/" + file + ".json")
	var body: Array = data.scenes[scene].sections[section].body
	var hits := body.filter(func(ins): return ins.op == opcode and ins.args.map(func(v): return int(v)) == args)
	assert(hits.size() == 1, "expected unique script instruction: " + file)
	print("script %s scene=%d section=%d op=%02x args=%s" % [file, scene, section, opcode, args])
	return hits[0]

func slot(address: int) -> Array:
	return [Mem.r8(address), Mem.r8(address + 1), Mem.r8(address + 2)]

func equipped_departing_member() -> Person:
	Game.new_game_state()
	var p := Game.person(1)
	p.member_byte = 0
	p.weapon = 23
	p.weapon_lvl = 3
	p.weapon_exp = 47
	p.armor = 38
	p.armor_lvl = 2
	p.armor_exp = 29
	p.accessory = 63
	Mem.w8(p.base + 0x35, 255)
	Mem.w8(p.base + 0x36, 255)
	return p

func _ready() -> void:
	var leave := instruction("R_06", 0, 0, 0x3b, [1, 255, 0])
	var remove := instruction("R_13", 1, 18, 0x6f, [63])
	var stack := instruction("R_03", 3, 12, 0x6f, [98])
	var p := equipped_departing_member()
	host.op_join(leave)
	print("leave bags: %s %s %s; equipment bytes: %s %s %s" % [slot(Game.BAG), slot(Game.BAG + 3), slot(Game.BAG + 6), slot(p.base + 0x2e), slot(p.base + 0x31), slot(p.base + 0x34)])
	assert(p.member_byte == 255 and slot(Game.BAG) == [23, 3, 0] and slot(Game.BAG + 3) == [38, 2, 0] and slot(Game.BAG + 6) == [63, 255, 255])
	assert(slot(p.base + 0x2e) == [255, 3, 47] and slot(p.base + 0x31) == [255, 2, 29])

	p = equipped_departing_member()
	for index in range(Game.BAG_SLOTS):
		Mem.w8(Game.BAG + index * 3, 0)
	host.op_join(leave)
	print("full leave returned synchronously: member=%d warehouse=%d inventory first=%s equip=%s/%s/%s" % [p.member_byte, Game.bag_entries().size(), slot(Game.BAG), p.weapon, p.armor, p.accessory])
	assert(p.member_byte == 255 and Game.bag_entries().size() == 200)
	assert(not Game.bag_entries().any(func(entry): return entry.id in [23, 38, 63]))
	assert(p.weapon == -1 and p.armor == -1 and p.accessory == -1)

	Game.new_game_state()
	for person in Game.persons:
		person.accessory = -1
	var outsider := Game.person(0)
	var member := Game.person(1)
	outsider.member_byte = 255
	member.member_byte = 0
	outsider.accessory = 63
	member.accessory = 63
	Mem.w8(Game.BAG, 63)
	Mem.w8(Game.BAG + 1, 17)
	Mem.w8(Game.BAG + 2, 29)
	assert(host.op_lose_item(remove) and slot(Game.BAG) == [255, 255, 255])
	assert(outsider.accessory == 63 and member.accessory == 63)
	assert(host.op_lose_item(remove) and outsider.accessory == -1 and member.accessory == 63)
	print("lose item 63: bag bytes=%s; outsider=%d member=%d" % [slot(Game.BAG), outsider.accessory, member.accessory])
	member.accessory = -1
	outsider.accessory = 63
	assert(host.op_lose_item(remove) and outsider.accessory == -1)
	print("lose item 63 with outsider as sole holder returned true")
	var invalid := host.op_lose_item({"args": [255]})
	assert(invalid)
	print("lose invalid sentinel 255 returned %s" % invalid)
	var counter := Game.STACKS + 98 - Game.STACK_FIRST
	Mem.w8(counter, 1)
	assert(host.op_lose_item(stack) and Mem.r8(counter) == 0)
	assert(not host.op_lose_item(stack))
	print("lose stack 98: returned true at count=1, false at count=0")
	host.free()
	print("inventory_probe: PASS")
	get_tree().quit()

