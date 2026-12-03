# 瓦岗山异闻录

[wagang-dotnet](wagang-dotnet/README.md) 是 Godot .NET 桌面重制工程。[analysis](analysis/) 收录原版研究资料，包括 [Ghidra 标注](analysis/ghidra/README.md)、[原版战场界面记录](analysis/original-ui/battle-window.md)和[重制对照记录](analysis/review/README.md)。

在仓库根目录执行 `dotnet build wagang-dotnet/Wagang.sln` 构建工程。将原版游戏数据放在根目录的 `game/` 后，可执行 `dotnet run --project wagang-dotnet/Tests/BattleChecks.csproj -- game` 运行战斗回归检查。

`game/` 由本机提供。`wagang-godot/` 是单独维护的参考仓库，两者均由本仓库忽略。
