# 实现进度与待办

**连续回归已打到第五战，下一段从 `R_05` 接着验证。** 全部 58 个战场都有建场和读档样本。117 份发行剧本的 8,135 个段落均已解码并检查相对跳转。后期关卡的定点样本见下表。[剧本检查](../tests/Scripting/ScenarioChecks.cs) · [战役检查](../tests/Campaign/)

## 战役回放

| 覆盖方式 | 已跑通的路线 |
| --- | --- |
| Godot 序章回放 | 从标题开局，核对选项、轩辕神枪、图鉴与解锁旗标进入首战。[序章抉择](campaign/flow-and-saves.md#序章抉择和授枪) |
| 核心连续回归 | 首战拾取、伏兵与断后 → 第二战护送家眷 → 青峰山东突围／守山口 → 汾水双开场 → 牛头沟选将。第五战逃离和击退孙家兄弟都接 `R_05`，击退路线另得印绶。[首战](../tests/Battle/FirstBattleChecks.cs) · [跨关](../tests/Campaign/CampaignChecks.cs) |
| `R_05` 至 `S_17` 定点 | 皇城三路，`R_08/R_09` 连续单挑的选招、收尾和保存。战场覆盖 `S_12` 延期后的第十回合忍者、`S_16` 援军与缩短上限、`S_17` 三条撤退线。[皇城分支](../analysis/ghidra/EEX.md#菜单选择与确认应答) · [撤退门槛](../analysis/ghidra/EEX.md#战场字段跳表与-s_17-撤退门槛) |
| 中后期定点 | `S_24 → R_25` 对照取得／错过太极旌后的魏征转职。`R_36 → S_36` 从领镜、交接走到原地首法击破杨林，核对印绶、条件授杖与 63。[转职](../analysis/ghidra/ScenarioAudit.md#太极旌到魏征转职) · [六军镜](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) |
| 后期分流定点 | `R_40 → R_41/R_46` 追踪仙果、884、柴绍好感与单雄信入队。`S_39 → R_53/R_54` 从诈开北门到皇宫分流、支援战返回，核对属性、评级和结局。[仙果与 884](campaign/rewards.md#r_40-提供仙果与旗标-884) · [分流剧本](../analysis/ghidra/ScenarioAudit.md) |

### 战役接续排查

Godot 无界面回放覆盖标题、序章与城镇按 Esc、`S_00 → R_01 → S_01` 的直接继续／过关档、`R_04` 跨场景读档、`S_05` 选将取消与重试、下一战缺失、坏档、败北确认、标题快读 `R_08` 到片尾及独立首战。部分样本从受控检查点开始。比较两条续跑路线时核对剧本位置、旗标、队伍、装备、现金和材料。[战役接续与恢复](campaign/flow-and-saves.md) · [独立测试入口](README.md#独立战场测试)

## 奖励、旗标与事件

### 待复核

| 触发条件 | 已知结果与下一步 |
| --- | --- |
| `R_07` 单挑经验从 39 升到 40 | 两段胜利（`0x340D4`、`0x62CE4`）只置 1240。`R_08` 同档奖励要求已置 1239 且未置 1240，后续胜利不会补发基础体力 +10 和物品 101。两个分支已定点复算，待走正常路线。另核对 `R_00:0x57A5`、`R_04:0xC4CE` 等「体力上限增加」提示，重制在 R 剧情忽略对应的属性 7 写入。[R_07](../game/R_07.wagan) · [R_08](../game/R_08.wagan) · [属性写入](../src/Core/Rules/Scripting/ScriptCommands.cs#L152) |
| `R_36` 房间材料交易 | 原版按时钟重置随机种子，重制沿用战役随机状态。待查固定和额外辰屑两个出口的扣款与天／地／人三类入账。[随机入口](../analysis/ghidra/RemakeFeasibility.md#房间事件随机种子与辰屑交易) |
| 击破、清退与援军 | 引导攻击的经验差仍需自然战例。`S_48` 援军与旗标 26 已定点验证，`S_06/S_07/S_52` 仍需核对阶段清退和剧本轮询的先后。[引导攻击](../analysis/ghidra/BattleAudit.md#引导攻击与原地连续施策的收尾) · [发行条件](../analysis/ghidra/RemakeFeasibility.md#可直接使用的发行条件) |
| 剧本段内恢复 | `R_08` 仅验证一个临时允许保存的选招点，原版城镇缺 E 档仍可能报告成功。若扩展段内保存或导入原版挂起档，须覆盖 `R_01` 的文字偏移样本。[城镇档](../analysis/ghidra/TownSaveAudit.md) · [原版游标](../analysis/ghidra/RemakeFeasibility.md#剧本文字与存档续跑位置) |

### 已有定点回归

| 已处理的风险 | 区分分支的样本 |
| --- | --- |
| 原版存档导入后续跑中断 | `S_37` 主将编号为 `0xFFFF`，读档定位镜头曾因查不到人物而中断。修复后回退到在场友方，实机复查麒麟峪第 8 回合。56 组本地原版档均通过转换和回读，覆盖 52 个战中档、2 个城镇档和 2 个过关档。另从 7 号城镇档选将进入麒麟峪，20、57 号过关档分别推进 `R_38`、`R_08` 首段。不同发行版本与后续分支仍待复核。[导入限制](campaign/flow-and-saves.md#导入原版存档) · [镜头定位](../src/Game/GameShell.cs) · [存档检查](../tests/Persistence/OriginalSaveChecks.cs) |
| 清场抢先结算胜利 | 全歼、单色清场、子块胜利均先拾取。`S_16` 援军仍在场时对照直接继续与读档。[拾取与完胜](campaign/rewards.md#击破退场与切场) |
| 暂存值改变剧情出口 | `S_28` 点火后可灭火，`S_18` 暂存值 4 不触发战果与 618。`R_06` 拒去客栈保留离开选项，避免误写 190、10 与进入禁军单挑。[胜败寄存器](../analysis/ghidra/EEX.md#战场胜败寄存器与剧本整数) · [菜单与确认](../analysis/ghidra/EEX.md#菜单选择与确认应答) |
| 击破、清退或空抽影响奖励 | 围攻、连续攻击按实际击破计奖，六军镜取消第二击仍保留辰屑机会与回气。`S_48` 覆盖清退时点，混乱／迷失也清 `EV[10]`。`S_45` 妖风无合格单位即结束，保留 40、41，后续仍可置 42。[命令收尾](campaign/rewards.md#命令收尾与连续攻击) · [阶段时序](../analysis/ghidra/BattleAudit.md#自动阶段的清退与-ev10) · [妖风](../analysis/ghidra/RandomTargetAudit.md) |
| 初始血量或地形改变触发时点 | `S_06` 武魁开场少血会提前发印绶、置 52 和 726。首次配装后补满血量与 MP，三级普通武具满级经验归一，另有 `S_50` 苏烈样本。点火格阻断通行，覆盖重复点火与战中读档。[部署](../tests/Campaign/DeploymentChecks.cs) · [火焰](../tests/Scripting/TerrainScriptChecks.cs) |
| 过关档漏记奖品或旗标 | `S_15` 保存后与直接继续执行 `R_16` 同一段剧情。[发奖与读档对照](campaign/flow-and-saves.md#s_15-的过关存档与-r_16-接续) |

## 实机验收

- **读档与城镇。** 核对取消、坏档、败北回标题和回合末读档。分别从标题、城镇、战中恢复 `R_44`，以 253、254、255 件补气酒触发返赠，记录两种提示、库存与旗标 34。确认武将能力页和换装面板的宿痕加成一致。[城镇赠礼](campaign/rewards.md#消耗品达到上限时的赠礼) · [宿痕回归](../tests/Combat/OfficerTalentChecks.cs)
- **画面与输入。** 在 100% 和 150% DPI 核对 `R_00:0x378/0x494` 的压暗与正常、快进两种播放。跨屏、缩放和拖动缩小图后检查命中格及弹窗；用较大阵容核对候选格、排序和槽框。检查检索未执行部队在换回合、读档和仅剩混乱或迷失时的行为。[窗口证据](../analysis/ghidra/UI.md) · [出征排序](../analysis/ghidra/RemakeFeasibility.md#出征候选排序) · [未执行部队检索](../analysis/ghidra/RemakeFeasibility.md#检索未执行部队的名单与读档)
- **剧情与声音。** 重放 `R_04` 盛彦师走位、`R_12` 士兵右缘退场和 `R_54` 房间图 34 的两种图组。录制最小化、同曲续播、单挑收尾、逐目标受击与升级。对照八阵图镜头、光环、1 点血量的毒伤、锻造、围攻、鬼门刀和 13 种剧本动作。[房间行走](../analysis/ghidra/RemakeFeasibility.md#房间行走的终点与读档落位) · [片尾图组](../analysis/ghidra/RemakeFeasibility.md#r_54-片尾图组) · [演出时序](client/presentation.md#战斗与角色技能演出)
- **自然战局。** 记录 `S_03/S_22/S_48` 友军落点、怯力和改令，`S_50` 苏烈扩展射程后的目标及抽数，`S_45` 回马枪两步拐弯时的落格。威震八荒待确认出手期间归零的自然触发；扬州五维 9999 异常待收集前后同槽档。[战斗核查](../analysis/ghidra/BattleAudit.md) · [AI 候选抽样](../analysis/ghidra/RemakeFeasibility.md#ai-选策的候选抽样顺序) · [回马枪](../analysis/ghidra/RemakeFeasibility.md#回马枪选侧格时的占位) · [扬州宿痕](../analysis/ghidra/ScarResearch.md)

## 兼容取舍

- 剧情单挑的管毅在 10、25、40、60、80 胜后的下一场各多一格开场血量。重制修正 26 段旧配置，并保留各段技能习得、对手血格和剧情特设血量。[耐力核查](../analysis/ghidra/SpiritDuelAudit.md#耐力升级与开场血格门槛) · [剧本修正](../src/Core/Original/ScenarioCorrections.cs)
- 战斗取舍随对应规则记录，包括九级宝物策略经验、70 级上限、苏烈 AI 射程和盖马三锤。地图和剧本修正集中在发行数据补丁。[装备经验](battle/equipment.md#装备经验) · [苏烈射程](battle/actions.md#苏烈的-ai-选策射程) · [人物特技](battle/skills.md#武将特技) · [剧本修正](../src/Core/Original/ScenarioCorrections.cs)
- 存档列表暂显示主将等级，原版显示均级。胜利在场次数暂未保存，尚未发现发行剧本依赖它发奖或置旗。未用 EEX 指令、四神策略及「天魔／弱杀」的发行入口见核查记录。[等级栏](../analysis/ghidra/RemakeFeasibility.md#保存列表等级) · [胜利计数](../analysis/ghidra/RemakeFeasibility.md#胜利在场计数与人物存档) · [发行指令](../analysis/ghidra/EEX.md#发行剧本未使用的-eex-指令) · [策略与异术](battle/skills.md#武将异术)
- 尉迟恭十三节钢鞭的即退触发率待评估。发行 `S_44` 的门槛为目标编号至少 210，供养一、二阶 20%，三、四阶 40%，攻略写 3%。[发行证据](../analysis/ghidra/SpiritDuelAudit.md#十三节钢鞭的退场顺序)

## 验证入口

按[项目开发约定](../AGENTS.md)选最小检查。界面改动先运行 `dotnet build Wagang.sln`，再复查受影响的[实机验收项](#实机验收)。核心回归从仓库根目录运行，默认读取 `game/`。

```powershell
dotnet run --project tests                               # 首战快检
dotnet run --project tests -- --combat --saves           # 战斗计算与存档
dotnet run --project tests -- 'D:\Games\Wagang' --assets # 指定素材目录
dotnet run --project tests -- --help                     # 查看所有测试组
```

快检覆盖首战部署、单挑经验和开场状态。`--battle`、`--combat`、`--scenarios`、`--campaign`、`--saves`、`--assets` 分别检查战场、战斗计算、剧本、战役、存档和素材，可组合使用。`--campaign` 取一条首战胜利路线接续后续关卡，`--battle` 覆盖首战的八条援军分支及教学、败北和奖励。[参数分派](../tests/Program.cs)
