# R_34 骰子与原版随机数

上游 `docs/rules.md` 第 2.3 节把常规路径写作 `MSVC rand() % n`，`docs/mod_patches.md` 则认为 Godot 的普通随机数与发行版一致。本地引擎在 `0x47fae7` 自行更新一个 32 位状态。上游保留了常用输入的输出范围，给同一起始种子时生成的随机序列会改变。[上游规则](../../../../wagang-godot/docs/rules.md#23-rng-c) · [重制实现](../../../../wagang-godot/game/src/core/rules.gd#L6)

## 原程序的常规路径

`0x47fb13 → 0x4d966f` 检查开关 `[0x55ad00]`，为零时跳回 `0x47fb1b`。无符号参数 n 小于 2 时直接返回 0，不消耗随机数。其余情况每调用一次按下列步骤计算，状态地址为 `0x48ecd4`。

```text
state = (state × 0x41c64e6d + 0x3039) mod 2^32
sample = (state >> 16) & 0x7fff
result = sample % n
```

`0x47fb05` 写入种子。已找到的调用点包括启动时写 0（`0x42b9f7`），以及场景模式 3 在运行战斗前用 `GetTickCount() % 0x7fffffff` 写入种子（`0x42c301–0x42c31e`）。常规概率判定 `0x47fb32 → 0x4d96bd` 也会走同一取数函数，比较 `rand(100) < p`。上游文档提到的另一条可选分支有自己独立的状态，本次探针只比较常规路径。

## 用真实剧本比较

最新版 `R_34.wagan` 场景 1、第 50 段「摇骰子（闲）」正文 98 在文件 `0x64a69` 把 6 写入 `EV[4088]`。正文 99 在 `0x64a83` 调用特殊功能 0，随后剧本按 0–5 分支，映射为骰子点数 1–6。原版分派表 `0x43646b` 的第 0 项指向 `0x43640e`，它把同一变量交给 `0x47fb13` 后写回。两边的 R_34 全文经同一解析器比较一致。

| 初始种子 1，连续执行这对指令 12 次 | EV[4088] 的结果 |
| --- | --- |
| 从本地 PE 验证指令字节并提取常数后计算 | 2、4、3、1、1、5、0、3、0、0、1、5 |
| Godot 4.7.2，经 EEX VM 执行 | 3、0、1、4、3、5、1、5、3、5、1、4 |

第一掷按剧本分别对应 3 点和 4 点。这是同种子、同调用顺序下的复现差异；普通游戏会按时钟等因素取种，本次未测量胜率或骰局输赢分布。

在项目根目录运行以下命令可重查。本地引擎一侧以原始机器码为依据，Godot 一侧运行生产脚本处理器。[原版校验](native_rolls.py) · [Godot 探针](probe.gd) · [实测日志](godot.log)

```powershell
python -B analysis/review/round3/random/native_rolls.py
$audit = (Resolve-Path analysis/review/round3/random).Path
$env:APPDATA = $audit
$env:LOCALAPPDATA = $audit
$launch = (Resolve-Path analysis/review/round2/events/launch.gd).Path
godot --headless --quit-after 120 --path wagang-godot/game --log-file "$audit/godot.log" --script $launch -- "$audit/probe.gd"
```
