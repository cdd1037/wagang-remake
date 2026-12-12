# 瓦岗原版 Ghidra 研究工程

[研究专题索引](../README.md#专题索引) · [定向逆向流程](#定向逆向流程) · [标注表](#研究资料) · [更新与重建](#更新与重建)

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

## 定向逆向流程

1. **先查现有 Ghidra 数据库。** 用标注表或覆盖清单定位入口，再在对应程序中沿反编译、指令和交叉引用追踪调用关系。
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

## 研究资料

查行为先用[研究专题索引](../README.md)，查函数覆盖口径用[逐函数覆盖清单](Coverage.md)。每条标注用程序名和虚拟地址定位，Listing 显示中文说明，来源路径相对工作区根目录。剧本偏移从单个文件起算。补录的字段、访问器和指令也保留了出处。[代码与文档补录](annotations/code-doc-backfill.tsv)

| 研究主题 | 可从哪里入手 |
| --- | --- |
| [剧本解释器](annotations/interpreter.tsv) · [剧本指令](annotations/opcodes.tsv) | 从本机 `0x410A3E` 分派表按编号跳到处理函数。0x02–0x79 共 120 个入口，部分沿用声音、装备、场景与单挑表中的命名；0x00、0x01 由分派器内联处理。入口地址已对照本机指针，行为说明可按行追溯来源。 |
| [发行剧本未使用的指令](EEX.md) | 11 条指令的参数与执行路径，包含气候／天气两字段、同步启动器消息和指向固定文件偏移的 `0x72`。 |
| [剧本与战斗](annotations/scenario.tsv) · [战场操作](annotations/battle.tsv) | 查骰点随机数、伏兵、人物兵模、血量归零、策略结算及战场命令。 |
| [装备与仓库](annotations/inventory.tsv) | 查入队配装、离队返仓、扣物优先级、图鉴登记及奖励归属。 |
| [对话框](annotations/dialogs.tsv) · [工具栏](annotations/toolbar.tsv) | 查标题花色、读写存档、头像落点、出征槽位、顶部菜单和城镇动作按钮。 |
| [声音](annotations/audio.tsv) · [启动器](annotations/launcher.tsv) | 查 WAV 播放占用、背景音乐、启动前素材准备及进程入口。 |
| [单挑](annotations/duel.tsv) | 从 0x68 准备双方，到单人动作、交锋、胜负演出及 0x5F 回到战场。 |
| [战场移动与 AI](annotations/movement.tsv) | 查地形移动消耗、控制区、射程、候选目标评分与行动顺序。 |
| [图像与特效](annotations/graphics.tsv) | 查地图宽高、兵模镜像、调色板、天气栏以及策略特效的加载和绘制。 |
| [战斗公式](annotations/combat.tsv) · [数据与成长](annotations/growth.tsv) | 查物理攻击的命中、致命、连击和反击，策略分派与结算，人物和装备记录、等级及经验。 |
| [回合流程](annotations/phase.tsv) · [人物技能](annotations/character-skills.tsv) | 查阵营阶段切换、相邻技能触发、异常恢复、能力变化衰退，以及行动结束后的技能效果。 |
| [宿痕与出手异常](ScarResearch.md) | 扬州之战的能力回写、材料显示与进阶、B 档短读和特技判定除零。 |
| [武将情报](annotations/officer-info.tsv) · [一览和战场预测](annotations/battle-reports.tsv) | 查武将主窗和四个页签、人物浏览名单、装备与策略详情、技能说明，以及部队一览、地形一览、缩小图和行动预测。 |
| [战场命令](annotations/commands.tsv) | 查九种绝招、围攻和破围、连续行动、交给、行囊及命令取消后返回哪一层。 |
| [出征、部署与存档](annotations/deploy-save.tsv) | 查出征名单、轮换自动存档、剧情恢复、角色行走和头像显示。 |
| [交易](annotations/trade.tsv) | 查买卖价格和数量上限、装备预览，以及仓库与队员所穿装备如何分别计数。 |

### 异常恢复的随机判定顺序

原版依次判定麻痹、穷计、怯力、迷失、混乱、中毒，魏征「明镜」走独立清除分支。历史参考仓库 `bb4237d` 把中毒放到第三位，同一随机序列可能因此解除不同异常。[原版阶段标注](annotations/phase.tsv) · [参考仓库恢复函数](../../wagang-godot/game/src/battle/battle_phase.gd#L156)

## 来源书签

普通攻击与施策各阶段的地址、取消分支、扣费和行动交还已集中到[战斗入口复核](BattleAudit.md#玩家普通攻击如何执行并交还输入)。查原版界面的资源模板和消息分派见[窗口与控件](UI.md)。

在 Ghidra 的 Bookmarks 查 `Wagang upstream / source` 可追溯上游原文。每个程序地址的书签汇集上游文件和行号。涉及区间端点、数据字段或数值误识别时，以地址对应的研究注释为准。上游剧本规范和补丁描述的部分勘误见本地参考仓库提交 `c8f24fc`，书签仍指向生成时的固定版本。[上游基线](https://github.com/seedds/wagang-godot/tree/bb4237d1ecf651dbda1041c66223d6fd45e7ddae)

## 本地文件清理

[存读档探针](TownSaveAudit.md#复跑存读档探针)和[函数扫描脚本](scripts/scan_function_gaps.py)随仓库保存在 `scripts/`。可以单独清理 `.work/coverage/` 的 TSV 和 `.work/function-gap-audit/` 的 JSON，复查时按[逐函数导出](Coverage.md#重新生成逐函数表)和[漏识别核查](Coverage.md#函数漏识别核查)重新生成。

保留 `project/` 中的工程和数据库。[MCP 启动脚本](start-mcp.ps1)使用 `.work/mecha_ghidra/.venv/`。清理其他目录前，先确认其中是否有本机依赖、仍在使用的日志或数据库备份。

## 更新与重建

在 `analysis/ghidra/` 目录中运行命令前，先关闭其他 Ghidra 进程中打开的同一工程。脚本会校对[原版文件的哈希值](programs.tsv)，复用已有程序，并保留研究标记块以外的手写注释。

### 同步标注

日常修改标注时，用 `--program` 指定发生变化的程序。以下命令只同步游戏引擎。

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
