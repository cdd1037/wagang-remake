# 开发手册

从源码启动见[运行游戏](../README.md#运行游戏)。要复现某一关，先查[战役回放覆盖范围](implementation.md#战役回放)，确认需要从标题开局、载入过关档，还是可以直接建场。

## 按改动查规则和代码

| 要解决的问题 | 规则与案例 | 代码入口 |
| --- | --- | --- |
| 能走到哪里，AI 为什么选这个目标 | [战场行动与 AI](battle/actions.md) | [寻路](../src/Core/Rules/Battle/MovementRange.cs) · [AI 选点](../src/Core/Rules/Battle/BattleAiActions.cs) |
| 一击造成多少伤害，装备和经验何时结算 | [物理战斗、装备与经验](battle/equipment.md) | [CombatEngine](../src/Core/Rules/Combat/CombatEngine.cs) 经 [ICombatField](../src/Core/Rules/Combat/ICombatField.cs) 访问战场 |
| 策略或人物技能为何发动，效果如何叠加 | [策略与人物技能](battle/skills.md) | [施策](../src/Core/Rules/Combat/BattleStrategies.cs) · [特技](../src/Core/Rules/Combat/AttackTechniques.cs) |
| 谁能出阵，上场时使用哪套装备 | [城镇整备与出征](campaign/preparation.md) | [交易](../src/Core/Rules/Campaign/TownShop.cs) · [部署与继承](../src/Core/Rules/Campaign/BattleTransition.cs) |
| 击破后漏奖、提前切场，或跨关条件不成立 | [奖励与事件时序](campaign/rewards.md) · [好感度变量表](campaign/affection.md) | [共用剧本指令](../src/Core/Rules/Scripting/ScriptCommands.cs) · [战场轮询](../src/Core/Rules/Scripting/BattleScript.cs) |
| 胜败后走哪条分支，读档恢复哪些状态 | [战役接续与存读档](campaign/flow-and-saves.md) | [战役接续](../src/Game/CampaignFlow.cs) · [城镇剧本](../src/Core/Rules/Campaign/StoryScene.cs) · [存档](../src/Core/Rules/Persistence/) |
| 何时播放动作、更新画面或交还输入 | [客户端画面、声音与输入](client/presentation.md) | [逐击与施策演出](../src/Game/Battle/Playback/) · [演出中的武将状态](../src/Game/Battle/Playback/PresentedUnits.cs) |
| 如何解码原版素材、规则表和地形 | [发行文件与原版研究](../analysis/README.md) | [解码](../src/Core/Original/) · [纹理](../src/Game/Media/OriginalArt.cs) · [战场地形补丁](../src/Core/Rules/Battle/BattleTerrain.cs) |

## 独立战场测试

在仓库根目录运行 `godot --path src -- --battle-test` 单独启动首战，追加 `--skip-opening` 可跳过开场。结束后可重开本场。此入口使用 `user://battle-test/` 的独立存档、设置和系统记录。核对序章授物、旗标继承或过关续跑时，从正式标题开始或读取战役档。[核心验证命令](implementation.md#验证入口)

## 桌面导出

从仓库根目录用 PowerShell 7 运行下列命令。默认导出 Windows x64。Godot 4.7.2 .NET 未加入 PATH 时传入 `-GodotPath`。[导出脚本](../tools/export-client.ps1)

```powershell
./tools/export-client.ps1
./tools/export-client.ps1 -Platform linux
./tools/export-client.ps1 -Platform macos
```

| 平台 | 产物（相对 `local/export/`） |
| --- | --- |
| Windows x64 | `windows-x64/Wagang.exe` |
| Linux x64 | `linux-x64/Wagang.x86_64` |
| macOS Apple Silicon | `macos-arm64/Wagang.zip` |

脚本下载 Release 模板并校验 SHA256，导出启用 .NET 部分裁剪。Windows 和 Linux 将 PCK 与 .NET 文件嵌入可执行文件，macOS 输出应用 ZIP。[4.7.2-slim.3 模板](https://github.com/cdd1037/godot-template/releases/tag/4.7.2-slim.3)

## 原版对照与变更记录

核对原行为时，从现有 Ghidra 工程按程序、地址或剧本偏移查证。影响玩家感知的变动，在对应规则页记录原行为、重制行为与原因；可能漏发奖励、漏写旗标或跳过事件的问题集中记入进度页。[定向逆向流程](../analysis/ghidra/README.md#定向逆向流程) · [实现进度与待办](implementation.md) · [项目开发约定](../AGENTS.md)
