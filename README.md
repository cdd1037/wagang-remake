# 瓦岗山异闻录 · 重制

Godot .NET 重制工程。安装 .NET 10 SDK，用 Godot 4.7.2 .NET 版打开 [`src/project.godot`](src/project.godot)，构建后按 F5。从命令行也可在仓库根目录执行 `dotnet build Wagang.sln`，再用 Godot .NET 运行 `godot --path src`。

默认读取仓库根目录的 `game/`，并显示标题菜单。「开始游戏」从序章进入首战，「读取进度」打开存档列表。进入战场后可在「文件」菜单切换原版目录。开场演出和人物对白中按 Esc 可快进。命令行加 `-- --skip-opening` 可直接进入首战我军回合。点管毅查看移动范围，点目的格后在人物旁选择命令。右键或 Esc 返回上一层，在命令窗取消会恢复原位和朝向。自由选人时，右键武将查看情报，右键空地询问是否结束回合。友军、敌军依次行动。

[研究资料](analysis/README.md) 包括 Ghidra 标注、原版界面研究和参考仓库的历史对照。`game/` 由本机提供，`wagang-godot/` 是单独维护的参考仓库。

## 实现原则

- 以本地最新版原程序、资源和剧本为行为依据。战场、城镇和剧本演出默认忠实于玩家看到、听到和操作到的效果，包括素材、配色、布局、操作层级、音效和播放顺序。逆向结果用于解释这些效果，实现时可选用合适的 Godot 能力。例如，对白以字形、字重、换行、位置和可读性为准，字体绘制与窗口缩放可交给引擎。原版细节可查阅 [Ghidra 研究索引](analysis/ghidra/README.md)。
- C# 直接处理原版数据，按场景解码并复用。原始文件留在用户选定的目录。普通 C# 类型管理数据与规则，Godot 负责窗口、输入、绘制和播放。
- 原作有问题时可以修正。有更合理的现代方案时也可以采用，包括改善高 DPI 下的清晰度、文字可读性或操作体验。有意改变玩家可感知的表现或游戏规则时，在相关实现旁或[实现进度](docs/implementation.md)中记录原行为、改动和原因。

## 工程与回归

Windows 客户端通过系统的 Media Foundation 直接播放原版 WMV 过场，无需安装 FFmpeg 或预先转码。游戏目录中如有同名 OGV，客户端会优先播放该文件。[剧本演出](docs/presentation-and-campaign.md#剧本演出)

[游戏入口](src/Game/GameShell.cs)连接主窗口和标题菜单。标题使用通用界面资源，选择新游戏或读档后才建立战斗会话。战场输入与回合推进在 [Battle](src/Game/Battle/)，城镇、商店与出阵在 [Campaign](src/Game/Campaign/)，对白与剧本播放在 [Story](src/Game/Story/)。通用窗口和媒体适配分别在 [Interface](src/Game/Interface/) 和 [Media](src/Game/Media/)。

[Wagang.Core](src/Core/) 由游戏与回归程序共用。[Original](src/Core/Original/) 解码原版文件，每场战斗共用一份只读的 `data.wa` 记录表。[Rules](src/Core/Rules/) 按战场流程（Battle）、战斗计算（Combat）、剧本执行（Scripting）、战役（Campaign）和存档（Persistence）分组。[回归用例](tests/) 按相同职责排列。

从仓库根目录运行 `dotnet run --project tests/BattleChecks.csproj`，默认只加载一次首战，检查部署、单挑经验和开场部队状态。需要完整核心回归时追加 `-- --scripts`，覆盖全量剧本解码、战斗分支、跨关和存读档。

战场演出可按需单独检查。构建 `Wagang.sln` 后，开场音频用 `godot --headless --path src --fixed-fps 60 --script ../tests/opening_audio.gd -- --battle-opening`，战场界面用 `godot --path src --fixed-fps 60 --script ../tests/presentation.gd -- --skip-opening`。

窗口回归用 `godot --path src --fixed-fps 60 --script ../tests/window_layout.gd` 检查标题与序章。追加 `-- --skip-opening` 检查战场缩小图和窗口位置恢复，再加 `--headless` 可检查独立地图倍率、窗口调整和镜头居中。战场菜单「地图倍率」可在 100%、125%、150% 和 200% 之间切换。

跨关入口按本地剧本的部署指令开放。核心回归已从落风麓首战推进到第五战两条胜利路线，接续 `R_05`。后续关卡的逐关验证、战斗规则与装备操作进度见[实现进度与待办](docs/implementation.md)。
