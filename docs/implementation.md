# 实现进度与待办

从标题菜单选择「新游戏」，经 `R_00` 序章进入落风麓之战。连续战役回归已覆盖前五战，第五战的两条胜利路线均可接续 `R_05`。后期关卡有单独的部署、事件和存读档检查，完整路线仍待逐关验证。[连续战役](presentation-and-campaign.md#连续战役)

## 待核对

| 范围 | 下一步 |
| --- | --- |
| 标题与读档 | 走完取消读档、读档失败、读取战场档、确认和取消设置、退出。重点核对序章场景 1 败北后返回标题，再分别新开游戏和读档。[标题流程](presentation-and-campaign.md#败北后返回标题) |
| 序章画面与快进 | 在 100% 和 150% DPI 下核对 `R_00:0x378` 的头像过场与 `0x494` 的图片旁白，检查底带五步压暗的色阶。正常播放和快进各走两条选择，对照进入首战时的路线值、授枪、图鉴及旗标。150% 下已看过标题至第一句旁白，两条路线的继承值已在核心核对。[旁白取景点](../analysis/ghidra/UI.md#剧情过程界面) · [序章抉择和授枪](presentation-and-campaign.md#序章抉择和授枪) |
| 战场窗口 | 实机检查改变窗口大小、地图倍率、拖动缩小图及跨屏 DPI 时，地图中心、工具栏和独立窗口的位置。[战场窗口](presentation-and-campaign.md#战场窗口) |
| 战斗演出 | 实机核对逐目标扣兵、经验变化框和升级详情的顺序，观察四向受击、异常逐项解除、击破退场及人物绝招与用物的动作衔接。[战斗与角色技能演出](presentation-and-campaign.md#战斗与角色技能演出) |

## 待考虑

- **文官的围攻资格。** 考虑是否限制谋士、道士和国师发起围攻或参与协攻。可按 `Data.Family` 的 9、10、18 识别。具体限制范围待定，暂缓实现。[现行围攻规则与兵种编号](reward-events.md#围攻协攻的资格和行动位)

## 实现范围

| 模块 | 行为与覆盖范围 |
| --- | --- |
| 剧本与部署 | 117 份发行剧本用到的 111 种指令均有入口。8,135 个段落各走过一条路径；58 份战场剧本各用一组入场条件完成建场、存档和读档。部署预览用随机状态副本，正式开场按同一序列选择阵容、站位及装备。[剧本执行](../src/Core/Rules/Scripting/EexMachine.cs) · [部署检查](../tests/Campaign/DeploymentChecks.cs) |
| 战场与角色 | 已接入移动、撤回、控制区、普攻、反击、围攻和波及。零 HP、MP 损失的主目标在格挡帧转向，反击者在实际出手时转向。规则覆盖 64 条可习得策略、17 种战场消耗品、9 种主动绝招、9 种自动特技、54 种发行装备效果，以及 28 种确认可触发的引擎异术。[物攻转向与节奏](presentation-and-campaign.md#物攻中的转身时点) · [战斗规则与装备](battle-rules.md) |
| 剧情与城镇 | 篇名、对白、影片和单挑按剧本播放。城镇支持自动事件、点人探索、买卖、换装、选将和出战。跨关继承队伍、金钱、逐件武具、消耗品和剧情变量。[剧本演出](presentation-and-campaign.md#剧本演出) · [城镇与商店](presentation-and-campaign.md#城镇商店与环境设定) |
| 存档与资源 | 手动与自动存档使用第 14 版 `.wgb`。标题、战场及等待输入的城镇共用战役读档菜单。城镇手动档记录已提交的剧情段落、人物位置、交易与旗标，读回后直接恢复城镇操作。战场档保存入场分支和战斗随机状态，并在我军阶段结束时按剧本许可轮换五个自动槽。原版资源先按原文件名查找，再逐层忽略大小写匹配，遇到歧义会列出候选。[存档格式](../src/Core/Rules/Persistence/CampaignSaveFile.cs) · [资源路径](../src/Core/Original/OriginalFiles.cs) |

发行版未用的 11 种 EEX 指令中，`0x10` 按空操作处理；尚未实现的有 `0x35/0x39/0x3C`、`0x54/0x56/0x57` 和 `0x5E/0x70/0x72/0x73`。四神策略在发行版没有习得途径，「天魔」「弱杀」没有剧本指定的持有者。[EEX 指令](../analysis/ghidra/EEX.md) · [武将异术](battle-rules.md#武将异术)

### 战场 AI

- **行动预览。** 友军、敌军自动走格前显示移动范围和起点的普攻射程，出手前显示最终站位的普攻或施策射程，再高亮目标并显示预测。每段约 0.4 秒，左右键可跳过，剧本强制移动只聚焦起点。[自动回合调度](../src/Game/Battle/BattleTurnController.cs#L96) · [战场回归](../tests/Battle/AiObjectiveChecks.cs)
- **单体治疗。** 按原版 `0x4395AE` 给负伤主目标的「医疗」「痊愈」「救护」分别打 50、55、60 分。`S_18` 裴仁基守备样本中，同侧目标剩 1 兵力，MP 充足时选「救护」，余 17 MP 时选「痊愈」，余 6 MP 时选「医疗」。[原版评分入口](../analysis/ghidra/annotations/movement.tsv#L45) · [重制检查](../tests/Battle/AiStrategyChecks.cs)
- **暗算。** 预计无法击破时，施术者缺兵力加 5 分，达到负伤门槛再加 10 分。`S_23` 谢天豹的固定随机样本中，兵力高于负伤门槛 1 点时选「陷阱」，达到门槛时选「暗算」。[原版评分入口](../analysis/ghidra/annotations/movement.tsv#L45) · [重制选策](../src/Core/Rules/Battle/BattleAiActions.cs#L88)
- **伤害估算落空。** 按原版 `0x4398A4` 保留 1 分基础分，再计算策略和范围修正。`S_23` 谢天豹对两格外的杨广估算「陷阱」时，命中率 70%、首抽 72，原版隔离评分仍保留 `1+10=11` 分。重制在同一受控条件下会选中「陷阱」。「濠壑」估算落空且没有附加目标时，若主目标相邻，范围扣分仍会让候选出局。实际施策另行抽样。[原版评分入口](../analysis/ghidra/annotations/movement.tsv#L45) · [重制检查](../tests/Battle/AiStrategyChecks.cs)
- **同分目标。** 普攻或同一策略的候选目标同分时，按施术或攻击位置的射程格序决定。开篇普攻与 `S_18`「痊愈」的北、东对照中，交换两人的部署站位后都选北格，评分较高的目标仍优先。策略保留既有的逐目标评分和抽数顺序，只在分数相等时比较射程格序。[原版正交遍历](../analysis/ghidra/annotations/movement.tsv#L22) · [重制射程格序](../src/Core/Rules/Combat/AttackCommand.cs#L23) · [重制检查](../tests/Battle/AiStrategyChecks.cs)
- **同名单位的行动位。** 「战备」「开导」「诫谕」检查选中目标自己的部署槽。`S_23` 受控样本中，友军伍云召移动后可成为目标，我军同名槽的行动位不参与判断。[原版可用性入口](../analysis/ghidra/annotations/combat.tsv#L61) · [重制目标检查](../src/Core/Rules/Combat/BattleStrategies.cs#L184)

## 奖励、旗标与事件

| 触发时点 | 当前行为 |
| --- | --- |
| 开场与部署 | `S_20` 的移动强化和 `S_29` 的交战槽写入后，剧本继续置旗标 520、529。`S_55` 分次部署保留先前登记的援军。`S_11` 在第三回合事件中公布胜利条件、置旗标 11。读档按入场时的分支恢复阵容，例如虎牢关的旗标 803。[剧本检查](../tests/Scripting/ScenarioChecks.cs) · [部署与读档](../tests/Campaign/DeploymentChecks.cs) |
| 行动结束 | `S_16` 单雄信没抽中再行动时，跳过该技能，后续事件照常检查。连续攻击按本次命令实际击破的人数结算辰屑和 MP，取消第二击也保留第一击的奖励。[再行动](reward-events.md#单雄信的再行动) · [连续攻击](reward-events.md#命令收尾与连续攻击) |
| 围攻击破收尾 | 重制选择在主攻或协攻击破围攻目标后结束围攻，未出手的协攻者保留行动。原版后续协攻仍出手，击倒同级普通敌军后零伤害的协攻仍得 32 点人物经验、1 点武器经验（倍率 100%）。[重制规则](reward-events.md#围攻协攻的资格和行动位) · [原版定点验证](reward-events.md#原版围攻经验) |
| 怯力与被动迎敌落点 | 怯力使 AI 的可攻击落点表为空。受控 `S_22` 中，健康的被动迎敌单位 246 留在 `(26,17)`，没有行动位，因此跳过本次落点轮询。解除怯力后，同一站位下它移动至 `(24,18)` 并选中管毅。墨阳剑始终由我方触发。[原版有效射程](../analysis/ghidra/annotations/movement.tsv) · [重制检查](../tests/Battle/AiObjectiveChecks.cs) |
| 取消选点与撤回命令 | 原版在退出范围预览、取消选点或撤回命令后仍按部队当时所在格轮询剧本。重制此前跳过这步，可能漏掉脚下的拾取奖励和旗标，现已补齐。[原版轮询](../analysis/ghidra/annotations/phase.tsv#L77) · [事件处理](../src/Core/Rules/Battle/BattleEvents.cs#L216) |
| 退场与胜负 | 同关切场、战斗胜利和败北分别处理。退场对白、落点奖励及本段旗标在切场前完成，包括 `S_16` 的祭品、`S_22` 的墨阳剑和 `S_44` 的内城秘藏。缺少单挑参战者时跳过该场单挑，继续执行后续指令。[击破、退场与切场](reward-events.md#击破退场与切场) · [单挑结算](../src/Core/Rules/Scripting/BattleScript.cs) |
| 辰屑秘藏与全歼同轮 | 原版在最后一敌退场后优先选中胜利段，脚下的辰屑及拾取旗标可能漏掉。重制把单格触发、一次领取的辰屑加料 `EV[3007..3009]` 纳入落点优先处理。`S_47`、`S_48` 秘藏 2、3 都验证了玩家和电脑友军击破最后一敌时先退场、再领秘藏并置旗、最后结算胜利；`S_48` 胜利自身的 2 点奖励照常到账。[原版事件选节](../analysis/ghidra/annotations/interpreter.tsv) · [重制拾取回归](../tests/Battle/PickupChecks.cs) |
| 战果与跨关 | 核心统一结算酬金、物品和能力。武具保留等级与经验，满仓时逐件处置。图鉴随剧情授物、战利品和直接授装登记。[库存与酬金](reward-events.md#库存酬金与系统记录) · [过关存档](presentation-and-campaign.md#s_15-的过关存档与-r_16-接续) |

## 兼容取舍

- **AI「战备」与「暗杀」。** 原版「战备」可以选中仍处于混乱或迷失的已行动队友。重制按自动行动资格筛选目标，避免为本轮仍无法行动的队友花费 56 MP。原版重复「暗杀」会把倒数重新设为 2。重制 AI 等待有效标记兑现，原施术者退场、标记已经失效时允许重新施放。玩家可以从命令菜单按原行为选人。[战备回归](../tests/Combat/ReactivationChecks.cs) · [暗杀回归](../tests/Combat/AssassinationChecks.cs)
- **部署与剧情。** `S_04` 给同时出阵的王伯当与鲁明星各用一个撤退旗标。`S_36` 姜松按低于 20 级、20–39 级和 40 级以上（含 40）分别使用兵种 6、7、8，临时友军配箭袖氅，已入队者保留玩家配装。`S_40` 用本关阵型补足缺少的站位；`S_45` 妖风抽不到合法目标时继续执行后续指令。[名单与撤退事件](reward-events.md#部署与撤退事件) · [关卡处理](../src/Core/Original/ScenarioCorrections.cs)
- **战斗与成长。** 重制沿用 70 级硬上限。苏烈的「逐影随行咒」在 AI 搜索和实际施策时都扩展射程，四格选敌对 `S_50` 走位与难度的影响待评估。只剩迷失单位时，玩家可以结束回合。[等级上限](battle-rules.md#跨过七十级的经验结算) · [苏烈的选策射程](battle-rules.md#苏烈的-ai-选策射程) · [迷失与结束回合](battle-rules.md#迷失单位与结束回合)
- **存档与随机数。** 战斗和致命台词共用随机序列，读档恢复保存时的状态。重制先校验整份存档再切换会话。宝物与结局保存在 `Niuniu.wa`，环境设定另存 `settings.cfg`，避免覆盖结局记录。[存档与随机数](presentation-and-campaign.md#原版槽位的文件与读档随机数) · [结局与设置](presentation-and-campaign.md#结局记录与环境设置)
- **演出。** 踏破连营即使因麻痹中止也恢复战场亮度。结局影片允许手动跳过。`S_44` 血手飞钹统一用有效矩形播放闪区和施加减益。[麻痹收尾](presentation-and-campaign.md#踏破连营的麻痹收尾) · [影片跳过](presentation-and-campaign.md#原版影片跳过) · [血手飞钹](presentation-and-campaign.md#玄女神刀与血手飞钹)

## 验证入口

从仓库根目录运行。日常构建使用 `dotnet build Wagang.sln`。核心回归单独使用 `dotnet run --project tests/Wagang.Tests.csproj`，可在命令末尾追加下表参数。原版目录默认为 `game/`，也可显式指定，如 `-- D:\Games\Wagang --combat`。

| 核心回归范围 | 追加参数 |
| --- | --- |
| 首战部署、单挑经验与开场状态 | 无 |
| 战场命令、AI、拾取与首战分支 | `-- --battle` |
| 攻击、策略、人物技能与成长 | `-- --combat` |
| 剧本解码与指令 | `-- --scenarios` |
| 商店、仓库和跨关，含生成战役起点的首战分支 | `-- --campaign` |
| 系统记录与自动存档 | `-- --saves` |
| 全部核心回归 | `-- --scripts` |

Godot 演出检查使用已构建的游戏。

| 演出范围 | 命令 |
| --- | --- |
| 开场音频 | `godot --headless --path src --fixed-fps 60 --script ../tests/opening_audio.gd -- --battle-opening` |
| 战场界面与悬停预报 | `godot --path src --fixed-fps 60 --script ../tests/presentation.gd -- --skip-opening` |
| 标题与序章窗口 | `godot --path src --fixed-fps 60 --script ../tests/window_layout.gd` |
| 战场缩小图与窗口位置恢复 | `godot --path src --fixed-fps 60 --script ../tests/window_layout.gd -- --skip-opening` |
| 地图倍率、窗口调整与镜头居中 | `godot --headless --path src --fixed-fps 60 --script ../tests/window_layout.gd -- --skip-opening` |
