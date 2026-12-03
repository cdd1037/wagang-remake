# 战斗剧情属性指令审计

审计对象为本地 `game/wagan.wa`（SHA-256 `D1C1A69C3FEEC6B32A753FCE81701ABFC33672A503E896E20DC2B861F46F3520`）和 Godot 上游 `bb4237d1ecf651dbda1041c66223d6fd45e7ddae`。原版结论来自 PE32 反汇编与随游戏分发的 EEX，Godot 结果来自 4.7.2 headless 实测。

## 0x38 把隐藏单位的战场 HP 降为 0 时漏发剧情信号

原版 `0x41215c–0x412180` 在 attr 7 操作完成后调用 `0x477adc`。该函数只跳过 state 0，能找到 state 1 的隐藏单位。找到后，若 HP ≤ 0，`0x4121b0` 先通过 `0x4d67b8(1)` 写 `EV[10] = 1`，然后调用 `0x441744(0,0)`。后者才检查 state 是否为 2，隐藏单位因此保留 state 1，但剧情仍读到信号。上游 `game/src/battle/battle_attrs.gd:54–67` 只对 state 2 调用负责写信号的 `unit_defeated`，隐藏单位归零后就没有信号。`docs/mod_patches.md:950` 将此机制标为已移植。

本地原始 `S_41.wagan` 的场景 1、第 0 段、正文 2593（文件偏移 `0x10ea6`）在「玄女神刀」伤害的致死分支执行 `38 set_attr EV[100] 7 0 0`。同场景第 44 段「合并所有HP0撤退」（`0x242e0`）以 `EV[10] >= 1` 为条件，包含个别角色的撤退对话、奖励和部署分支。探针从资产加载这条原有指令和原有条件，用 EEX VM 对同一目标分别执行以下两种状态。仅覆盖战斗界面刷新以便在无地图场景运行。

| 初始状态（HP=20、EV[10]=0） | 原版从分支推得的结果 | Godot 实测 |
| --- | --- | --- |
| 隐藏，state 1 | HP=0，state 1，EV[10]=1，撤退段条件为真 | HP=0，state 1，EV[10]=0，撤退段条件为假 |
| 在场，state 2 | HP=0，执行撤退，EV[10]=1，撤退段条件为真 | HP=0，state 3，EV[10]=1，撤退段条件为真 |

S_41 的候选扫描在所查片段按 HP 与坐标距离筛选，未见显式检查 state。验证使用受控的 `EV[100]` 和初始单位状态，尚未确认普通游玩中哪个隐藏目标会被完整候选流程选中，也未执行撤退段正文或在原版客户端实玩。可确认的差异是同一 EEX 写入之后，隐藏目标会给出相反的后续段落条件。

## 0x36 接受了原版拒绝的等级测试

原版 `0x4113e6–0x41145b` 仅接受 attr 0–7，或 attr 15 且物品 ID 在 `0x57..0x67`。其他输入在比较前直接返回假。上游 `game/src/battle/battle_attrs.gd:15–35` 和 `game/src/core/person_attrs.gd:6–18` 的通用读取逻辑同时用于 `test_attr`，所以等级等属性也进入比较。探针实测角色 59 的等级为 1，`test_attr 59 9 1 2` 在 Godot 返回真，原版会在比较前返回假。遍历上游 R/S JSON 的节条件、正文及其 IF 条件共发现 1,945 次 0x36，均使用 attr 7，与 `docs/eex.md:239` 相符。这一条目前仅对扩展或人为构造的剧本有已验证后果。

## 复现

在工作区根目录执行以下命令。探针只读取上游资源，把 Godot 用户数据和日志写入审计目录。

```powershell
$review = (Resolve-Path analysis/review/round2/events).Path
$env:APPDATA = $review
godot --headless --path wagang-godot/game --script "$review/launch.gd" -- "$review/probe.gd"
```

证据见 [Godot 实测日志](godot-run.log)、[原版反汇编](original-disassembly.txt) 和 [本地原版 S_41 剧本摘录](S_41-excerpt.txt)。

