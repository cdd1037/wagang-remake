extends SceneTree

func _initialize() -> void:
	call_deferred("_launch")

func _launch() -> void:
	var path := OS.get_cmdline_user_args()[0]
	var probe := load(path) as Script
	if probe == null:
		quit(2)
	else:
		root.add_child(probe.new())
