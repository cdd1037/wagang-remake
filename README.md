# 瓦岗原版 Ghidra 研究工程

用 Ghidra 的 **File → Open Project** 打开 `project/Wagang.gpr`，然后双击 `wagan.wa` 进入引擎，或双击 `wg.exe` 查看启动器。两个程序各自使用以 `0x400000` 为基址的地址空间。按 G 可跳到当前程序的地址，按 L 可在地址上查看或编辑标签。初始工程使用 Ghidra 12.2、JDK 25 建立。

| 程序 | 可直接查看的标注 | 入口示例 |
| --- | --- | --- |
| `wg.exe` | 启动器 13 处，含素材解包和创建子进程 | `0x401160 LauncherMain`。正常启动路径在 `0x402902` 以 `WaGan.wa` 为命令行调用 `CreateProcessA`。 |
| `wagan.wa` | 声音 31 处，战场和相关剧本行为 33 处 | 剧本音效从 `0x4157B4 ScriptOp23Wave` 进入 `0x474A07 DispatchScriptWaveMode`。战场命令窗见 `0x45BC05 OpenBattleCommandDialog`。 |

## 研究资料

[启动器](annotations/launcher.tsv)、[声音](annotations/audio.tsv)和[战场](annotations/battle.tsv)按程序名和虚拟地址保存。一行对应一个函数、数据标签或调用点，每行含中文结论和证据位置。来源路径以含 `game/`、`analysis/` 和 `wagang-godot/` 的工作区为起点。剧本文件偏移只出现在结论和证据中。数据库中的中文说明显示为 Listing 视图的前置注释，可从调用点导航到命名函数。

## 更新与重建

在当前研究目录运行以下命令，先关闭在 Ghidra 中打开的同一工程。脚本会检查两个游戏文件是否与[输入哈希](programs.tsv)一致。首次执行时建立工程并自动分析，已有程序直接复用。导入会保留研究标记块以外的手写注释；已有手工函数名与表格冲突时会报告地址，供人工合并。

```powershell
python -B manage.py sync
python -B manage.py verify
```

`sync` 写入后会另起只读会话，逐程序核验哈希、函数名、标签和注释。`verify` 可单独执行读取核验。若 Ghidra 的无界面启动器不在 PATH，可用 `--headless "C:\path\to\ghidra\support\analyzeHeadless.bat"` 指定。日志、临时文件和分析缓存位于本目录的 `.work/`。

本目录是独立的本地 Git 仓库。Git 保存标注和重建脚本，Ghidra 实际使用的数据库位于 `project/Wagang.rep/`，与 `Wagang.gpr` 一起保留在本机。后续要通过 Git 带走的手工命名和研究结论，也应更新到对应 TSV。
