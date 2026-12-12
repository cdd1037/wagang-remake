# 开发手册

[从源码运行](../README.md#从源码运行) · [验证改动](verification.md) · [导出桌面版本](#桌面导出) · [查看进度与待办](implementation.md) · [查询原版证据](../analysis/README.md)

核心规则位于 [src/Core/Rules/](../src/Core/Rules/)，原版文件的读取和修正位于 [src/Core/Original/](../src/Core/Original/)。Godot 客户端位于 [src/Game/](../src/Game/)，负责输入、画面、声音和场景切换。[tests/](../tests/) 可独立验证核心规则。

## 按改动查规则和代码

| 战场问题 | 规则与案例 | 代码入口 |
| --- | --- | --- |
| 部队能走到哪里，AI 如何选择目标 | [战场行动与 AI](battle/actions.md) | [寻路](../src/Core/Rules/Battle/MovementRange.cs) · [AI 选点](../src/Core/Rules/Battle/BattleAiActions.cs) |
| 每一击如何计算伤害，何时结算装备和经验 | [物理攻击、装备与经验](battle/equipment.md) | [战斗计算](../src/Core/Rules/Combat/CombatEngine.cs) · [战场接口](../src/Core/Rules/Combat/ICombatField.cs) |
| 策略、绝招、特技和异术如何生效 | [策略与武将技能](battle/skills.md) | [施策](../src/Core/Rules/Combat/BattleStrategies.cs) · [特技](../src/Core/Rules/Combat/AttackTechniques.cs) |

| 战役问题 | 规则与案例 | 代码入口 |
| --- | --- | --- |
| 谁能出征，入场时如何配装 | [城镇整备与出征](campaign/preparation.md) | [交易](../src/Core/Rules/Campaign/TownShop.cs) · [部署与继承](../src/Core/Rules/Campaign/BattleTransition.cs) |
| 击破后何时发奖，哪些旗标影响后续剧情 | [奖励、旗标与切场](campaign/rewards.md) · [好感度变量](campaign/affection.md) | [剧本指令](../src/Core/Rules/Scripting/ScriptCommands.cs) · [战场事件](../src/Core/Rules/Scripting/BattleScript.cs) |
| 胜败后进入哪个场景，读档恢复哪些状态 | [战役流程与存档恢复](campaign/flow-and-saves.md) | [场景切换](../src/Game/CampaignFlow.cs) · [城镇剧本](../src/Core/Rules/Campaign/StoryScene.cs) · [存档](../src/Core/Rules/Persistence/) |
| 原版存档能导入哪些内容 | [玩家操作和限制](saves.md) · [转换流程](campaign/flow-and-saves.md#导入原版存档) | [原版文件](../src/Core/Original/OriginalSave.cs) · [存档转换](../src/Core/Rules/Persistence/OriginalSaveImport.cs) |

| 客户端与资源问题 | 规则与案例 | 代码入口 |
| --- | --- | --- |
| 何时播放动作、更新画面或恢复输入 | [画面、声音与输入](client/presentation.md) | [战斗演出](../src/Game/Battle/Playback/) · [演出中的武将状态](../src/Game/Battle/Playback/PresentedUnits.cs) |
| 如何读取原版素材、规则表和地形 | [原版研究资料](../analysis/README.md) | [解码](../src/Core/Original/) · [纹理](../src/Game/Media/OriginalArt.cs) · [战场地形修正](../src/Core/Rules/Battle/BattleTerrain.cs) |

## 剧本编号与术语

- `R_00` 是序章，`S_00` 是首战。`R_` 表示剧情和城镇剧本，`S_` 表示战场剧本。`S_00:0xC837` 这类写法表示剧本文件名和文件内的字节偏移。原版程序地址则用程序名区分，例如 `wagan.wa:0x4109EF`。
- **旗标**记录条件是否成立。`EV[n]` 是剧本扩展整数变量，可保存好感度、计数等数值。编号相同的旗标和变量分别存储。
- **击破、退场和切场**可能发生在不同时间。血量归零后，剧本仍可让武将发言或恢复血量。排查漏奖时要追踪到下一个场景首次读取相关旗标的位置。
- **原版**指本机 `game/` 中的发行版，**重制版**指本仓库的 .NET 实现，**参考仓库**指独立的 `wagang-godot/`。后两者的验证结果要分开看。`game/` 和 `wagang-godot/` 由本机提供，指向这两个目录的链接仅在具备对应文件的工作区可用。

## 桌面导出

从仓库根目录用 PowerShell 7 运行[导出脚本](../tools/export-client.ps1)。默认目标是 Windows x64。如果找不到 Godot 4.7.2 .NET，可用 `-GodotPath` 指定编辑器路径。

| 平台 | 命令 | 产物（相对 `local/export/`） |
| --- | --- | --- |
| Windows x64 | `./tools/export-client.ps1` | `windows-x64/Wagang.exe` |
| Linux x64 | `./tools/export-client.ps1 -Platform linux` | `linux-x64/Wagang.x86_64` |
| macOS Apple Silicon | `./tools/export-client.ps1 -Platform macos` | `macos-arm64/Wagang.zip` |

脚本下载 [4.7.2-slim.3 导出模板](https://github.com/cdd1037/godot-template/releases/tag/4.7.2-slim.3)并校验文件的 SHA-256。导出时启用 .NET 部分裁剪。Windows 和 Linux 将 PCK 与 .NET 文件嵌入可执行文件，macOS 输出应用压缩包。导入和导出日志位于 `local/logs/export/` 下对应的平台目录。

## 原版对照与变更记录

按[定向逆向流程](../analysis/ghidra/README.md#定向逆向流程)查证原版行为。程序地址、剧本偏移和实验结果保存在 [analysis/](../analysis/README.md)。玩家可感知的差异、原因和验证案例写在对应规则页。按[项目开发约定](../AGENTS.md)，发现可能漏算奖励、漏写剧情旗标或切场跳过事件的问题时，主动报告并记入[待复核清单](implementation.md#待复核)。
