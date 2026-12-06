# 原版与 Godot 参考仓库对照

这里记录独立参考仓库 `wagang-godot/` 的历史差异。当前 .NET 重制的状态见[实现进度与待办](../../docs/implementation.md)。

## 对照基线

| 输入 | 版本与读法 |
| --- | --- |
| 本机发行引擎 | `game/wagan.wa`，SHA-256 为 `d1c1a69c3feec6b32a753fce81701abfc33672a503e896e20dc2b861f46f3520`。引擎地址为虚拟地址，剧本偏移从单个文件开头起算。 |
| Godot 参考仓库 | 基线为 [`bb4237d`](https://github.com/seedds/wagang-godot/tree/bb4237d1ecf651dbda1041c66223d6fd45e7ddae)。专题中的行号和探针输出以各自记录的版本为准。 |
| Windows 界面 | 模板尺寸用 DLU，原生窗口和截图测量用像素。原版模板探针、反汇编和完整客户端回放在各专题内分别说明。 |

## 专题索引

<a name="部署策略和事件"></a><a name="队伍库存和图鉴"></a><a name="窗口输入与画面"></a>

| 范围 | 证据 |
| --- | --- |
| 部署与战斗 | [隐藏槽位](round4/deployment/findings.md) · [策略伤害与异常](round4/skills/findings.md) · [飞钹倒序矩形](round3/battle/findings.md) |
| 剧本解释器 | [隐藏单位归零与属性条件](round2/events/findings.md) · [扣血退场与资源读取](round3/vm/findings.md) · [切场字段](round4/scenario/findings.md) · [骰点](round3/random/findings.md) |
| 队伍、装备与图鉴 | [入队配装](issue-3/README.md) · [离队与扣物](round2/inventory/findings.md) · [配装指令和图鉴](round3/equipment/findings.md) |
| 窗口与画面 | [标题](round2/title/findings.md) · [对话框与输入](dialogs/findings.md) · [存读档](round2/save-ui/findings.md) · [对白与出征](dialogue/findings.md) · [工具栏](toolbar/findings.md) · [首战兵模](round4/first-battle/hero.md) · [首战取色](round4/first-battle/colour.md) |

## 战斗命令窗如何避开选中的单位

原程序 `0x43de76–0x43de89` 把选中单位的格坐标交给命令窗口。`0x45b930` 计算该格左上角在客户区中的像素位置，格边长 48。初始化资源 279 时，`0x45baf7` 调用 `0x45b9bb`，先用 `GetWindowRect` 取整个命令窗口的实际宽高。设格左上角为 `(x,y)`、视区为 `W×H`、窗口外框为 `w×h`，定位规则为：

```text
当 x < floor(W/2) 时，窗口左边 = x + 64
当 x ≥ floor(W/2) 时，窗口左边 = x - w - 16
窗口顶边 = max(0, min(y - trunc((h - 48)/2), H - h))
```

左右分支在 `0x45b9f6–0x45ba14`，垂直居中及边缘限制在 `0x45ba17–0x45ba65`。最后通过父窗口的 `ClientToScreen` 和 `SetWindowPos` 定位，保持既有窗口尺寸。参考仓库基线 `battle_input.gd:237` 取格左上角加 `(56,-10)`，随后 `choice_menu.gd` 将面板限制在视口内。因此即使两端都容得下面板，把人物从左半屏移到右半屏时也会得到不同的位置。

**例**：在 640×480 视区，若格左上角为 (432,192)，取本机 96 DPI 模板实测的 104×216 外框，原版公式得到 **(312,108)**，面板在人物左侧。参考仓库通用菜单的起点为 **(488,182)**，面板在人物右侧。这是按真实代码代入的算例，未采集同一存档的两张实机画面。

**取消键的证据限度**：279 模板含 IDCANCEL（ID 2），其顶边为 102 DLU，模板客户区高仅 99 DLU。本机以数据文件方式载入原资源，在 96 DPI 创建隐藏模板，测得客户区 98×210，取消控件从 y=217 开始，排在客户区之外。单凭资源中有这条记录，不能断言玩家在原版能看见或点到“第八行”。可见七项的资源排列和图标索引与参考仓库一致。

## 剧本版本差异

参考仓库基线中 58 个战斗剧本及 `R_00–R_39` 与本地原版完整结构一致，`R_40–R_58` 的 19 个剧本存在指令差异。同步这些剧本后，参考仓库的 117 份剧本重新比对一致。基线的哈希、差异指令和原始偏移见[比对快照](input-comparison/input-comparison.json)。

| 样本 | 差异 |
| --- | --- |
| `R_40` 场景 0、段 0 | 原版在 `0x34b4–0x3846` 逐人检查撤退次数。参考仓库基线在正文索引 359 直接跳到角色 19，可能少清旗标 884。 |
| `R_41` 场景 0、段 0 | 原版在 `0x469` 先判断旗标 859 关闭，再在 `0x479` 读取角色 17 的撤退次数。参考仓库基线直接读次数。场景 1 会再读取旗标 884。 |

`R_06` 离队、`R_13` 扣物、`R_03` 堆叠道具和 `S_41` 撤退条件均在剧本一致的 98 个样本内，可据此定位到参考仓库运行逻辑。

## 战场移动音效

本地原版每走完一格从 `0x4425f4` 调用 `0x43f38b`，按地形与兵种选音。`0x43f468–0x43f473` 传入 0，经过 `0x47467a` 后以模式 1 调用播放器。若编号与上次相同，`0x47492c–0x474937` 使用 `sndPlaySoundA` 的 `SND_NOSTOP`，上一声还在播就跳过此次请求。若编号变更，`0x474947` 调用 `0x474652` 停掉旧声，再播放新声。

参考仓库基线的 [move_unit](../../wagang-godot/game/src/battle/battle_actions.gd) 也在每格结束时请求一次，通用音效池会从六个播放器中另找空位。普通速度下骑乘兵种约每 100 毫秒走一格，而 Se24.wav 长约 286 毫秒，连续移动可出现三份同音同时播放。Se23 至 Se29 两版均为单声道 22050 Hz，帧数一致，原版 8 位无符号 PCM 换算到 16 位有符号后，每个采样值均与重制资源相同。

参考仓库修正后将战场逐格移动和单挑进退接到同一个[脚步声播放器](../../wagang-godot/game/src/core/audio.gd)。同一脚步声播放中会跳过重复请求，换音时在同一播放器上替换，关闭音效也会停止脚步声。本项依据原版反汇编、Godot 源码及 WAV 逐样本比对，未启动游戏试听。

## 其他音效与背景音乐

播放路径依据本地 `game/wagan.wa`、发行剧本和声音文件作了静态对照。两版的 98 个 WAV 声道数、采样率和帧数相同，统一到有符号 16 位后逐采样一致。02 至 73 共 72 首 MP3 的 SHA-256 也逐文件一致。

原版 WAV 共用一个播放器。调用者决定遇到正在播放的声音时如何处理：脚步可跳过，单挑格挡和剧本单次音效可打断重播，部分窗口提示音在声道忙时让过。背景音乐独立播放。参考仓库的[音效管理](../../wagang-godot/game/src/core/audio.gd)使用六个普通播放器，另有独立的脚步与剧本循环播放器。

| 场景 | 本地原版 | 参考仓库表现 |
| --- | --- | --- |
| 剧情连续响三声 | `R_00` 场景 1 节 0，偏移 `0x2698/0x26ac/0x26c0` 与参考仓库为同一组指令。三次 SE15 间各等约 100 毫秒，音长约 191 毫秒。模式 1 经 `0x474a43 → 0x47467a` 强制重新起播。 | [剧本音效](../../wagang-godot/game/src/core/sound_map.gd)把三次请求交给普通池，按标称时序每两声约有 91 毫秒重叠。 |
| 剧情循环声中插入音效 | `R_52` 场景 1 节 29，`0x6923f` 开始循环 SE208，一段管毅对白后 `0x692fb` 请求 SE34。循环成功会设锁（`0x4746ef`），普通请求在 `0x47479d` 被跳过。两版指令一致。 | 循环与一次性声音由不同播放器播放，SE34 可以盖在循环声上。剧本模式 255 在原版会停止当前 WAV（`0x474a36`），参考仓库只停止循环播放器。 |
| 单挑格挡与命中 | 格挡 SE31、命中 SE36 连续两帧请求时均指定强制重播（`0x4463f4`、`0x446445`），后一帧截断前一声。 | [单挑动画](../../wagang-godot/game/src/battle/duel_layer.gd)保留了两帧触发，但两份音效可同时播放。 |
| 施放策略 | 施法 SE08 与报策略名的 SE39 先后经 `0x42198c`、`0x421c34` 请求，各自使用强制替换。 | [策略演出](../../wagang-godot/game/src/battle/battle_actions.gd)在同一帧连续请求两个普通音效，两声可同时起播。原版两次调用间的实际耗时还没有实测。 |
| 标题菜单进入「环境设定」 | 顺着标题按钮 1058 的命令处理 `0x41c1e5`、打开设置 `0x41bf43` 和初始化 `0x41bdb1/0x4d970c`，均无游戏 WAV 请求。 | [菜单确认](../../wagang-godot/game/src/ui/choice_menu.gd)请求 SE01，随后[打开设置](../../wagang-godot/game/src/ui/settings_window.gd)又请求 SE00。 |
| 武将情报快速切页 | 窗口可见时，`0x479109 → 0x4746ad` 以 `SND_NOSTOP` 请求 SE00，已有 WAV 在播就跳过。 | [情报窗口](../../wagang-godot/game/src/ui/info_window.gd)音号一致，快速切页时普通池会重复播放。 |
| 从标题读取没有背景音乐的存档 | 普通读档恢复在 `0x41b105` 先停当前音乐，再从存档取曲号。无曲标记 `0xff` 在 `0x4745b8` 跳过起播，场景保持安静。 | [剧情](../../wagang-godot/game/src/story/story_stage.gd)和[战场](../../wagang-godot/game/src/battle/battle_stage.gd)恢复时，仅处理非负曲号。读到明确记录 `bgm=-1` 的存档时，标题的第 18 曲可以持续到下一次停曲或换曲。 |

本地 117 个 R/S 剧本共出现 17,863 条 `0x23` 音效指令，模式 0、1、255 分别有 2,125、13,605、2,133 条。原版另支持指定有限重复次数，重制会按一次播放；本批剧本没有直接使用这一分支。以上按程序调用、剧本次序及素材核对，未运行游戏试听。

## 复查与生成资料

从项目根目录执行。输入比对需要 Pillow 和 pefile，Win32 模板测量使用 Windows Python 标准库。两条命令将结果写到标准输出。

```powershell
python -B analysis/review/input-comparison/compare_inputs.py
python -B analysis/review/dialogs/probe_command_dialog.py
```

专题目录保存日志、原版反汇编和关键剧本摘录。需要完整解码时，使用参考仓库的 EEX 工具从发行剧本生成 JSON、文本和 `opcodes.json`。以下命令可重建这组样本的完整导出。

```powershell
$names = @('R_00','R_06','R_11','R_12','R_13','S_13','S_41','S_42','S_44','S_45')
$inputs = $names | ForEach-Object { "game/$_.wagan" }
python -B wagang-godot/tools/eex.py --out=analysis/ghidra/.work/eex-export --offsets @inputs
```
