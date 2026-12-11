# 实现进度与待办

序章到首战的旗标继承有 Godot 定点回放。核心回归从首战推进到第五战，两条胜利路线均接续 `R_05`。剧本检查解码全部 117 份发行剧本的 8,135 个段落，并核对相对跳转。58 个战场各有建场和读档样本。后期关卡另有定点回归，逐关连续游玩仍从 `R_05` 继续验证。[剧本回归](../tests/Scripting/ScenarioChecks.cs) · [战役与部署回归](../tests/Campaign/)

## 战役回放

以下样本对照直接继续和过关读档，核对下一剧本、旗标、队伍、装备、金钱和材料。

| 路线 | 核对结果 |
| --- | --- |
| `R_05` 至 `S_17` | 重放 `R_06` 的离开后同意、离开后拒绝、主动搜索三路，核对 `R_08/R_09` 连续单挑的选招、收尾和保存许可。检查 `S_12` 延期后第十回合的忍者、`S_16` 援军与缩短上限、`S_17` 的三条撤退线。皇城三路及撤退门槛已有定点证据。[皇城选项](../analysis/ghidra/EEX.md#菜单选择与确认应答) · [撤退门槛](../analysis/ghidra/EEX.md#战场字段跳表与-s_17-撤退门槛) · [回合上限](reward-events.md#回合上限与超时退场) |
| `S_24 → R_25`、`R_36 → S_36` | 对照取到和错过太极旌后的魏征转职。从实际领镜、交接走到薛凤池原地首法击破杨林，核对印绶、条件授杖和旗标 63。[转职分支](../analysis/ghidra/ScenarioAudit.md#太极旌到魏征转职) · [六军镜定点样本](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) |
| `R_40 → R_41/R_46`、`S_39 → R_53/R_54` | 交仙果后追踪 884、柴绍好感与单雄信入队。由诈开北门跟到皇宫分流，再从支援战回到 `R_54`，核对属性、评级和结局。[仙果与 884](reward-events.md#r_40-提供仙果与旗标-884) · [后期分流与支援战](../analysis/ghidra/ScenarioAudit.md) |

## 战役接续排查

正式入口、存读档和战斗结束共用战役接续流程。战场执行到结算结束后交还控制，战役按状态进入剧情、恢复战中档、返回标题或退出。[战役接续](../src/Game/CampaignFlow.cs) · [标题入口](../src/Game/Interface/TitleMenu.cs)

| 核对路径 | 处理结果 |
| --- | --- |
| 序章与城镇待输入 | Esc 在演出中快进，等待点击人物或出征时留在当前场景。此前 Esc 会结束等待，序章退回标题，城镇可能重新显示上一战场。[输入分派](../src/Game/Battle/BattleInput.cs) · [城镇接续](../src/Game/Story/StoryController.cs) |
| 战胜、过关档与出征失败 | 实时胜利先执行剧本结算与段尾旗标，再询问保存并继续。过关档直接进入其已保存的剧情位置。取消自动接续的选将或无法进入下一战时保留检查点，在过渡画面提供重试或返回标题。[战场结算](../src/Core/Rules/Scripting/BattleScript.cs) · [过关接续](../src/Game/CampaignFlow.cs) |
| 战败与片尾 | 战场败北和剧情 `0x6A` 共用再玩提示，`0x0F` 登记结局后播片尾并退出。发行版的 `0x0F` 共见于 `R_08`、`R_53` 和 `R_54` 四处，走同一出口。标题普通读档和快读也接收退出结果，结束时无需重建标题菜单。[原版片尾](../analysis/ghidra/annotations/dialogs.tsv) · [剧情出口](../src/Game/Story/StoryController.cs) |
| 城镇与战场互相读档 | 保存位置随档恢复。读档绑定失败时尝试恢复原会话，战场保留原镜头；城镇沿原已提交检查点恢复。[读档分派](../src/Game/Interface/SaveMenu.cs) · [绑定与恢复](../src/Game/CampaignFlow.cs) |
| 独立战场测试 | 开发入口单独启动首战，结束后可重开本场，使用隔离的存档、设置和系统记录。正式游戏从标题进入。[测试入口](../src/Game/Battle/BattleTest.cs) · [数据目录](../src/Game/UserData.cs) |

Godot 无界面回放覆盖标题开局、序章与城镇按 Esc、`S_00 → R_01 → S_01` 的实时和过关档接续、`R_04` 城镇读档、`S_05` 选将取消与重试、下一战缺失、坏档、战败确认、标题快读 `R_08` 至片尾退出，以及独立战场。部分样本从受控检查点开始。

## 奖励、旗标与事件

| 风险 | 当前处理与验证边界 |
| --- | --- |
| 同轮歼敌可能跳过拾取，旧全歼记录可能让援军刚到就发奖 | 先发落点奖励、写旗标，再进已识别的胜利出口。`S_16` 完胜检查当前在场敌军，保留四路主将退兵出口。拾取回归覆盖全歼、单色清场和子块胜利，`S_16` 已对照直接继续和读档。[拾取时序](reward-events.md#击破退场与切场) · [完胜修正](reward-events.md#s_16-原版完胜判定缺陷) |
| 扩展整数与胜败寄存器混用，或确认框覆盖上一次菜单选择 | 重制已分开存储。`S_28` 可以继续灭火，`S_18` 的暂存值 4 不会提前触发战果与 618。`R_06` 拒绝前往客栈时保留离开选项，避免误写 190、10 及进入禁军单挑。[胜败寄存器](../analysis/ghidra/EEX.md#战场胜败寄存器与剧本整数) · [皇城分支](../analysis/ghidra/EEX.md#菜单选择与确认应答) |
| 零血量单位重复提供击破经验，或首击退场后漏算辰屑、回气与剧本奖品 | 围攻和连续攻击按实际击破结算。六军镜取消第二击仍保留首击所得，`S_36` 定点覆盖原地首法击破时发奖并写 63。引导攻击的经验差还需自然战例。[命令收尾](reward-events.md#命令收尾与连续攻击) · [引导与连续施策](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) |
| 阶段入口过早清退、额外轮询，或混乱／迷失单位保留旧击破信号 | 友军入口延后清退，我军、敌军入口清退后进入阶段效果。混乱、迷失也清 `EV[10]` 并扫描清退。定点验证 `S_48` 援军和旗标 26 的时点，`S_06/S_07/S_52` 尚待自然战例。[发行条件](../analysis/ghidra/RemakeFeasibility.md#可直接使用的发行条件) · [时序回归](../tests/Scripting/BattleTimingChecks.cs) |
| 原版 `S_45` 妖风只剩友军可触发时会反复重抽 | 无合格单位即结束本节，保留 40、41，后续反水事件满足条件仍置 42。[妖风空候选](../analysis/ghidra/RandomTargetAudit.md) |
| 部署配装与火焰地形可能改变击破、奖励或触发时机 | 三级普通武具满级经验归一，首次配装后补满血量和 MP。回归覆盖 `S_06` 武魁和 `S_50` 苏烈。武魁开场少血会使印绶及旗标 52、726 提前结算。点火格不可通行，反复点火与战中读档有回归。[部署回归](../tests/Campaign/DeploymentChecks.cs) · [火焰回归](../tests/Scripting/TerrainScriptChecks.cs) |
| 保存过早或游标、伴随档异常可能改变后续事件 | `S_15` 在奖品和 615 结算后保存，读档接同一段 `R_16`。`R_08` 的段内续跑仅验证一个临时开放保存的选招点；原版城镇缺 E 档仍可能报告成功。若扩展段内保存或导入原版挂起档，需覆盖 `R_01` 的文字偏移样本。[过关接续](presentation-and-campaign.md#s_15-的过关存档与-r_16-接续) · [原版城镇档](../analysis/ghidra/TownSaveAudit.md) · [原版游标边界](../analysis/ghidra/RemakeFeasibility.md#剧本文字与存档续跑位置) |
| 战后剧本在单幕结束时退回，阻断后续场景 | `R_01:0xC6C` 的「请继续玩赏」位于第一幕末尾，之后还有四幕。界面沿已提交的剧情检查点接续各幕，最后按剧本进入 `S_01`。[发行剧本](../game/R_01.wagan) · [剧情接续](../src/Game/Story/StoryController.cs) |
| 登记结局后误回上一战场 | `R_08` 两处同意和初尘离开的选项均置旗标 161，下一幕在 `0x1DB92` 登记结局 1。原版 `wagan.wa:0x42B7C6` 播完演职员画面后关闭游戏。重制提交剧情后执行同一退出流程。读取旧版误留的已结束战役档时回标题。[发行剧本](../game/R_08.wagan) · [原版片尾处理](../analysis/ghidra/annotations/dialogs.tsv) · [重制结局退出](../src/Game/Story/StoryController.cs) |
| 房间随机种子会改变额外材料类别 | 原版以时钟重置，重制沿用战役随机状态。待复查 `R_36` 的固定和额外辰屑出口，核对扣款和天／地／人三类入账。[随机入口](../analysis/ghidra/RemakeFeasibility.md#房间事件随机种子与辰屑交易) |
| 早期剧情单挑的耐力奖励可能漏发 | `R_07` 两段胜利在经验 39 → 40 时只写旗标 1240（`0x340D4`、`0x62CE4`）。`R_08` 的同档奖励要求 1239 已置且 1240 未置，升档发生在 `R_07` 时，后续胜利不会补发基础体力 +10 和物品 101。已按发行剧本定点复算两个分支和 `R_08` 对照，正常路线待实机回放。`R_00:0x57A5` 和 `R_04:0xC4CE` 的「体力上限增加」代表分支使用属性 7，重制在 R 剧情忽略该属性的写入，待复核早期各档提示及奖励。[R_07](../game/R_07.wagan) · [R_08](../game/R_08.wagan) · [属性写入](../src/Core/Rules/Scripting/ScriptCommands.cs#L152) |

## 实机验收

- **读档与城镇。** 核对取消、坏档、败北回标题和回合末读档。分别从标题、城镇、战中恢复 `R_44`，以 253、254、255 件补气酒触发返赠，记录两种提示、库存与旗标 34。确认武将能力页和换装面板的宿痕加成一致。[城镇赠礼](reward-events.md#消耗品达到上限时的赠礼) · [宿痕回归](../tests/Combat/OfficerTalentChecks.cs)
- **画面与输入。** 在 100% 和 150% DPI 核对 `R_00:0x378/0x494` 的压暗与正常、快进两种播放。跨屏、缩放和拖动缩小图后检查命中格及弹窗；用较大阵容核对候选格、排序和槽框。检查检索未执行部队在换回合、读档和仅剩混乱或迷失时的行为。[窗口证据](../analysis/ghidra/UI.md) · [出征排序](../analysis/ghidra/RemakeFeasibility.md#出征候选排序) · [未执行部队检索](../analysis/ghidra/RemakeFeasibility.md#检索未执行部队的名单与读档)
- **剧情与声音。** 重放 `R_04` 盛彦师走位、`R_12` 士兵右缘退场和 `R_54` 房间图 34 的两种图组。录制最小化、同曲续播、单挑收尾、逐目标受击与升级。对照八阵图镜头、光环、1 点血量的毒伤、锻造、围攻、鬼门刀和 13 种剧本动作。[房间行走](../analysis/ghidra/RemakeFeasibility.md#房间行走的终点与读档落位) · [片尾图组](../analysis/ghidra/RemakeFeasibility.md#r_54-片尾图组) · [演出时序](presentation-and-campaign.md#战斗与角色技能演出)
- **自然战局。** 记录 `S_03/S_22/S_48` 友军落点、怯力和改令，`S_50` 苏烈扩展射程后的目标及抽数，`S_45` 回马枪两步拐弯时的落格。威震八荒待确认出手期间归零的自然触发；扬州五维 9999 异常待收集前后同槽档。[战斗核查](../analysis/ghidra/BattleAudit.md) · [AI 候选抽样](../analysis/ghidra/RemakeFeasibility.md#ai-选策的候选抽样顺序) · [回马枪](../analysis/ghidra/RemakeFeasibility.md#回马枪选侧格时的占位) · [扬州宿痕](../analysis/ghidra/ScarResearch.md)

## 兼容取舍

- 剧情单挑的管毅在 10、25、40、60、80 胜后的下一场各多一格开场血量。重制修正 26 段旧配置，并保留各段技能习得、对手血格和剧情特设血量。[耐力核查](../analysis/ghidra/SpiritDuelAudit.md#耐力升级与开场血格门槛) · [剧本修正](../src/Core/Original/ScenarioCorrections.cs)
- 战斗取舍随对应规则记录，包括九级宝物策略经验、70 级上限、苏烈 AI 射程和盖马三锤。地图和剧本修正集中在发行数据补丁。[战斗规则](battle-rules.md) · [剧本修正](../src/Core/Original/ScenarioCorrections.cs)
- 存档列表暂显示主将等级，原版显示均级。胜利在场次数暂未保存，尚未发现发行剧本依赖它发奖或置旗。未用 EEX 指令、四神策略及「天魔／弱杀」的发行入口见核查记录。[等级栏](../analysis/ghidra/RemakeFeasibility.md#保存列表等级) · [胜利计数](../analysis/ghidra/RemakeFeasibility.md#胜利在场计数与人物存档) · [发行指令](../analysis/ghidra/EEX.md#发行剧本未使用的-eex-指令) · [策略与异术](battle-rules.md#武将异术)
- 尉迟恭十三节钢鞭的即退触发率待评估。发行 `S_44` 的门槛为目标编号至少 210，供养一、二阶 20%，三、四阶 40%，攻略写 3%。[发行证据](../analysis/ghidra/SpiritDuelAudit.md#十三节钢鞭的退场顺序)

## 验证入口

日常按改动范围选最小验证。纯文档或注释改动只检查差异。改界面时先用 `dotnet build Wagang.sln` 构建，再按上面的实机验收项复查受影响的画面和输入。只有定点检查无法覆盖影响范围，或用户明确要求时，才使用 `--all`。

在仓库根目录运行核心回归。默认读取 `game/`，也可在测试组选项前传入原版目录。

```powershell
dotnet run --project tests                               # 首战快检
dotnet run --project tests -- --combat --saves           # 战斗计算与存档
dotnet run --project tests -- 'D:\Games\Wagang' --assets # 指定素材目录
dotnet run --project tests -- --help                     # 查看所有测试组
```

快检覆盖首战部署、单挑经验和开场状态。`--battle`、`--combat`、`--scenarios`、`--campaign`、`--saves`、`--assets` 分别检查战场、战斗计算、剧本、战役、存档和素材，可组合使用。`--campaign` 取一条首战胜利路线接续后续关卡，`--battle` 覆盖首战的八条援军分支及教学、败北和奖励。[参数分派](../tests/Program.cs)
