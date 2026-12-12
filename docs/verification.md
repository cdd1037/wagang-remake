# 验证方法

按[项目开发约定](../AGENTS.md)选择能覆盖改动的最小检查。纯文档或注释改动只检查差异。行为改动优先选单项检查或最小测试组。定点检查无法覆盖影响范围，或用户明确要求时，再运行全量回归。

## 核心规则测试

在仓库根目录运行。默认从 `game/` 读取原版文件，也可以传入一个目录路径。多个测试组可组合使用。

```powershell
dotnet run --project tests
dotnet run --project tests -- --combat --saves
dotnet run --project tests -- 'D:\Games\Wagang' --assets
dotnet run --project tests -- --help
```

| 参数 | 覆盖范围 |
| --- | --- |
| 不指定测试组 | 首战部署、单挑经验和开场状态。 |
| `--battle` | 首战的八条援军分支、教学、败北和奖励，以及拾取、交接、命令和 AI 行动。 |
| `--combat` | 伤害、装备、经验、策略和武将技能。 |
| `--scenarios` | 剧本解码、相对跳转和战场事件时序。 |
| `--campaign` | 城镇商店、仓库和跨关流程。首战只走一条胜利路线。 |
| `--saves` | 系统记录、存档列表排序与空档位、页签切换与位置恢复、自动存档轮换和原版存档导入。 |
| `--assets` | 原版素材读取。 |
| `--all` | 运行以上全部测试组。 |

[参数与测试组分派](../tests/Program.cs) · [战役回放范围](implementation.md#战役回放)

## 独立战场测试

检查界面改动时，先在仓库根目录运行 `dotnet build Wagang.sln`。只需复现首战操作时，可从编辑器命令行直接启动战场。

```powershell
godot --path src -- --battle-test
godot --path src -- --battle-test --skip-opening
```

第二条命令跳过开场。战斗结束后可重开本场。此模式使用 `user://battle-test/` 下的独立存档、设置和系统记录。[启动条件](../src/Game/UserData.cs) · [测试入口](../src/Game/Battle/BattleTest.cs)

核对序章授物或初始旗标时，从标题开始新游戏。核对过关存档时，在同一个胜利分支分别直接继续和读档继续，比较下一幕的剧本位置、旗标、队伍、装备、现金和材料。[过关存档对照样本](campaign/flow-and-saves.md#s_15-的过关存档与-r_16-接续)

## 实机验收

按改动选择相关场景。下表列出仍需实机复查的项目，已验证的分支见[实现进度与待办](implementation.md)。

| 场景 | 操作和观察项 |
| --- | --- |
| 读档与败北 | 取消读档、读取损坏存档、败北后回标题、回合末读档。核对返回位置和自动存档轮换。[战役流程](campaign/flow-and-saves.md) |
| 城镇赠礼与宿痕 | 分别从标题、城镇和战场恢复 `R_44`。以 253、254、255 件补气酒触发返赠，记录两种提示、库存和旗标 34。对比武将能力页与换装面板的宿痕加成。[城镇赠礼](campaign/rewards.md#消耗品达到上限时的赠礼) · [宿痕检查](../tests/Combat/OfficerTalentChecks.cs) |
| 缩放与输入 | 在 100% 和 150% DPI 下正常播放和快进 `R_00:0x378/0x494`，检查画面压暗效果。跨屏、缩放、拖动缩小图后，检查鼠标对应的地图格和弹窗位置。[窗口证据](../analysis/ghidra/client/windows.md) |
| 选将与检索 | 用较大阵容检查出征候选格、排序和槽框。换回合、读档或仅剩混乱和迷失部队时，检查「检索未执行部队」。[出征排序](../analysis/ghidra/campaign/equipment.md#出征候选排序) · [检索名单](../analysis/ghidra/client/input.md#检索未执行部队的名单与读档) |
| 剧情与声音 | 重放 `R_04` 盛彦师走位、`R_12` 士兵从右侧退场和 `R_54` 房间图 34 的两种图组。录制窗口最小化、同曲续播和单挑收尾。[房间行走](../analysis/ghidra/campaign/town.md#房间行走的终点与读档落位) · [片尾图组](../analysis/ghidra/client/presentation.md#r_54-片尾图组) |
| 战斗演出 | 录制逐目标受击和升级过程。对照八阵图镜头、光环、剩 1 点血量时的毒伤、锻造、围攻、鬼门刀和 13 种剧本动作。[演出时序](client/presentation.md#战斗与角色技能演出) |
| AI 行动 | 在正常战局记录 `S_03/S_22/S_48` 友军落点、怯力与指令变更，`S_50` 苏烈扩展射程后的目标和随机数调用次数，以及 `S_45` 回马枪两步拐弯时的落点。[战斗核查](../analysis/ghidra/battle/actions.md) · [候选抽样](../analysis/ghidra/battle/targeting.md#ai-选策的候选抽样顺序) · [回马枪](../analysis/ghidra/battle/targeting.md#回马枪选侧格时的占位) |
| 特殊战况 | 确认正常战局中威震八荒出手期间能否触发血量归零。收集扬州五维变为 9999 前后同一编号的存档。[扬州宿痕](../analysis/ghidra/battle/scars.md) |
