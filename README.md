# 瓦岗原版 Ghidra 研究工程

用 Ghidra 的 **File → Open Project** 打开 `project/Wagang.gpr`，然后双击 `wagan.wa` 进入引擎，或双击 `wg.exe` 查看启动器。两个程序各自使用以 `0x400000` 为基址的地址空间。按 G 可跳到当前程序的地址，按 L 可在地址上查看或编辑标签。初始工程使用 Ghidra 12.2、JDK 25 建立。

| 程序 | 可直接查看的标注 | 入口示例 |
| --- | --- | --- |
| `wg.exe` | 启动器 13 处，含素材解包和创建子进程 | `0x401160 LauncherMain`。正常启动路径在 `0x402902` 以 `WaGan.wa` 为命令行调用 `CreateProcessA`。 |
| `wagan.wa` | 剧本解释器、战场、声音、装备、窗口及工具栏 | 剧本分派见 `0x4109EF DispatchScenarioOpcode`。战场命令窗见 `0x45BC05 OpenBattleCommandDialog`。 |

## 研究资料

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

## 更新与重建

在当前研究目录运行以下命令，先关闭在 Ghidra 中打开的同一工程。脚本会检查两个游戏文件是否与[输入哈希](programs.tsv)一致。首次执行时建立工程并自动分析，已有程序直接复用。导入会保留研究标记块以外的手写注释；已有手工函数名与表格冲突时会报告地址，供人工合并。

```powershell
python -B manage.py sync
python -B manage.py sync --program wagan.wa
```

第一条命令同步整个工程，第二条仅写入游戏引擎，按需要选择其一。需要独立读回时可手动运行 `python -B manage.py verify`。若 Ghidra 的无界面启动器不在 PATH，可用 `--headless "C:\path\to\ghidra\support\analyzeHeadless.bat"` 指定。日志、临时文件和分析缓存位于本目录的 `.work/`。

本目录是独立的本地 Git 仓库。Git 保存标注和重建脚本，Ghidra 实际使用的数据库位于 `project/Wagang.rep/`，与 `Wagang.gpr` 一起保留在本机。后续要通过 Git 带走的手工命名和研究结论，也应更新到对应 TSV。
