extends SceneTree
## Run after building with --headless --path src --fixed-fps 60 --script ../tests/window_layout.gd.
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
    return Vector2(view.scroll_horizontal,view.scroll_vertical)/board.scale + (page/board.scale).min(board.size)/2

func header_rects(scene: Node) -> Array[Rect2]:
    var stretch := root.get_stretch_transform()
    var controls: Array[Control] = [scene.get_node("MenuBar"),scene.get_node("Top"),
        scene.get_node("%Menus").get_child(0),scene.get_node("%Tools").get_child(0)]
    var rects: Array[Rect2] = []
    for control in controls:
        rects.append(stretch * control.get_global_rect())
    return rects

func battle_zoom_menu(scene: Node) -> PopupMenu:
    for menu in scene.get_node("%Menus").get_children():
        if menu is MenuButton and menu.text == "拓展配置":
            var popup: PopupMenu = menu.get_popup()
            for index in popup.item_count:
                if popup.get_item_text(index) == "地图缩放倍率":
                    return popup.get_node_or_null(NodePath(popup.get_item_submenu(index))) as PopupMenu
    return null

func window_frame(window: Window) -> Rect2i:
    return Rect2i(window.get_position_with_decorations(), window.get_size_with_decorations())

func check_owned_window(window: Window, centered: bool) -> bool:
    var frame := window_frame(window)
    var work_area := DisplayServer.screen_get_usable_rect(root.current_screen)
    var scale := root.get_stretch_transform().get_scale()
    var preferred := Vector2(window.content_scale_size) * minf(scale.x, scale.y)
    var size_limit := Vector2(work_area.size - (frame.size - window.size))
    var fit := minf(1, minf(size_limit.x / preferred.x, size_limit.y / preferred.y))
    var expected := (preferred * fit).round()
    var content_size := Vector2(window.content_scale_size) * window.get_stretch_transform().get_scale()
    return expect(content_size.distance_to(expected) <= 2 and
        work_area.encloses(frame) and (not centered or
        frame.get_center().distance_to(root.position + root.size / 2) <= 2),
        "Owned window %s has content %s, expected %s, with frame %s and work area %s" %
        [window.title, content_size, expected, frame, work_area])

func check_scene_switch(scene: Node) -> void:
    var picture: TextureRect = scene.get_node("%TitlePicture")
    var board: Control = scene.get_node("%Board")
    var start: Button
    for button in scene.find_children("*", "Button", true, false):
        if button.text == "新游戏":
            start = button
            break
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
    print("Passed shared title and story window size and header geometry.")
    scene.queue_free()
    await frames(3)
    quit()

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
    if not direct_battle:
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

    var zoom := battle_zoom_menu(scene)
    if not expect(zoom != null,"Expected a battle map zoom menu"):
        return
    var header := header_rects(scene)
    zoom.id_pressed.emit(150)
    await frames(5)
    if not expect(board.scale == Vector2(1.5,1.5) and image.scale == board.scale and
        header_rects(scene) == header and view_center(view,board).distance_to(center) <= 2,
        "Map zoom should scale the tiles and units around the camera without scaling the header"):
        return
    zoom.id_pressed.emit(100)
    await frames(5)

    root.size = Vector2i(1200,1400)
    await frames(5)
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
    print("Passed independent map zoom, window resizing, camera anchoring and full-map centering.")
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
    var view: ScrollContainer = scene.get_node("%Viewport")
    var anchor := Vector2(root.position) + root.get_final_transform() * view.get_global_transform_with_canvas() * \
        Vector2(view.size.x - 8, 30)
    if not expect(Vector2(minimap.position + Vector2i(minimap.size.x, 0)).distance_to(anchor.round()) <= 2,
        "The native minimap should open at the top-right of the battle viewport"):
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
    if not expect(minimap.visible, "Expected the minimap to reopen after closing") or not check_owned_window(minimap, false):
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
    slots.get_root().get_first_child().select(0)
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

    var zoom := battle_zoom_menu(scene)
    if not expect(zoom != null, "Expected a battle map zoom menu"):
        return
    zoom.id_pressed.emit(200)
    root.mode = Window.MODE_MAXIMIZED
    await frames(5)
    var image: TextureRect = scene.get_node("%MapImage")
    var previous := image.texture
    if not await pick_first_save_slot(scene, "读取", "是") or not expect(image.texture != previous and
        image.scale == Vector2(2,2), "Expected to reload the battle at the selected map zoom") or not check_map_fit(scene):
        return
    print("Passed automatic map fitting on first entry and in-battle save loading.")
    scene.queue_free()
    await frames(3)
    quit()
