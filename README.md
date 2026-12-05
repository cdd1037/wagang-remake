# 瓦岗山异闻录 · 重制

用 Godot .NET 和 C# 直接读取原版资源、规则表与剧本。玩家从序章进入落风麓之战，随后在战场、城镇和剧情之间推进战役。连续战役回归已覆盖前五战及第五战通往 `R_05` 的两条胜利路线。[实现进度与待办](docs/implementation.md)

## 运行游戏

准备 .NET 10 SDK、Godot 4.7.2 .NET 版和本机原版游戏目录。默认从仓库根目录的 `game/` 读取原版文件。在编辑器中打开 [project.godot](src/project.godot)，构建后按 F5。也可在仓库根目录运行：

```powershell
dotnet build Wagang.sln
godot --path src
```

标题菜单的「新游戏」从序章开始，「读取进度」可恢复战役。战场「文件」菜单可切换原版目录。Windows 直接用 Media Foundation 播放原版 WMV。游戏目录里有同名 OGV 时优先播放 OGV。战役存档位于 Godot 用户目录的 `saves/`，轮换自动档位于 `saves/auto/`。当前读取第 14 版 `.wgb`，更早版本需新开战役。

**首战操作**　点击管毅查看移动范围，再点目的格选择命令。右键或 Esc 返回上一层，在命令窗取消会恢复原位和朝向。自由选人时，右键武将查看情报，右键空地会询问是否结束我军回合。Esc 可快进剧情。开发时运行 `godot --path src -- --skip-opening` 可直达首战我军回合；验证序章选择、授枪和旗标继承需从标题开始。

**拓展配置**　在顶部菜单中调整战场地图缩放倍率和游戏速度，子菜单以勾选标明当前设置。主键盘和数字小键盘的 `1`、`2`、`3`、`4` 可直接切换倍速。按 `Z` 开关超级加速，跳过剧情对白、影片和战场演出，剧本选项、战场操作和存档确认仍由玩家决定。再按 `Z` 回到开启前的倍率。地图缩放、游戏倍率和超级加速开关都会在重启后恢复。

## 开发入口

| 要做的事 | 文档 | 代码入口 |
| --- | --- | --- |
| 查覆盖范围、已知风险和待回放关卡 | [实现进度与待办](docs/implementation.md) | [核心回归](tests/) |
| 修改移动、AI、策略、人物或装备 | [战斗规则与装备](docs/battle-rules.md) | [战场调度](src/Core/Rules/Battle/) · [战斗计算](src/Core/Rules/Combat/) |
| 查击破、拾取、发奖和切场顺序 | [奖励、旗标与切场](docs/reward-events.md) | [剧本解释器](src/Core/Rules/Scripting/) · [战役状态](src/Core/Rules/Campaign/) |
| 调整演出、界面或读档流程 | [游戏演出与战役流程](docs/presentation-and-campaign.md) | [游戏入口](src/Game/GameShell.cs) · [存档](src/Core/Rules/Persistence/) |
| 运行核心或 Godot 回归 | [验证入口](docs/implementation.md#验证入口) | [测试参数分派](tests/Program.cs) |
| 查原版函数、资源和历史对照 | [研究资料](analysis/README.md) | [原版数据解码](src/Core/Original/) |

## 实现原则

以本机发行程序、素材和剧本为依据，优先还原玩家看到、听到和操作到的效果，包括行动顺序、界面层级和声音时机。C# 按场景解码并复用原版数据，Godot 负责窗口、输入、绘制和播放。原始文件保留在玩家选定的目录。

可以修正原作缺陷，也可以改善高 DPI 显示、文字和操作体验。有意改变可感知的表现或规则时，在相关实现旁或进度页记录原行为、改动和原因。[项目开发约定](AGENTS.md)
