# 瓦岗研究资料

当前 .NET 重制的实现状态见[实现进度与待办](../docs/implementation.md)。原版行为以本机 `game/` 的发行文件为准。

| 要找的资料 | 入口 |
| --- | --- |
| 原版引擎的函数、指令和交叉引用 | [Ghidra 研究工程与定向逆向流程](ghidra/README.md) · [按主题维护的标注](ghidra/annotations/) · [逐函数覆盖清单](ghidra/Coverage.md) |
| 原版对话框、绘制、键鼠和窗口行为 | [界面研究索引](ghidra/UI.md) · [对话框探针](review/dialogs/) · [对白与出征](review/dialogue/findings.md) · [工具栏](review/toolbar/findings.md) |
| 发行剧本解释器和指令 | [EEX 指令笔记](ghidra/EEX.md) · [指令入口](ghidra/annotations/opcodes.tsv) · [原版与参考仓库的输入比对](review/README.md#剧本版本差异) |
| 扬州之战的能力、宿痕和出手异常 | [原版宿痕与出手异常](ghidra/ScarResearch.md) |
| `wagang-godot/` 参考仓库的剧情、战斗和界面差异 | [按主题索引的对照记录](review/README.md) · [入队装备问题](review/issue-3/README.md) |

## 本机工作目录

- `ghidra/project/` 保存实际打开的 Ghidra 数据库。可随仓库携带的标注与重建脚本位于 `ghidra/annotations/` 和 `ghidra/scripts/`。
- `ghidra/.work/` 保存本机导出、日志和临时探针。逐函数导出位于 `coverage/`，启动器日志位于 `headless/`，MP3 服务还原数据位于 `mp3serv/`，历次定点核查使用各自的探针目录。
- `review/` 保存探针、日志、截图和关键指令摘录。完整剧本解析可按[复查与生成资料](review/README.md#复查与生成资料)生成到 `.work/`。
