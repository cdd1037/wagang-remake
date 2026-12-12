# 原版研究资料

这里保存原版程序和剧本的行为证据。要查重制版目前如何实现，先看[开发手册](../docs/README.md#按改动查规则和代码)和[实现进度与待办](../docs/implementation.md)。

## 如何查证

1. 在下表找到专题，记下程序名和虚拟地址，或剧本名和文件偏移。`wagan.wa:0x4109EF` 是程序地址，`S_00:0xC837` 是剧本文件内的字节偏移。
2. 按[定向逆向流程](ghidra/README.md#定向逆向流程)打开本机已有的 Ghidra 工程，结合[标注表](ghidra/annotations/)和[函数覆盖清单](ghidra/Coverage.md)追踪调用路径。
3. 查阅结论时，区分静态分析、预设条件下的测试和正常战局回放。可用[战役回放范围](../docs/implementation.md#战役回放)确认某一分支是否已从前一关连续验证。

## 专题索引

| 要核对的问题 | 从这里开始 |
| --- | --- |
| 哪条剧本指令触发了某项行为 | [EEX 条件与指令](ghidra/EEX.md) · [解释器](ghidra/annotations/interpreter.tsv) · [指令分派表](ghidra/annotations/opcodes.tsv) |
| 哪些原版行为仍需核对 | [重制版逆向可行性](ghidra/RemakeFeasibility.md) |
| 退场、胜利和切场按什么顺序发生 | [切场与战果](ghidra/ScenarioAudit.md) · [同轮拾取](ghidra/EventOrderAudit.md) |
| 部署、行动、伤害和经验如何结算 | [战斗入口](ghidra/BattleAudit.md) · [伍氏入队](ghidra/RecruitmentAudit.md) · [妖风抽签](ghidra/RandomTargetAudit.md) · [苏烈射程](ghidra/SulieRangeAudit.md) · [扬州宿痕](ghidra/ScarResearch.md) |
| 宿力成长、供养奖励和剧情单挑如何结算 | [攻略与发行剧本核对](ghidra/SpiritDuelAudit.md) |
| 玩家看到什么、何时能操作 | [窗口与控件](ghidra/UI.md) · [施策、输入与逐帧演出](ghidra/PresentationAudit.md) |
| 城镇或战场读档能恢复什么 | [存档编号、配套文件与读档样本](ghidra/TownSaveAudit.md) |
| 独立的 Godot 参考仓库与原版有何差异 | [历史对照与复查命令](review/README.md) |

## 文件位置

下表中的路径相对于仓库根目录。`game/`、`wagang-godot/` 和本机 Ghidra 数据库不随仓库分发。

| 位置 | 内容与用途 |
| --- | --- |
| [analysis/ghidra/](ghidra/README.md) | 研究专题、[程序清单](ghidra/programs.tsv)、[标注](ghidra/annotations/)和[脚本](ghidra/scripts/)。在新环境中按[更新与重建](ghidra/README.md#更新与重建)恢复工程。 |
| `analysis/ghidra/project/` | 本机 Ghidra 数据库。已有工程可直接打开 `Wagang.gpr`。 |
| `analysis/ghidra/.work/` | [逐函数表](ghidra/Coverage.md#重新生成逐函数表)和[函数漏识别扫描结果](ghidra/Coverage.md#函数漏识别核查)可以重新生成。此处也可能存放 MCP 服务、Python 环境和手工备份，清理时请分开处理。 |
| `game/` | 本机原版程序、素材和剧本。 |
| [analysis/review/](review/README.md) | 独立参考仓库的历史对照，含探针、关键剧本摘录、日志和截图。[复查与生成资料](review/README.md#复查与生成资料)需要本机的 `wagang-godot/`。 |
