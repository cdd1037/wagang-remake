# 瓦岗原版 Ghidra 研究工程

[研究专题](#研究专题) · [标注表](annotations/README.md) · [函数覆盖](Coverage.md) · [打开工程](#打开已有工程) · [定向逆向流程](#定向逆向流程) · [只读查询](#只读查询) · [更新与重建](#更新与重建)

## 研究专题

文中的「主库」指本仓库的 `src/Core` 和 `src/Game`。原版地址按程序区分，剧本偏移从各自文件开头起算。

| 范围 | 核对内容 |
| --- | --- |
| 战斗行动 | [攻击、施策与经验](battle/actions.md) · [阶段、退场与战果](battle/phases.md) · [地形与 AI 选敌](battle/targeting.md) |
| 技能与关卡 | [宿力与剧情单挑](battle/spirit-duels.md) · [宿痕与出手异常](battle/scars.md) · [S_45 妖风](battle/s45-wind.md) · [S_50 苏烈](battle/s50-sulie.md) |
| 剧本与奖励 | [EEX 条件与指令](campaign/eex.md) · [战役分支与切场](campaign/events.md) · [胜利同轮拾取](campaign/victory-pickups.md) |
| 队伍与城镇 | [伍氏入队](campaign/recruitment.md) · [出征与配装](campaign/equipment.md) · [行走、交易与点击](campaign/town.md) · [存档与恢复](campaign/saves.md) |
| 客户端 | [窗口、字体与控件](client/windows.md) · [鼠标与剧情输入](client/input.md) · [演出与音效](client/presentation.md) |

[待复核问题](../../docs/implementation.md#待复核) · [主库开发手册](../../docs/README.md) · [历史 Godot 对照](../review/README.md)

## 定向逆向流程

1. **先查现有 Ghidra 数据库。** 用[标注表](annotations/README.md)或[覆盖清单](Coverage.md)定位入口，再在对应程序中沿反编译、指令和交叉引用追踪调用关系。
2. **按共用入口成组查。** 优先查会改变战斗结果、人物技能和动画、奖励、剧情旗标或切场的分支。同一分派路径集中核查，单独验证有独立条件或不同表现的例外。
3. **只对静态证据不足的关键行为做定点验证。** 例如动作用哪个序列、何时播放，或切场前奖励和旗标是否写完。选能区分分支的最小样本。常规研究限于本轮涉及的程序与剧本片段。
4. **记录依据和结论。** 标明程序和地址、已确认的行为、与重制版的差异及仍待验证的例外。同一专题的标注先写入 TSV，集中[同步到对应程序](#同步标注)。发现可能漏算奖励、漏写旗标或因切场跳过事件时，主动向用户报告，并记入[实现进度与待办](../../docs/implementation.md)。

### MCP 批量保存

1. 纯查询不调用 `db.save()`。
2. 先完成反编译和核对，再把需要直接写库的相关修改放进 `db.write(说明, 回调)` 的短事务。回调抛出异常时本批修改回滚。按专题维护的标注仍需写入对应的 TSV。
3. 专题结束时，对本次修改过的程序各调用一次 `db.save()`。

## 只读查询

以下命令在 `analysis/ghidra/` 下运行。只读查询仍需取得工程锁，请先确认没有其他 Ghidra 进程或 MCP 服务占用该工程。

使用[配套的 PyGhidra 环境](Coverage.md#函数漏识别核查)运行[地址查询](scripts/inspect_addresses.py)，可以一次查询多个地址。默认查询 `wagan.wa`，输出注释、交叉引用和反编译结果。加 `--disassembly` 查看指令。

```powershell
python -B scripts/inspect_addresses.py 0x4109EF 0x45BC05
python -B scripts/inspect_addresses.py --program wg.exe 0x401160 --disassembly
```

核对已保存的研究标注用 `python -B manage.py verify --program wagan.wa`。省略 `--program` 时一次检查五个程序。[逐函数表和漏识别扫描](Coverage.md)也使用只读接口。

这些命令用 `getReadOnlyDomainObject` 打开程序，避免生成用于下次保存的数据库副本。单独给 `analyzeHeadless -process` 加 `-readOnly` 会丢弃修改，但仍可能触发后台预复制。日志、工程索引和导出结果仍可能写入磁盘。

## 打开已有工程

在 Ghidra 中选择 **File → Open Project**，打开本目录下的 `project/Wagang.gpr`。双击 `wagan.wa` 查看游戏引擎，双击 `wg.exe` 查看启动器。按 `G` 跳转到当前程序内的地址，按 `L` 查看或编辑标签。首次建立工程时使用了 Ghidra 12.2 和 JDK 25。

`wagan.wa`、`wg.exe` 和 `mp3serv.dat` 的基址均为 `0x400000`，两个 DLL 的基址均为 `0x10000000`。查地址时先确认选中的程序。

| 程序 | 可直接查看的标注 | 入口示例 |
| --- | --- | --- |
| `wg.exe` | 素材解包、创建子进程及剧情结束后的再次启动 | `0x401160 LauncherMain`。正常启动路径在 `0x402902` 创建 `WaGan.wa` 进程，剧情结束后再玩的入口在 `0x402156`。 |
| `wagan.wa` | 剧本解释器、战场、声音、装备、窗口及工具栏 | 剧本分派见 `0x4109EF DispatchScenarioOpcode`。战场命令窗见 `0x45BC05 OpenBattleCommandDialog`。 |
| `AutoDLL.dll` | 空格切换快速点击、固定槽存档设置 | `0x10001200 StartFastClickIfEnabled`。 |
| `Koeicda.dll` | 背景音乐请求、暂停、恢复、停止与状态桩 | `0x10001080 GetMp3ServiceWindow`。 |
| `mp3serv.dat` | 还原了 MP3 服务的播放列表、DirectShow 回放、循环与退出 | `0x401D6B DispatchMp3ServiceMessage`。 |

## 更新与重建

在 `analysis/ghidra/` 目录中运行命令前，先关闭其他 Ghidra 进程中打开的同一工程。脚本会校对[原版文件的哈希值](programs.tsv)，复用已有程序，并保留研究标记块以外的手写注释。

### 同步标注

日常修改[标注表](annotations/README.md)时，用 `--program` 指定发生变化的程序。以下命令只同步游戏引擎。

```powershell
python -B manage.py sync --program wagan.wa
```

同步先只读核对工程中已保存的内容。核对通过的程序跳过写入，缺少的程序走首次导入。需要更新的程序各打开一次进行写入，集中应用标注、书签、界面引用和跳表后保存一次。

脚本会匹配原地址、旧研究名和标记块，再更新已复核的符号名。遇到其他手工函数名冲突时，脚本会报告地址，供人工合并。同步时还会按[跳表入口](jump-tables.tsv)从程序映像读取目标地址，恢复跳转引用和反编译分支。

### 首次建立或完整同步

首次导入 `mp3serv.dat` 前，先为当前 Python 安装映像还原依赖。第二条命令用于建立工程并自动分析，也可以对已有工程执行完整同步。

```powershell
python -m pip install pefile unicorn
python -B manage.py sync
```

如果 Ghidra 的无界面启动器不在 PATH，可用 `--headless "C:\path\to\ghidra\support\analyzeHeadless.bat"` 指定路径。日志、临时文件和分析缓存位于本目录的 `.work/`。要从本地参考仓库的固定版本重建来源书签，运行 `python -B upstream_index.py`。

数据库 `project/Wagang.rep/` 和工程文件 `project/Wagang.gpr` 只保存在本机。需要随 Git 共享的手工命名和研究结论，请同步到对应的 TSV 标注表。

## 本地文件清理

[存读档探针](campaign/saves.md#复跑存读档探针)和[函数扫描脚本](scripts/scan_function_gaps.py)随仓库保存在 `scripts/`。可以单独清理 `.work/coverage/` 的 TSV 和 `.work/function-gap-audit/` 的 JSON，复查时按[逐函数导出](Coverage.md#重新生成逐函数表)和[漏识别核查](Coverage.md#函数漏识别核查)重新生成。

保留 `project/` 中的工程和数据库。[MCP 启动脚本](start-mcp.ps1)使用 `.work/mecha_ghidra/.venv/`。清理其他目录前，先确认其中是否有本机依赖、仍在使用的日志或数据库备份。
