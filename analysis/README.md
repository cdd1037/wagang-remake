# 原版研究资料

这里保存原版程序和剧本的行为证据。要查重制版目前如何实现，先看[开发手册](../docs/README.md#按改动查规则和代码)和[实现进度与待办](../docs/implementation.md)。

## 如何查证

1. 在[研究专题](ghidra/README.md#研究专题)中找到对应文档，记下程序名和虚拟地址，或剧本名和文件偏移。`wagan.wa:0x4109EF` 是程序地址，`S_00:0xC837` 是剧本文件内的字节偏移。
2. 按[定向逆向流程](ghidra/README.md#定向逆向流程)打开本机已有的 Ghidra 工程，结合[标注表](ghidra/annotations/README.md)和[函数覆盖清单](ghidra/Coverage.md)追踪调用路径。
3. 查阅结论时，区分静态分析、预设条件下的测试和正常战局回放。可用[战役回放范围](../docs/implementation.md#战役回放)确认某一分支是否已从前一关连续验证。

## 专题索引

| 想查什么 | 入口 |
| --- | --- |
| 原版行为与关卡证据 | [战斗、战役与客户端专题](ghidra/README.md#研究专题) |
| 程序地址、函数和指令 | [标注表](ghidra/annotations/README.md) · [逐函数覆盖](ghidra/Coverage.md) |
| 尚未解决的差异 | [待复核问题](../docs/implementation.md#待复核) · [原版发行条件](ghidra/battle/phases.md#可直接使用的发行条件) |
| 独立 Godot 参考仓库 | [历史对照与复查命令](review/README.md) |

## 文件位置

下表中的路径相对于仓库根目录。`game/`、`wagang-godot/` 和本机 Ghidra 数据库不随仓库分发。

| 位置 | 内容与用途 |
| --- | --- |
| [analysis/ghidra/](ghidra/README.md) | 研究专题、[程序清单](ghidra/programs.tsv)、[标注](ghidra/annotations/README.md)和[脚本](ghidra/scripts/)。在新环境中按[更新与重建](ghidra/README.md#更新与重建)恢复工程。 |
| `analysis/ghidra/project/` | 本机 Ghidra 数据库。已有工程可直接打开 `Wagang.gpr`。 |
| `analysis/ghidra/.work/` | [逐函数表](ghidra/Coverage.md#重新生成逐函数表)和[函数漏识别扫描结果](ghidra/Coverage.md#函数漏识别核查)可以重新生成。此处也可能存放 MCP 服务、Python 环境和手工备份，清理时请分开处理。 |
| `game/` | 本机原版程序、素材和剧本。 |
| [analysis/review/](review/README.md) | 独立参考仓库的历史对照，含探针、关键剧本摘录、日志和截图。[复查与生成资料](review/README.md#复查与生成资料)需要本机的 `wagang-godot/`。 |
