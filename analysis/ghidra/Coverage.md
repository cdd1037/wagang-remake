# 原版二进制覆盖清单

覆盖范围为本地发行文件。逐个导出 Ghidra 识别出的函数入口，关联函数体内的中文标注和上游来源地址，并记录入口的直接控制流和其他交叉引用。间接调用、共用栈帧的补丁和数据驱动的剧本入口仍用指令、指针表与发行剧本核对。[输入哈希](programs.tsv) · [导出脚本](scripts/WagangCoverage.java)

## 逐函数核对

`*-functions.tsv` 每行对应一个 Ghidra 函数。`annotation` 的 `entry` 和 `body` 分别表示入口命中及仅函数体命中。`analysis` 记录 Ghidra 薄跳转、Function ID 匹配库与其余候选。`flow_caller_entries` 是直接控制流引用所属的函数，`other_reference_sites` 保留数据引用和归属不明的调用点。`*-detached-evidence.tsv` 列出无所属函数的标注及上游地址，便于查虚表、寄存器和字段访问、补丁续段与资源。

最近一次导出记录了 4,176 个函数。其中 1,958 个候选尚未关联标注或来源，610 个有已关联证据的直接调用者。候选池还包括 Ghidra 尚未匹配的库、绘制和容器辅助、补丁续段以及缺少调用证据的入口。判断优先级时，先看发行剧本和实际游戏入口能否到达，再看对玩家状态、战果和演出的影响。

| 程序及本地逐函数表 | 函数入口 | 库匹配与薄跳转 | 已关联标注或来源的候选 | 未关联的候选 | 其中有已标注直接调用者 |
| --- | ---: | ---: | ---: | ---: | ---: |
| [wagan.wa](.work/coverage/wagan.wa-functions.tsv) | 3,387 | 42 | 1,746 | 1,599 | 573 |
| [wg.exe](.work/coverage/wg.exe-functions.tsv) | 289 | 24 | 9 | 256 | 30 |
| [AutoDLL.dll](.work/coverage/AutoDLL.dll-functions.tsv) | 123 | 92 | 7 | 24 | 0 |
| [Koeicda.dll](.work/coverage/Koeicda.dll-functions.tsv) | 124 | 92 | 7 | 25 | 0 |
| [mp3serv.dat](.work/coverage/mp3serv.dat-functions.tsv) | 253 | 189 | 10 | 54 | 7 |

在 `analysis/ghidra` 目录中运行以下命令可刷新五个程序的本地表。生成的 TSV 保存在 `.work/coverage/`。

```powershell
$researchRoot = (Get-Location).Path
$outputDir = Join-Path $researchRoot '.work/coverage'
foreach ($program in 'wagan.wa', 'wg.exe', 'AutoDLL.dll', 'Koeicda.dll', 'mp3serv.dat') {
    analyzeHeadless (Join-Path $researchRoot 'project') Wagang -process $program -noanalysis -readOnly `
        -scriptPath (Join-Path $researchRoot 'scripts') -postScript WagangCoverage.java $researchRoot $outputDir
}
```

## 重制相关的入口和已验证差异

按当前主库可接入的行为、静态证据和发行条件定位后续工作，见[重制版逆向可行性](RemakeFeasibility.md)。

| 何时查 | 已核对的入口与样本 |
| --- | --- |
| 条件成立却没有执行预期事件 | EEX 胜败寄存器、整数、选节副作用及菜单应答；`S_28` 灭火、`R_06` 确认后重选。[条件与指令](EEX.md) · [选节标注](annotations/engine-eex-selection.tsv) |
| 切场吞掉脚下拾取或战后结算 | `S_11/S_40/S_41/S_47/S_48` 的同轮奖励，以及 `S_54–S_57` 的第三场结算。[落点对照](EventOrderAudit.md) · [场景与文件出口](ScenarioAudit.md) |
| 同名人物、出征与撤退 | 候选人数裁剪、普通入队重建与模式 1、`S_23` 互斥登场和退场选槽。[入队与单挑](RecruitmentAudit.md) · [退场指令](EEX.md#剧本退场的选槽与计数) |
| 站位、伤害或经验不一致 | 占位避让、苏烈的守备射程、零血量波及、盖马三锤、围攻及六军镜命令尾。[战斗与经验](BattleAudit.md) · [苏烈样本](SulieRangeAudit.md) · [移动标注](annotations/engine-script-movement.tsv) |
| 战果、交换物品与后续旗标 | 胜利物品入库与满仓成交、`R_40` 扣果、`S_24 → R_25` 太极旌、玄武门与 883。[战果与物品](../../docs/reward-events.md) · [跨关分支](ScenarioAudit.md) |
| 指令改变时序或阻塞轮询 | `S_12` 延期、`S_15` 辐射和保存许可、`S_45` 妖风空候选、`R_17` 平手续跑。[回合上限](../../docs/reward-events.md#回合上限与超时退场) · [辐射](EEX.md#s_15-辐射与当前血量和策略值) · [妖风](RandomTargetAudit.md) · [剧情续跑](PresentationAudit.md) |
| 读档后阵容、旗标或占位变化 | S 档的单位槽和占位、D 档的演员、E 档的基础旗标与剧本字段。标题和战斗内读档都重置临时胜败寄存器。[读档样本](TownSaveAudit.md) · [恢复标注](annotations/engine-save-resume.tsv) |

`0x78` 的四张跳表共 51 个跳转项。手写标注与代码、文档已有释义的补录分开保存，补录表覆盖人物属性、回合、绘制和情报等 76 个地址。[跳表清单](jump-tables.tsv) · [补录来源](annotations/code-doc-backfill.tsv)

## 主引擎静态核对范围

从 117 份发行剧本的条件头、正文和正文子块收集了 111 种使用中的指令，再逐项查询主引擎的分派表 `0x410A3E`。其中两种块控制由分派器内联处理，其余 109 个指令均已关联命名入口。四条结局指令和 207 条剧情败北指令在自己的块内都紧接 END。对余下的引擎入口，按剧本、战斗、存档和战果的已覆盖调用者筛出 108 个至少 64 字节的候选，复查调用关系后追到出征名单、入队成长及默认装备等影响玩法的分支。窗口重绘、通用文件包装、C 运行库初始化等辅助入口可以按需查阅。[指令分派](annotations/interpreter.tsv) · [覆盖导出](#逐函数核对)

本轮静态对照使用主仓库的 C# 规则和游戏界面。发行地图上的指定站位和寄存器输入用来验证触发条件。自然战局能否到达这些组合、原版实机演出间隔，以及未定位到发行入口的辅助函数，仍按各专题的证据边界记录。[主仓库实现进度与待办](../../docs/implementation.md)

| 优先级 | 本轮覆盖 | 尚待验证 |
| --- | --- | --- |
| 1. 战果、旗标与战役恢复 | 受控核对 `S_54`–`S_57` 四胜和 `S_56` 提前撤回，第三场收尾后回 `R_54`。模式 2 城镇档已隔离写入、读回和选节，缺 E 时会丢保存场景号和旗标。`S_17` 三条撤退门槛已对照发行条件头。[支援路线](ScenarioAudit.md) · [城镇档](TownSaveAudit.md) · [字段分派](EEX.md#战场字段跳表与-s_17-撤退门槛) | 完整原版客户端的城镇存取、挂起剧本、后期战役连续游玩。 |
| 2. 战斗规则和 AI | 核对有效射程、被动迎敌、战备重排、装备技能和经验。`S_22` 的发行站位确认怯力落点与施策差异，墨阳剑只由我方触发。`S_48` 的回场友军可触发秘藏，受控样本未抵达目标格。[战斗](BattleAudit.md) · [战备](../../docs/battle-rules.md#战备与行动重排) | 自然施加怯力并保持到行动时的完整发行路线。受控样本尚未复现漏奖或漏旗标。 |
| 3. 演出、输入和媒体 | 施法镜头、Xben 可见目标、地形弹窗、目标输入、启动器接收窗口、快速点击启停和 MP3 服务的自动启动。[演出与输入](PresentationAudit.md) · [伴随程序](annotations/companion.tsv) | 窗口内的点击极端时序、自动异术演出节奏与 DirectShow 实际循环间隔。 |

此前的战役接续、重复人物、援军让位、AI 选策抽数、龙吟降级、中毒与围攻演出已分别归档。[战役证据](../../docs/reward-events.md) · [战斗规则证据](../../docs/battle-rules.md) · [表现证据](../../docs/presentation-and-campaign.md)

| 范围 | 已核对的本轮边界 | 仍需的证据 |
| --- | --- | --- |
| 战斗规则和 AI | 已核对 AI 落点轮询、目标退场后的追踪清理、协攻资格与经验、神枪反制。补充普通反击和抽屉枪的怯力门槛、血战续轮、致命台词参与战斗随机数的时点。 | `S_03` 两条开局的秘藏格均是敌军守备，尚缺自然游玩中友军占位提前触发，或被跟踪者撤退后先回场的实例。多轮伤害与状态变化仍需更多正常战斗对照。[奖励风险](../../docs/reward-events.md) · [战斗规则](../../docs/battle-rules.md) |
| 剧本、部署和战果 | 全 117 份发行剧本指令扫描。已核实 `S_03` 恢复状态对能力奖励的影响、`S_05` 的退场人物奖励提示、首战发奖人数及结算顺序。 | 跨关全部选择和条件组合仍缺实机回放。受控的零血量漏奖案例尚需自然触发证据。[解释器](annotations/interpreter.tsv) · [奖励风险](../../docs/reward-events.md) |
| 战斗与角色技能演出 | 核实 `S_30` 左天成变身、四种大型策略续播、数种物理绝招、炎雷和毒烟的附片。用同一组输入对照普通、人物专用和尽命三锤的动作表，核实纯 MP 损失、零血量和副目标的受击反馈。 | 其他自动异术与专用动画的正常战斗核对，以及窗口内实际播放节奏对照。[演出差异](../../docs/presentation-and-campaign.md#战斗与角色技能演出) · [物攻反馈](../../docs/presentation-and-campaign.md#物攻动作表与主副目标反馈) |
| 存档和系统记录 | 正常槽位的序章旗标与图鉴、Niuniu 初建、战中读档重设时钟种子、过关存档与重制校验。 | 正常读档后影响玩法的状态恢复和剧情衔接。[战役与存档](../../docs/presentation-and-campaign.md) |
| 画面、输入和资源 | 补入 Xben 目标缓存、兵模合成、格掩码、出征卡和排序按钮、商店人物面板、缩小图与单位菜单定位、无我军时的镜头落点、对话翻页等待。已识别 `0x43419F` 内置地形教程，入口没有找到直接调用或绝对引用。 | 地形教程在发行版的实际可达性。过场、输入、DPI 和夜间调色仍需原版实机对照。[界面索引](UI.md) · [入口标注](annotations/census.tsv) |
| 启动与媒体 | 标题、重玩、编号读档入口；曲号去重、窗口最小化与恢复、两个伴随 DLL 和外置 MP3 服务。隔离验证了首次输入时较大编号的影片可以受旧栈值影响而跳过。 | DirectShow 在发行环境的实际循环间隔，及影片实机的输入时序和调色板初值。[影片跳过](../../docs/presentation-and-campaign.md#原版影片跳过) |

### 未注释入口的静态对照

从上一轮逐函数表中，先查战场、奖励和策略入口直接调用的未注释函数，再沿原版指令核对重制中对应的行为。以下结论来自 `wagan.wa` 的反编译、指令、跳表和交叉引用，主库影响由当前 C# 调用关系判定。

| 入口 | 核查结果 |
| --- | --- |
| `0x44DA7A → 0x44EB1F → 0x43AD2B`，`0x44E98B → 0x44E9B3` | 查明混乱和迷失单位清 `EV[10]` 的顺序，以及友军入口与敌军入口的清退差异。主库已修正阶段入口和自动调度时序，发行自然战局的触发条件待回放。[阶段与击破状态](BattleAudit.md#自动阶段的清退与-ev10) |
| `0x4D5556 → 0x4D559A`，`0x40629A` | 回旋杀手锏收尾的第二槽来自本击重新初始化的目标列表。没有波及时该字节为 `FF`，收尾仍使用它。主库对结果中的实际第二目标降攻防。[第二目标](BattleAudit.md#回旋杀手锏的第二目标) |
| `0x4D23E8`，`0x4D56C4` | 前者把兵种 39 的受策伤害乘 9 除 10，接入同一策略伤害续段。后者按八卦宣花斧等级和 `EV[3185]` 低字节求三板斧命中，两项公式与主库一致。[伤害分派](annotations/combat.tsv) · [三板斧命中](annotations/commands.tsv) |
| `0x40DC23`，`0x4D28C2`，`0x4D9D0D` | 道具购买与剧本扣金共用无符号扣减，余额不足写零。普通「交给」传递人物辅助槽的物品编号。樊虎行囊的启用门槛与实际可交物列表独立，只有编号 47 时两端都无法开启命令；有 53–86 号物品时 47 也可选。[扣金](annotations/trade.tsv) · [交给](annotations/commands.tsv) |
| `0x4528E5 → 0x4D7A40` | 射程码 7、8、9 分别标出曼哈顿距离 3–4、3–5、恰为 3 的格子，与原版选敌及主库判定的格集合一致。原版标记助手会裁掉越界格。[高亮跳表](annotations/graphics.tsv) · [主库射程](../../src/Core/Rules/Combat/AttackCommand.cs) |
| `0x442775 → 0x43FBD0`，`0x45A649 → 0x43F935` | 部署使用共享函数写战场槽颜色。归队字段的改写出现在独立换槽路径，`0x45A46E` 在数据库中无入向交叉引用，发行流程的可达性仍待确认。[颜色写入与换槽](annotations/battle.tsv) |

## 随附 PE 的用途

递归检查 `game/` 的文件头，共找到 12 个 PE。主引擎和启动器以外的文件按本地 PE 段、导出、导入与数据路径核对。

| 文件 | 发行行为与重制边界 |
| --- | --- |
| `wagan.wa`、`wg.exe` | 游戏和启动器。启动器还有安装、下载、登录与旧社区外壳。游戏内兼容重点是标题、读档、启动及重玩路径。 |
| `AutoDLL.dll` | 线程键盘回调与快速点击工作线程。发行 `AutoDLL.ini` 开启空格切换快速点击，关闭固定槽自动保存。游戏内另外已有五槽轮换。 |
| `Koeicda.dll` | 20 个旧 CD 音频导出，大多共用返回成功的桩。播放、暂停、恢复、停止经不同请求交给 `Mp3SERV.DAT`。 |
| `mp3serv.dat` | 外置媒体服务。UPX 工具报告校验错误，使用隔离指令模拟还原了代码和 83 个导入槽。服务按 `mp3list.txt` 选曲，解码完毕后从头重建并播放同一首。停止保留图，暂停与恢复使用同一个播放对象。装载失败时不选替代曲。 |
| `Cmdicon.dll`、`Itemicon.dll`、`Mapatr.dll`、`Mgcicon.dll`、`mark.wa` | 无导出，共用同一份 `.text`。功能性素材位于位图资源。 |
| `sge.wa`、`XRes.dll` | 无导出，共用另一份 `.text`。前者为头像与游戏位图资源，后者为启动器界面资源。 |

启动器从 `face.wa` 的内置 ZIP 解出的 `~gtl.dll`、`~kvr.db`、`~zl1g.dat` 是 Ls12 档案。两个 DLL 各以 `0x10000000` 为基址。服务以 `0x400000` 为基址，研究工程同时可查看打包入口和已还原的服务代码。[伴随程序标注](annotations/companion.tsv) · [服务映像还原](scripts/recover_mp3_service.py)

服务窗口分派用测试播放列表和 DirectShow 代用接口执行了七个受控探针，覆盖曲号上下界、有效选曲、停止、暂停、恢复和收到播放完成事件后重播最后路径。
