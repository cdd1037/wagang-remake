# 瓦岗原版 Ghidra 研究工程

[研究资料总索引](../README.md)

用 Ghidra 的 **File → Open Project** 打开 `project/Wagang.gpr`，然后双击 `wagan.wa` 进入引擎，或双击 `wg.exe` 查看启动器。两者各自的基址是 `0x400000`。快速点击与旧音频转接的两个 DLL 也在同一工程，各自的基址为 `0x10000000`。按 G 跳到当前程序的地址，按 L 查看或编辑标签。初始工程使用 Ghidra 12.2、JDK 25 建立。

| 程序 | 可直接查看的标注 | 入口示例 |
| --- | --- | --- |
| `wg.exe` | 素材解包、创建子进程及剧情结束后的再次启动 | `0x401160 LauncherMain`。正常启动路径在 `0x402902` 创建 `WaGan.wa` 进程，剧情结束后再玩的入口在 `0x402156`。 |
| `wagan.wa` | 剧本解释器、战场、声音、装备、窗口及工具栏 | 剧本分派见 `0x4109EF DispatchScenarioOpcode`。战场命令窗见 `0x45BC05 OpenBattleCommandDialog`。 |
| `AutoDLL.dll` | 空格切换快速点击、固定槽存档设置 | `0x10001200 StartFastClickIfEnabled`。 |
| `Koeicda.dll` | 背景音乐请求、暂停、恢复、停止与状态桩 | `0x10001080 GetMp3ServiceWindow`。 |
| `mp3serv.dat` | 还原了 MP3 服务的播放列表、DirectShow 回放、循环与退出 | `0x401D6B DispatchMp3ServiceMessage`，基址 `0x400000`。 |

## 定向逆向流程

1. **先查现有 Ghidra 数据库。** 用标注表或覆盖清单定位入口，再在对应程序中沿反编译、指令和交叉引用追踪调用关系。命令行可用官方 PyGhidra 打开现有工程，也可用 `analyzeHeadless -process <程序> -readOnly -noanalysis` 运行 Ghidra 脚本。
2. **按共用入口成组查。** 优先查会改变战斗结果、人物技能和动画、奖励、剧情旗标或切场的分支。同一分派路径集中核查，单独验证有独立条件或不同表现的例外。
3. **只对静态证据不足的关键行为做定点验证。** 例如动作用哪个序列、何时播放，或切场前奖励和旗标是否写完。选能区分分支的最小样本。常规研究限于本轮涉及的程序与剧本片段。
4. **记录依据和结论。** 标明程序和地址、已确认的行为、与重制的差异及仍待验证的例外。新增标注同步到对应程序。发现可能漏算奖励、漏写旗标或因切场跳过事件时，主动向用户报告，并记入[实现进度与待办](../../docs/implementation.md)。

## 研究资料

查行为先用[研究专题索引](../README.md)，查函数覆盖口径用[逐函数覆盖清单](Coverage.md)。每条标注用程序名和虚拟地址定位，Listing 显示中文说明，来源路径相对工作区根目录。剧本偏移从单个文件起算。补录的字段、访问器和指令也保留了出处。[代码与文档补录](annotations/code-doc-backfill.tsv)

| 研究主题 | 可从哪里入手 |
| --- | --- |
| [剧本解释器](annotations/interpreter.tsv) · [剧本指令](annotations/opcodes.tsv) | 从本机 `0x410A3E` 分派表按编号跳到处理函数。0x02–0x79 共 120 个入口，部分沿用声音、装备、场景与单挑表中的命名；0x00、0x01 由分派器内联处理。入口地址已对照本机指针，行为说明可按行追溯来源。 |
| [发行剧本未使用的指令](EEX.md) | 11 条指令的参数与执行路径，包含气候／天气两字段、同步启动器消息和指向固定文件偏移的 `0x72`。 |
| [剧本与战斗](annotations/scenario.tsv) · [战场操作](annotations/battle.tsv) | 查骰点随机数、伏兵、人物兵模、HP 归零、策略结算及战场命令。 |
| [装备与仓库](annotations/inventory.tsv) | 查入队配装、离队返仓、扣物优先级、图鉴登记及奖励归属。 |
| [对话框](annotations/dialogs.tsv) · [工具栏](annotations/toolbar.tsv) | 查标题花色、读写存档、头像落点、出征槽位、顶部菜单和城镇动作按钮。 |
| [声音](annotations/audio.tsv) · [启动器](annotations/launcher.tsv) | 查 WAV 播放占用、背景音乐、启动前素材准备及进程入口。 |
| [单挑](annotations/duel.tsv) | 从 0x68 准备双方，到单人动作、交锋、胜负演出及 0x5F 回到战场。 |
| [战场移动与 AI](annotations/movement.tsv) | 查地形移动消耗、控制区、射程、候选目标评分与行动顺序。 |
| [图像与特效](annotations/graphics.tsv) | 查地图宽高、兵模镜像、调色板、天气栏以及策略特效的加载和绘制。 |
| [战斗公式](annotations/combat.tsv) · [数据与成长](annotations/growth.tsv) | 查物理攻击的命中、致命、连击和反击，策略分派与结算，人物和装备记录、等级及经验。 |
| [回合流程](annotations/phase.tsv) · [人物技能](annotations/character-skills.tsv) | 查阵营阶段切换、相邻技能触发、异常恢复、能力变化衰退，以及行动结束后的技能效果。 |
| [宿痕与出手异常](ScarResearch.md) | 扬州之战的能力回写、材料显示与进阶、B 档短读和特技判定除零。 |
| [武将情报](annotations/officer-info.tsv) · [一览和战场预测](annotations/battle-reports.tsv) | 查武将主窗和四个页签、人物浏览名单、装备与策略详情、技能说明，以及部队一览、地形一览、缩小图和行动预测。 |
| [战场命令](annotations/commands.tsv) | 查九种绝招、围攻和破围、连续行动、交给、行囊及命令取消后返回哪一层。 |
| [出征、部署与存档](annotations/deploy-save.tsv) | 查出征名单、轮换自动存档、剧情恢复、角色行走和头像显示。 |
| [交易](annotations/trade.tsv) | 查买卖价格和数量上限、装备预览，以及仓库与队员所穿装备如何分别计数。 |

### 异常恢复的随机判定顺序

在本地引擎的普通恢复路径中，`0x43C7D6` 先检查麻痹（`0x43C83E`）与穷计（`0x43C87B`），再跳到怯力（`0x43EEDA`）、迷失（`0x43EF2F`），随后返回混乱（`0x43C8B8`）和中毒（`0x43C934`）。上游 `bb4237d` 的重制将中毒放在第三位。以同时中毒、怯力且需要分别抽数的单位为例，原版第一次抽数分配给怯力，重制分配给中毒，同一随机序列可能解除不同异常。这是静态执行顺序对照；魏征「明镜」直接清除异常的分支单独处理。[重制的恢复函数](../../wagang-godot/game/src/battle/battle_phase.gd#L156)

### 胜败、拾取与技能入口

- 战斗败北在 `wagan.wa:0x42BF8A` 的主循环处理，确认再玩会回到同一标题菜单。剧情 `0x6A` 在确认后向 `wg.exe:0x402156` 投递重启消息。序章入口、编号读档和败北段尾部旗标均可顺着这些标注核对。[标题与败北处理](../../docs/presentation-and-campaign.md#败北后返回标题)
- `0x44C2DE` 与 `0x4564CC` 分别记录「天眼开」的地形来源和叠加层写入。`0x411643` 与 `0x4101D8` 显示全图歼敌条件与同轮事件优先级如何使秘藏被切场跳过。[奖励、地形和事件实例](../../docs/reward-events.md#击破退场与切场)
- `0x569FE7` 是即时暗杀命中位，`0x423253` 消费后保留零伤害命中。`0x55E228` 是 `EV[3210]`，发行剧本用它决定单雄信击破后能否再行动。[暗杀](../../docs/battle-rules.md#策略) · [武将异术](../../docs/battle-rules.md#武将异术)

## 来源书签

普通攻击与施策各阶段的地址、取消分支、扣费和行动交还已集中到[战斗入口复核](BattleAudit.md#玩家普通攻击如何执行并交还输入)。查原版界面的资源模板和消息分派见[窗口与控件](UI.md)。

在 Ghidra 的 Bookmarks 查 `Wagang upstream / source` 可追溯上游原文。每个程序地址的书签汇集上游文件和行号。涉及区间端点、数据字段或数值误识别时，以地址对应的研究注释为准。上游剧本规范和补丁描述的部分勘误见本地参考仓库提交 `c8f24fc`，书签仍指向生成时的固定版本。[上游基线](https://github.com/seedds/wagang-godot/tree/bb4237d1ecf651dbda1041c66223d6fd45e7ddae)

## 更新与重建

在当前研究目录运行以下命令，先关闭其他 Ghidra 进程中打开的同一工程。脚本会把注册的原版文件与[输入哈希](programs.tsv)校对。首次执行时建立工程并自动分析，已有程序直接复用。导入会保留研究标记块以外的手写注释。对于复核后更名的符号，同步会在原地址匹配旧研究名和标记块后原地改名。其他手工函数名发生冲突时会报告地址，供人工合并。

```powershell
python -B manage.py sync
python -B manage.py sync --program wagan.wa
```

第一条用于重建或同步整个工程。日常更新标注时，用第二条的 `--program` 指定有变更的程序。同步还会按[跳表入口](jump-tables.tsv)从程序映像读出目标地址，恢复跳转引用与反编译分支。首次建立工程并导入 `mp3serv.dat` 时，先用 `python -m pip install pefile unicorn` 为当前 Python 安装映像还原依赖。若 Ghidra 的无界面启动器不在 PATH，可用 `--headless "C:\path\to\ghidra\support\analyzeHeadless.bat"` 指定。日志、临时文件和分析缓存位于本目录的 `.work/`。可运行 `python -B upstream_index.py` 从本地参考仓库的固定版本重建来源书签。

工作区的 Git 仓库保存本目录的标注和重建脚本。Ghidra 实际使用的数据库位于 `project/Wagang.rep/`，与 `Wagang.gpr` 一起保留在本机。后续要通过 Git 带走的手工命名和研究结论，也应更新到对应 TSV。
