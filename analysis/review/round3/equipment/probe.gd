extends Node

class TestUI extends GameUI:
	var messages: Array[String] = []
	func message(text: String) -> void:
		messages.append(text)

class TestBattle extends BattleStage:
	var shown_cells: Array[Vector2i] = []
	func wait(_sec: float) -> void:
		if hud.icon_over.has("cell"):
			shown_cells.append(hud.icon_over.cell)
	func refresh_units() -> void:
		pass

func instruction(file: String, scene: int, section: int, opcode: int, offset: int, args: Array) -> Dictionary:
	var data: Dictionary = Assets.json("scripts/" + file + ".json")
	var body: Array = data.scenes[scene].sections[section].body
	var hits := body.filter(func(ins): return ins.op == opcode and ins.args.map(func(v): return int(v)) == args)
	assert(hits.size() == 1, "expected unique script instruction: " + file + " " + str(offset))
	print("script %s scene=%d section=%d off=0x%x op=%02x args=%s" % [file, scene, section, offset, opcode, args])
	return hits[0]

func _ready() -> void:
	var takeoff := instruction("R_44", 0, 0, 0x3e, 0x49e3, [3, 7, 0, 4, 0, 1])
	var equip := instruction("R_44", 0, 0, 0x3e, 0x49b5, [3, 7, 0, 4, 0, 24])
	var treasure := instruction("R_00", 1, 0, 0x3e, 0x2216, [0, 25, 0, 0, 0, 0])
	var deployment_equipment := instruction("S_52", 0, 0, 0x48, 0x1dc6, [3, 7, 0, 4, 0, 1])
	var reward := instruction("S_00", 1, 14, 0x3d, 0x9256, [98, 65535, 1, 1027])
	var level_reward := instruction("S_16", 1, 47, 0x3d, 0x1b6f9, [34, 0, 1, 1027])
	var host := ScriptHost.new()
	Game.new_game_state()
	var p := Game.person(3)
	p.accessory = 75
	p.member_byte = 0
	SpecialFuncs.write_niuniu(78, 0)
	assert(Person.slot_of(Game.item(52)) == 1)
	host.op_set_equipment(takeoff)
	assert(p.accessory == -1)
	print("R_44 code 1: Godot accessory=%d; mapped native code 1 item 52 category=%s; fixture before=75" % [p.accessory, Game.item(52).category])
	var chapter: Array = Assets.json("scripts/R_44.json").scenes[0].sections[0].body
	var join: Dictionary = chapter[chapter.find(equip) - 2]
	assert(join.name == "join" and int(join.args[0]) == 3 and int(join.args[1]) == 0)
	p.member_byte = 255
	host.op_join(join)
	assert(Game.is_member(3))
	assert(p.can_equip(75))
	host.op_set_equipment(equip)
	assert(p.accessory == 75 and SpecialFuncs.read_niuniu()[78] == 0)
	print("R_44 after authored join, code 24: Godot accessory=%d record[78]=0" % p.accessory)

	p = Game.person(0)
	p.member_byte = 0
	p.level = 15
	assert(p.can_equip(23) and int(Game.item(23).unk_18) == 1)
	SpecialFuncs.write_niuniu(26, 0)
	host.op_set_equipment(treasure)
	assert(p.weapon == 23 and p.weapon_lvl == 3 and p.weapon_exp == 0)
	assert(SpecialFuncs.read_niuniu()[26] == 0)
	print("R_00 equip: weapon=%d level=%d xp=%d member=%d record[26]=%d" % [p.weapon, p.weapon_lvl, p.weapon_exp, p.member_byte, SpecialFuncs.read_niuniu()[26]])

	var stage := TestBattle.new()
	stage.deploy.resize(115)
	stage.deployment.op_battle_init({})
	stage.deploy[15] = {"person": 3, "flags": 2}
	stage.deployment.op_battle_equipment(deployment_equipment)
	var d: Dictionary = stage.deploy[15]
	assert([d.weapon, d.wlv, d.armor, d.alv, d.acc] == [7, 0, 4, 0, 1])
	assert(Game.person(3).accessory == 75)
	print("S_52 deployment stored codes [7, 0, 4, 0, 1] and kept existing equipment before start")
	stage.ui = TestUI.new()
	stage.hud = BattleHUD.new()
	Mem.w8(Addr.SCENE_MODE, 3)
	Game.instant = false
	var actor := BUnit.new()
	actor.slot = 0
	actor.pid = 0
	actor.pos = Vector2i(3, 7)
	actor.state = BUnit.STATE_ON_MAP
	actor.hp = 20
	var other := BUnit.new()
	other.slot = 1
	other.pid = 1
	other.pos = Vector2i(4, 7)
	other.state = BUnit.STATE_ON_MAP
	other.hp = 20
	stage.units = [actor, other]
	stage.current_unit = actor
	Mem.w8(0x4927f0, other.slot)
	Mem.w8(0x4927f1, actor.slot)
	var before := Game.stack_count(98)
	await stage.op_get_item(reward)
	assert(Game.stack_count(98) == before + 1)
	assert(stage.shown_cells.size() == 9 and stage.shown_cells.all(func(cell): return cell == actor.pos))
	print("S_00 0x403: %d icon holds at %s; second unit at %s; stack=%d and message=%s" % [stage.shown_cells.size(), actor.pos, other.pos, Game.stack_count(98), stage.ui.messages])
	stage.current_unit = null
	for pid in 26:
		Game.person(pid).member_byte = 255
	p.member_byte = 0
	p.level = 63
	await stage.op_get_item(level_reward)
	assert(Game.bag_entries().any(func(entry): return entry.id == 34 and entry.lvl == 10 and entry.exp == 255))
	assert(SpecialFuncs.read_niuniu()[37] == 1)
	print("S_16 automatic treasure received at party level %d with XP=255 and record[37]=1" % Game.party_avg_level())
	stage.ui.free()
	stage.hud.free()
	stage.free()
	host.free()
	print("equipment_probe: PASS")
	get_tree().quit()



