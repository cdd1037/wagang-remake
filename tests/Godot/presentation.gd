extends SceneTree
## Run after building with --path src --script ../tests/Godot/presentation.gd -- --skip-opening.
var scene: Node
var toolbar := {}

func _initialize() -> void:
    run.call_deferred()

func frames(count: int) -> void:
    for i in count:
        await process_frame

func active_window(parent: Node) -> Window:
    for child in parent.get_children():
        if child is Window and child.visible and child.title != "战场缩略图":
            return child
    return null

func button(parent: Node, caption: String) -> Button:
    for child in parent.find_children("*", "Button", true, false):
        if child.text == caption and child.is_visible_in_tree():
            return child
    return null

func officer_meter_text_aligned(detail: Window) -> bool:
    var meters := 0
    for light: Label in detail.find_children("*", "Label", true, false):
        var clip := light.get_parent() as Control
        if not clip or not clip.clip_contents or not light.has_theme_color_override("font_color"):
            continue
        var dark := clip.get_parent().get_child(clip.get_index() - 1) as Label
        if not dark or dark.text != light.text or dark.size != light.size \
                or dark.get_global_rect() != light.get_global_rect():
            return false
        meters += 1
    return meters > 0

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func click_dialog_close(window: Window) -> bool:
    var close := window.find_child("CloseButton", true, false) as Button
    if not close or not close.is_visible_in_tree():
        fail("Expected a title bar close button for " + window.title)
        return false
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        event.position = close.get_global_rect().get_center()
        window.push_input(event, true)
    return true

func hover_cell(board: Control, cell: Vector2i) -> void:
    board.warp_mouse(Vector2(cell*48) + Vector2(24,24))
    await frames(5)

func click_cell(board: Control, cell: Vector2i) -> void:
    await hover_cell(board,cell)
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        event.position = board.get_global_transform() * (Vector2(cell*48) + Vector2(24,24))
        root.push_input(event,true)
    await frames(3)

# The hit-rate caption has palette index 0x43. Ordinary terrain names use 0x53 (green).
func has_hit_caption(report: Control) -> bool:
    await RenderingServer.frame_post_draw
    var pixels := root.get_texture().get_image()
    var region := Rect2i(root.get_final_transform() * report.get_global_transform() * Rect2(Vector2(104,75),Vector2(32,16)))
    for y in range(region.position.y,region.end.y):
        for x in range(region.position.x,region.end.x):
            var ink := pixels.get_pixel(x,y)
            if ink.r > 0.9 and ink.g > 0.9 and ink.b < 0.5:
                return true
    return false

func check_unit_report() -> String:
    var board: Control = scene.get_node("%Board")
    var view: ScrollContainer = scene.get_node("%Viewport")
    var report: Control = scene.find_child("UnitReport",true,false)
    var hero := Vector2i(6,13)
    var enemy := Vector2i(7,16)
    var destination := Vector2i(7,15)
    root.grab_focus()
    view.scroll_horizontal = int(7*48*board.scale.x-view.size.x/2)
    view.scroll_vertical = int(15*48*board.scale.y-view.size.y/2)
    await frames(5)
    await hover_cell(board,hero)
    var hero_tile := board.get_global_transform() * Rect2(Vector2(hero*48),Vector2(48,48))
    if not report.visible or report.size != Vector2(192,96) or report.get_global_rect().intersects(hero_tile):
        return "Expected the hero's 4×2 report beside the hovered cell"
    await hover_cell(board,enemy)
    if not report.visible or await has_hit_caption(report):
        return "Expected an ordinary enemy report before selecting an action"
    await hover_cell(board,Vector2i(6,14))
    if report.visible:
        return "Expected empty ground to clear the unit report"
    await click_cell(board,hero)
    await click_cell(board,destination)
    for i in 200:
        await process_frame
        if scene.get_node("%Commands").visible: break
    var attack: Button = scene.get_node("%Attack")
    if not attack.is_visible_in_tree() or attack.disabled or report.visible:
        return "Expected the attack command after moving beside the spy"
    attack.pressed.emit()
    await hover_cell(board,enemy)
    var actor_tile := board.get_global_transform() * Rect2(Vector2(destination*48),Vector2(48,48))
    if not report.visible or report.get_global_rect().intersects(actor_tile) or not await has_hit_caption(report):
        return "Expected a hit forecast that leaves the attacker visible"
    await hover_cell(board,destination)
    if not report.visible or await has_hit_caption(report):
        return "Expected the ordinary report on an ineligible attack target"
    var goal: Button = scene.get_node("%Goal")
    await click_cell(board,enemy)
    if not goal.disabled:
        return "Expected the first attack to start playback"
    var dialogue: Control = scene.get_node("CommandLayer").get_child(-1)
    for i in 600:
        await process_frame
        if not goal.disabled:
            return ""
        if dialogue.visible and i % 4 == 0:
            var advance := InputEventKey.new()
            advance.keycode = KEY_ENTER
            advance.pressed = true
            root.push_input(advance)
            advance.pressed = false
            root.push_input(advance)
    return "Expected the first attack to complete and return player input"

func run() -> void:
    scene = (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(scene)
    for child in scene.get_node("%Tools").get_children():
        if child is Button:
            toolbar[child.tooltip_text] = child
    for i in 500:
        await process_frame
        if not toolbar["武将一览"].disabled:
            break
    for pair in [["武将一览", "部队情报一览"], ["持有道具一览", "道具一览"], ["地形情报一览", "地形情报一览"],
            ["环境设定", "环境设定"], ["保存", "保存进度"], ["读取", "读取进度"], ["胜利条件", "胜利条件"]]:
        toolbar[pair[0]].pressed.emit()
        await frames(4)
        var window := active_window(scene)
        if pair[0] == "读取":
            var deadline := Time.get_ticks_msec() + 5000
            while not window and Time.get_ticks_msec() < deadline:
                await process_frame
                window = active_window(scene)
        if not window or window.title != pair[1]:
            fail("Failed to open " + pair[1])
            return
        if pair[0] == "胜利条件":
            var ok := button(window, "OK")
            if not ok or ok.size != Vector2(87, 30):
                fail("Expected the victory dialog's OK button to use the 87×30 template size")
                return
        var lists := window.find_children("*", "Tree", true, false)
        if pair[0] == "保存":
            if lists[0].get_root().get_child_count() != 100:
                fail("Expected 100 save slots")
                return
        if pair[0] == "读取":
            if lists.size() != 1:
                fail("Expected a single load list")
                return
            var list: Tree = lists[0]
            var automatic := list.get_root().get_child(0)
            var manual := list.get_root().get_child(9)
            var browse := button(window, "选择文件…")
            if not automatic or not manual or automatic.get_text(0) != "自动存档" or manual.get_text(0) != "手动存档" \
                    or automatic.is_selectable(0) or manual.is_selectable(0) or not browse \
                    or button(window, "自动存档") or button(window, "手动存档"):
                fail("Expected both save groups in one list with eight automatic slots")
                return
            browse.pressed.emit()
            await frames(4)
            var picker := active_window(window) as FileDialog
            if not picker:
                fail("Expected the file picker to open over the save lists")
                return
            picker.canceled.emit()
            await frames(4)
            if active_window(scene) != window or active_window(window):
                fail("Expected canceling file selection to return to the same load window")
                return
        if pair[0] in ["武将一览", "持有道具一览"]:
            var list: Tree = lists[0]
            var first := list.get_root().get_first_child()
            first.select(0)
            list.item_activated.emit()
            await frames(3)
            var detail := active_window(window)
            if not detail:
                fail("Failed to inspect a row in " + pair[1])
                return
            if detail.title == "武将情报":
                if not officer_meter_text_aligned(detail):
                    fail("Expected the officer meters' two text layers to use the same rectangle")
                    return
                for page in ["装备", "策略", "兵种", "能力"]:
                    button(detail, page).pressed.emit()
                    await frames(2)
            if not click_dialog_close(detail):
                return
            await frames(2)
        if pair[0] == "地形情报一览":
            var list: Tree = lists[0]
            list.column_title_clicked.emit(1, MOUSE_BUTTON_LEFT)
            if list.get_root().get_child_count() != 12:
                fail("Expected the twelve enabled terrain rows")
                return
        if not click_dialog_close(window):
            return
        await frames(4)
    var saved_mouse := root.get_mouse_position()
    var error := await check_unit_report()
    root.warp_mouse(saved_mouse)
    if error != "":
        fail(error)
        return
    scene.queue_free()
    await frames(3)
    print("Passed hover summaries, the first attack and its forecast, battle reports, four officer pages, display settings, save slots and victory conditions.")
    quit()
