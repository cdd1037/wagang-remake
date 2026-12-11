# 原版研究资料

研究从本机 `game/` 的发行文件出发。先按问题找专题，再用程序名、虚拟地址或剧本文件偏移回查证据。需要对照当前实现时，可按同一行为查找重制规则、代码入口及验证范围。[开发手册](../docs/README.md#按改动查规则和代码) · [实现进度](../docs/implementation.md)

| 要核对的问题 | 从这里开始 |
| --- | --- |
| 某段行为由哪条原版指令决定 | [Ghidra 定向逆向流程](ghidra/README.md#定向逆向流程) · [函数覆盖清单](ghidra/Coverage.md) · [主题标注](ghidra/annotations/) |
| 哪些逆向盲区会影响当前重制 | [重制版逆向可行性](ghidra/RemakeFeasibility.md) |
| 退场、胜利或切场先发生哪一个 | [EEX 条件与指令](ghidra/EEX.md) · [切场与战果](ghidra/ScenarioAudit.md) · [同轮拾取](ghidra/EventOrderAudit.md) |
| 部署、行动、伤害和经验如何结算 | [战斗入口](ghidra/BattleAudit.md) · [伍氏入队](ghidra/RecruitmentAudit.md) · [妖风抽签](ghidra/RandomTargetAudit.md) · [苏烈射程](ghidra/SulieRangeAudit.md) · [扬州宿痕](ghidra/ScarResearch.md) |
| 宿力成长、供养奖励和剧情单挑如何结算 | [攻略与发行剧本核对](ghidra/SpiritDuelAudit.md) |
| 玩家看到什么、何时能操作 | [窗口与控件](ghidra/UI.md) · [施策、输入与逐帧演出](ghidra/PresentationAudit.md) |
| 城镇或战场读档能恢复什么 | [原版槽位、伴随档与恢复样本](ghidra/TownSaveAudit.md) |
| 早期 Godot 参考仓库与原版有何差异 | [历史对照与复查命令](review/README.md) |

## 文件位置

- **可随仓库重建的资料**在 `ghidra/annotations/`、`ghidra/scripts/` 和各专题目录。`review/` 保留对照探针、关键剧本摘录、日志与截图。
- **本机数据库**在 `ghidra/project/`。临时导出位于 `ghidra/.work/`，其中 `coverage/` 存逐函数导出，`headless/` 存启动日志，`mp3serv/` 存映像还原数据。
- **对照输入**由本机提供。原版程序和剧本在 `game/`，独立维护的参考仓库在 `wagang-godot/`。完整剧本解码可按[导出命令](review/README.md#复查与生成资料)再生。
