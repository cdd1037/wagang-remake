# 对话框审计

原版 `game/wagan.wa` 与提取用 [resources.json](../../original-ui/resources.json) 的 SHA-256 一致（`d1c1a69c3feec6b32a753fce81701abfc33672a503e896e20dc2b861f46f3520`）。重制检出 `bb4237d1ecf651dbda1041c66223d6fd45e7ddae`。VA 按原版固定映射基址 `0x400000` 表示。原版整游戏启动未到达目标对话框。下列原版运行证据来自 Windows 实际加载同一 EXE 的原始模板和原生控件，应用消息处理另以反汇编核对。重制实测用 Windows Godot 4.7.2 stable mono。

## 确定问题：Windows 下原版 GBK 字符串读写失败

- [mem.gd:192](../../../wagang-godot/game/src/core/mem.gd#L192) 写入用 `to_multibyte_char_buffer("GBK")`。失败时直接补一个 NUL，写出空串。[mem.gd:202](../../../wagang-godot/game/src/core/mem.gd#L202) 读取用 `get_string_from_multibyte_char("GBK")`，失败时返回空串。依赖此入口的装备词条、地形/部队属性表头以及章节/地点文字可以为空。商品名等从已转换 JSON 取值的文本仍可显示。
- 独立[双向探针](encoding_probe.gd)确认，`GBK`、`CP936` 和 `936` 都报 `Unknown encoding`。同一 Windows 运行时用 `GB2312` 解码 `CE DE 81 40 20` 得到 `无丂 `，再编码 `无丂` 得到 `cede814000`。其中 `81 40` 是 GBK 扩展，能检出把解码收窄为严格 GB2312 的错误。[实测输出](encoding_probe.log)
- `t_menus` 失败包含原版 `0x558100` 对应的地形及兵种表头为空，以及两项存档后标题/地点栏还原检查失败。隔离的源码副本只将 `mem.gd` 中两处编码参数改为 `GB2312` 后，三项均通过，商店与存档检查也通过，三套日志均不再报编码错误。该改动只用于定位原因。`t_shop` 虽通过但也报编码错误，购买/仓库数据断言不能验证文字。`t_save` 的金币仍恢复到 1234，写入“第二章”的 `w_str` 独立报错，随后金币和标题的联合断言失败。[菜单日志](t_menus.log) · [商店日志](t_shop.log) · [存档日志](t_save.log) · [A/B 菜单](ab_t_menus.log) · [A/B 商店](ab_t_shop.log) · [A/B 存档](ab_t_save.log)
- 建议按 Windows 与 Unix 后端选择经过验证的编码别名，或用同一份明确的 CP936 映射。验证读写双向，并检查工作前已有存档中的原始 GBK 字节仍可解码。在任务本身未改动重制源码。

## 确定问题：环境设定的鼠标与键盘焦点脱节

- 原版 `KANKYOU` 的确认、取消、BGM、花色分别为 ID 1、2、1036、1488。原始模板的 ID 1488 为 `CBS_DROPDOWNLIST`。VA `0x41badd` 分发 `WM_COMMAND` 到 `0x41bd27`，ID 1 从 `0x41bd38` 调用补丁入口 `0x4d978c`，ID 2 直接结束。ID 1488 且通知值 9（`CBN_SELENDOK`）时，`0x41bd93` / `0x41bd9d` 触发重绘。模板探针实测点击 BGM 后焦点成为 1036，展开花色时第一次 Esc 只关闭下拉，第二次 Esc 才发 ID 2。[原始模板运行日志](native_template_probe.log)
- 重制 [dlg_panel.gd:288](../../../wagang-godot/game/src/ui/dlg_panel.gd#L288) 调用点击命中但未同步 `focus`。探针使用相同命中坐标点 BGM，勾选已改变而焦点仍停在“取消”。这会使下一次 Space 或 Enter 操作旧焦点。[dlg_panel.gd:381](../../../wagang-godot/game/src/ui/dlg_panel.gd#L381) 在设置窗取得键盘事件前全局执行取消，花色已下拉时会关闭整窗。[dlg_panel.gd:428](../../../wagang-godot/game/src/ui/dlg_panel.gd#L428) 的 Space 分支也不处理 combo，而 [settings_window.gd:180](../../../wagang-godot/game/src/ui/settings_window.gd#L180) 只处理上下键直接改选。有需要时对照 F4 / Alt+Down 的原生路径。重制探针复现了 Space 未展开以及 Esc 关闭整窗。[重制输入日志](settings_runtime.log)
- ID 1038 窗口自动最大化在模板里是可用的自动复选框（`0x50010003`）。原版开战时读取选项位 `0x4000`。重制桌面战场已接入此选项，设置窗支持鼠标勾选和 Tab、空格操作，触屏外壳仍将它置灰。[设置窗口](../../../wagang-godot/game/src/ui/settings_window.gd) · [开战时的窗口处理](../../original-ui/battle-window.md#开战最大化和调整窗口大小)
- 验收时先 Shift+Tab / Tab 将焦点移走，再点击 BGM 后按 Space 并观察只切换 BGM。展开花色后依次按 Esc 两次，并分别检查下拉与窗口的关闭时机、预览和 Niuniu 持久状态。通用焦点改动还需回归原版 186 / ID 1026 的部队列表和 325 的道具列表。

## 商店、装备和存读档

| 区域 | 原版可定位证据 | 重制入口与结论 |
|---|---|---|
| 买进、卖出 | 327 / 329，原版入口 `0x46aa02` / `0x46b7ce`；列表 1457 / 1003，页签分别 1389 / 1390。卖出模板的仓库现存量为 2000。两入口分别可见 `WM_INITDIALOG` 分支，`0x46b7ed` 调用 `0x4db000` 计仓容。 | [shop_window.gd:183](../../../wagang-godot/game/src/ui/shop_window.gd#L183) 共享自绘页签与仓库计数，[shop_window.gd:332](../../../wagang-godot/game/src/ui/shop_window.gd#L332) 扣金币和替换装备。既有 `t_shop` 覆盖交易数据，原版满仓时条目 200 的显示与交易取消顺序仍需实机对拍。 |
| 装备 | 328，`0x46c43a`；`0x46c452` 压入 0x5B1（1457），`0x46c45d` 调用 `GetDlgItem`。仓容 ID 2000，人物下拉 1098，前后按钮 1027/1028。 | [equip_window.gd:175](../../../wagang-godot/game/src/ui/equip_window.gd#L175) 穿戴前先腾出来源仓格，[equip_window.gd:208](../../../wagang-godot/game/src/ui/equip_window.gd#L208) 主动卸下则先拦截满仓。没有发现仅靠此路径即可断定的库存错误。用 199/200、200/200 两种容量，验证直接换装与先卸后装的不同结果，连同双方等级和经验逐字节核对。 |
| 存读档 | 读 337、写 338 都是 `237×139` DLU，用 1487 原生列表、ID 2 取消按钮与选择提示。选择函数 `0x46efdc` 的 `0x46f00b` / `0x46f021` 分别将 338 / 337 传给 `0x46d098`，写入入口 `0x41a4b0` 调用选择函数时传入 1。业务确认 VA `0x41b16a` / `0x41ad06`。 | [main.gd:354](../../../wagang-godot/game/src/main.gd#L354)、[main.gd:371](../../../wagang-godot/game/src/main.gd#L371) 使用 `ChoiceMenu` 通用单列选择器，再显示写入/读取确认。布局、焦点和可见取消按钮属于控件迁移差异。原版空行点击、滚动、键盘选中和确认的细节需跑整游戏。资源 339 的按钮仅有 “OK”，不能据此把它等同于存读档业务上的“是/否”。 |

## 复查

从工作区根目录运行 `python analysis/review/dialogs/native_template_probe.py`。编码探针用 `godot --headless --path wagang-godot/game --script <encoding_probe.gd 的绝对路径>`。设置探针将绝对脚本路径设为 `TEST`，以 `godot --headless --path wagang-godot/game res://src/debug/test_runner.tscn` 执行。内置检查的 `TEST` 分别为 `res://src/debug/t_menus.gd`、`res://src/debug/t_shop.gd`、`res://src/debug/t_save.gd`。

