# 原版二进制覆盖清单

覆盖范围为本地发行文件。逐个导出 Ghidra 识别出的函数入口，关联函数体内的中文标注和上游来源地址，并记录入口的直接控制流和其他交叉引用。间接调用、共用栈帧的补丁和数据驱动的剧本入口仍用指令、指针表与发行剧本核对。[输入哈希](programs.tsv) · [导出脚本](scripts/WagangCoverage.java)

## 逐函数核对

`*-functions.tsv` 每行对应一个 Ghidra 函数。`annotation` 的 `entry` 和 `body` 分别表示入口命中及仅函数体命中。`analysis` 记录 Ghidra 薄跳转、Function ID 匹配库与其余候选。`flow_caller_entries` 是直接控制流引用所属的函数，`other_reference_sites` 保留数据引用和归属不明的调用点。`*-detached-evidence.tsv` 列出无所属函数的标注及上游地址，便于查虚表、寄存器和字段访问、补丁续段与资源。

最近一次完整导出记录了 4,175 个函数。其中 2,132 个候选尚未关联标注或来源，732 个有已标注的直接调用者。本表保留当时的覆盖快照。核查优先沿发行剧本和正常战斗可达的入口，覆盖奖励、旗标、战斗动作、技能动画和效果写回。候选还包括 Ghidra 尚未识别的库函数、绘制与容器辅助、内联补丁续段和调用证据不足的入口。

| 程序及本地逐函数表 | 函数入口 | 库匹配与薄跳转 | 已关联标注或来源的候选 | 未关联的候选 | 其中有已标注直接调用者 |
| --- | ---: | ---: | ---: | ---: | ---: |
| [wagan.wa](.work/coverage/wagan.wa-functions.tsv) | 3,386 | 42 | 1,578 | 1,766 | 697 |
| [wg.exe](.work/coverage/wg.exe-functions.tsv) | 289 | 24 | 7 | 258 | 28 |
| [AutoDLL.dll](.work/coverage/AutoDLL.dll-functions.tsv) | 123 | 92 | 5 | 26 | 0 |
| [Koeicda.dll](.work/coverage/Koeicda.dll-functions.tsv) | 124 | 92 | 6 | 26 | 1 |
| [mp3serv.dat](.work/coverage/mp3serv.dat-functions.tsv) | 253 | 189 | 8 | 56 | 6 |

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

战役接续的证据已补到正常入场接口。`S_24`、`S_35`、`S_44` 的战前切场误判为胜利，`S_23` 因同人物占用我军和友军两个槽报错，`S_40` 因未显式配置最后一人的坐标报错。原版的前一战坐标沿用、友军记录覆盖、重复人物查找和 `S_00` 援军让位也分别做了隔离。战斗规则已补查 AI 选策的原始射程与抽数时机、龙吟降级后的属性，演出已补查持续中毒、装备升级和围攻提示。启动器与音频服务另外核实了重玩返回标题和切曲交接。逐函数数量仍使用上方历史快照。[战役证据](../../docs/reward-events.md) · [战斗规则证据](../../docs/battle-rules.md) · [表现证据](../../docs/presentation-and-campaign.md)

| 范围 | 已核对的本轮边界 | 仍需的证据 |
| --- | --- | --- |
| 战斗规则和 AI | 已核对 AI 落点轮询、目标退场后的追踪清理、协攻资格与经验、神枪反制。补充普通反击和抽屉枪的怯力门槛、血战续轮、致命台词参与战斗随机数的时点。 | `S_03` 两条开局的秘藏格均是敌军守备，尚缺自然游玩中友军占位提前触发，或被跟踪者撤退后先回场的实例。多轮伤害与状态变化仍需更多正常战斗对照。[奖励风险](../../docs/reward-events.md) · [战斗规则](../../docs/battle-rules.md) |
| 剧本、部署和战果 | 全 117 份发行剧本指令扫描。已核实 `S_03` 恢复状态对能力奖励的影响、`S_05` 的退场人物奖励提示、首战发奖人数及结算顺序。 | 跨关全部选择和条件组合仍缺实机回放。受控的零兵力漏奖案例尚需自然触发证据。[解释器](annotations/interpreter.tsv) · [奖励风险](../../docs/reward-events.md) |
| 战斗与角色技能演出 | 核实 `S_30` 左天成变身、四种大型策略续播、数种物理绝招、炎雷和毒烟的附片。用同一组输入对照普通、人物专用和尽命三锤的动作表，核实纯 MP 损失、零兵力和副目标的受击反馈。 | 其他自动异术与专用动画的正常战斗核对，以及窗口内实际播放节奏对照。[演出差异](../../docs/presentation-and-campaign.md#战斗与角色技能演出) · [物攻反馈](../../docs/presentation-and-campaign.md#物攻动作表与主副目标反馈) |
| 存档和系统记录 | 正常槽位的序章旗标与图鉴、Niuniu 初建、战中读档重设时钟种子、过关存档与重制校验。 | 正常读档后影响玩法的状态恢复和剧情衔接。[战役与存档](../../docs/presentation-and-campaign.md) |
| 画面、输入和资源 | 补入 Xben 目标缓存、兵模合成、格掩码、出征卡和排序按钮、商店人物面板、缩小图与单位菜单定位、无我军时的镜头落点、对话翻页等待。已识别 `0x43419F` 内置地形教程，入口没有找到直接调用或绝对引用。 | 地形教程在发行版的实际可达性。过场、输入、DPI 和夜间调色仍需原版实机对照。[界面索引](UI.md) · [入口标注](annotations/census.tsv) |
| 启动与媒体 | 标题、重玩、编号读档入口；曲号去重、窗口最小化与恢复、两个伴随 DLL 和外置 MP3 服务。隔离验证了首次输入时较大编号的影片可以受旧栈值影响而跳过。 | DirectShow 在发行环境的实际循环间隔，及影片实机的输入时序和调色板初值。[影片跳过](../../docs/presentation-and-campaign.md#原版影片跳过) |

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
