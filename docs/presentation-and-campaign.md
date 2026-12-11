# 游戏演出与战役流程

## 启动影片

原版在 `0x42BA0E` 进入开屏播放例程，游戏状态的 `0x200` 位为零时由 `0x42BF80` 播放 3 号影片 `Pre.wmv`，随后绘制标题图。重制在 Windows 首次打开标题时播放，可点击影片或按回车进入标题。标题音乐随菜单开始播放。其他平台直接进入标题。[原版启动标注](../analysis/ghidra/annotations/graphics.tsv) · [重制标题入口](../src/Game/Interface/TitleMenu.cs)

## 剧本演出

章节牌依次淡入篇名和剧本标题，各停留最多两秒、四秒，点击可提前结束当前停留。章节牌或剧本影片结束后，画面保持黑屏，等剧本下一次渐显。入场、结局和游戏结束图直接读取 GHAI 图像及色表。结局图铺满 640×400 剧情区，至少停留五秒。Windows 执行视频指令时先停止音乐和音效，有同名 OGV 时优先用 Godot 播放，否则用 Media Foundation 解码原版影片。缺片或解码失败时显示片名，再继续剧本。其他平台跳过视频播放，保留当前音乐和音效，继续执行后续剧情。[影片和静态画面](../src/Game/Story/ScriptScreens.cs) · [原版影片读取](../src/Core/Original/WindowsMovie.cs)

### 对白的输入轮询

对白每页三行，保留剧本换行。点击或键盘确认先补齐当前行，再翻页。头像随发言者换边，管毅固定在左。战场对准发言者所在格，城镇按人物位置选上排或下排。抉择逐项显示，展开后可点击或用方向键和确认键选择。原版对白每 100 毫秒轮询一次鼠标。重制按事件推进。原版空格快速点击由 `AutoDLL.dll` 模拟左键，按键重复也会切换。[对白布局](../analysis/review/dialogue/findings.md) · [快速点击标注](../analysis/ghidra/annotations/companion.tsv) · [重制对白](../src/Game/Story/ScriptMessageView.cs)

Esc 快进整段演出，选项仍等待玩家确认。快进照常执行开场单挑经验、授物、满仓处理、旗标和结局记录。[跳过与续跑证据](../analysis/ghidra/PresentationAudit.md#剧情输入接管跳过和续跑)

### 首位发言者前的空行

发行剧本的对白指令 `0x14` 有五处以换行紧接发言者标记 `&` 开头。南阳关救援战 `S_09` 的四处位于 `0x651B`、`0x68B6`、`0x84E1`、`0x8877`，涵盖管毅游说和挑战韩擒虎。`R_30:0xFBDF` 是贾润甫的对白。原版解析器会继续处理具名台词，原版是否出现可见空框尚未实机核对。[指令标注](../analysis/ghidra/annotations/opcodes.tsv#L40)

重制曾把开头的换行显示成独立的旁白框。战场和城镇共用的对白播放器现在忽略首位发言者前仅由空白字符组成的内容，并保留台词正文的换行。定点验证从第 22 回合的存档副本加载战场，在内存中恢复韩擒虎的在场状态和触发所需的旗标后，重放游说分支。韩擒虎问起轩辕神枪后直接显示管毅的回应，随后写入旗标 44 和 45。[共用对白播放器](../src/Game/Story/BattleScenePlayer.cs#L294)

### 原版影片跳过

原版开场影片 1 无法跳过。编号至少为 4 的影片只能在首轮输入与既有请求槽值同时满足条件时提前退出，隔离样本覆盖了编号 4。实机时机待测。重制在播放时接受点击或回车跳过，`R_54` 后续结局指令照常执行。[原版影片标注](../analysis/ghidra/annotations/graphics.tsv) · [片尾指令](../analysis/ghidra/PresentationAudit.md#发行样例中的奖励和旗标)

### 原版音频和窗口恢复

换景时同曲续播，显式停曲后再请求会从头播放。`R_06` 同曲换景和 15 → 11 → 15 的换曲已做消息对照。原版由外置服务通过 DirectShow 重建播放图循环，重制由 Godot 音频流循环。原版最小化时暂停影片和 MP3、停循环 WAV、隐藏缩小图并缓存卷图位置，恢复时继续影片和背景曲，循环 WAV 不会重播。重制尚未接入等价的最小化处理。[引擎播放](../analysis/ghidra/annotations/audio.tsv) · [外置服务](../analysis/ghidra/annotations/companion.tsv) · [重制音频](../src/Game/Media/BattleAudio.cs)

### 单挑收尾的背景音乐

首战单挑结束后在单挑曲下保留最长约三秒、可点击跳过的停留。重画地图后恢复战场曲，再显示经验。隔离样本核对了计时和请求顺序。[原版单挑收尾](../analysis/ghidra/annotations/duel.tsv) · [重制收尾](../src/Game/Battle/BattleDuel.cs)

## 战斗与角色技能演出

| 场合 | 演出顺序 |
| --- | --- |
| <a name="普通策略的逐目标反馈"></a>施策 | 通常先响 SE8、聚焦首目标，再播施策姿势并在画面中部的底框显示技名。八阵图和天气策略跳过起手聚焦。八阵图在播放大型动画时聚焦首个结果目标，间隔 200 毫秒后分组播放效果。炼狱、海啸、龙挂、地裂的大型动画也留出 200 毫秒间隔。主特效后按本轮目标数等待 500、750 或 1,000 毫秒，再逐目标结算。落空同样计入目标数。天气策略在施法后等 250 毫秒再播放结果。飓风无目标时播完起手即收尾。炎雷落空单播失败片。毒烟可以只中毒，致死则跳过中毒。[原版施策与镜头](../analysis/ghidra/PresentationAudit.md#施法镜头与结果表) · [重制施策](../src/Game/Battle/Playback/CommandPlayback.cs) |
| 道具、异常与光环 | 馒头、补气酒先举物，图标在目标格淡出，再显示回复量并结算。自然恢复按麻痹、穷计、怯力、迷失、混乱、中毒逐项播放后清状态，明镜一次清除多项。云袖、仙乐、神将、雄师以首目标居中。云袖、仙乐的实际回复量随特效首帧出现。[原版回合效果](../analysis/ghidra/annotations/phase.tsv) · [动画入口](../analysis/ghidra/annotations/graphics.tsv) |
| <a name="战场装备经验面板"></a><a name="获得经验与升级的演出时序"></a>数值和经验 | 物攻逐击播放受击和数字，击打结束后才显示附加异常，再逐目标播放变化框，撤框后应用资源与护具经验。首击后的升级可影响下一击。出手者的吸血、人物与武器经验合并在命令收尾。变化框在我军显示五项，其他阵营只显示血量和 MP。人物升级后依次报告成长、新策略。武具升级先播动作，再开装备详情。[面板布局](../analysis/ghidra/PresentationAudit.md#战场装备经验面板) · [计时与写回](../analysis/ghidra/PresentationAudit.md#获得经验与升级的演出时序) |
| <a name="致死一击与武将退场"></a>退场与剧本动作 | 先处理击破剧本，再清退仍在场的零血量单位。零血量但仍在场的武将可以演出或复原，例如 `S_30` 左天成先播动作 9 和 SE8，再恢复血量、写旗标。重制接入 13 种发行战场动作，末帧停留和指令回接仍需逐项实机核对。[击破时序](reward-events.md#击破退场与切场) · [原版退场分支](../analysis/ghidra/annotations/battle.tsv) · [重制播放器](../src/Game/Story/BattleScenePlayer.cs) |

青峰山之战第三回合「杀手出现·第二批」在 `S_02:0x35DC` 给王伯当摆出格挡姿势，在 `0x3B74` 给谢映登摆出攻击准备姿势。原版 `0x45778F` 保留这些动作的画面，回到选人后由 `0x44E247` 的定时重绘恢复通常姿势。重制在战场事件处理结束时清除临时姿势，演出中的对白仍可保留姿势。[发行剧本](../game/S_02.wagan) · [原版定时重绘](../analysis/ghidra/annotations/graphics.tsv#L7) · [重制事件收尾](../src/Game/Story/BattleScenePlayer.cs)

能力升降在主特效后逐目标写回属性，再播对应的附片。豪气和八阵的综合强化播 Xben 0x26，八阵的综合弱化播 0x2B。攻击与精神一起强化时共用一段 0x22。[原版附片分派](../analysis/ghidra/annotations/graphics.tsv) · [重制施策](../src/Game/Battle/Playback/CommandPlayback.cs)

战备恢复目标的行动资格后播放 Xben 0x2C。成功、失败或解除异常等结果只要播了附片，且目标的血量和策略值没有变化，附片结束后停留 400 毫秒。Xben 播放中按左键或右键可省去当前特效剩余的帧延时，各帧的画面、回调和音效仍会处理。[原版逐目标演出](../analysis/ghidra/PresentationAudit.md#战斗演出差异)

### 绝招阴影与解除

<a name="踏破连营的麻痹收尾"></a>

原版用色表 `0x2D` 为战场叠棋盘格遮罩，从左到右刷新，技名居中约一秒。苍龙过阵枪、杀手锏和回马枪在击打时再次压暗，处理完血量及经验后恢复。威震八荒及多数自动特技在技名后先恢复。踏破连营出枪后若因麻痹中止，原版会遗留遮罩，重制照常解除。[遮罩与分支](../analysis/ghidra/annotations/graphics.tsv) · [特技逐列刷新](../analysis/ghidra/annotations/character-skills.tsv) · [重制演出](../src/Game/Battle/BattlePresentation.cs)

### 物攻动作表与主副目标反馈

<a name="受击姿势与伤害数字"></a><a name="地图物攻的格挡动作"></a><a name="物攻中的转身时点"></a>

普通攻击、管毅与张善相的专用起手、尽命三锤沿用各自动作表。血量损失数字优先于 MP，纯 MP 损失使用格挡帧、受击音效和黄色数字。两项均无损失时主目标随格挡转向攻方，并保留新朝向。扣血或纯扣 MP 时保留原朝向，实际反击另行转向。零血量主目标可播放收尾音效，零血量副目标只重画。尽命三锤第 17 步只反馈主目标。[帧、取色、坐标与时点](../analysis/ghidra/annotations/graphics.tsv) · [重制物攻演出](../src/Game/Battle/Playback/StrikePlayback.cs)

### 施策朝向与阶段灰显

策略起手朝向本轮首个目标，自身施法保留朝向，斜角等距取横向。阵营横幅结束时，我军和敌军入口清全体移动位、行动位并恢复灰显。友军接续我军的标记，读档恢复已有标记。[原版选帧](../analysis/ghidra/annotations/graphics.tsv) · [阶段入口](../analysis/ghidra/annotations/phase.tsv) · [重制回合调度](../src/Game/Battle/BattleTurnController.cs)

### 玄女神刀与血手飞钹

- **`S_41` 玄女神刀。** 先喊话、两次挥击，再显示技名。每名目标先播受击动作 3 与 SE8，保留旧血量和受击姿势 400 毫秒，再由 `0x78` 写新血量。[发行剧本](../game/S_41.wagan) · [重制技名演出](../src/Game/Story/BattleScenePlayer.cs)
- **`S_41` 血手飞钹。** 播 SE48、聚焦并预装 MCALL04，然后闪区并施加五项减益。预装 `0x6B` 不会播放动画，`S_45` 妖风的后续 109 才是播放例。[地图特效分派](../analysis/ghidra/annotations/graphics.tsv) · [发行剧本](../game/S_41.wagan)
- **`S_44` 血手飞钹。** 发行版 12 个事件有 14 组倒序范围，原版跳过闪区和减益。第六回合的原人数检查为 `(14,6)–(22,14)`，镜头居中于 `(18,10)`，提示第 16 行可能是笔误。重制采用 `(14,14)–(22,16)` 统一人数检查、闪区与减益，镜头改为 `(18,15)`，保留两处直接施放的回退。Windows 客户端已定点播放 `S_41` 玄女神刀、`S_44` 第六回合飞钹和 `S_45` 首次妖风。[倒序范围证据](../analysis/review/round3/battle/findings.md) · [发行数据修正](../src/Core/Original/ScenarioCorrections.cs)

### 回马枪的追兵路线

确定追兵落点后，罗成沿本次移动路线退回。追兵逐格检查占位和地形，必要时落到侧格，保留原移动和行动标记。`S_06` 中设罗成从 `(5,5)` 到 `(9,5)`，管毅占 `(6,5)`，原版依次请求盛彦师移动到 `(9,5)`、`(8,5)`、`(7,5)`、`(5,6)`。实际脚步由每次寻路决定。[原版强制移动](../analysis/ghidra/annotations/commands.tsv) · [追兵移动](../src/Core/Rules/Combat/SpecialMovement.cs)

## 战场窗口

标题、序章和城镇使用 640×400 的场景画面，菜单和工具栏另占空间。「环境设定」中的「缩放倍率」可选 100%、125%、150%、175%、200%。独立窗口按缩放倍率和当前显示器 DPI 缩放，标题、剧情、战场和游戏界面使用同一设置，空间不足时等比缩小。战场窗口首次打开时使用工作区宽、高各 80% 的预算，之后从 `window.cfg` 恢复位置、大小和最大化状态。开启「战斗时，窗口自动适应地图」后，新开战和战中读档按整个工作区重新适配。调整倍率或窗口大小时尽量保留镜头中心，完整可见的轴居中。[主窗口](../src/Game/Interface/GameWindow.cs) · [战场视区](../src/Game/Battle/BattleViewport.cs)

- **战场信息。** 格旁简报显示单位状态。选择攻击后对有效目标显示预计伤害和命中率。左下角装备和属性面板避让单位与简报，空格可打开地形卡。「显示单位血条」默认开启。指向部队可查看精确血量。[原版界面](../analysis/ghidra/UI.md) · [目标预测](../src/Game/Battle/TargetForecast.cs) · [补充情报](../src/Game/Battle/BattleHoverDetails.cs)
- **窗口与焦点。** 标题菜单、部队命令列聚焦首个可用项。战场独立缩小图和模板对话框使用 Godot 标题栏，Windows 上缩小图由主窗口持有。武将情报分能力、装备、策略、兵种四页。部队一览可切换阵营、按列排序。[窗口与控件证据](../analysis/ghidra/UI.md#窗口图标与控件绘制) · [对话框布局](../src/Game/Interface/DialogLayout.cs)
- **界面术语。** 血量在武将情报、部队一览、出战选人和装备面板中沿用原版标签「HP」。详细升级报告沿用原版 `wagan.wa:0x555600` 的「HP MAX」。装备功效和原版说明按资源原文显示。[原版对话框模板](../analysis/ghidra/annotations/ui-resources.tsv) · [成长报告](../src/Game/Battle/BattleTurnController.cs)
- **战况。** 开场和阶段切换使用棋盘格遮罩。胜利条件逐行出现，最后显示回合上限。战果先显示酬金，再依次显示物品。[简报与战况标注](../analysis/ghidra/annotations/battle-reports.tsv)

酬金和战利品共用色号 `0x1F` 的战场棋盘格遮罩。原版在战利品入口 `0x44B100` 重画战场时仍保留遮罩，待战利品画面结束后才在 `0x44BA6B` 解除。没有战利品时，酬金画面结束即解除。[重制战果绘制](../src/Game/Battle/BattleOutcomeView.cs#L363)

### 胜败条件提示的区域闪烁

`0x19` 保存菜单里的胜败条件正文，`0x1A` 播放全屏胜利条件简报，`0x5B` 单独指定并闪烁地图上的区域。首战 `S_00`「尚师徒援军出现」依次在 `0x7D2E`、`0x7D87`、`0x7DA2` 执行这三条指令。最后一条传入 `(19,6)–(19,10)` 和参数 `0`，镜头对准 `(19,8)`，闪烁最右列的五格。`S_26:0x16444` 的闪区和 `0x18E69` 的「敌军攻入虎牢关」败北判定使用同一个矩形 `(19,1)–(25,16)`。[首战剧本](../game/S_00.wagan) · [虎牢关剧本](../game/S_26.wagan) · [原版指令](../analysis/ghidra/annotations/opcodes.tsv)

原版 `wagan.wa:0x416CBB` 每次覆盖上次保存的矩形。第五参数为 `0`（`0xFFFF` 也按 `0` 处理）时，关闭「情报 → 胜利条件」弹窗会重放最后保存的区域。非零参数只在剧本执行当下播放，例如 `S_41:0x12A9B` 的血手飞钹提示。`S_13:0x39BE–0x3A18` 连续闪四个出口，菜单回看只闪第四个。[战况入口与区域状态](../analysis/ghidra/annotations/battle-reports.tsv) · [S_13 剧本](../game/S_13.wagan) · [S_41 剧本](../game/S_41.wagan)

`0x45A0CE` 先把闭区间的四个端点各自限制在地图内。裁切后任一轴起点大于终点就跳过。每轴跨 1–3 格选起点，跨 4 格以上选向大坐标取整的中点。镜头按整格滚到目标后，`0x451C2A` 为每格生成 48×48 棋盘点阵，偶数 `x+y` 用当场色表的 `0x28`，奇数位置透明。`0x45218F` 在光标和兵模下方叠绘点阵。亮、灭各十个 50 毫秒的引擎拍，共三轮，镜头到位后约三秒。[原版镜头与绘制](../analysis/ghidra/annotations/battle-reports.tsv) · [原版计时](../analysis/ghidra/annotations/interpreter.tsv)

重制在地形标记上、光标和兵模下叠绘同样的整格点阵。镜头直接移到按整格计算的位置，再闪烁三轮。超级加速会跳过等待。[区域状态](../src/Core/Rules/Battle/BattleEvents.cs#L166) · [播放入口](../src/Game/GameShell.cs#L215) · [镜头](../src/Game/Battle/BattleViewport.cs#L90) · [绘制](../src/Game/Battle/BattleBoard.cs#L265) · [计时](../src/Game/Battle/BattlePresentation.cs#L456)

## 地图、兵模与镜头

以首战为例，`Yun.wa[0]` 提供地形和 20×20 格尺寸，`Fei.WA[0]` 提供色表，`HM00.wa` 按 48×48 格存索引像素。地图和 `face.wa` 的兵模共用当场色表，重制保留完整通道精度，原版取各通道高四位。格框和异常图标取自 `Kao.wa`。待机、中毒变色与异常图标分别按拍更新，暗杀倒数非零时加入图标候选。移动逐格播放脚步声。[原版地图与色表](../analysis/ghidra/annotations/graphics.tsv) · [兵模显示核查](../analysis/ghidra/PresentationAudit.md#战场兵模与兵种页)

战场贴边立即卷动，之后约每 100 毫秒一步。悬停走一格，按住左键走八格，角落可同时走两轴。指针按实际可卷的方向切换八向箭头，滚到地图尽头时恢复普通箭头。[卷图核查](../analysis/ghidra/PresentationAudit.md#战场地图滚动) · [指针资源](../analysis/ghidra/PresentationAudit.md#战场鼠标指针)

原版用 `Kao.wa` 的绿色点阵框标出策略波及格。重制沿用攻击预览框的双层圆角样式，以外深绿、内亮绿的描边标出中心以外的波及格。红底表示可选目标范围。[战场光标绘制](../src/Game/Battle/BattleBoard.cs)

### 大河上的兵模

逻辑地形为 13（大河）时，`wagan.wa:0x45151A` 用 `Kao.wa` 遮罩擦去兵模下部，`0x451745` 再叠 48×48 的船身。遮罩和船身随战场动画拍切换两帧，向右时镜像左向素材。64×64 的攻击帧使用对应尺寸的遮罩，船身居中叠绘。重制在待机、移动和战场动作中使用这套素材，移动时按当前步的起始格判断地形。[原版合成标注](../analysis/ghidra/annotations/graphics.tsv) · [重制船身绘制](../src/Game/Battle/BattleBoard.cs)

本仓库的瓦岗发行版在这两处只比较地图格的地形号，装备黄骠马或具有「水军」异术的丁天庆在大河上仍显示船身。曹操传另有「破浪履」补丁，将「恶路移动」改成「凌波微步」，使具有该特效的单位在大河上省去船身。[瓦岗地形规则标注](../analysis/ghidra/annotations/movement.tsv) · [曹操传补丁作者说明](https://www.xycq.org.cn/forum/viewthread.php?action=printable&tid=59356)

## 城镇、商店与环境设定

- **探索与出征。** 地点和人物由剧本开放。库存、武具一览、装备、买卖和出征使用同一战役状态。武具逐件保存等级和经验。出征可按兵种、等级、攻击、精神或防御排序，排序只影响候选，已选阵容按槽序提交。位置预览使用原版地形和剧本部署坐标。[城镇按钮](../analysis/review/toolbar/findings.md) · [出征规则](reward-events.md#出征确认的人数下限) · [选将窗](../src/Game/Town/SortieWindow.cs)
- **买卖与装备界面。** 买进、卖出按武器店和道具店分页。点击武具打开交易确认，点击道具打开数量和报价，右键查看详情。买进和装备共用右侧武将面板，指向可装备的武具会显示能力差值。切到买进的道具店时停用武将面板。装备窗口可直接从左侧仓库换上武具，点击右侧已穿戴的装备可以卸下。[原版窗口与运行流程](../analysis/ghidra/UI.md#城镇交易装备与宿力)
- **武将面板数值宽度。** 买进和装备的数值框、差值框保持 40、36 个逻辑像素，默认最多显示四位数字，差值带正负号。超过四位时显示省略号。例如 HP 为 `9999` 时预览增加 `120`，数值栏显示 `…`，差值栏显示 `+120`。完整预览数值仍为 `10119`。[武将面板绘制](../src/Game/Town/TownOfficerPanel.cs)
- **交易。** 道具购买受现金和每种 99 件上限约束，在队的贾润甫使买价打八折。武具买进后直接穿戴，旧件保留等级和经验返仓。有空装备槽时，满仓也能买进。武器和护具的卖价为基础卖价乘以（等级 + 1）再除以 2。三级普通武具卖出时赠送对应果子，果子已满 255 枚时折现 65,535 金，仍受现金上限约束。关店时更新城镇存档点并检查剧情条件。[原版交易标注](../analysis/ghidra/annotations/trade.tsv) · [重制交易](../src/Core/Rules/Campaign/TownShop.cs) · [专项回归](../tests/Campaign/TownShopChecks.cs)
- **成交提示。** 按原版流程，普通成交直接刷新现金与列表。卖出三级普通武具赠果时，城镇弹出三行商人对白，战斗中满仓卖出走通用提示框。满仓处置若触发送果，关闭提示后才退出卖出窗口。[原版卖出分支](../analysis/ghidra/annotations/trade.tsv#L40) · [重制商店](../src/Game/Town/TownShopWindow.cs)

装备窗按在队状态列出武将。武将选择器保留按出战状态显示灰字和提示的能力，现有装备窗使用普通字色，玩家可照常选人换装。[原版选人](../analysis/ghidra/annotations/trade.tsv#L37) · [重制装备窗](../src/Game/Town/TownEquipmentWindow.cs) · [武将选择器](../src/Game/Town/TownOfficerSelector.cs)

选人下拉框在展开或改选武将时请求 SE00，取消时请求 SE01（原版 `0x469ECB`）。装备窗穿上武具时立即播放 SE09（`0x46BC8D`），卸下成功时请求 SE01（`0x46BEFB`）。[原版交易与装备标注](../analysis/ghidra/annotations/trade.tsv) · [重制选人框](../src/Game/Town/TownOfficerSelector.cs)
- **设置。** 音乐、音效、移动与消息速度、成长详情、花色、缩放倍率和辅助设置会保存到用户目录。「环境设定」的「游戏速度」可选 1×、2×、3×、4× 或超级加速。数字键 1–4 调整游戏速度，Z 切换超级加速。启用「升级显示能力成长」后显示五维及血量、MP 上限增量，新学策略单独提示。[环境设定](../src/Game/Interface/DisplaySettings.cs) · [成长演出](../src/Game/Battle/BattleTurnController.cs)

### 装备窗的出战状态核对

按正常剧情路线，仅当武将整备时仍在队、且本关没有机会由玩家下令时，才适合提示不可出战。扫描了 58 个发行战场及对应剧情，并定点回放了关键分支。下表记录已有证据的置灰名单，旧档阵容仍需按实际队伍判断。

| 关卡 | 适合置灰的在队武将 |
| --- | --- |
| `S_12` 渤海湾之战 | 管毅。开场隐藏，提前击退鳌鱼时只在胜利演出登场。第 20 或 25 回合来援时，登场后同轮结算胜利。[战斗剧本](../game/S_12.wagan) |
| `S_13` 济南之战 | 秦琼。点击出征后离队。[战前剧情](../game/R_13.wagan) |
| `S_18` 潼关撤退战 | 管毅。程咬金出征，管毅留守山寨。[战前剧情](../game/R_18.wagan) |
| `S_34` 羁马川破围战 | 罗成及其他仍在队的留守武将。马车小队固定为管毅、侯君集、王伯当、王君珂、张公瑾，其余条目随前一关的分兵结果变化。[战前剧情](../game/R_34.wagan) |
| `S_37` 麒麟峪伏击战 | 秦琼。伏击队明确排除秦琼。[战前剧情](../game/R_37.wagan) |
| `S_38` 姜家铺救援战 | 王伯当。救援队明确排除王伯当，仍在装备列表时适合置灰。[战前剧情](../game/R_38.wagan) |

济南之战和金墉城撤退战在整备时只登记管毅，点击出征后才由剧情写入实际阵容。两关的强制出战人员应显示普通字色。金墉城的秦琼、程咬金、罗士信虽以援军登场，之后仍有玩家行动机会。出战提示若重新接入，应使用战役实际可操控的人选，装备窗的选将名单不足以覆盖这些路径。[济南战前剧情](../game/R_13.wagan) · [金墉城战前剧情](../game/R_40.wagan) · [金墉城战斗剧本](../game/S_40.wagan)

<a name="城镇赠礼提示与入库"></a>

城镇返赠的提示、入库与旗标见[消耗品达到上限时的赠礼](reward-events.md#消耗品达到上限时的赠礼)。

### 结局记录与环境设置

原版把结局 0、1、2 直接写到 `Niuniu.wa` 对应字节，结局 1、2 与环境设置冲突。重制以独立系统记录保存结局和图鉴，环境设定写 `settings.cfg`。读取较早的战役档仍保留已有收集。[原版设置标注](../analysis/ghidra/annotations/deploy-save.tsv) · [结局指令](../analysis/ghidra/annotations/opcodes.tsv) · [系统记录](../src/Core/Rules/Persistence/SystemRecordFile.cs)

## 战役回归实例

### 败北后返回标题

战场剧本判败会先播放剧本提供的败因并执行段尾旗标，超时则先提示并处理撤退。两条路径与剧情 `0x6A` 共用原版游戏结束图及音效 40。画面淡入后停留 2.5 秒，再在图上弹出「再玩一次吗？」。选「是」回标题，选「否」或关闭确认框退出。超级加速可跳过淡入与等待，确认框仍显示在结束图上。原版剧情再玩由启动器重开引擎，重制在当前进程重进标题。[原版败北流程](../analysis/ghidra/PresentationAudit.md#战场败北与游戏结束) · [重制结束画面](../src/Game/Story/ScriptScreens.cs) · [重制标题循环](../src/Game/Interface/TitleMenu.cs)

### 序章抉择和授枪

`R_00` 初始路线值 50，`EV[1001..1016]` 为 1050。管毅先装备轩辕神枪，登记图鉴并置旗标 1322，再出现选择。立即答应把路线值改为 55，`R_12` 可进「游龙于野」。先问问题改为 40、置 701，进「草莽之气」。两路都保留神枪与解锁旗标，`R_16` 用 1322 判断供养解锁。核对继承需从标题开新游戏。[序章剧本](../game/R_00.wagan) · [发行旗标与快进](../analysis/ghidra/PresentationAudit.md#发行样例中的奖励和旗标)

### 连续战役

核心回归串联首战拾取、伏兵和断后，第二战家眷护送，青峰山东突围与守山口，汾水双开场，以及牛头沟选将到第五战。第五战的逃离和击退孙家兄弟均接续 `R_05`，后者可获得印绶。[首战回归](../tests/Battle/FirstBattleChecks.cs) · [跨关回归](../tests/Campaign/CampaignChecks.cs) · [后续回放](implementation.md#战役回放)

## 存档与续跑

重制用一个带校验的 `.wgb` 保存战役与随机状态，文件上限 4 MiB。存读档列表只读文件开头的等级与进度摘要，选档后校验正文并构造新会话。战斗「读档随机」默认开启，关闭时续用档内随机序列。保存列表有 100 个手动槽，读档列表显示八个自动槽和已有的手动档，也可选择命名存档。[存档格式](../src/Core/Rules/Persistence/CampaignSaveFile.cs) · [存档菜单](../src/Game/Interface/SaveMenu.cs) · [战役读写](../src/Core/Rules/Persistence/CampaignSave.cs)

### 城镇存读档

等待城镇输入时可读档，手动保存需剧本许可。城镇档记录已完成的剧情段、演员位置、库存和旗标。可从标题、战场或另一个城镇恢复该档。恢复城镇档或接续剧情的过关档时，直接使用剧情窗口尺寸。城镇待命时 Esc 保留当前场景。[城镇续跑样本](../analysis/ghidra/TownSaveAudit.md) · [城镇输入](../src/Game/Battle/BattleInput.cs)

### 原版存档的战场和剧本伴随档

<a name="原版槽位的文件与读档随机数"></a>

原版 D 档保存模式、演员与人物，E 档保存部署、旗标和剧本游标，S 档保存战术快照，B 档保存扩展变量。隔离样本中，缺 E 档可能沿用旧旗标，缺 S 档可能带着空单位槽续跑。原版进入战场时按时钟重新播种。[读档顺序与缺档样本](../analysis/ghidra/TownSaveAudit.md)

### 战场读档的状态边界

按恢复的单位与坐标重建占位。扩展整数 5、6 随档恢复，临时胜败条件重新检查。[战场快照](../analysis/ghidra/TownSaveAudit.md#战场读档的状态边界) · [完胜判定](reward-events.md#s_16-原版完胜判定缺陷)

### 回合末读档与自动存档轮换

载入战场档时保留我军阶段和已行动标记。手动档、自动档和快捷档读回后，直接结束我军阶段会沿用已有存档并推进阶段。提交行动或结算战场事件后，结束我军阶段时按剧本许可轮换自动槽。同一回合也可以保存新的进度。[原版阶段入口](../analysis/ghidra/annotations/phase.tsv) · [重制自动存档回归](../tests/Persistence/AutosaveChecks.cs)

### 剧本保存许可与过关提示

原版在战果和战后剧本收尾后清空主画面，再切到模式 4 显示「保存进度吗？」。`wagan.wa:0x44ED5B` 仅在点「是」时打开存档列表，返回 `0x44ED52` 后两条路径都继续轮询剧本。重制在黑底上弹出提示，拒绝保存或退出保存流程后接续剧情。读取过关档时从已保存的剧本位置直接接续。下一战进入失败或自动接续的选将取消时，过渡画面保留进度并提供重试。返回标题前可按存档许可保存当前进度。[原版战斗收尾](../analysis/ghidra/annotations/phase.tsv#L65) · [重制战役接续](../src/Game/CampaignFlow.cs)

战果演出播放 CD 第 9 曲。发行版 58 份战场剧本的第三场会在过关提示之前执行 `0x24 [255]` 停止背景音乐。首战的停曲指令位于 `S_00:0xC837`，在淡出之前执行。存档提示沿用此时的声音状态，下一段剧情按自己的剧本换曲。[原版战果演出](../analysis/ghidra/annotations/battle-reports.tsv#L45) · [原版音乐指令](../analysis/ghidra/annotations/audio.tsv#L10) · [重制音乐分派](../src/Game/Story/BattleScenePlayer.cs#L150)

58 份战场剧本都在退场段以 `0x1D` 将地图渐暗，首战位于 `S_00:0xC843`。遮罩现在沿用当前透明度，渐暗结束后保持黑屏，直到切出战场。载入战场会重置遮罩，开场渐显由剧本触发。[首战剧本](../game/S_00.wagan) · [战场遮罩](../src/Game/Battle/BattleOutcomeView.cs#L26)

`0x74` 控制保存许可。原版手动菜单检查整个许可，自动存档只查低字节，过关提示可直接打开保存列表。重制的过关写档也检查许可。发行参数都是 0 或 1，当前已定位的 `S_15` 胜利路径会恢复许可。[原版许可入口](../analysis/ghidra/annotations/engine-save-permission.tsv) · [重制许可](../src/Core/Rules/Persistence/CampaignSave.cs)

### S_15 的过关存档与 R_16 接续

「三斧砍山门」关闭存档，胜利段恢复许可、发 800 金和印绶，请求结束战斗后继续写旗标 0、615 并播放尾声，最后提示保存。定点验证中，直接继续和读回过关档都保留所得、旗标 615，并执行 `R_16` 第一幕的同一组 191 个步骤。[发行剧本](../game/S_15.wagan) · [胜利存档入口](../analysis/ghidra/annotations/phase.tsv) · [重制胜利段](../src/Core/Rules/Scripting/BattleScript.cs)
