extends SceneTree
## Run after building with --headless --path src --fixed-fps 60 --script ../tests/Godot/window_layout.gd.
## Add -- --skip-opening to check battle camera resizing.
## Remove --headless to also check native dialogs, minimap sizing, saved placement and automatic map fitting.

func _initialize() -> void:
    ProjectSettings.set_setting("application/config/custom_user_dir_name",
        "wagang-window-test-" + str(OS.get_process_id()))
    DirAccess.make_dir_recursive_absolute(OS.get_user_data_dir())
    run.call_deferred()

func frames(count: int) -> void:
    for i in count:
        await process_frame

func expect(condition: bool, reason: String) -> bool:
    if not condition:
        push_error(reason)
        quit(1)
    return condition

func view_center(view: ScrollContainer, board: Control) -> Vector2:
    var page := Vector2(view.get_h_scroll_bar().page,view.get_v_scroll_bar().page)
    return Vector2(view.scroll_horizontal,view.scroll_vertical) + page.min(board.size)/2

func header_rects(scene: Node) -> Array[Rect2]:
    var stretch := root.get_stretch_transform()
    var controls: Array[Control] = [scene.get_node("MenuBar"),scene.get_node("Top"),
        scene.get_node("%Menus").get_child(0),scene.get_node("%Tools").get_child(0)]
    var rects: Array[Rect2] = []
    for control in controls:
        rects.append(stretch * control.get_global_rect())
    return rects

func select_scale(settings: Button, previous: int, percent: int, previous_speed := 1, speed := 1) -> bool:
    if not expect(settings != null and not settings.disabled, "Expected an enabled environment settings button"):
        return false
    settings.pressed.emit()
    await frames(3)
    var scale_option: OptionButton
    var skin_option: OptionButton
    var speed_option: OptionButton
    for option in root.find_children("*","OptionButton",true,false):
        if option.accessibility_name == "缩放倍率" and option.is_visible_in_tree():
            scale_option = option
        if option.accessibility_name == "对话框花色" and option.is_visible_in_tree():
            skin_option = option
        if option.accessibility_name == "游戏速度" and option.is_visible_in_tree():
            speed_option = option
    if not expect(scale_option != null and scale_option.get_selected_id() == previous,
        "Expected the previously selected scale in environment settings"):
        return false
    if not expect(speed_option != null and speed_option.get_selected_id() == previous_speed and
        speed_option.get_item_index(speed) >= 0, "Expected the game speed control with the current speed"):
        return false
    speed_option.select(speed_option.get_item_index(speed))
    var dialog := scale_option.get_window()
    var skin_label: Label
    for label in dialog.find_children("*","Label",true,false):
        if label.text == "对话框花色":
            skin_label = label
            break
    if not expect(skin_label != null and skin_option != null and
        absf(skin_label.get_rect().get_center().y - skin_option.get_rect().get_center().y) <= 0.5 and
        skin_option.position.x == scale_option.position.x and skin_option.size.x == scale_option.size.x,
        "Expected aligned skin label and dropdowns"):
        return false
    var levels: Array[int] = []
    for index in scale_option.item_count:
        levels.append(scale_option.get_item_id(index))
    if not expect(levels == [100,125,150,175,200], "Expected all five scale settings"):
        return false
    scale_option.select(scale_option.get_item_index(percent))
    var confirm := find_button(dialog,"确定")
    if not expect(confirm != null, "Expected the environment settings confirmation"):
        return false
    confirm.pressed.emit()
    await frames(5)
    return true

func toolbar_button(scene: Node, caption: String) -> Button:
    for button in scene.get_node("%Tools").get_children():
        if button is Button and button.tooltip_text == caption:
            return button
    return null

func window_frame(window: Window) -> Rect2i:
    return Rect2i(window.get_position_with_decorations(), window.get_size_with_decorations())

func check_owned_window(window: Window, centered: bool, within_work_area := true) -> bool:
    var frame := window_frame(window)
    var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
    var scale := root.get_stretch_transform().get_scale()
    var preferred := Vector2(window.content_scale_size) * minf(scale.x, scale.y)
    var size_limit := Vector2(work_area.size - (frame.size - window.size))
    var fit := minf(1, minf(size_limit.x / preferred.x, size_limit.y / preferred.y))
    var expected := (preferred * fit).round()
    var content_size := Vector2(window.content_scale_size) * window.get_stretch_transform().get_scale()
    return expect(content_size.distance_to(expected) <= 2 and
        (not within_work_area or work_area.encloses(frame)) and (not centered or
        frame.get_center().distance_to(root.position + root.size / 2) <= 2),
        "Owned window %s has content %s, expected %s, with frame %s and work area %s" %
        [window.title, content_size, expected, frame, work_area])

func check_scene_switch(scene: Node) -> void:
    var picture: TextureRect = scene.get_node("%TitlePicture")
    var board: Control = scene.get_node("%Board")
    var start := find_button(scene,"新游戏")
    if not expect(picture.visible and picture.texture != null and start != null,
        "Expected the title screen and its new game button"):
        return
    var title_size := root.size
    var title_header := header_rects(scene)
    if not expect(title_header[0].position == Vector2.ZERO and absf(title_header[0].size.x-root.size.x) < 1,
        "The title header should fill the width at the top of the window"):
        return
    if DisplayServer.get_name() != "headless":
        if not expect(root.unresizable and picture.size == Vector2(640,400) and
            absf(root.size.y - root.size.x * root.content_scale_size.y / 640.0) < 1,
            "The native title client should fit the complete cover and header without letterboxing"):
            return
        var menu: Window = start.get_window()
        if not check_owned_window(menu, true):
            return
        var base_scale := root.get_stretch_transform().get_scale()
        if not await select_scale(find_button(menu,"环境设定"),100,150):
            return
        start = find_button(scene,"新游戏")
        var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
        var limit := Vector2(work_area.size - (window_frame(root).size - root.size))
        var canvas := Vector2(root.content_scale_size)
        var expected := (canvas * (base_scale * 1.5).min(limit / canvas)).round()
        if not expect(start != null and Vector2(root.size).distance_to(expected) <= 2 and
            picture.size == Vector2(640,400), "Expected title art and header to scale together"):
            return
        if not check_owned_window(start.get_window(), true):
            return
        title_size = root.size
        title_header = header_rects(scene)

    start.pressed.emit()
    await frames(3)
    if not expect(not picture.visible and board.visible and not scene.get_node("%MapTitle").visible,
        "Expected the story view after starting a new game"):
        return
    if not expect(root.size == title_size and header_rects(scene) == title_header,
        "The story should keep the title window size and header geometry"):
        return
    if DisplayServer.get_name() != "headless" and not expect(board.size == picture.size,
        "The story should use the same 640×400 drawing area as the cover"):
        return
    print("Passed shared title and story window scaling and header geometry.")
    scene.queue_free()
    await frames(3)
    quit()

func find_button(parent: Node, caption: String) -> Button:
    for button in parent.find_children("*","Button",true,false):
        if button.text == caption and button.is_visible_in_tree():
            return button
    return null

func run() -> void:
    var direct_battle := "--skip-opening" in OS.get_cmdline_user_args()
    var native := DisplayServer.get_name() != "headless"
    if native and direct_battle:
        var old_settings := ConfigFile.new()
        old_settings.set_value("window", "maximized", true)
        if not expect(old_settings.save("user://window.cfg") == OK, "Expected to write the old window settings fixture"):
            return
    if native and not expect(not root.transparent and not root.transparent_bg and not root.borderless and
        not root.unfocusable, "The native root must start opaque with a title bar and allow focus"):
        return
    if not native:
        root.size = Vector2i(960,720) if direct_battle else Vector2i(1440,1080)
    var scene := (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(scene)
    if not expect(scene.get_node("%Menus").get_children().map(func(menu): return menu.text) == ["文件","功能","情报"],
        "Expected only the File, Function and Information menus"):
        return
    if not direct_battle:
        await frames(5)
        if OS.get_name() == "Windows":
            var board: Control = scene.get_node("%Board")
            var playing := board.get_children().any(func(node):
                return node is AudioStreamPlayer and node.stream is AudioStreamGenerator and node.playing)
            if not expect(board.is_visible_in_tree() and playing and not scene.get_node("%TitlePicture").visible and
                find_button(scene,"新游戏") == null, "Expected Pre.wmv to play before the title menu"):
                return
            if native:
                board.warp_mouse(board.size / 2)
                await frames(3)
                for down in [true,false]:
                    var click := InputEventMouseButton.new()
                    click.button_index = MOUSE_BUTTON_LEFT
                    click.pressed = down
                    click.position = board.get_global_rect().get_center()
                    root.push_input(click,true)
            else:
                for down in [true,false]:
                    var skip := InputEventKey.new()
                    skip.keycode = KEY_ENTER
                    skip.pressed = down
                    root.push_input(skip)
            await frames(5)
        await check_scene_switch(scene)
        return
    var view: ScrollContainer = scene.get_node("%Viewport")
    var board: Control = scene.get_node("%Board")
    var image: TextureRect = scene.get_node("%MapImage")
    for i in 500:
        if image.texture != null and board.visible:
            break
        await process_frame
    if native:
        await check_native_battle(scene)
        return
    root.size = Vector2i(700,540)
    await frames(5)
    if not expect(image.size == Vector2(960,960) and board.scale == Vector2.ONE,
        "Expected the first battle's 20×20 map at 100%"):
        return
    view.scroll_horizontal = 120
    view.scroll_vertical = 170
    await frames(3)
    var center := view_center(view,board)
    var initial_page := view.get_v_scroll_bar().page
    var scale := root.get_stretch_transform().get_scale()

    root.size = Vector2i(820,650)
    await frames(5)
    if not expect(root.get_stretch_transform().get_scale().is_equal_approx(scale) and
        view.get_v_scroll_bar().page > initial_page and view_center(view,board).distance_to(center) <= 2,
        "Resizing should expose more map around the same center at the same scale"):
        return

    var header := header_rects(scene)
    var page := view.get_v_scroll_bar().page
    var settings_button := toolbar_button(scene,"环境设定")
    if not await select_scale(settings_button,100,175,1,3):
        return
    var settings := ConfigFile.new()
    if not expect(settings.load("user://settings.cfg") == OK and settings.get_value("display","overall_scale") == 175,
        "Expected to save the overall scale"):
        return
    if not expect(settings.get_value("display","game_speed") == 3 and
        Engine.time_scale == 3, "Expected the game speed setting to apply and save 3×"):
        return
    if not expect(board.scale == Vector2.ONE and image.scale == Vector2.ONE and
        root.get_stretch_transform().get_scale().is_equal_approx(scale * 1.75) and
        header_rects(scene)[3].size.is_equal_approx(header[3].size * 1.75) and
        view.get_v_scroll_bar().page < page and view_center(view,board).distance_to(center) <= 2,
        "Overall scale should enlarge the map and toolbar together, keeping the camera center"):
        return
    root.size = Vector2i(1200,1400)
    await frames(5)
    if not await select_scale(settings_button,175,100,3,0):
        return
    if not expect(settings.load("user://settings.cfg") == OK and settings.get_value("display","super_speed") and
        settings.get_value("display","game_speed") == 3 and Engine.time_scale == 3,
        "Expected super speed to preserve the underlying game speed"):
        return
    if not expect(image.position == ((view.size-image.size)/2).floor() and
        view.scroll_horizontal == 0 and view.scroll_vertical == 0 and
        not view.get_h_scroll_bar().visible and not view.get_v_scroll_bar().visible,
        "A fully visible map should be centered with no scroll bars or scroll offsets"):
        return

    root.size = Vector2i(700,540)
    await frames(5)
    if not expect(view_center(view,board).distance_to(Vector2(480,480)) <= 2,
        "Shrinking a full-map view should start from the center of the map"):
        return
    print("Passed overall battle scaling, window resizing, camera anchoring and full-map centering.")
    quit()

func check_native_battle(scene: Node) -> void:
    await frames(5)
    if not expect(root.mode == Window.MODE_WINDOWED, "Expected the unversioned settings to be ignored"):
        return
    var minimap_button: Button
    for button in scene.get_node("%Tools").get_children():
        if button is Button and button.tooltip_text == "战场缩小图":
            minimap_button = button
            break
    if not expect(minimap_button != null, "Expected the minimap tool"):
        return
    minimap_button.pressed.emit()
    await frames(4)
    var minimap: Window
    for child in scene.get_children():
        if child is Window and child.title == "战场缩略图":
            minimap = child
            break
    if not expect(minimap != null and minimap.visible and minimap.borderless and not minimap.is_embedded(),
        "Expected the minimap to open in a borderless native window") or \
        not check_owned_window(minimap, false):
        return
    var title_bar := minimap.find_child("TitleBar", true, false) as Control
    if not expect(title_bar != null, "Expected a custom minimap title bar"):
        return
    var titles := title_bar.find_children("*", "Label", true, false)
    var close := title_bar.find_child("CloseButton", true, false) as Button
    if not expect(titles.size() == 1 and titles[0].text == minimap.title and close != null and close.is_visible_in_tree() and
        minimap.content_scale_size == Vector2i(122,146), "Expected the title and close button above the full 120×120 map"):
        return
    var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
    var anchor := root.position + Vector2i(root.size.x, 0)
    anchor.x = mini(anchor.x, work_area.end.x - minimap.size.x)
    var minimap_position := minimap.position
    if not expect(minimap_position.distance_to(anchor) <= 2,
        "The native minimap should open beside the main client area or against the work area right edge"):
        return
    var settings_button := toolbar_button(scene,"环境设定")
    if not await select_scale(settings_button,100,125):
        return
    if not check_owned_window(minimap, false, false):
        return
    if not await select_scale(settings_button,125,100):
        return
    root.size = Vector2i(Vector2(root.size) * 0.8).max(root.min_size)
    await frames(5)
    if not check_owned_window(minimap, false):
        return
    for pressed in [true, false]:
        var click := InputEventMouseButton.new()
        click.button_index = MOUSE_BUTTON_LEFT
        click.pressed = pressed
        click.position = close.get_global_rect().get_center()
        minimap.push_input(click, true)
    if not expect(not minimap.visible, "The custom close button should hide the minimap"):
        return
    minimap_button.pressed.emit()
    await frames(4)
    if not expect(minimap.visible and minimap.position == minimap_position,
        "The minimap should keep its position after resizing the owner, closing and reopening") or not check_owned_window(minimap, false):
        return

    var size := root.size
    var position := window_frame(root).position
    scene.queue_free()
    await frames(3)
    var saved := ConfigFile.new()
    if not expect(saved.load("user://window.cfg") == OK and saved.get_value("window", "version", 0) == 1,
        "Expected normal window placement to be saved in the current format"):
        return
    root.position += Vector2i(30,30)
    root.size += Vector2i(48,48)
    var reopened := (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(reopened)
    await frames(5)
    if not expect(root.size.distance_to(size) <= 1 and window_frame(root).position == position,
        "Expected the saved native window size and frame position to be restored"):
        return
    print("Passed native minimap scaling and window placement restore.")
    reopened.queue_free()
    await frames(3)
    var size_only := ConfigFile.new()
    if not expect(size_only.load("user://window.cfg") == OK, "Expected to read the saved window settings"):
        return
    size_only.erase_section_key("window", "position")
    if not expect(size_only.save("user://window.cfg") == OK, "Expected to save window settings without a position"):
        return
    root.size += Vector2i(48,48)
    reopened = (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(reopened)
    await frames(5)
    if not expect(root.size.distance_to(size) <= 1, "Expected to restore the saved size without a saved position"):
        return
    print("Passed native window size restore without a saved position.")
    reopened.queue_free()
    await frames(3)
    await check_auto_fit_battle()

func check_map_fit(scene: Node) -> bool:
    var view: ScrollContainer = scene.get_node("%Viewport")
    var image: TextureRect = scene.get_node("%MapImage")
    var map_size := image.size * image.scale
    var drawable := view.size
    var horizontal := view.get_h_scroll_bar()
    var vertical := view.get_v_scroll_bar()
    if vertical.visible:
        drawable.x -= vertical.size.x
    if horizontal.visible:
        drawable.y -= horizontal.size.y
    var frame := window_frame(root)
    var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
    var unused := Vector2(work_area.size - frame.size) / root.get_stretch_transform().get_scale()
    var grid := 48 * image.scale
    return expect(root.mode == Window.MODE_WINDOWED and work_area.encloses(frame) and
        drawable.x <= map_size.x + 1 and drawable.y <= map_size.y + 1 and
        (map_size.x <= drawable.x + 1 or horizontal.visible and unused.x < grid.x + vertical.size.x + 1) and
        (map_size.y <= drawable.y + 1 or vertical.visible and unused.y < grid.y + horizontal.size.y + 1),
        "Expected a windowed map fit within the work area, got drawable %s for map %s, frame %s in %s" %
        [drawable, map_size, frame, work_area])

func pick_first_save_slot(scene: Node, tool: String, confirm: String) -> bool:
    for button in scene.get_node("%Tools").get_children():
        if button is Button and button.tooltip_text == tool:
            button.pressed.emit()
            break
    await frames(4)
    var lists := scene.find_children("*", "Tree", true, false)
    if not expect(lists.size() == 1, "Expected the %s slot list" % tool):
        return false
    var slots: Tree = lists[0]
    var slot := slots.get_root().get_first_child()
    if tool == "读取":
        while slot != null and slot.get_text(0) != "手动存档":
            slot = slot.get_next()
        if slot != null:
            slot = slot.get_next()
    if not expect(slot != null and slot.is_selectable(0), "Expected a selectable manual save slot"):
        return false
    slot.select(0)
    slots.item_activated.emit()
    await frames(4)
    for button in scene.find_children("*", "Button", true, false):
        if button.text == confirm and button.is_visible_in_tree():
            button.pressed.emit()
            await frames(5)
            return true
    return expect(false, "Expected the %s confirmation" % tool)

func check_auto_fit_battle() -> void:
    var settings := ConfigFile.new()
    settings.set_value("display", "auto_maximize", true)
    settings.save("user://settings.cfg")
    var placement := ConfigFile.new()
    placement.load("user://window.cfg")
    placement.set_value("window", "maximized", true)
    placement.save("user://window.cfg")
    var scene := (load(ProjectSettings.get_setting("application/run/main_scene")) as PackedScene).instantiate()
    root.add_child(scene)
    await frames(8)
    if not check_map_fit(scene) or not await pick_first_save_slot(scene, "保存", "OK"):
        return

    var base_scale := root.get_stretch_transform().get_scale().x
    if not await select_scale(toolbar_button(scene,"环境设定"),100,200):
        return
    root.mode = Window.MODE_MAXIMIZED
    await frames(5)
    var image: TextureRect = scene.get_node("%MapImage")
    var previous := image.texture
    if not await pick_first_save_slot(scene, "读取", "是") or not check_map_fit(scene):
        return
    var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
    var limit := Vector2(work_area.size - (window_frame(root).size - root.size))
    var expected := minf(2 * base_scale,minf(limit.x / 640,limit.y / 440))
    if not expect(image.texture != previous and image.scale == Vector2.ONE and
        is_equal_approx(root.get_stretch_transform().get_scale().x,expected),
        "Expected to reload the battle at the selected overall scale"):
        return
    print("Passed automatic map fitting on first entry and in-battle save loading.")
    scene.queue_free()
    await frames(3)
    quit()
