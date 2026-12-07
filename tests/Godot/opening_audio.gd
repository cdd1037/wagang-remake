extends SceneTree
## Run with Godot .NET after building: --headless --path src --fixed-fps 60 --script ../tests/Godot/opening_audio.gd -- --battle-opening
## Uses the bundled S_00 opening with sound enabled in the original settings.

func _initialize() -> void:
    run.call_deferred()

func run() -> void:
    var config := ConfigFile.new()
    config.load("user://original.cfg")
    var directory: String = config.get_value("original", "directory", ProjectSettings.globalize_path("res://../game"))
    var turn := AudioStreamWAV.load_from_file(directory.path_join("Se06.wav"))
    var poison := AudioStreamWAV.load_from_file(directory.path_join("Se_m_29.wav"))
    if turn == null or poison == null:
        quit(1)
        return
    var scene := (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(scene)
    # The dummy display starts at 64x64. Give the battle map a visible area for its effect clips.
    scene.get_node("%Viewport").custom_minimum_size = Vector2(768, 550)
    var board := scene.get_node("%Board")
    var player: AudioStreamPlayer = board.find_children("*", "AudioStreamPlayer", false, false)[0]
    var dialogue: Control = scene.get_node("CommandLayer").get_child(-1)
    var first_line := false
    var left_first_line := false
    var first_turn := false
    var deadline := Time.get_ticks_msec() + 45000
    var previous_stream: AudioStream
    while Time.get_ticks_msec() < deadline:
        await process_frame
        if dialogue.visible:
            if not first_line:
                # The preceding spin uses the same sample. Only count playback started after this line.
                player.stop()
                first_line = true
            elif left_first_line and not first_turn:
                push_error("The second dialogue opened without the scripted turn cue.")
                quit(1)
                return
            if Engine.get_process_frames() % 4 == 0:
                var key := InputEventKey.new()
                key.keycode = KEY_ENTER
                key.pressed = true
                root.push_input(key)
                key.pressed = false
                root.push_input(key)
        elif first_line:
            left_first_line = true
            if not player.playing or not player.stream is AudioStreamWAV:
                continue
            var wave := player.stream as AudioStreamWAV
            if wave == previous_stream:
                continue
            previous_stream = wave
            if wave.data == poison.data:
                print("Passed S_00 scripted turn and poison effect playback.")
                player.stop()
                scene.queue_free()
                await scene.tree_exited
                await process_frame
                quit(0)
                return
            if wave.data == turn.data:
                first_turn = true
    push_error("Opening did not play the expected turn and poison WAVs.")
    quit(1)
