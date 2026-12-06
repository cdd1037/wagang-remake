# 瓦岗山异闻录 · 重制

用 Godot .NET 和 C# 读取原版素材、规则表与剧本，从序章开始在剧情、城镇和战场之间推进战役。连续核心回归已跑通前五战。[实现进度与待办](docs/implementation.md)

## 运行游戏

准备 .NET 10 SDK、Godot 4.7.2 .NET 版和原版游戏文件。默认从仓库根目录的 `game/` 读取，也可在战场「文件」菜单选择原版目录。在 Godot 编辑器中打开 [project.godot](src/project.godot)，构建后按 F5，或在仓库根目录运行以下命令。

```powershell
dotnet build Wagang.sln
godot --path src
```

- **开始和续玩**。标题选「新游戏」进入序章，选「读取进度」继续。战役档位于 Godot 用户目录的 `saves/`，轮换自动档在 `saves/auto/`。当前支持第 15 版 `.wgb`，更早版本需新开战役。
- **战场操作**。点击武将查看移动范围，点击目的格下令。右键或 Esc 返回上一层，取消移动命令会恢复原位和朝向。自由选人时，右键武将查看情报，右键空格询问是否结束回合。
- **快捷键**。Esc 快进剧情，`1`–`4` 切换倍速，`Z` 开关超级加速。超级加速仍等待剧情选项、战场指令和存档确认。Tab 打开辅助页，可调整经验获取、存档限制、友军控制与敌军属性倍率。F1／F2 快速写入／读取 0 号档。
- **开发入口**。`godot --path src -- --skip-opening` 直达首战我军回合。核对序章授枪、选择与旗标继承时，从标题开局。

## 开发文档

| 文档 | 内容 |
| --- | --- |
| [实现进度与待办](docs/implementation.md) | 连续战役覆盖、已知风险、实机待验收项和[测试命令](docs/implementation.md#验证入口) |
| [战斗规则与装备](docs/battle-rules.md) | 移动、AI、伤害、策略、装备与人物技能 |
| [奖励、旗标与切场](docs/reward-events.md) | 退场、拾取、战果、入库和跨关事件 |
| [游戏演出与战役流程](docs/presentation-and-campaign.md) | 输入与演出、界面、城镇与存读档 |
| [原版研究资料](analysis/README.md) | Ghidra 工程、发行剧本证据和历史对照 |

[Core](src/Core/) 解码原版数据并执行规则，[Game](src/Game/) 处理 Godot 的窗口、输入、绘制与播放。原版文件留在玩家选定的目录。影响玩家感知的规则或演出改动，应记录原行为、改动和原因。[项目开发约定](AGENTS.md)
