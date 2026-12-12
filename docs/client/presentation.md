# 客户端画面、声音与输入

剧本负责请求演出，播放器决定何时显示反馈、何时归还输入。战场命中、经验和奖品的结算由核心规则处理。[物攻与经验](../battle/equipment.md) · [奖励时序](../campaign/rewards.md)

## 启动影片

原版 `0x42BA0E` 检查游戏状态的 `0x200` 位，为零时由 `0x42BF80` 播放 3 号影片 `Pre.wmv`，再绘制标题。重制在 Windows 首次打开标题时播放，点击或回车可进入菜单。其他平台直接进入标题，标题音乐随菜单开始。[原版启动标注](../../analysis/ghidra/annotations/graphics.tsv) · [重制标题入口](../../src/Game/Interface/TitleMenu.cs)

## 剧本演出

章节牌依次淡入篇名与剧本标题，最多各停两秒、四秒，点击可提前结束停留。章节牌或影片结束后保持黑屏，直到剧本渐显。入场、结局和游戏结束图读取 GHAI 图像与色表。结局图铺满 640×400 剧情区，至少停留五秒。[静态画面](../../src/Game/Story/ScriptScreens.cs)

### 对白的输入轮询

对白每页三行，保留剧本换行。点击或键盘确认先补齐当前行，再翻页。头像随发言者换边，管毅固定在左。战场对准发言者所在格，城镇按人物位置选上排或下排。抉择逐项显示，展开后可点击或用方向键和确认键选择。原版对白每 100 毫秒轮询一次鼠标。重制按事件推进。原版空格快速点击由 `AutoDLL.dll` 模拟左键，按键重复也会切换。[对白布局](../../analysis/review/dialogue/findings.md) · [快速点击标注](../../analysis/ghidra/annotations/companion.tsv) · [重制对白](../../src/Game/Story/ScriptMessageView.cs)

Esc 快进整段演出，选项仍等待玩家确认。快进照常执行开场单挑经验、授物、满仓处理、旗标和结局记录。[跳过与续跑证据](../../analysis/ghidra/PresentationAudit.md#剧情输入接管跳过和续跑)

### 首位发言者前的空行

对白播放器忽略首位发言者标记 `&` 前的纯空白，保留台词正文换行。发行指令 `0x14` 有五例，分别是 `S_09:0x651B/0x68B6/0x84E1/0x8877` 和 `R_30:0xFBDF`。原版能解析具名台词，是否显示过空框仍待实机观察。重制用第 22 回合存档在内存恢复韩擒虎与触发旗标，游说时管毅直接回应，随后置 44、45。[指令证据](../../analysis/ghidra/annotations/opcodes.tsv#L40) · [共用播放器](../../src/Game/Story/BattleScenePlayer.cs#L294)

### 原版影片跳过

原版开场影片 1 无法跳过。编号至少为 4 的影片仅在首轮输入与请求槽同时满足条件时可提前退出，已隔离验证编号 4，实机时机待测。[原版影片标注](../../analysis/ghidra/annotations/graphics.tsv)

重制在 Windows 播片前停止音乐与音效，优先用 Godot 播放同名 OGV，否则用 Media Foundation 解码原片。点击或回车可跳过，解码失败或缺片时显示片名。其他平台跳过影片并延续当前声音。跳片后继续剧本，包括 `R_54` 的结局指令。[影片播放](../../src/Game/Story/ScriptScreens.cs) · [原片解码](../../src/Core/Original/WindowsMovie.cs) · [片尾指令](../../analysis/ghidra/PresentationAudit.md#发行样例中的奖励和旗标)

### 原版音频和窗口恢复

换景时同曲续播，显式停曲后再请求会从头播放。`R_06` 同曲换景和 15 → 11 → 15 的换曲已做消息对照。原版由外置服务通过 DirectShow 重建播放图循环，重制由 Godot 音频流循环。原版最小化时暂停影片和 MP3、停循环 WAV、隐藏缩小图并缓存卷图位置，恢复时继续影片和背景曲，循环 WAV 不会重播。重制尚未接入等价的最小化处理。[引擎播放](../../analysis/ghidra/annotations/audio.tsv) · [外置服务](../../analysis/ghidra/annotations/companion.tsv) · [重制音频](../../src/Game/Media/BattleAudio.cs)

### 单挑收尾的背景音乐

首战单挑结束后在单挑曲下保留最长约三秒、可点击跳过的停留。重画地图后恢复战场曲，再显示经验。隔离样本核对了计时和请求顺序。[原版单挑收尾](../../analysis/ghidra/annotations/duel.tsv) · [重制收尾](../../src/Game/Battle/BattleDuel.cs)

## 战斗与角色技能演出

| 场合 | 演出顺序 |
| --- | --- |
| <a name="普通策略的逐目标反馈"></a>施策 | 通常先响 SE8、聚焦首目标，再播施策姿势并在画面中部的底框显示技名。八阵图和天气策略跳过起手聚焦。八阵图在播放大型动画时聚焦首个结果目标，间隔 200 毫秒后分组播放效果。炼狱、海啸、龙挂、地裂的大型动画也留出 200 毫秒间隔。主特效后按本轮目标数等待 500、750 或 1,000 毫秒，再逐目标结算。落空同样计入目标数。天气策略在施法后等 250 毫秒再播放结果。飓风无目标时播完起手即收尾。炎雷落空单播失败片。毒烟可以只中毒，致死则跳过中毒。[原版施策与镜头](../../analysis/ghidra/PresentationAudit.md#施法镜头与结果表) · [重制施策](../../src/Game/Battle/Playback/CommandPlayback.cs) |
| 道具、异常与光环 | 馒头、补气酒先举物，图标在目标格淡出，再显示回复量并结算。自然恢复按麻痹、穷计、怯力、迷失、混乱、中毒逐项播放后清状态，明镜一次清除多项。云袖、仙乐、神将、雄师以首目标居中。云袖、仙乐的实际回复量随特效首帧出现。[原版回合效果](../../analysis/ghidra/annotations/phase.tsv) · [动画入口](../../analysis/ghidra/annotations/graphics.tsv) |
| <a name="战场装备经验面板"></a><a name="获得经验与升级的演出时序"></a>数值和经验 | 物攻逐击播放受击和数字，击打结束后才显示附加异常，再逐目标播放变化框，撤框后应用资源与护具经验。首击后的升级可影响下一击。出手者的吸血、人物与武器经验合并在命令收尾。变化框在我军显示五项，其他阵营只显示血量和 MP。人物升级后依次报告成长、新策略。武具升级先播动作，再开装备详情。[面板布局](../../analysis/ghidra/PresentationAudit.md#战场装备经验面板) · [计时与写回](../../analysis/ghidra/PresentationAudit.md#获得经验与升级的演出时序) |
| <a name="致死一击与武将退场"></a>退场与剧本动作 | 先处理击破剧本，再清退仍在场的零血量单位。零血量但仍在场的武将可以演出或复原，例如 `S_30` 左天成先播动作 9 和 SE8，再恢复血量、写旗标。重制接入 13 种发行战场动作，末帧停留和指令回接仍需逐项实机核对。[击破时序](../campaign/rewards.md#击破退场与切场) · [原版退场分支](../../analysis/ghidra/annotations/battle.tsv) · [重制播放器](../../src/Game/Story/BattleScenePlayer.cs) |

青峰山之战第三回合「杀手出现·第二批」在 `S_02:0x35DC` 给王伯当摆出格挡姿势，在 `0x3B74` 给谢映登摆出攻击准备姿势。原版 `0x45778F` 保留这些动作的画面，回到选人后由 `0x44E247` 的定时重绘恢复通常姿势。重制在战场事件处理结束时清除临时姿势，演出中的对白仍可保留姿势。[发行剧本](../../game/S_02.wagan) · [原版定时重绘](../../analysis/ghidra/annotations/graphics.tsv#L7) · [重制事件收尾](../../src/Game/Story/BattleScenePlayer.cs)

能力升降在主特效后逐目标写回属性，再播对应的附片。豪气和八阵的综合强化播 Xben 0x26，八阵的综合弱化播 0x2B。攻击与精神一起强化时共用一段 0x22。[原版附片分派](../../analysis/ghidra/annotations/graphics.tsv) · [重制施策](../../src/Game/Battle/Playback/CommandPlayback.cs)

战备恢复目标的行动资格后播放 Xben 0x2C。成功、失败或解除异常等结果只要播了附片，且目标的血量和策略值没有变化，附片结束后停留 400 毫秒。Xben 播放中按左键或右键可省去当前特效剩余的帧延时，各帧的画面、回调和音效仍会处理。[原版逐目标演出](../../analysis/ghidra/PresentationAudit.md#战斗演出差异)

### 绝招阴影与解除

<a name="踏破连营的麻痹收尾"></a>

原版用色表 `0x2D` 为战场叠棋盘格遮罩，从左到右刷新，技名居中约一秒。苍龙过阵枪、杀手锏和回马枪在击打时再次压暗，处理完血量及经验后恢复。威震八荒及多数自动特技在技名后先恢复。踏破连营出枪后若因麻痹中止，原版会遗留遮罩，重制照常解除。[遮罩与分支](../../analysis/ghidra/annotations/graphics.tsv) · [特技逐列刷新](../../analysis/ghidra/annotations/character-skills.tsv) · [重制演出](../../src/Game/Battle/BattlePresentation.cs)

### 物攻动作表与主副目标反馈

<a name="受击姿势与伤害数字"></a><a name="地图物攻的格挡动作"></a><a name="物攻中的转身时点"></a>

普通攻击、管毅与张善相的专用起手、尽命三锤沿用各自动作表。血量损失数字优先于 MP，纯 MP 损失使用格挡帧、受击音效和黄色数字。两项均无损失时主目标随格挡转向攻方，并保留新朝向。扣血或纯扣 MP 时保留原朝向，实际反击另行转向。零血量主目标可播放收尾音效，零血量副目标只重画。尽命三锤第 17 步只反馈主目标。[帧、取色、坐标与时点](../../analysis/ghidra/annotations/graphics.tsv) · [重制物攻演出](../../src/Game/Battle/Playback/StrikePlayback.cs)

### 施策朝向与阶段灰显

策略起手朝向本轮首个目标，自身施法保留朝向，斜角等距取横向。阵营横幅结束时，我军和敌军入口清全体移动位、行动位并恢复灰显。友军接续我军的标记，读档恢复已有标记。[原版选帧](../../analysis/ghidra/annotations/graphics.tsv) · [阶段入口](../../analysis/ghidra/annotations/phase.tsv) · [重制回合调度](../../src/Game/Battle/BattleTurnController.cs)

### 玄女神刀与血手飞钹

- **`S_41` 玄女神刀。** 先喊话、两次挥击，再显示技名。每名目标先播受击动作 3 与 SE8，保留旧血量和受击姿势 400 毫秒，再由 `0x78` 写新血量。[发行剧本](../../game/S_41.wagan) · [重制技名演出](../../src/Game/Story/BattleScenePlayer.cs)
- **`S_41` 血手飞钹。** 播 SE48、聚焦并预装 MCALL04，然后闪区并施加五项减益。预装 `0x6B` 不会播放动画，`S_45` 妖风的后续 109 才是播放例。[地图特效分派](../../analysis/ghidra/annotations/graphics.tsv) · [发行剧本](../../game/S_41.wagan)
- **`S_44` 血手飞钹。** 发行版 12 个事件有 14 组倒序范围，原版跳过闪区和减益。第六回合的原人数检查为 `(14,6)–(22,14)`，镜头居中于 `(18,10)`，提示第 16 行可能是笔误。重制采用 `(14,14)–(22,16)` 统一人数检查、闪区与减益，镜头改为 `(18,15)`，保留两处直接施放的回退。Windows 客户端已定点播放 `S_41` 玄女神刀、`S_44` 第六回合飞钹和 `S_45` 首次妖风。[倒序范围证据](../../analysis/review/round3/battle/findings.md) · [发行数据修正](../../src/Core/Original/ScenarioCorrections.cs)

### 回马枪的追兵路线

确定追兵落点后，罗成沿本次移动路线退回。追兵逐格检查占位和地形，必要时落到侧格，保留原移动和行动标记。`S_06` 中设罗成从 `(5,5)` 到 `(9,5)`，管毅占 `(6,5)`，原版依次请求盛彦师移动到 `(9,5)`、`(8,5)`、`(7,5)`、`(5,6)`。实际脚步由每次寻路决定。[原版强制移动](../../analysis/ghidra/annotations/commands.tsv) · [追兵移动](../../src/Core/Rules/Combat/SpecialMovement.cs)

## 战场窗口

- **尺寸与 DPI。** 标题、序章与城镇场景为 640×400，菜单、工具栏另计。各窗口共用 100%–200%（每档 25%）的倍率，再按当前屏幕 DPI 缩放，空间不足时等比缩小。默认开启「窗口适应地图」，新开战和战中读档按整个工作区适配。关闭后，战场首次用工作区宽高各 80%，以后从 `window.cfg` 恢复位置、尺寸和最大化状态。缩放保留镜头中心，完整可见的轴居中。[窗口](../../src/Game/Interface/GameWindow.cs) · [视区](../../src/Game/Battle/BattleViewport.cs)
- **悬停与预测。** 格旁简报显示状态，可查看精确血量。血条默认开启。选攻后显示预计伤害与命中，左下装备和属性面板避让单位与简报，空格可开地形卡。[目标预测](../../src/Game/Battle/TargetForecast.cs) · [补充情报](../../src/Game/Battle/BattleHoverDetails.cs)
- **焦点与情报。** 标题菜单与战场命令聚焦首个可用项。缩小图和模板对话框用 Godot 标题栏，Windows 缩小图由主窗持有。武将情报分能力、装备、策略、兵种四页，部队一览可切阵营、按列排序。情报与换装等面板沿用「HP」，详细成长报告用「HP MAX」，装备说明取资源原文。[窗口控件](../../analysis/ghidra/UI.md#窗口图标与控件绘制) · [对话框布局](../../src/Game/Interface/DialogLayout.cs)
- **AI 行动预览。** 依次显示起点移动与攻击范围、落点攻击或施策射程、目标与预测。每段约 0.4 秒，左右键可跳过。开启格消耗与适性时省略默认的 1 和 100%。强制移动只聚焦起点。[预览顺序](../../analysis/ghidra/PresentationAudit.md#友军与敌军的行动预览) · [回合调度](../../src/Game/Battle/BattleTurnController.cs)
- **简报与战果。** 开场、阶段切换使用棋盘格遮罩。胜利条件逐行显示，回合上限最后出现。酬金在战利品前显示，共用色号 `0x1F` 遮罩。有战利品时保留到发物结束，无战利品时随酬金画面解除。[原版战果](../../analysis/ghidra/annotations/battle-reports.tsv) · [战果绘制](../../src/Game/Battle/BattleOutcomeView.cs#L363)

### 战场武将情报中的策略

右键点击战场单位，或从武将一览打开情报，切到「策略」页可查看每条策略的习得等级。点击「习得」列头可按等级排序。

环境设定中的「预览未习得策略」默认开启。已学策略下方会按等级列出当前兵种升至 70 级途中可学的策略。未习得策略仅用暗红色标出习得等级，点击可查看详情。预览不改变施策菜单，也不包含临时借用或转职后才能学到的策略。[策略页](../../src/Game/Interface/OfficerWindow.cs) · [习得与施策规则](../battle/skills.md)

### 胜败条件提示的区域闪烁

| 剧本步骤 | 客户端行为 |
| --- | --- |
| `0x19 / 0x1A / 0x5B` | 分别保存菜单正文、播全屏简报、闪指定区域。`S_00:0x7D2E/0x7D87/0x7DA2` 依次执行，镜头在 `(19,8)` 闪最右列五格。`S_26:0x16444` 与败北段 `0x18E69` 共用矩形 `(19,1)–(25,16)`。[原版指令](../../analysis/ghidra/annotations/opcodes.tsv) |
| 关闭「情报 → 胜利条件」 | 每次覆盖旧矩形。第五参数是 0 或 `0xFFFF` 时重放最后一处，`S_13:0x39BE–0x3A18` 的四个出口只重闪第四个。非零只在当下闪，如 `S_41:0x12A9B`。[区域状态](../../analysis/ghidra/annotations/battle-reports.tsv) |
| 定位并闪烁 | 闭区间四端各裁到地图内，任一轴倒序即跳过。每轴跨 1–3 格取起点，跨至少 4 格取向大坐标取整的中点。原版滚到该格，重制直接移镜。每格叠 48×48 点阵，偶数 `x+y` 用色号 `0x28`，奇数透明，位于地形标记之上、光标与兵模之下。亮灭各十拍，每拍 50 毫秒，三轮约三秒。超级加速跳过等待。[镜头与绘制](../../analysis/ghidra/annotations/battle-reports.tsv) · [播放计时](../../src/Game/Battle/BattlePresentation.cs#L456) |

## 地图、兵模与镜头

以首战为例，`Yun.wa[0]` 提供地形和 20×20 格尺寸，`Fei.WA[0]` 提供色表，`HM00.wa` 按 48×48 格存索引像素。地图和 `face.wa` 的兵模共用当场色表，重制保留完整通道精度，原版取各通道高四位。格框和异常图标取自 `Kao.wa`。待机、中毒变色与异常图标分别按拍更新，暗杀倒数非零时加入图标候选。移动逐格播放脚步声。[原版地图与色表](../../analysis/ghidra/annotations/graphics.tsv) · [兵模显示核查](../../analysis/ghidra/PresentationAudit.md#战场兵模与兵种页)

战场贴边立即卷动，之后约每 100 毫秒一步。悬停走一格，按住左键走八格，角落可同时走两轴。指针按实际可卷的方向切换八向箭头，滚到地图尽头时恢复普通箭头。[卷图核查](../../analysis/ghidra/PresentationAudit.md#战场地图滚动) · [指针资源](../../analysis/ghidra/PresentationAudit.md#战场鼠标指针)

原版用 `Kao.wa` 的绿色点阵框标出策略波及格。重制沿用攻击预览框的双层圆角样式，以外深绿、内亮绿的描边标出中心以外的波及格。红底表示可选目标范围。[战场光标绘制](../../src/Game/Battle/BattleBoard.cs)

环境设定中的「普攻波及范围」默认开启。查看射程或选择普攻目标时，鼠标移到射程内的任意格子都能用绿框查看穿透、四邻或八邻波及范围。空格和友军格也能预览，只有敌方单位可作为普攻目标。AI 普攻选定目标时也显示。预览按兵种、人物和装备最终生效的常规范围计算，不预测概率特技、特殊绝招或围攻。[波及规则](../../src/Core/Rules/Combat/PhysicalAttackArea.cs) · [简报](../../src/Game/Battle/TargetForecast.cs)

### 大河上的兵模

逻辑地形为 13（大河）时，`wagan.wa:0x45151A` 用 `Kao.wa` 遮罩擦去兵模下部，`0x451745` 再叠 48×48 的船身。遮罩和船身随战场动画拍切换两帧，向右时镜像左向素材。64×64 的攻击帧使用对应尺寸的遮罩，船身居中叠绘。重制在待机、移动和战场动作中使用这套素材，移动时按当前步的起始格判断地形。[原版合成标注](../../analysis/ghidra/annotations/graphics.tsv) · [重制船身绘制](../../src/Game/Battle/BattleBoard.cs)

本仓库的瓦岗发行版在这两处只比较地图格的地形号，装备黄骠马或具有「水军」异术的丁天庆在大河上仍显示船身。曹操传另有「破浪履」补丁，将「恶路移动」改成「凌波微步」，使具有该特效的单位在大河上省去船身。[瓦岗地形规则标注](../../analysis/ghidra/annotations/movement.tsv) · [曹操传补丁作者说明](https://www.xycq.org.cn/forum/viewthread.php?action=printable&tid=59356)
