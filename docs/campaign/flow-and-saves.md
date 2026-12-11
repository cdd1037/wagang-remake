# 战役接续与存读档

新游戏从序章开始，战场胜利后先执行剧本收尾，再决定保存和切场。读档从档内的场景与剧本位置接续。连续游玩的覆盖范围见[战役回放](../implementation.md#战役回放)。

## 序章抉择和授枪

`R_00` 初始路线值 50，`EV[1001..1016]` 为 1050。管毅先装备轩辕神枪，登记图鉴并置旗标 1322，再出现选择。立即答应把路线值改为 55，`R_12` 可进「游龙于野」。先问问题改为 40、置 701，进「草莽之气」。两路都保留神枪与解锁旗标，`R_16` 用 1322 判断供养解锁。核对继承需从标题开新游戏。[序章剧本](../../game/R_00.wagan) · [发行旗标与快进](../../analysis/ghidra/PresentationAudit.md#发行样例中的奖励和旗标)

## 切场与恢复

| 出口 | 接续位置 |
| --- | --- |
| 等待玩家输入 | 序章、城镇的 Esc 用于快进，等选人或出征时停在当前场景。剧本单幕结束后按检查点继续。`R_01:0xC6C`「请继续玩赏」之后还有四幕，全部完成才进入 `S_01`。[城镇输入](../../src/Game/Battle/BattleInput.cs) · [发行剧本](../../game/R_01.wagan) |
| 读档失败 | 战场与城镇可互相读档。绑定失败时尝试恢复原会话，战场保留镜头，城镇从已提交的检查点继续。[读档分派](../../src/Game/Interface/SaveMenu.cs) · [场景绑定](../../src/Game/CampaignFlow.cs) |
| 登记结局 | `0x0F` 共见于 `R_08/R_53/R_54` 四处，播片尾后退出。`R_08` 的两处同意和初尘离开都置 161，下一幕在 `0x1DB92` 登记结局 1。标题普通读档与快读均接收退出结果，读回旧版误存的已结束战役则回标题。[原版片尾 `0x42B7C6`](../../analysis/ghidra/annotations/dialogs.tsv) · [剧情出口](../../src/Game/Story/StoryController.cs) |

## 存档与续跑

单个 `.wgb` 保存战役与随机状态，最多 4 MiB。列表先读等级与进度摘要，选档后再校验正文并构造会话。手动保存有 100 槽，读档列出已有手动档和八个自动槽，也支持命名档。战斗「读档随机」默认开启，关闭时沿用存档的随机序列。[文件格式](../../src/Core/Rules/Persistence/CampaignSaveFile.cs) · [存档菜单](../../src/Game/Interface/SaveMenu.cs)

### 城镇存读档

等待城镇输入时可读档，手动保存需剧本许可。城镇档记录已完成的剧情段、演员位置、库存和旗标。可从标题、战场或另一个城镇恢复该档。恢复城镇档或接续剧情的过关档时，直接使用剧情窗口尺寸。城镇待命时 Esc 保留当前场景。[城镇续跑样本](../../analysis/ghidra/TownSaveAudit.md) · [城镇输入](../../src/Game/Battle/BattleInput.cs)

### 原版存档的战场和剧本伴随档

<a name="原版槽位的文件与读档随机数"></a>

原版 D 档保存模式、演员与人物，E 档保存部署、旗标和剧本游标，S 档保存战术快照，B 档保存扩展变量。隔离样本中，缺 E 档可能沿用旧旗标，缺 S 档可能带着空单位槽续跑。原版进入战场时按时钟重新播种。[读档顺序与缺档样本](../../analysis/ghidra/TownSaveAudit.md)

### 战场读档的状态边界

按恢复的单位与坐标重建占位。扩展整数 5、6 随档恢复，临时胜败条件重新检查。[战场快照](../../analysis/ghidra/TownSaveAudit.md#战场读档的状态边界) · [完胜判定](rewards.md#s_16-原版完胜判定缺陷)

### 回合末读档与自动存档轮换

载入战场档时保留我军阶段和已行动标记。手动档、自动档和快捷档读回后，直接结束我军阶段会沿用已有存档并推进阶段。提交行动或结算战场事件后，结束我军阶段时按剧本许可轮换自动槽。同一回合也可以保存新的进度。[原版阶段入口](../../analysis/ghidra/annotations/phase.tsv) · [重制自动存档回归](../../tests/Persistence/AutosaveChecks.cs)

### 剧本保存许可与过关提示

| 时点 | 声音、画面与保存行为 |
| --- | --- |
| 战果与退场 | 战果播放 CD 第 9 曲。58 份战场剧本都在第三场以 `0x24 [255]` 停曲，退场段以 `0x1D` 渐暗地图。首战两条指令依次位于 `S_00:0xC837`、`0xC843`。遮罩从当前透明度渐暗，保持黑屏直到切场。载入战场重置遮罩，新场渐显由剧本触发。[战果音乐](../../analysis/ghidra/annotations/battle-reports.tsv#L45) · [停曲指令](../../analysis/ghidra/annotations/audio.tsv#L10) · [音乐分派](../../src/Game/Story/BattleScenePlayer.cs#L150) · [战场遮罩](../../src/Game/Battle/BattleOutcomeView.cs#L26) |
| 询问保存 | 剧本收尾后，原版切模式 4，在黑底询问「保存进度吗？」。`0x44ED5B` 点「是」才开存档列表，两路在 `0x44ED52` 继续轮询。提示沿用现有声音，后续剧情自行换曲。[原版战斗收尾](../../analysis/ghidra/annotations/phase.tsv#L65) |
| 保存许可 | `0x74` 控制许可，发行参数均为 0 或 1。原版手动菜单查整个值，自动档查低字节，过关提示可直接开保存列表。重制写过关档也检查许可，已定位的 `S_15` 胜利路径会恢复许可。[原版许可入口](../../analysis/ghidra/annotations/engine-save-permission.tsv) · [重制许可](../../src/Core/Rules/Persistence/CampaignSave.cs) |
| 接续与重试 | 拒绝保存或离开列表后接续剧情。读过关档直接恢复已保存的位置。下一战载入失败或取消选将时，可从过渡画面重试，或按许可保存后返回标题。[战役接续](../../src/Game/CampaignFlow.cs) |

### S_15 的过关存档与 R_16 接续

「三斧砍山门」关闭存档，胜利段恢复许可、发 800 金和印绶，请求结束战斗后继续写旗标 0、615 并播放尾声，最后提示保存。定点验证中，直接继续和读回过关档都保留所得、旗标 615，并执行 `R_16` 第一幕的同一组 191 个步骤。[发行剧本](../../game/S_15.wagan) · [胜利存档入口](../../analysis/ghidra/annotations/phase.tsv) · [重制胜利段](../../src/Core/Rules/Scripting/BattleScript.cs)

## 败北后返回标题

战场剧本判败会先播放剧本提供的败因并执行段尾旗标，超时则先提示并处理撤退。两条路径与剧情 `0x6A` 共用原版游戏结束图及音效 40。画面淡入后停留 2.5 秒，再在图上弹出「再玩一次吗？」。选「是」回标题，选「否」或关闭确认框退出。超级加速可跳过淡入与等待，确认框仍显示在结束图上。原版剧情再玩由启动器重开引擎，重制在当前进程重进标题。[原版败北流程](../../analysis/ghidra/PresentationAudit.md#战场败北与游戏结束) · [重制结束画面](../../src/Game/Story/ScriptScreens.cs) · [重制标题循环](../../src/Game/Interface/TitleMenu.cs)

## 结局记录与环境设置

原版把结局 0、1、2 直接写到 `Niuniu.wa` 对应字节，结局 1、2 与环境设置冲突。重制以独立系统记录保存结局和图鉴，环境设定写 `settings.cfg`。读取较早的战役档仍保留已有收集。[原版设置标注](../../analysis/ghidra/annotations/deploy-save.tsv) · [结局指令](../../analysis/ghidra/annotations/opcodes.tsv) · [系统记录](../../src/Core/Rules/Persistence/SystemRecordFile.cs)
