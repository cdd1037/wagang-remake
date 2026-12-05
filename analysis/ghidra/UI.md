# 原版 UI 对照索引

在 [Wagang.gpr](project/Wagang.gpr) 打开 `wagan.wa`，按 **G** 输入下表中的地址或符号。找某个控件时，在 Symbol Tree 搜索 `UiDlg<模板号>_ID<控件号>`。例如 `UiDlg320_ID1437` 是商店数量编辑框。在该标签上查看 **References → Show References To**，可回到初始化焦点和更新输入值的指令。

从本地引擎的 PE 资源目录逐项解码得到 33 份 RT_DIALOG、409 个控件和一份 APPMENU，记录了模板与控件在引擎里的实际地址。控件的矩形按父窗口客户区的对话框单位（DLU）记录。字体、字号和运行时窗口调整共同决定屏幕像素。标题字段中的 `99`、`List1` 等是模板初值，实际内容要沿窗口过程查。没有业务 ID 的静态项可按模板内顺序及地址查找。[资源与控件标注](annotations/ui-resources.tsv)

| 要对齐的界面 | Ghidra 入口 | 已核实的原版行为 |
| --- | --- | --- |
| 战场命令、策略和道具 | `UiDlg279_BattleCommands`、`0x45B9BB`、`0x45BAB4`、模板 282 / 242 | 命令窗按实际外框尺寸贴近选中格。七个动作按钮占固定位置，取消控件 ID 2 的初始位置在客户区下方。动作编号写入窗口对象，取消为 0xFF。策略、道具有各自的列表模板。 |
| 战场格旁部队简报 | `ShowHoveredUnitSummary`（`0x44049E`）、`BuildBattleActionForecast`（`0x4404BD`）、`FindBattleChangePanelCell`（`0x44FC4B`） | 普通悬停进入模式 0。面板占 4×2 个 48 像素格，随目标置左或右。姓名描军色边，顶行另画兵种与等级。底行显示我军经验或友军／敌军标识、所在地形和兵种地形效果。 |
| 行动目标预测 | `RefreshHoveredTargetForecast`（`0x4541A9`）、`DrawBattleForecastText`（`0x440E89`）、`0x450F31`、`0x45117E` | 射程和阵营匹配时切换到相应行动模式，面板避让行动者。物攻底行显示损伤和命中率，128×8 双色条显示预计变化，叠字保留当前值与上限。无效阵营或射程外单位回到普通简报，空格清除面板。 |
| 地形弹窗 | `ShowBattleTerrainPopup`（`0x45576D`）、`0x455962`、`0x455A74` | 点选空格弹出 3×2 格面板，截取本格 48×48 画面。Y+68 绘四枚 Kao 图标，按火、水、地、风的施策条件分别恢复原色。 |
| 出阵、撤人和位置预览 | `UiDlg236_Sortie`、`0x45C57A`、`0x45C614`、`UiDlg333_SortieMap` | 候选区从 (8,8) 起按 56×72 分格，显示顺序经索引表映射到武将。已选区按 50×64 分格，读取独立槽表。位置预览是单独创建的窗口，决定键还检查人数门槛。 |
| 城镇买卖、换装和数量输入 | `0x419F22`、模板 327 / 328 / 329、`UiDlg320_Quantity`、`0x46DE9C` | 底部动作窗各占 50×50 像素，隐藏项移到 X=640，后续按钮补位。输入框和微调按钮共用报价更新。上限 35 时输入 47，原程序会写回 27；输入无效或取余为零时清空并禁用确定。 |
| 武将情报、仓库和部队一览 | `UiDlg166_OfficerInfo`、`OfficerPageTemplateIds`、`OfficerPageDialogProcedures`、`0x4641C4` | 武将四页按能力、装备、策略、兵种对应模板 178、179、200、284。确定和取消都隐藏主窗。共用列表按测量宽分配列宽，首列吸收舍入余数；左键执行和右键详情有独立路径。 |
| 具名对白、抉择和场景字体 | `0x42D1CB`、`0x42D980`、`0x42DFEB`、`DrawSceneTextCell` | 具名对白底条为 305×80，故事抉择底条为 288×64，选项逐行出现。抉择每行保存 288×18 的局部图像，行距 20。场景用 16 像素宋体转单色字模，十个数字另读内置点阵。 |
| 标题、设置、存读档和史录 | `UiMenu_AppMenu`、模板 193 / KANKYOU / 337 / 338 / 341 | 可从菜单查命令 ID，从模板查按钮、列表、标题、字体和初始位置，从资源引用回到打开窗口的调用处。资源 347 为旧图鉴子页；现行史录使用 341。 |

模板里的数字资源 ID 不会自动形成 PE 指针引用。工程维护了 50 条 Ghidra 数据引用，连接已核对的资源参数、控件号及武将子页表与对应资源记录。其余入口可按原始模板号及窗口过程查找。同步和只读核验都覆盖这些引用。[运行时代码标注](annotations/ui-runtime.tsv) · [资源交叉引用](ui-references.tsv)

## 窗口图标与控件绘制

原版主窗口在 `0x4752D1`、战场缩小图在 `0x45FC90` 注册窗口类，两处均加载图标 137。武将、部队一览、道具、设置等窗口走 RT_DIALOG 的系统对话框类。在 Windows 用原资源创建模板 166、167、186、236、242、282、285、325、333、335、337–341、348 和 KANKYOU 的对话框。17 个模板的 WM_GETICON（SMALL、BIG、SMALL2）和窗口类的大小图标句柄均为零；数据已标到各自的 `UiDlg` 模板地址。模板 339、340、348 中的 137 号图标属于客户区静态控件。

武将情报的装备子页有三个入口。模板 179 的 `OfficerEquipmentPageDialogProc` 分派鼠标消息，`UpdateOfficerEquipmentHover` 切换悬停槽，`PaintOfficerEquipmentHover` 绘制名称。命中框从名称左上角延伸至效果文字右下角，空槽也能命中。窗口仅重绘前后两栏的名称，使用系统选中色和对齐到客户区原点的 48×48 花纹。左右键释放均可查看已装备物品。[装备页标注](annotations/officer-info.tsv)

单选和复选的标记尺寸、文字预留及普通按钮按下位移可从 `PaintDialogButtonContent`（`0x4719B4`）定位。部队一览使用的列表虚表位于 `0x487700`；`0x465053` 把 WM_SETCURSOR、WM_MOUSEMOVE、左右键松开分别交给虚表 +0x48、+0x4C、+0x50。鼠标移入有效行即可选中，移出清除，松开按当前行执行。工具栏按命令 ID 提供提示文字，见 `0x475116`。[列表与按钮标注](annotations/dialogs.tsv) · [工具栏标注](annotations/toolbar.tsv)

## 研究与实现入口

只读核验使用 `python -B analysis/ghidra/manage.py verify --program wagan.wa`。从普通悬停追到预测主体，查 `ShowHoveredUnitSummary`，再从 `DrawCurrentBattleResourceGauge` 与 `DrawBattleForecastText` 分别跟踪量条和底行。[部队简报与预测](annotations/battle-reports.tsv) · [窗口类与绘制](annotations/ui-runtime.tsv)

当前客户端的预测、地形卡、出征、购物、换装和剧情抉择见[游戏演出与战役流程](../../docs/presentation-and-campaign.md)及[实现进度](../../docs/implementation.md)。
