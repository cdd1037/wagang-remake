# 实现进度与待办

连续核心回归从 `R_00` 序章推进到第五战，两条胜利路线均接续 `R_05`。全 117 份发行剧本、8,135 个段落各有一条执行路径，58 个战场各有一组建场和读档样本。后期关卡另有定点回归，逐关连续游玩仍从 `R_05` 继续验证。[剧本回归](../tests/Scripting/ScenarioChecks.cs) · [战役与部署回归](../tests/Campaign/)

## 战役回放

以下样本对照直接继续和过关读档，核对下一剧本、旗标、队伍、装备、金钱和材料。

| 路线 | 核对结果 |
| --- | --- |
| `R_05` 至 `S_17` | 重放 `R_06` 的离开后同意、离开后拒绝、主动搜索三路，核对 `R_08/R_09` 连续单挑的选招、收尾和保存许可。检查 `S_12` 延期后第十回合的忍者、`S_16` 援军与缩短上限、`S_17` 的三条撤退线。皇城三路及撤退门槛已有定点证据。[皇城选项](../analysis/ghidra/EEX.md#菜单选择与确认应答) · [撤退门槛](../analysis/ghidra/EEX.md#战场字段跳表与-s_17-撤退门槛) · [回合上限](reward-events.md#回合上限与超时退场) |
| `S_24 → R_25`、`R_36 → S_36` | 对照取到和错过太极旌后的魏征转职。从实际领镜、交接走到薛凤池原地首法击破杨林，核对印绶、条件授杖和旗标 63。[转职分支](../analysis/ghidra/ScenarioAudit.md#太极旌到魏征转职) · [六军镜定点样本](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) |
| `R_40 → R_41/R_46`、`S_39 → R_53/R_54` | 交仙果后追踪 884、柴绍好感与单雄信入队。由诈开北门跟到皇宫分流，再从支援战回到 `R_54`，核对属性、评级和结局。[仙果与 884](reward-events.md#r_40-提供仙果与旗标-884) · [后期分流与支援战](../analysis/ghidra/ScenarioAudit.md) |

## 奖励、旗标与事件

| 风险 | 当前处理与验证边界 |
| --- | --- |
| 同轮歼敌可能跳过拾取，旧全歼记录可能让援军刚到就发奖 | 先发落点奖励、写旗标，再进已识别的胜利出口。`S_16` 完胜检查当前在场敌军，保留四路主将退兵出口。拾取回归覆盖全歼、单色清场和子块胜利，`S_16` 已对照直接继续和读档。[拾取时序](reward-events.md#击破退场与切场) · [完胜修正](reward-events.md#s_16-原版完胜判定缺陷) |
| 扩展整数与胜败寄存器混用，或确认框覆盖上一次菜单选择 | 重制已分开存储。`S_28` 可以继续灭火，`S_18` 的暂存值 4 不会提前触发战果与 618。`R_06` 拒绝前往客栈时保留离开选项，避免误写 190、10 及进入禁军单挑。[胜败寄存器](../analysis/ghidra/EEX.md#战场胜败寄存器与剧本整数) · [皇城分支](../analysis/ghidra/EEX.md#菜单选择与确认应答) |
| 零血量单位重复提供击破经验，或首击退场后漏算辰屑、回气与剧本奖品 | 围攻和连续攻击按实际击破结算。六军镜取消第二击仍保留首击所得，`S_36` 定点覆盖原地首法击破时发奖并写 63。引导攻击的经验差还需自然战例。[命令收尾](reward-events.md#命令收尾与连续攻击) · [引导与连续施策](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) |
| 阶段入口过早清退、额外轮询，或混乱／迷失单位保留旧击破信号 | 友军入口延后清退，我军、敌军入口清退后进入阶段效果。混乱、迷失也清 `EV[10]` 并扫描清退。定点验证 `S_48` 援军和旗标 26 的时点，`S_06/S_07/S_52` 尚待自然战例。[发行条件](../analysis/ghidra/RemakeFeasibility.md#可直接使用的发行条件) · [时序回归](../tests/Scripting/BattleTimingChecks.cs) |
| 原版 `S_45` 妖风只剩友军可触发时会反复重抽 | 无合格单位即结束本节，保留 40、41，后续反水事件满足条件仍置 42。[妖风空候选](../analysis/ghidra/RandomTargetAudit.md) |
| 部署配装与火焰地形可能改变击破、奖励或触发时机 | 三级普通武具满级经验归一，首次配装后补满血量和 MP。回归覆盖 `S_06` 武魁和 `S_50` 苏烈。武魁开场少血会使印绶及旗标 52、726 提前结算。点火格不可通行，反复点火与战中读档有回归。[部署回归](../tests/Campaign/DeploymentChecks.cs) · [火焰回归](../tests/Scripting/ScenarioChecks.cs) |
| 保存过早或游标、伴随档异常可能改变后续事件 | `S_15` 在奖品和 615 结算后保存，读档接同一段 `R_16`。`R_08` 的段内续跑仅验证一个临时开放保存的选招点；原版城镇缺 E 档仍可能报告成功。若扩展段内保存或导入原版挂起档，需覆盖 `R_01` 的文字偏移样本。[过关接续](presentation-and-campaign.md#s_15-的过关存档与-r_16-接续) · [原版城镇档](../analysis/ghidra/TownSaveAudit.md) · [原版游标边界](../analysis/ghidra/RemakeFeasibility.md#剧本文字与存档续跑位置) |
| 战后剧本在单幕结束时退回，阻断后续场景 | `R_01:0xC6C` 的「请继续玩赏」位于第一幕末尾，之后还有四幕。界面沿已提交的剧情检查点接续各幕，最后按剧本进入 `S_01`。[发行剧本](../game/R_01.wagan) · [剧情接续](../src/Game/Story/StoryController.cs#L113) |
| 房间随机种子会改变额外材料类别 | 原版以时钟重置，重制沿用战役随机状态。待复查 `R_36` 的固定和额外辰屑出口，核对扣款和天／地／人三类入账。[随机入口](../analysis/ghidra/RemakeFeasibility.md#房间事件随机种子与辰屑交易) |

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

日常按改动范围选最小验证。纯文档或注释改动只检查差异。改伤害计算可只跑 `--combat`，改存档可只跑 `--saves`，改界面可只跑下表中受影响的 Godot 检查。只有定点检查无法覆盖影响范围，或用户明确要求时，才使用 `--all`。

在仓库根目录用 PowerShell 运行。核心回归默认读取 `game/`，也可传入原版目录，例如 `.\test.ps1 'D:\Games\Wagang' --combat`。

```powershell
.\test.ps1 --combat                   # 只验证战斗计算
.\test.ps1 --assets                   # 原版按条目读取与解码
.\test.ps1                            # 首战快检
.\test.ps1 --combat --saves           # 按改动组合测试组
.\test.ps1 --all                      # 完整核心回归
.\test.ps1 --help                     # 查看参数
```

快检覆盖首战部署、单挑经验和开场状态。`--battle`、`--combat`、`--scenarios`、`--campaign`、`--saves` 分别检查战场、战斗计算、剧本、战役和存档，可组合使用。也可直接运行 `dotnet run --project tests/Wagang.Tests.csproj -- --all`。[参数分派](../tests/Program.cs)

原版资源改动用 `--assets`。它对照头像、宝物和策略图片的逐条读取，核对兵模表及演出的内容。兵模外层 ZIP 采用整段 deflate，读取靠后的条目仍须解压前缀；前缀按需缓存，不重复解压。地图等确实要使用的整张画面仍一次解码。

战场 AI 用例在 [`tests/Battle/Ai`](../tests/Battle/Ai/)，物攻与策略用例分别在 [`tests/Combat/Physical`](../tests/Combat/Physical/) 和 [`tests/Combat/Strategies`](../tests/Combat/Strategies/)。共享夹具与临时存档工具见 [`tests/Support`](../tests/Support/)，图形和音频检查见 [`tests/Godot`](../tests/Godot/)。

验证 Godot 界面或音频前，先执行 `dotnet build Wagang.sln`。

| Godot 检查 | 构建后的运行命令 |
| --- | --- |
| 开场音频 | `godot --headless --path src --fixed-fps 60 --script ../tests/Godot/opening_audio.gd -- --battle-opening` |
| 战场界面与预测 | `godot --path src --fixed-fps 60 --script ../tests/Godot/presentation.gd -- --skip-opening`。部队简报和预测按正常战场窗口尺寸验证。 |
| 标题与序章窗口 | `godot --path src --fixed-fps 60 --script ../tests/Godot/window_layout.gd` |
| 战场窗口、缩小图与镜头 | `godot --path src --fixed-fps 60 --script ../tests/Godot/window_layout.gd -- --skip-opening`。加 `--headless` 可单独检查缩放、尺寸和镜头。 |
