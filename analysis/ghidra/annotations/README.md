# Ghidra 标注表

[研究专题](../README.md#研究专题) · [同步标注](../README.md#同步标注) · [来源书签](#来源书签)

用 `program` 和 `va` 定位程序与虚拟地址。`kind` 区分函数、标签和注释，`name` 是符号名，`comment` 是 Listing 中的中文说明。`source` 记录相对于仓库根目录的来源。剧本偏移从各自文件开头起算。

## 剧本与战役

| 核对内容 | 标注表 |
| --- | --- |
| 指令分派与条件 | [解释器](interpreter.tsv) · [指令入口](opcodes.tsv) · [事件选节](engine-eex-selection.tsv) · [整数运算](engine-script-integers.tsv) |
| 角色与场景 | [场景状态](scenario.tsv) · [移动](engine-script-movement.tsv) · [退场选槽](engine-script-retreat.tsv) · [属性写回](engine-script-unit-stats.tsv) |
| 切场与战果 | [场景退出](engine-scenario-exit.tsv) · [事件顺序](engine-event-order.tsv) · [分支与战果](scenario-audit.tsv) · [玄武门](gate-route-audit.tsv) · [辰屑秘藏](late-cache-audit.tsv) |
| 入队与整备 | [伍氏入队](recruitment-audit.tsv) · [出征名单](engine-sortie-party.tsv) · [装备与仓库](inventory.tsv) · [交易](trade.tsv) |
| 存档与读档 | [部署与存档](deploy-save.tsv) · [保存许可](engine-save-permission.tsv) · [城镇读档](town-save-audit.tsv) · [战场恢复](engine-save-resume.tsv) |

`wagan.wa` 的 `0x410A3E` 分派表按编号给出 `0x02–0x79` 共 120 个入口，部分沿用声音、装备、场景与单挑表的命名。`0x00` 和 `0x01` 由分派器内联处理。另见[发行剧本未使用的 11 条指令](../campaign/eex.md#发行剧本未使用的-eex-指令)。

## 战斗

| 核对内容 | 标注表 |
| --- | --- |
| 玩家行动 | [战场操作](battle.tsv) · [命令与取消](commands.tsv) · [行动与经验](battle-audit.tsv) · [单挑](duel.tsv) |
| 回合与胜败 | [阵营阶段](phase.tsv) · [退场轮询](engine-retirement-audit.tsv) · [战场条件](engine-battle-conditions.tsv) · [回合上限](engine-turn-limit.tsv) |
| 选敌与移动 | [寻路与 AI](movement.tsv) · [范围筛选](engine-area-audit.tsv) · [引导攻击](engine-followup-audit.tsv) · [AI 事件](ai-event-audit.tsv) · [妖风](random-target-audit.tsv) · [苏烈射程](sulie-range-audit.tsv) |
| 伤害与成长 | [战斗公式](combat.tsv) · [人物技能](character-skills.tsv) · [数据与成长](growth.tsv) · [成长奖励](engine-growth-rewards.tsv) · [战利品](engine-spoils.tsv) |

## 客户端与程序入口

| 核对内容 | 标注表 |
| --- | --- |
| 窗口与控件 | [资源模板](ui-resources.tsv) · [运行时绘制](ui-runtime.tsv) · [对话框](dialogs.tsv) · [工具栏](toolbar.tsv) |
| 情报与战报 | [武将情报](officer-info.tsv) · [部队一览、行动预测与战报](battle-reports.tsv) |
| 图像与演出 | [图像与特效](graphics.tsv) · [演出与输入](presentation-audit.tsv) · [演出恢复](engine-presentation-resume.tsv) |
| 启动与声音 | [启动器](launcher.tsv) · [声音](audio.tsv) · [配套程序](companion.tsv) |
| 函数覆盖 | [逐函数核对](census.tsv) · [代码与文档补录](code-doc-backfill.tsv) |

## 来源书签

在 Ghidra 的 Bookmarks 查 `Wagang upstream / source` 可追溯上游原文。每个程序地址的书签汇集上游文件和行号。涉及区间端点、数据字段或数值误识别时，以地址对应的研究注释为准。上游剧本规范和补丁描述的部分勘误见本地参考仓库提交 `c8f24fc`，书签仍指向生成时的固定版本。[上游基线](https://github.com/seedds/wagang-godot/tree/bb4237d1ecf651dbda1041c66223d6fd45e7ddae)
