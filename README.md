# 瓦岗山异闻录 · 重制

用 Godot .NET 和 C# 读取原版素材、规则表与剧本，从序章开始在剧情、城镇和战场之间推进战役。连续核心回归已跑通前五战。[实现进度与待办](docs/implementation.md)

## 运行游戏

准备 .NET 10 SDK、Godot 4.7.2 .NET 版和原版游戏文件。从编辑器运行时默认读取仓库根目录的 `game/`。在 Godot 编辑器中打开 [project.godot](src/project.godot)，构建后按 F5，或在仓库根目录运行以下命令。

```powershell
dotnet build Wagang.sln
godot --path src
```

导出版本可以直接放在原版目录里。启动时优先使用已保存的目录，其次用同级的 `wagan.wa` 识别原版目录，最后查找 `../game/`。在战场「文件」菜单可切换原版目录。

- **开始和续玩**。标题选「新游戏」进入序章，选「读取进度」继续。导出版本把游戏数据写入可执行文件同级的 `userdata/`，从 Godot 编辑器运行时仍使用 `user://`。战役档在数据目录的 `saves/`，轮换自动档在 `saves/auto/`。当前支持第 15 版 `.wgb`，更早版本需新开战役。
- **战场操作**。点击武将查看移动范围，点击目的格下令。右键或 Esc 返回上一层，取消移动命令会恢复原位和朝向。自由选人时，右键武将查看情报，右键空格询问是否结束回合。
- **快捷键**。Esc 快进剧情，`1`–`4` 切换倍速，`Z` 开关超级加速。超级加速仍等待剧情选项、战场指令和存档确认。Tab 打开辅助页，可调整经验获取、存档限制、友军控制与敌军属性倍率。F1／F2 快速写入／读取 0 号档。

### 独立战场测试

在开发环境运行 `godot --path src -- --battle-test` 可单独测试首战，追加 `--skip-opening` 可跳过开场演出。测试结束可以重开本场，存档和设置使用 `user://battle-test/`。核对序章、奖励继承或过关续跑时，从正式标题开局或读取战役档。

## 桌面导出

在仓库根目录用 PowerShell 7 运行 `./tools/export-client.ps1`。默认导出 Windows x64，也可传入 `-Platform linux` 或 `-Platform macos`。如果 Godot 4.7.2 .NET 不在 PATH 中，用 `-GodotPath` 指定编辑器。

脚本下载并校验 [4.7.2-slim.3 自定义 Release 模板](https://github.com/cdd1037/godot-template/releases/tag/4.7.2-slim.3) 的 SHA256。Release 导出启用 .NET 部分裁剪。Windows 和 Linux 将 PCK 与 .NET 文件嵌入可执行文件，macOS 输出 Apple Silicon 应用 ZIP。

| 平台 | 产物（相对 `local/export/`） |
| --- | --- |
| Windows x64 | `windows-x64/Wagang.exe` |
| Linux x64 | `linux-x64/Wagang.x86_64` |
| macOS Apple Silicon | `macos-arm64/Wagang.zip` |

## 开发文档

| 文档 | 内容 |
| --- | --- |
| [实现进度与待办](docs/implementation.md) | 连续战役覆盖、已知风险、实机待验收项和[测试命令](docs/implementation.md#验证入口) |
| [战斗规则与装备](docs/battle-rules.md) | 移动、AI、伤害、策略、装备与人物技能 |
| [奖励、旗标与切场](docs/reward-events.md) | 退场、拾取、战果、入库和跨关事件 |
| [游戏演出与战役流程](docs/presentation-and-campaign.md) | 输入与演出、界面、城镇与存读档 |
| [原版研究资料](analysis/README.md) | Ghidra 工程、发行剧本证据和历史对照 |

## 代码入口

| 要改动的行为 | 从哪里开始 |
| --- | --- |
| 读取原版文件、规则表和索引图像 | [Original](src/Core/Original/) 负责解码，Godot 纹理由 [OriginalArt](src/Game/Media/OriginalArt.cs) 创建。 |
| 增加剧本指令或条件 | 城镇与战场共用的行为在 [ScriptCommands](src/Core/Rules/Scripting/ScriptCommands.cs)，需要等待选择、退场或切场的步骤在 [StoryScene](src/Core/Rules/Campaign/StoryScene.cs) 和 [BattleScript](src/Core/Rules/Scripting/BattleScript.cs) 编排。 |
| 修改战斗规则和战役接续 | [CombatEngine](src/Core/Rules/Combat/CombatEngine.cs) 通过 [ICombatField](src/Core/Rules/Combat/ICombatField.cs) 访问当前战场，下一战的出阵选择和继承由 [BattleTransition](src/Core/Rules/Campaign/BattleTransition.cs) 处理。 |
| 修改地形与存档 | [BattleTerrain](src/Core/Rules/Battle/BattleTerrain.cs) 管理补丁的应用、撤销和恢复，[Persistence](src/Core/Rules/Persistence/) 读写存档。 |
| 修改战斗演出 | [Playback](src/Game/Battle/Playback/) 分别处理逐击、策略与道具、回合与战场公告。演出中的血量、位置和朝向由 [PresentedUnits](src/Game/Battle/Playback/PresentedUnits.cs) 提供。 |

原版文件留在玩家选定的目录。影响玩家感知的规则或演出改动，应记录原行为、改动和原因。[项目开发约定](AGENTS.md)
