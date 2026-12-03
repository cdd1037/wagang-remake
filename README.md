# 瓦岗原版 Ghidra 研究工程

用 Ghidra 的 **File → Open Project** 打开 `project/Wagang.gpr`，然后双击 `wagan.wa` 进入引擎，或双击 `wg.exe` 查看启动器。两个程序各自使用以 `0x400000` 为基址的地址空间。按 G 可跳到当前程序的地址，按 L 可在地址上查看或编辑标签。初始工程使用 Ghidra 12.2、JDK 25 建立。

| 程序 | 可直接查看的标注 | 入口示例 |
| --- | --- | --- |
| `wg.exe` | 启动器 13 处，含素材解包和创建子进程 | `0x401160 LauncherMain`。正常启动路径在 `0x402902` 以 `WaGan.wa` 为命令行调用 `CreateProcessA`。 |
| `wagan.wa` | 剧本解释器、战场、声音、装备、窗口及工具栏 | 剧本分派见 `0x4109EF DispatchScenarioOpcode`。战场命令窗见 `0x45BC05 OpenBattleCommandDialog`。 |

## 研究资料

对齐原作界面可先查 [UI 对照索引](UI.md)。它列出资源模板、控件 ID、运行时绘制和鼠标分派的入口，也记录了当前 .NET 实现中的差距。下文数量是各研究阶段的快照，完整数据库的现行数量可由 `manage.py verify` 读回。

每条标注由程序名和虚拟地址定位，附中文结论和来源。来源路径以含 `game/`、`analysis/` 和 `wagang-godot/` 的工作区为起点。剧本文件偏移只出现在结论和证据中。数据库中的中文说明显示在 Listing 视图的对应地址上。

| 研究主题 | 可从哪里入手 |
| --- | --- |
| [剧本解释器](annotations/interpreter.tsv) · [剧本指令](annotations/opcodes.tsv) | 从本机 `0x410A3E` 分派表按编号跳到处理函数。0x02–0x79 共 120 个入口，部分沿用声音、装备、场景与单挑表中的命名；0x00、0x01 由分派器内联处理。入口地址已对照本机指针，行为说明可按行追溯来源。 |
| [剧本与战斗](annotations/scenario.tsv) · [战场操作](annotations/battle.tsv) | 查骰点随机数、伏兵、人物兵模、HP 归零、策略结算及战场命令。 |
| [装备与仓库](annotations/inventory.tsv) | 查入队配装、离队返仓、扣物优先级、图鉴登记及奖励归属。 |
| [对话框](annotations/dialogs.tsv) · [工具栏](annotations/toolbar.tsv) | 查标题花色、读写存档、头像落点、出征槽位、顶部菜单和城镇动作按钮。 |
| [声音](annotations/audio.tsv) · [启动器](annotations/launcher.tsv) | 查 WAV 播放占用、背景音乐、启动前素材准备及进程入口。 |
| [单挑](annotations/duel.tsv) | 从 0x68 准备双方，到单人动作、交锋、胜负演出及 0x5F 回到战场。 |
| [战场移动与 AI](annotations/movement.tsv) | 查地形移动消耗、控制区、射程、候选目标评分与行动顺序。 |
| [图像与特效](annotations/graphics.tsv) | 查地图宽高、兵模镜像、调色板、天气栏以及策略特效的加载和绘制。 |
| [战斗公式](annotations/combat.tsv) · [数据与成长](annotations/growth.tsv) | 查物理攻击的命中、致命、连击和反击，策略分派与结算，人物和装备记录、等级及经验。 |
| [回合流程](annotations/phase.tsv) · [人物技能](annotations/character-skills.tsv) | 查阵营阶段切换、相邻技能触发、异常恢复、能力变化衰退，以及行动结束后的技能效果。 |
| [武将情报](annotations/officer-info.tsv) · [一览和战场预测](annotations/battle-reports.tsv) | 查武将主窗和四个页签、人物浏览名单、装备与策略详情、技能说明，以及部队一览、地形一览、缩小图和行动预测。 |
| [战场命令](annotations/commands.tsv) | 查九种绝招、围攻和破围、连续行动、交给、行囊及命令取消后返回哪一层。 |
| [出征、部署与存档](annotations/deploy-save.tsv) | 查出征名单、轮换自动存档、剧情恢复、角色行走和头像显示。 |
| [交易](annotations/trade.tsv) | 查买卖价格和数量上限、装备预览，以及仓库与队员所穿装备如何分别计数。 |

### 异常恢复的随机判定顺序

在本地引擎的普通恢复路径中，`0x43C7D6` 先检查麻痹（`0x43C83E`）与穷计（`0x43C87B`），再跳到怯力（`0x43EEDA`）、迷失（`0x43EF2F`），随后返回混乱（`0x43C8B8`）和中毒（`0x43C934`）。上游 `bb4237d` 的重制将中毒放在第三位。以同时中毒、怯力且需要分别抽数的单位为例，原版第一次抽数分配给怯力，重制分配给中毒，同一随机序列可能解除不同异常。这是静态执行顺序对照；魏征「明镜」直接清除异常的分支单独处理。[重制的恢复函数](../../wagang-godot/game/src/battle/battle_phase.gd#L156)

## 结论与出处

原版行为的研究结论统一维护在 Ghidra 的中文注释中。引擎共 1,134 处标注，其中 773 个函数有研究名称。启动器共 13 处，其中 5 个函数有研究名称。剧本内容和版本差异以本地 `game/` 中的原版文件为准。

这 1,147 处均已对照本地原版作过静态复核。逐地址比较了工程内存与原始 PE 映射的字节，并对照函数入口、指令、调用方或数据内容检查行为。含义依赖调用方的地方，在相应备注中区分了函数本身和该调用的用途。尚缺直接依据的触发条件、素材含义和实机表现，按各条备注中的限定使用。复核没有运行游戏。

复核中确认的上游原文错误已修入本地 `wagang-godot` 的 `c8f24fc`。例如可在[剧本规范](../../wagang-godot/docs/eex.md)查到音效与背景音乐的实际指令，在[补丁审计](../../wagang-godot/docs/mod_patches.md)查到战斗存档表头的取整规则。来源书签的行号仍指向下述上游基线。

要追溯某个地址，在 Ghidra 的 Bookmarks 窗口查看 `Wagang upstream / source`。同一程序的同一地址只有一条来源书签，汇集上游文档、实现、工具和数据表中引用它的文件与行号。地址也可能出现在区间端点、代码操作数或误报说明中。书签只用于定位原文，行为结论看该处研究注释。没有可执行地址的资源格式、剧本和规则沿用上游原文。[上游固定版本](https://github.com/seedds/wagang-godot/tree/bb4237d1ecf651dbda1041c66223d6fd45e7ddae)

重建工程只需使用下方同步命令。需要重新生成书签输入时，运行 `python -B upstream_index.py`，该脚本从本地上游 Git 对象读取固定版本。

## 更新与重建

在当前研究目录运行以下命令，先关闭在 Ghidra 中打开的同一工程。脚本会检查两个游戏文件是否与[输入哈希](programs.tsv)一致。首次执行时建立工程并自动分析，已有程序直接复用。导入会保留研究标记块以外的手写注释。对于复核后更名的符号，同步会在原地址匹配旧研究名和标记块后原地改名。其他手工函数名发生冲突时会报告地址，供人工合并。

```powershell
python -B manage.py sync
python -B manage.py sync --program wagan.wa
```

第一条命令同步整个工程，第二条仅写入游戏引擎，按需要选择其一。需要独立读回时可手动运行 `python -B manage.py verify`。若 Ghidra 的无界面启动器不在 PATH，可用 `--headless "C:\path\to\ghidra\support\analyzeHeadless.bat"` 指定。日志、临时文件和分析缓存位于本目录的 `.work/`。

本目录是独立的本地 Git 仓库。Git 保存标注和重建脚本，Ghidra 实际使用的数据库位于 `project/Wagang.rep/`，与 `Wagang.gpr` 一起保留在本机。后续要通过 Git 带走的手工命名和研究结论，也应更新到对应 TSV。
