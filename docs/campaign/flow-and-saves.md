# 战役流程与存档恢复

从标题开始新游戏时，序章决定初始装备和剧情分支。战场胜利后，剧本先发放奖励、写入旗标并播放尾声，再询问是否保存。读取过关存档后，应与当时直接继续进入同一段剧情。

[存档操作与原版导入](../saves.md) · [战役回放范围](../implementation.md#战役回放) · [奖励与事件顺序](rewards.md)

## 序章抉择和授枪

`R_00` 的路线初值为 50，`EV[1001]` 至 `EV[1016]` 的初值均为 1050。玩家做出选择前，管毅已经装备轩辕神枪，游戏也已登记图鉴并设置旗标 1322。

| 选择 | 剧情变化 | `R_12` 路线 |
| --- | --- | --- |
| 立即答应 | 路线值改为 55 | 可进入「游龙于野」 |
| 先问问题 | 路线值改为 40，设置旗标 701 | 进入「草莽之气」 |

两条路线都保留神枪和旗标 1322。`R_16` 根据这个旗标判断是否解锁供养。要核对继承结果，需从标题开始新游戏。[序章剧本](../../game/R_00.wagan) · [奖励和旗标](../../analysis/ghidra/PresentationAudit.md#发行样例中的奖励和旗标) · [好感度变量](affection.md)

## 切场与恢复

| 触发条件 | 场景处理 |
| --- | --- |
| 等待玩家输入 | 在序章和城镇按 `Esc` 可快进剧情。等待选人或出征时，按键会保留当前场景。剧本单幕结束后按检查点继续。`R_01:0xC6C`「请继续玩赏」之后还有四幕，全部完成才进入 `S_01`。[城镇输入](../../src/Game/Battle/BattleInput.cs) · [发行剧本](../../game/R_01.wagan) |
| 读档失败 | 战场与城镇可互相读档。绑定失败时尝试恢复原会话，战场保留镜头，城镇从已提交的检查点继续。[读档分派](../../src/Game/Interface/SaveMenu.cs) · [场景绑定](../../src/Game/CampaignFlow.cs) |
| 登记结局 | `R_08/R_53/R_54` 共有四处 `0x0F`，播放片尾后退出。`R_08` 中两处选择同意和初尘离开的分支都会设置旗标 161，下一幕在 `0x1DB92` 登记结局 1。从标题正常读档或快速读档都能在片尾退出。载入误存的已结束战役时返回标题。[原版片尾 `0x42B7C6`](../../analysis/ghidra/annotations/dialogs.tsv) · [剧情出口](../../src/Game/Story/StoryController.cs) |

<a name="存档与续跑"></a>

## 存档与读档

每个 `.wgb` 文件最多 4 MiB，包含战役进度与随机数状态。保存或导入时计算平均等级并写入进度摘要。存档列表只读取摘要，玩家选定存档后，游戏再校验正文并创建会话。关闭「读档随机」后，战斗会沿用存档中的随机数序列。[等级栏](../../analysis/ghidra/RemakeFeasibility.md#保存列表等级) · [文件格式](../../src/Core/Rules/Persistence/CampaignSaveFile.cs) · [存档菜单](../../src/Game/Interface/SaveMenu.cs)

### 城镇存读档

城镇等待玩家输入时可读档，手动存档需剧本许可。城镇存档记录已完成的剧情段、演员位置、库存和旗标，可从标题、战场或另一个城镇恢复。读取城镇存档或进入后续剧情的过关存档时，直接使用剧情窗口尺寸。[城镇读档样本](../../analysis/ghidra/TownSaveAudit.md) · [城镇输入](../../src/Game/Battle/BattleInput.cs)

### 导入原版存档

支持的存档类型、文件命名和覆盖范围见[原版存档导入指南](../saves.md#导入原版存档)。转换分三步进行。

1. [批量导入](../../src/Core/Rules/Persistence/OriginalSaveBatch.cs)按编号扫描主档。发现重复编号时停止，确认前记录各目标文件的修改时间。
2. [读取器](../../src/Core/Original/OriginalSave.cs)解析同一编号的文件。[转换器](../../src/Core/Rules/Persistence/OriginalSaveImport.cs)结合剧本、旗标和扩展变量还原部署，分别恢复战场或剧情状态。先写临时文件，再按重制版读档流程回读校验，最后保留主档修改时间并替换目标文件。若原有存档的修改时间在确认后发生变化，转换器会跳过该编号。
3. 各编号单独处理，单个编号失败不影响后续转换。最后单独合并一次 `Niuniu.wa`，只补充宝物图鉴和结局。[系统记录](#结局记录与环境设置) · [导入检查](../../tests/Persistence/OriginalSaveChecks.cs)

### 原版存档的战场和剧本伴随档

<a name="原版槽位的文件与读档随机数"></a>

原版 D 档保存模式、演员与人物，E 档保存部署、旗标和剧本游标，S 档保存战术快照，B 档保存扩展变量。隔离样本中，缺 E 档可能沿用旧旗标，缺 S 档时可能在单位槽为空的情况下继续战斗。原版进入战场时按系统时钟重设随机数种子。[读档顺序与缺档样本](../../analysis/ghidra/TownSaveAudit.md)

### 战场读档的状态边界

读档时，游戏按恢复的单位与坐标重建地图占位。`EV[5]`、`EV[6]` 随存档恢复，临时胜败条件则根据当前战场重新判断。[战场快照](../../analysis/ghidra/TownSaveAudit.md#战场读档的状态边界) · [完胜判定](rewards.md#s_16-原版完胜判定缺陷)

### 回合末读档与自动存档轮换

载入战场存档后，游戏保留我军阶段和已行动标记。此时直接结束我军阶段会沿用已有存档。若已提交行动或结算战场事件，结束我军阶段时会按剧本许可轮换自动存档，即使仍在同一回合。这条规则适用于手动存档、自动存档和快存。[原版阶段入口](../../analysis/ghidra/annotations/phase.tsv) · [重制版自动存档回归](../../tests/Persistence/AutosaveChecks.cs)

### 剧本保存许可与过关提示

| 时点 | 声音、画面与保存行为 |
| --- | --- |
| 战果与退场 | 战果播放 CD 第 9 曲。58 份战场剧本都在第三场以 `0x24 [255]` 停曲，退场段以 `0x1D` 渐暗地图。首战两条指令依次位于 `S_00:0xC837`、`0xC843`。遮罩从当前透明度渐暗，保持黑屏直到切场。载入战场重置遮罩，新场渐显由剧本触发。[战果音乐](../../analysis/ghidra/annotations/battle-reports.tsv#L45) · [停曲指令](../../analysis/ghidra/annotations/audio.tsv#L10) · [音乐分派](../../src/Game/Story/BattleScenePlayer.cs#L158) · [战场遮罩](../../src/Game/Battle/BattleOutcomeView.cs#L26) |
| 询问保存 | 剧本收尾后，原版切模式 4，在黑底询问「保存进度吗？」。`0x44ED5B` 点「是」才开存档列表，两路在 `0x44ED52` 继续轮询。提示沿用现有声音，后续剧情自行换曲。[原版战斗收尾](../../analysis/ghidra/annotations/phase.tsv#L65) |
| 保存许可 | `0x74` 控制许可，发行参数均为 0 或 1。原版手动菜单查整个值，自动存档检查低字节，过关提示可直接开保存列表。重制版写过关存档也检查许可，已定位的 `S_15` 胜利路径会恢复许可。[原版许可入口](../../analysis/ghidra/annotations/engine-save-permission.tsv) · [重制版许可](../../src/Core/Rules/Persistence/CampaignSave.cs) |
| 接续与重试 | 拒绝保存或离开列表后接续剧情。读过关存档直接恢复已保存的位置。下一战载入失败或取消选将时，可从过渡画面重试，或按许可保存后返回标题。[战役接续](../../src/Game/CampaignFlow.cs) |

### S_15 的过关存档与 R_16 接续

「三斧砍山门」关闭存档，胜利段恢复许可、发 800 金和印绶，请求结束战斗后继续写旗标 0、615 并播放尾声，最后提示保存。定点验证中，直接继续和读回过关存档都保留所得、旗标 615，并执行 `R_16` 第一幕的同一组 191 个步骤。[发行剧本](../../game/S_15.wagan) · [胜利存档入口](../../analysis/ghidra/annotations/phase.tsv) · [重制版胜利段](../../src/Core/Rules/Scripting/BattleScript.cs)

## 败北后返回标题

战场剧本判定败北后，先显示败因并写入段尾旗标，超时则先提示并处理撤退。两条路径与剧情 `0x6A` 共用原版游戏结束图及音效 40。画面淡入后停留 2.5 秒，再在图上弹出「再玩一次吗？」。选「是」回标题，选「否」或关闭确认框退出。超级加速可跳过淡入与等待，确认框仍显示在结束图上。原版剧情再玩由启动器重开引擎，重制版在当前进程返回标题。[原版败北流程](../../analysis/ghidra/PresentationAudit.md#战场败北与游戏结束) · [重制版结束画面](../../src/Game/Story/ScriptScreens.cs) · [重制版标题循环](../../src/Game/Interface/TitleMenu.cs)

## 结局记录与环境设置

原版把结局 0、1、2 直接写到 `Niuniu.wa` 对应字节，结局 1、2 与环境设定共用存储位置。重制版以独立系统记录保存结局和图鉴，环境设定写 `settings.cfg`。读取较早的战役存档仍保留已有收集。[原版设置标注](../../analysis/ghidra/annotations/deploy-save.tsv) · [结局指令](../../analysis/ghidra/annotations/opcodes.tsv) · [系统记录](../../src/Core/Rules/Persistence/SystemRecordFile.cs)
