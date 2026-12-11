using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private readonly record struct StagePose(UnitSheet Sheet, int Frame, bool Mirror, int Tone = 0,
        int ClipHeight = int.MaxValue, float Alpha = 1, int OffsetY = 0, int OffsetX = 0, int? Facing = null);
    private readonly Dictionary<BattleActor, StagePose> staged = [];
    private readonly Dictionary<BattleActor,(int HP,int MaxHP)> presentedHealth = [];
    private readonly Dictionary<BattleActor,int> strikeStatuses = [];
    private readonly Dictionary<BattleActor,(int X,int Y)> strikePositions = [];
    private readonly Dictionary<BattleActor,int> strikeFacings = [];
    private readonly Dictionary<BattleActor,int> strikeActionFlags = [];
    internal (int X,int Y) PresentedPosition(BattleActor unit) => strikePositions.GetValueOrDefault(unit,unit.Position);
    internal bool PresentedActed(BattleActor unit) => strikeActionFlags.TryGetValue(unit,out int flags)
        ? (flags & 2) != 0 : unit.Acted;
    private int PresentedFacing(BattleActor unit) => strikeFacings.GetValueOrDefault(unit,unit.Facing);
    private readonly Dictionary<BattleActor,(int Value,int Ink,int Edge)> damageNumbers = [];
    private readonly Dictionary<BattleActor, (string Text, Color Color)> captions = [];
    private string? strategyTitle;
    private int loadedMapEffect = -1;
    private BattleEffects effects = null!;
    private bool presenting;
    private Texture2D? itemPicture;
    private (BattleActor Unit,int Sprite)? promoting;
    private Vector2 itemOrigin;
    private float itemAlpha;

    internal void EndPose(BattleActor unit) => staged.Remove(unit);

    internal void EndEventPoses()
    {
        if (staged.Count == 0) return;
        staged.Clear();
        QueueRedraw();
    }

    internal void PresentTurn(BattleActor unit)
    {
        // 0x457532 and 0x457699 request SE06 before changing the facing.
        PlaySound(6);
        EndPose(unit);
    }

    internal bool CellVisible((int X,int Y) cell) => InVisibleMap(GetGlobalTransform()*(Pixel(cell)+TileSize/2));

    internal async Task Withdraw(BattleActor unit, int mode)
    {
        try
        {
            if (mode == 1)
            {
                PlaySound(6);
                staged[unit] = new(UnitSheet.Move,6,false);
                await Hold(0.2);
                PlaySound(17);
                for (int height = Tile; height > 0; height -= 4)
                {
                    staged[unit] = new(UnitSheet.Special,0,false,ClipHeight:height);
                    await Hold(0.05);
                }
            }
            else if (mode == 2 || unit.Data.PersonId == 0)
            {
                var pose = new StagePose(UnitSheet.Move,9,false);
                for (int i = 0; i < 10; i++)
                {
                    double delay = i < 4 ? 0.15 : 0.05;
                    staged[unit] = pose with { ClipHeight = 0 };
                    await Hold(delay);
                    staged[unit] = pose;
                    await Hold(delay);
                }
                PlaySound(22);
                int tone = 0;
                for (int i = 0; i < 16; i++)
                {
                    tone = Math.Min(15,tone + i/2 + 1);
                    staged[unit] = pose with { Tone = tone };
                    await Hold(0.05);
                }
                for (int i = 0; i < 16; i++)
                {
                    staged[unit] = pose with { Tone = tone, Alpha = (16-i)/16f };
                    await Hold(0.05);
                }
            }
            else
            {
                PlaySound(16);
                for (int i = 0; i < 2; i++)
                {
                    staged[unit] = new(UnitSheet.Move,0,false,ClipHeight:0);
                    await Hold(0.15);
                    EndPose(unit);
                    await Hold(0.15);
                }
            }
        }
        finally { EndPose(unit); }
    }

    internal async Task ScriptAction(BattleActor unit, int kind, bool pre, bool post)
    {
        if (pre && kind is not (0 or 11)) await Hold(0.4);
        switch (kind)
        {
            case 0:
                EndPose(unit);
                break;
            case 1:
                staged[unit] = new(UnitSheet.Special,4,false);
                PlaySound(8);
                break;
            case 2:
                React(unit,unit.Facing,false);
                PlaySound(8);
                break;
            case 5:
                AttackPose(unit,unit.Facing,0);
                PlaySound(8);
                break;
            case 3:
                React(unit,unit.Facing,true);
                PlaySound(8);
                break;
            case 4:
                staged[unit] = new(UnitSheet.Move,9,false);
                PlaySound(8);
                break;
            case 6: case 7:
                for (int swing = 0; swing < (kind == 6 ? 1 : 2); swing++)
                {
                    PlaySound(7);
                    for (int frame = 0; frame < 4; frame++)
                    {
                        AttackPose(unit,unit.Facing,frame);
                        await Hold(kind == 6 ? 0.05 : 0.1);
                    }
                }
                if (kind == 7) EndPose(unit);
                break;
            case 8:
                foreach (int facing in new[] {1,3,0,2})
                {
                    if (facing is 1 or 0) PlaySound(6);
                    for (int beat = 0; beat < 4; beat++)
                    {
                        staged[unit] = new(UnitSheet.Move,(facing switch { 0 => 2, 2 => 0, _ => 4 }) + beat%2,
                            facing == 1,Facing:facing);
                        await Hold(0.1);
                    }
                }
                break;
            case 9:
                PlaySound(8);
                for (int beat = 0; beat < 6; beat++)
                {
                    staged[unit] = new(UnitSheet.Move,9+beat%2,false);
                    await Hold(0.4);
                }
                break;
            case 10:
                PlaySound(8);
                Stand(unit,unit.Facing);
                await Hold(0.1);
                staged[unit] = new(UnitSheet.Special,3,false,OffsetY:-4);
                await Hold(0.15);
                Stand(unit,unit.Facing);
                break;
            case 11: case 12:
                int[] directions = [2,3,0,1];
                for (int beat = 0; beat < (kind == 11 ? 9 : 5); beat++)
                {
                    Stand(unit,directions[beat % 4]);
                    await Hold(0.1);
                }
                if (kind == 11) staged[unit] = new(UnitSheet.Special,4,false);
                break;
            default: throw new InvalidDataException($"未支持的战场动作 {kind}。");
        }
        if (post && kind is not (0 or 11)) await Hold(0.4);
        if (kind is 6 or 8) EndPose(unit);
        QueueRedraw();
    }

    private void BindPresentation(string directory,byte[] palette,NativeResources engine)
    {
        loadedMapEffect = -1;
        effects = new BattleEffects(directory,palette,engine);
        BindGaugePanel();
        ClearPresentation();
    }

    internal void FinishIntroduction()
    {
        SetBattleBlackout(false);
        CloseDuel();
        ClearPresentation();
    }

    internal static readonly (int Bit,string Name)[] StatusNames =
        [(8,"混乱"),(2,"麻痹"),(64,"迷失"),(32,"怯力"),(16,"中毒"),(4,"穷计")];
    private static readonly string[] BuffNames = ["攻击","防御","精神","反应","士气","移动"];

    internal async Task ShowPathSkill(PathSkillEffect effect)
    {
        var unit = effect.Unit;
        switch (effect)
        {
            case BoruoEffect { BuffChanged:true } boruo:
                captions[unit] = (BuffNames[boruo.Stat]+"↑",Colors.Gold);
                try { await PlayEffect(BuffEffects[boruo.Stat].Up,[unit],null); }
                finally { captions.Remove(unit); QueueRedraw(); }
                break;
            case ForgingEffect forge:
                if (forge.Leveled) await ShowEquipmentLevelUp(unit,forge.Slot,unit.EquipmentLevel(forge.Slot));
                await ScriptAction(unit,1,false,false);
                PlaySound(30);
                await Hold(0.4);
                EndPose(unit);
                break;
        }
    }

    internal async Task ShowPhaseChange(PhaseChange change)
    {
        var unit = change.Actor;
        if (change.Regeneration is {} growth)
        {
            await ShowGrowth([growth],unit);
            return;
        }
        if (change.Effect is PhaseEffect.Mingjing or PhaseEffect.StatusRecovery)
        {
            await PlayEffect(0x2c,[unit],null);
            return;
        }
        if (change.Effect == PhaseEffect.BuffExpired)
        {
            var clip = BuffEffects[change.Value];
            await PlayEffect(unit.Buff(change.Value) < 3 ? clip.Up : clip.Down,[unit],null);
            return;
        }
        if (change.Effect == PhaseEffect.YunxiuPose)
        {
            try
            {
                await ScriptAction(unit,12,true,false);
                await ScriptAction(unit,1,false,true);
            }
            finally { EndPose(unit); QueueRedraw(); }
            return;
        }
        if (change.AuraImpacts is {} impacts)
        {
            var targets = impacts.Select(hit => hit.Target).ToArray();
            if (change.Effect == PhaseEffect.PoisonAura)
            {
                foreach (var target in targets) await PlayEffect(0x31,[target],null);
                return;
            }
            int clip = change.Effect switch
            {
                PhaseEffect.HealthAura => 10, PhaseEffect.MagicAura => 11,
                PhaseEffect.AttackAura => 0x11, PhaseEffect.MoraleAura => 0x10,
                _ => throw new InvalidOperationException($"未知的阶段技能 {change.Effect}。")
            };
            if (change.Effect is PhaseEffect.HealthAura or PhaseEffect.MagicAura)
            {
                if (change.Effect == PhaseEffect.HealthAura)
                    foreach (var hit in impacts)
                        if (hit.Amount > 0)
                            presentedHealth[hit.Target] = (hit.Target.HP-hit.Amount,hit.Target.MaxHP);
                try
                {
                    await PlayEffect(clip,targets,() =>
                    {
                        foreach (var hit in impacts)
                        {
                            presentedHealth.Remove(hit.Target);
                            if (hit.Amount > 0) damageNumbers[hit.Target] = (hit.Amount,0x12,0x18);
                        }
                    });
                }
                finally
                {
                    foreach (var target in targets)
                    {
                        presentedHealth.Remove(target);
                        damageNumbers.Remove(target);
                    }
                    QueueRedraw();
                }
            }
            else
            {
                await PlayEffect(clip,targets,null);
                await PlayEffect(change.Effect == PhaseEffect.AttackAura ? 0x22 : 0x25,targets,null);
            }
            return;
        }
        captions[unit] = ($"中毒 −{change.Value-unit.HP}",Colors.LightSalmon);
        try { await ShowScriptDamage(unit,change.Value); }
        finally { captions.Remove(unit); QueueRedraw(); }
    }

    internal Task ShowScriptDamage(BattleActor unit,int before) => ShowGauge(unit,unit,before,unit.MP,unit.HP,unit.MP);

    // 0x43E69F chooses one Xben clip per change. Each clip carries its sound and trigger frame.
    private static readonly (int Down,int Up)[] BuffEffects =
        [(0x27,0x22),(0x28,0x23),(0x27,0x22),(0x29,0x24),(0x2a,0x25),(0x2f,0x2e)];

    private static int StrategyBuffEffect(StrategyImpact hit)
    {
        bool raised = hit.RaisedStats != 0;
        int stats = raised ? hit.RaisedStats : hit.LoweredStats;
        // 0x422625 and 0x42274E use one clip for the combined change, including 八阵 outcomes.
        const int combined = (1 << 1) | (1 << 3) | (1 << 4);
        if ((stats & combined) == combined) return raised ? 0x26 : 0x2b;

        var clip = BuffEffects[System.Numerics.BitOperations.TrailingZeroCount((uint)stats)];
        return raised ? clip.Up : clip.Down;
    }

    internal async Task ShowScriptChanges(BattleActor unit, SceneStep step)
    {
        int stat = step.Items![8];
        if ((uint)stat < BuffEffects.Length)
        {
            int previous = unit.Buff(stat);
            int level = step.Items[9] switch { 0 => 0, 2 => 6, _ => 3 };
            if (previous != level)
                await PlayEffect(level > previous ? BuffEffects[stat].Up : BuffEffects[stat].Down,[unit],null);
        }
        int bits = step.X;
        if (bits == 0xffff) return;
        int effect = AilmentEffect(bits);
        if (effect >= 0) await PlayEffect(effect,[unit],null);
    }

    private static int AilmentEffect(int bits) => bits switch
        {
            _ when (bits & 0x80) != 0 => 0x2c,
            _ when (bits & 16) != 0 => 0x31,
            _ when (bits & 8) != 0 => 0x30,
            _ when (bits & 4) != 0 => 0x33,
            _ when (bits & 2) != 0 => 0x32,
            _ => -1
        };

    private bool techniqueMasked;
    private float techniqueSweep = 1;
    private string techniqueTitle = "";
    private Rect2? shadedTitleView;
    private readonly HashSet<BattleActor> exposedStrikeUnits = [];

    private void ResetTechniqueShade()
    {
        techniqueMasked = false;
        techniqueSweep = 1;
        techniqueTitle = "";
        shadedTitleView = null;
        exposedStrikeUnits.Clear();
        QueueRedraw();
    }

    private void ClearScrolledTitleShade()
    {
        if (shadedTitleView is not {} previous || previous == VisibleField) return;
        shadedTitleView = null;
        techniqueMasked = false;
    }

    // Both native loops repaint columns from the left, pumping messages without a wait per column.
    // Batch columns per display frame. The example capture completes either sweep between 40 ms samples.
    private async Task SweepTechniqueShade(bool cover)
    {
        exposedStrikeUnits.Clear();
        ClearScrolledTitleShade();
        shadedTitleView = null;
        QueueRedraw();
        if (techniqueMasked == cover) return;
        techniqueMasked = cover;
        techniqueSweep = 0;
        while (techniqueSweep < 1)
        {
            techniqueSweep = SkipPresentation ? 1 : Math.Min(1,techniqueSweep+(float)(GetProcessDeltaTime()*30));
            QueueRedraw();
            if (techniqueSweep < 1) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task ShowTechniqueTitle(string text)
    {
        await SweepTechniqueShade(true);
        techniqueTitle = text;
        try { await Hold(1); }
        finally
        {
            // 0x4D64D0 disables further masked repaints but leaves the existing map pixels on screen.
            shadedTitleView = VisibleField;
            techniqueTitle = "";
            QueueRedraw();
        }
    }

    internal async Task ShowTechniqueBanner(string text)
    {
        try
        {
            await ShowTechniqueTitle(text);
            await SweepTechniqueShade(false);
        }
        finally { ResetTechniqueShade(); }
    }

    private Texture2D? fieldMask;
    internal BattleChromeArt Chrome { get; set; } = null!;
    private string[] conditionLines = [];
    private int maskColumns, revealedLines, clearedRows;
    private bool startBanner, conditionLimit;

    internal async Task ShowBattleAnnouncement(string? goal = null)
    {
        var view = VisibleField;
        int cols = Mathf.CeilToInt(view.Size.X/Tile);
        int rows = Mathf.CeilToInt(view.Size.Y/Tile);
        fieldMask = Chrome.Dither(0x1f);
        presenting = true;
        try
        {
            // 0x44BAC2 covers the field one column from either end before printing the title.
            if (goal == null)
            {
                for (maskColumns=1; maskColumns*2 < cols; maskColumns++) await Hold(0);
                startBanner = true;
            }
            else
            {
                maskColumns = cols;
                conditionLines = WrapGoal(goal).ToArray();
            }
            await Hold(1);
            if (goal != null)
            {
                for (int i=0;i<conditionLines.Length;i++) { revealedLines++; await Hold(1); }
                conditionLimit = true;
                await Hold(1);
                await WaitRewardPage(2);
            }
            startBanner = conditionLimit = false;
            conditionLines = [];
            for (clearedRows=1;clearedRows<rows;clearedRows++) await Hold(0);
        }
        finally
        {
            fieldMask = null;
            conditionLines = [];
            startBanner = conditionLimit = presenting = false;
            clearedRows = revealedLines = maskColumns = 0;
            QueueRedraw();
        }
    }

    private static IEnumerable<string> WrapGoal(string text)
    {
        byte[] bytes = OriginalText.Gbk.GetBytes(text.Replace("\r",""));
        int offset = 0;
        while (offset < bytes.Length)
        {
            int length = 0;
            while (length < 28 && offset+length < bytes.Length && bytes[offset+length] != 10) length++;
            yield return "  "+OriginalText.Gbk.GetString(bytes,offset,length);
            offset += length;
            if (length < 28 && offset < bytes.Length) offset++;
        }
    }

    private void DrawAnnouncement()
    {
        if (fieldMask == null) return;
        var art = Chrome;
        var view = VisibleField;
        float y = view.Position.Y + clearedRows*Tile;
        float h = view.End.Y-y;
        float w = Math.Min(maskColumns*Tile,view.Size.X/2);
        if (h <= 0) return;
        DrawTextureRect(fieldMask,new(view.Position.X,y,w,h),true);
        DrawTextureRect(fieldMask,new(view.End.X-w,y,w,h),true);
        if (clearedRows != 0) return;
        int size = view.Size.X < 720 ? 32 : view.Size.X < 960 ? 48 : 64;
        if (startBanner)
        {
            size = view.Size.X < 720 ? 48 : 64;
            Line(art.Engine.TextAt(0x48e1c8),view.GetCenter().Y-size/2,0x18,0x15);
        }
        else if (maskColumns*Tile >= view.Size.X-1 || conditionLines.Length > 0 || conditionLimit)
        {
            // The text rectangle begins 72 pixels from the top of the main client, including its toolbar.
            float top = view.Position.Y+Math.Max(0,72-(Camera?.DrawableBounds.Position.Y ?? 0))/Scale.Y;
            Line(art.Engine.TextAt(0x48e1d4),top,0x2a,0x28);
            for (int i=0;i<revealedLines && i<conditionLines.Length;i++)
            {
                top += size+16;
                Line(conditionLines[i],top,0x18,0x15);
            }
            if (conditionLimit) Line(art.Engine.TextAt(0x48e1e0).Replace("%3u",session!.TurnLimit.ToString().PadLeft(3)),
                top+size+64,0x1f,0x18);
        }

        void Line(string text,float top,int outer,int inner) => ShowBattleHeading(text,top,size,outer,inner);
    }

    private readonly List<Label> headingLabels = [];
    private readonly Font headingFont = new SystemFont
    {
        FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
        FontWeight = 700
    };
    private int headingCount;

    private void ShowHeading(string text,Vector2 top,float width,int size,Color color,
        Color near,Color far,Color? third = null,float scale = 1,float alpha = 1)
    {
        if (headingCount == headingLabels.Count)
        {
            var newLabel = new Label
            {
                Name = $"PresentationHeading{headingCount}",
                HorizontalAlignment = HorizontalAlignment.Center,
                ClipText = true,
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.Linear,
                OversamplingWithScale = OversamplingWithScaleEnum.Enabled,
                LabelSettings = new LabelSettings { Font = headingFont }
            };
            AddChild(newLabel);
            headingLabels.Add(newLabel);
        }

        var label = headingLabels[headingCount++];
        var settings = label.LabelSettings;
        settings.FontSize = size;
        settings.FontColor = color;
        int shadows = third.HasValue ? 3 : 2;
        if (settings.StackedShadowCount != shadows)
        {
            settings.StackedShadowCount = shadows;
            for (int i=0;i<shadows;i++) settings.SetStackedShadowOffset(i,Vector2.One*(i+1));
        }
        settings.SetStackedShadowColor(0,near);
        settings.SetStackedShadowColor(1,far);
        if (third is {} outer) settings.SetStackedShadowColor(2,outer);
        label.Text = text;
        label.Position = top;
        label.Size = new(width,headingFont.GetHeight(size));
        label.Scale = Vector2.One*scale;
        label.Modulate = new Color(1,1,1,alpha);
        label.Show();
    }

    private void ShowBattleHeading(string text,float top,int size,int outer,int inner,int ink = 0x12)
    {
        var view = VisibleField;
        ShowHeading(text,new(view.Position.X,top),view.Size.X,size,Chrome.PaletteColor(ink),
            Chrome.PaletteColor(inner),Chrome.PaletteColor(outer));
    }

    // 0x44AC28 sweeps in opposite directions for the player and enemy phases.
    private BattlePhase? announcedPhase;
    private int phaseColumns,phaseCleared;
    private bool phaseTitle,phaseTurn;

    internal async Task ShowPhaseBanner(BattlePhase phase,Action resetActionFlags)
    {
        announcedPhase = phase;
        int columns = Mathf.CeilToInt(VisibleField.Size.X/Tile);
        presenting = true;
        try
        {
            for (phaseColumns=1;phaseColumns<columns;phaseColumns++) await Hold(0);
            phaseTitle = true;
            if (phase == BattlePhase.Player)
            {
                await Hold(0.5);
                phaseTurn = true;
            }
            await Hold(1);
            resetActionFlags();
            phaseTitle = phaseTurn = false;
            for (phaseCleared=1;phaseCleared<columns;phaseCleared++) await Hold(0);
        }
        finally
        {
            announcedPhase = null;
            phaseColumns = phaseCleared = 0;
            phaseTitle = phaseTurn = presenting = false;
            QueueRedraw();
        }
    }

    private void DrawPhaseBanner(BattlePhase phase)
    {
        var view = VisibleField;
        bool player = phase == BattlePhase.Player;
        float covered = Math.Min(view.Size.X,phaseColumns*Tile);
        float cleared = Math.Min(covered,phaseCleared*Tile);
        float x = player ? view.Position.X+cleared : view.End.X-covered;
        DrawTextureRect(Chrome.Dither(player ? 0x2d : 0x3f),new(x,view.Position.Y,covered-cleared,view.Size.Y),true);
        if (!phaseTitle) return;
        int size = view.Size.X < 720 ? 48 : 64;
        float y = view.GetCenter().Y-size/2;
        ShowBattleHeading(Chrome.Engine.TextAt(player ? 0x48e154 : 0x48e160),y,size,player ? 0x2a : 0x3a,player ? 0x24 : 0x35);
        if (!phaseTurn) return;
        var battle = session!;
        string turn = battle.Turn >= battle.TurnLimit ? Chrome.Engine.TextAt(0x48e16c) :
            Chrome.Engine.TextAt(0x48e178).Replace("%2u",battle.Turn.ToString().PadLeft(2));
        ShowBattleHeading(turn,y+size+8,size,0x1f,0x18);
    }

    private void ClearPresentation()
    {
        staged.Clear();
        presentedHealth.Clear();
        strikeStatuses.Clear();
        strikePositions.Clear();
        strikeFacings.Clear();
        strikeActionFlags.Clear();
        damageNumbers.Clear();
        captions.Clear();
        presenting = false;
        itemPicture = null;
        promoting = null;
        ResetTechniqueShade();
    }

    private readonly HashSet<TaskCompletionSource<bool>> presentationWaits = [];
    private TaskCompletionSource<bool>? xbenFrameWait;
    internal bool SkipPresentation { get; private set; }

    internal bool AccelerateXben()
    {
        if (xbenFrameWait is not {} wait) return false;
        wait.TrySetResult(false);
        return true;
    }

    internal void SetSkipPresentation(bool enabled)
    {
        if (SkipPresentation == enabled) return;
        SkipPresentation = enabled;
        QueueRedraw();
        if (!enabled) return;
        StopSound();
        // Finishing a wait can resume its caller and remove it from the set.
        foreach (var wait in presentationWaits.ToArray()) wait.TrySetResult(false);
    }

    internal async Task<bool> WaitForPresentation(double seconds,TaskCompletionSource<bool>? wait = null)
    {
        if (SkipPresentation) return false;
        wait ??= new();
        var timer = GetTree().CreateTimer(seconds);
        void OnTimeout() => wait.TrySetResult(true);
        presentationWaits.Add(wait);
        timer.Timeout += OnTimeout;
        try { return await wait.Task; }
        finally
        {
            timer.Timeout -= OnTimeout;
            presentationWaits.Remove(wait);
        }
    }

    private Task Hold(double seconds)
    {
        QueueRedraw();
        return WaitForPresentation(seconds);
    }

    private void DrawStagePose(BattleActor actor, StagePose pose)
    {
        int width = MovementSprites.Width(pose.Sheet);
        int height = Math.Min(width,pose.ClipHeight);
        if (height <= 0) return;
        var cell = PresentedPosition(actor);
        byte terrain = session!.Map.TerrainAt(cell.X,cell.Y);
        var boat = RiverBoatPose(terrain,pose.Facing ?? PresentedFacing(actor),width);
        var sheet = ActorSheet(actor,pose.Sheet,terrain,pose.Mirror,tone:pose.Tone,boat:boat);
        if (sheet == null) return;
        var cellOrigin = Pixel(cell);
        var origin = cellOrigin + Vector2.One * ((Tile-width)/2);
        origin += new Vector2(pose.OffsetX,pose.OffsetY);
        DrawBattleUnitFrame(sheet,origin,new Rect2(0,pose.Frame*width,width,height),pose.Mirror,boat,
            new Color(1,1,1,pose.Alpha));
        DrawUnitHealthBar(actor,cellOrigin);
    }

    private void Stand(BattleActor unit, int facing) =>
        staged[unit] = new(UnitSheet.Move, facing switch { 0 => 7, 2 => 6, _ => 8 }, facing == 1,Facing:facing);

    private void AttackPose(BattleActor unit, int facing, int frame, int tone = 0) =>
        staged[unit] = new(UnitSheet.Attack, (facing switch { 0 => 4, 2 => 0, _ => 8 })+frame,
            facing == 1,tone,Facing:facing);

    private void React(BattleActor unit, int facing, bool hurt, int tone = 0,int recoil = 0) =>
        staged[unit] = new(UnitSheet.Special,hurt ? 3 : facing switch { 0 => 1, 2 => 0, _ => 2 },
            !hurt && facing == 1,tone,OffsetY:facing == 0 ? recoil : facing == 2 ? -recoil : 0,
            OffsetX:facing == 3 ? recoil : facing == 1 ? -recoil : 0);

    private void DrawPresentation()
    {
        if (storyGraphics != null) { DrawStory(); return; }
        if (battleFade > 0) { DrawRect(VisibleField,new Color(0,0,0,battleFade)); return; }
        if (duelists.Length != 0) { DrawDuel(); return; }
        if (itemPicture != null)
            DrawTexture(itemPicture,itemOrigin,new Color(1,1,1,itemAlpha));
        foreach (var (actor,caption) in captions)
        {
            var point = Pixel(PresentedPosition(actor)) + new Vector2(Tile/2,6);
            DrawCaption(caption.Text,point,caption.Color);
        }
        foreach (var (actor,amount) in damageNumbers)
        {
            var view = VisibleField;
            var point = Pixel(PresentedPosition(actor));
            if (!view.HasPoint(point)) continue;
            point.X = view.Position.X+Mathf.Floor((point.X-view.Position.X)/8)*8;
            Chrome.DrawBattleText(this,amount.Value.ToString(),point,amount.Ink,amount.Edge);
        }
        if (equipmentReport is {} report) DrawEquipmentReport(report.Unit,report.Slot,report.Level);
        if (spoils != null) DrawSpoils(spoils);
        if (announcedPhase is {} phase) DrawPhaseBanner(phase);
        if (fieldMask != null) DrawAnnouncement();
        if (strategyTitle is {} spell) DrawStrategyTitle(spell);
        if (techniqueTitle.Length != 0)
        {
            int size = VisibleField.Size.X < 720 ? 48 : 64;
            var client = GetGlobalTransform().AffineInverse()*(Camera?.BattleClient ?? GetViewportRect());
            ShowHeading(techniqueTitle,new(client.Position.X,client.GetCenter().Y-headingFont.GetHeight(size)/2),
                client.Size.X,size,Chrome.PaletteColor(0x12),Chrome.PaletteColor(0x24),Chrome.PaletteColor(0x2a));
        }
    }

    private void DrawStrategyTitle(string text)
    {
        // 0x42F433 sizes the tiled notice in 48 px units and positions text in 8 px columns.
        int cells = (OriginalText.Gbk.GetByteCount(text)+1)/2;
        int remainder = cells%3;
        int width = Tile*Math.Max(2,cells/3+(remainder == 2 ? 2 : 1));
        int inset = remainder switch { 0 => 24, 1 => 16, _ => 32 };
        var view = VisibleField;
        float clientTop = Camera is {} camera
            ? (GetGlobalTransform().AffineInverse()*camera.BattleClient.Position).Y
            : view.Position.Y;
        float top = Math.Max(view.Position.Y,clientTop+view.Size.Y/2-Tile);
        var origin = new Vector2(view.GetCenter().X-width/2,top).Floor();
        Chrome.DrawTiledPanel(this,new(origin,new Vector2(width,Tile)));
        float textX = view.Position.X+Mathf.Floor((origin.X+inset-view.Position.X)/8)*8;
        Chrome.DrawBattleText(this,text,new Vector2(textX,origin.Y+16),0xac);
    }

    private void DrawCaption(string text, Vector2 center, Color color)
    {
        const int size = 16;
        var font = Chrome.SceneFont;
        center.X -= font.GetStringSize(text,fontSize:size).X/2;
        DrawStringOutline(font,center,text,fontSize:size,size:BattleChromeArt.OnePixelOutline,modulate:Colors.Black);
        DrawString(font,center,text,fontSize:size,modulate:color);
    }

    private static readonly string[] AxeLines = ["劈脑袋！","掏耳朵！","小鬼剔牙！"];

    internal void BeginStrikes(IReadOnlyList<AttackRound> rounds,SpecialAttack? special)
    {
        var battle = session!;
        void RememberHealth(BattleActor unit,CombatReading reading) =>
            presentedHealth.TryAdd(unit,(reading.HP,reading.MaxHP));

        // Combat has already resolved the entire command. Keep each unit's earliest reading
        // on screen until its part of the playback, including during the siege notice.
        foreach (var round in rounds)
        {
            foreach (var change in round.Barrage?.OpeningGrowth ?? [])
                RememberHealth(battle.Actor(change.Person),change.Before);
            foreach (var hit in round.Hits)
            {
                var defender = battle.Actor(hit.Defender);
                RememberHealth(defender,hit.Before);
                strikeStatuses.TryAdd(defender,hit.StatusBefore);
                if (hit.AttackerActionFlagsBefore is int flags)
                    strikeActionFlags.TryAdd(battle.Actor(hit.Attacker),flags);
                if (hit.LifeDrain is {} drain)
                    RememberHealth(battle.Actor(drain.Person),drain.Before);
                foreach (var change in hit.Growth ?? [])
                    RememberHealth(battle.Actor(change.Person),change.Before);
                if (hit.Facing is not {} facing) continue;
                strikeFacings.TryAdd(battle.Actor(hit.Attacker),facing.AttackerBefore);
                strikeFacings.TryAdd(defender,facing.DefenderBefore);
            }
            foreach (var status in round.Barrage?.Statuses ?? [])
                strikeStatuses.TryAdd(status.Unit,status.Before);
        }
        if (special != null)
            foreach (var walk in special.Approach.Concat(special.Displacements))
                strikePositions.TryAdd(walk.Unit,walk.From);
        presenting = true;
        QueueRedraw();
    }

    internal void EndStrikes()
    {
        ClearPresentation();
        StrikeVisibilityChanged?.Invoke();
    }

    internal async Task ShowStrikes(IReadOnlyList<CombatHit> hits, Action<BattleActor> focus,
        SpecialAttack? special,Func<CombatHit,Task> beforeStrike,Func<BattleActor,string,Task> speak,HammerBarrage? barrage = null)
    {
        if (session == null || hits.Count == 0 && barrage == null) return;
        try
        {
            if (barrage != null)
            {
                focus(barrage.User);
                await ShowTechniqueBanner(AttackTechnique.HammerBarrage.Name());
                if (barrage.OpeningGrowth.Count > 0) await ShowGrowth(barrage.OpeningGrowth,barrage.User);
            }
            if (special != null)
            {
                var actor = session.Actor(hits[0].Attacker);
                focus(actor);
                if (special.Approach.Count > 0)
                {
                    var follower = special.Approach[1];
                    if (follower.ClearedStatus != 0)
                    {
                        strikeStatuses[follower.Unit] |= follower.ClearedStatus;
                        await PlayEffect(0x2c,[follower.Unit],null);
                        strikeStatuses[follower.Unit] &= ~follower.ClearedStatus;
                    }
                    await ShowSpecialWalk(special.Approach[0],focus);
                    await speak(follower.Unit,"哪里逃？");
                    await ShowSpecialWalk(follower,focus);
                }
                if (special.Move == SpecialMove.Sweep) await speak(actor,"滚开，滚开！");
                if (special.Banner)
                {
                    await ShowTechniqueTitle(special.Name);
                    if (special.Move == SpecialMove.Intimidate) await SweepTechniqueShade(false);
                }
                await ShowSpecialBuffs(special.Before,focus);
            }
            int blow = 0;
            for (int start=0; start<hits.Count;)
            {
                int end=start+1;
                while (end<hits.Count && hits[end].Secondary) end++;
                var main = hits[start];
                var attacker = session.Actor(main.Attacker);
                var defender = session.Actor(main.Defender);
                if (main.Facing is {} facing)
                {
                    strikeFacings[attacker] = facing.AttackDirection;
                    strikeFacings[defender] = facing.DefenderBefore;
                }
                if (main.Technique is {} technique)
                {
                    focus(attacker);
                    await ShowTechniqueBanner(technique.Name());
                }
                focus(defender);
                if (special != null && special.Move != SpecialMove.Intimidate)
                    await SweepTechniqueShade(true);
                if (special?.Move == SpecialMove.ThreeAxes)
                    await speak(attacker,AxeLines[blow++]);
                await beforeStrike(main);
                await StrikeSteps(hits,start,end,special?.Move == SpecialMove.ThreeHammers);
                captions.Clear();
                for (int i=start; i<end; i++)
                {
                    var hit = hits[i];
                    var unit = session.Actor(hit.Defender);
                    strikeStatuses[unit] = hit.StatusAfter;
                    if (hit.MovementLowered) await ShowSpecialBuffs([new(unit,5,false)],focus);
                    var before = hit.ArmorBefore with { HP = hit.Before.HP, MP = hit.Before.MP };
                    if (!CellVisible(PresentedPosition(unit))) focus(unit);
                    var spent = before with { HP = hit.RemainingHP, MP = before.MP-hit.MagicLoss };
                    await ShowGauge(unit,attacker,before,spent.HP,spent.MP+hit.SilentMagicLoss,armor:hit.ArmorGain);
                    GrowthChange? armor = hit.Growth is { Count: > 0 } changes && changes[0].Person == hit.Defender
                        ? changes[0] : null;
                    if (armor is {} growth) spent = growth.After with { HP = spent.HP, MP = spent.MP };
                    presentedHealth[unit] = (spent.HP,spent.MaxHP);
                    EndPose(unit);
                    if (armor is {} report) await ShowGrowthReports(unit,report.Before,report.After);
                    if (hit.BunHealing > 0)
                    {
                        await ShowAutomaticBun(unit,spent,hit.BunHealing);
                        presentedHealth[unit] = (spent.HP+hit.BunHealing,spent.MaxHP);
                    }
                }
                var last = hits[end-1];
                var other = session.Actor(last.Defender);
                var drain = last.LifeDrain;
                foreach (var change in last.Growth ?? [])
                {
                    if (change.Person == last.Defender) continue; // Already shown in this target's panel.
                    var unit = session.Actor(change.Person);
                    if (!CellVisible(PresentedPosition(unit))) focus(unit);
                    var startReading = drain?.Before ?? change.Before;
                    await ShowGrowth(change,other,startReading);
                    drain = null;
                }
                if (drain is {} recovery)
                {
                    var unit = session.Actor(recovery.Person);
                    await ShowGauge(unit,other,recovery.Before,recovery.After.HP,recovery.After.MP,longHold:true);
                    presentedHealth[unit] = (recovery.After.HP,recovery.After.MaxHP);
                }
                if (last.AttackerActionFlagsBefore.HasValue)
                {
                    strikeActionFlags.Remove(attacker);
                    QueueRedraw();
                }
                StrikeVisibilityChanged?.Invoke();
                start=end;
            }
            if (barrage != null)
            {
                foreach (var status in barrage.Statuses) strikeStatuses[status.Unit] = status.After;
                StrikeVisibilityChanged?.Invoke();
            }
            if (special != null)
            {
                foreach (var walk in special.Displacements) await ShowSpecialWalk(walk,focus);
                if (special.Move != SpecialMove.Charge) await SweepTechniqueShade(false);
                await ShowSpecialBuffs(special.After,focus);
                if (special.Move == SpecialMove.Charge)
                    await SweepTechniqueShade(false);
            }
        }
        finally { ResetTechniqueShade(); }
    }

    private async Task ShowSpecialWalk(SpecialWalk step,Action<BattleActor> focus)
    {
        focus(step.Unit);
        exposedStrikeUnits.Remove(step.Unit);
        if (strikeStatuses.ContainsKey(step.Unit)) strikeStatuses[step.Unit] &= ~step.ClearedStatus;
        await Walk(step.Unit,step.Path,step.From);
        if (step.Path.Count > 0)
        {
            strikePositions[step.Unit] = step.Path[^1];
            var previous = step.Path.Count > 1 ? step.Path[^2] : step.From;
            strikeFacings[step.Unit] = BattleActor.Direction(previous,step.Path[^1],PresentedFacing(step.Unit));
        }
        QueueRedraw();
        StrikeVisibilityChanged?.Invoke();
    }

    private async Task StrikeSteps(IReadOnlyList<CombatHit> hits, int start, int end,bool threeHammers)
    {
        var main = hits[start];
        var attacker = session!.Actor(main.Attacker);
        var defender = session.Actor(main.Defender);
        if (techniqueMasked)
        {
            exposedStrikeUnits.Add(attacker);
            exposedStrikeUnits.Add(defender);
        }
        int facing = PresentedFacing(attacker);
        int guard = main.Facing?.ReactionDirection ?? PresentedFacing(defender);
        int table = main.Attacker is 0 or 204 ? 0x42bef2 : threeHammers ? 0x42bf08 : 0x40572e;
        int family = attacker.Data.Family;
        int swing = (uint)family < 27 ? effects.Engine.ByteAt(0x4400df+family) : 0;
        bool hurt = main.Damage > 0;
        bool loss = hurt || main.MagicLoss > 0;
        Stand(defender,PresentedFacing(defender));
        double remaining = 0;
        async Task Wait(double seconds)
        {
            if (SkipPresentation) return;
            // Carry frame rounding forward so consecutive 50 ms beats keep their cadence.
            remaining = Math.Max(0,remaining+seconds);
            QueueRedraw();
            do
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                remaining -= GetProcessDeltaTime();
            } while (remaining > 1e-6 && !SkipPresentation);
        }
        for (int step=0; step<23; step++)
        {
            int action = step<22 ? effects.Engine.ByteAt(table+step) : 9;
            switch (action)
            {
                case 0:
                    Stand(attacker,facing);
                    Stand(defender,PresentedFacing(defender));
                    break;
                case 8:
                    EndPose(attacker);
                    for (int i=start; i<end; i++)
                    {
                        var hit = hits[i];
                        var unit = session.Actor(hit.Defender);
                        damageNumbers.Remove(unit);
                        // Keep the recovery pose through the change panel while HP is still staged.
                        if (hit.RemainingHP < hit.Before.MaxHP/5)
                            staged[unit] = new(UnitSheet.Move,9,false);
                        else EndPose(unit);
                        if (i != start) await Wait(0.1);
                    }
                    break;
                case 1: case 3:
                    Stand(defender,PresentedFacing(defender));
                    AttackPose(attacker,facing,action == 1 ? 0 : 1);
                    break;
                case 10:
                    PlaySound(37-swing);
                    break;
                case 2:
                    Stand(defender,PresentedFacing(defender));
                    int frame = swing == 0 ? 1 : 0;
                    AttackPose(attacker,facing,frame);
                    if (main.Critical)
                    {
                        PlaySound(33);
                        for (int tick=0; tick<6; tick++)
                        {
                            AttackPose(attacker,facing,frame,1+tick/2);
                            await Wait(0.05);
                        }
                        AttackPose(attacker,facing,frame);
                    }
                    if (swing == 0) await Wait(0.4);
                    break;
                case 4: case 5: case 6: case 7:
                    AttackPose(attacker,facing,action == 4 ? 2 : 3);
                    bool recoil = action is 4 or 5;
                    int tone = recoil && loss ? action == 5 && main.Critical ? -1 : 12 : 0;
                    if (main.Before.HP > 0)
                        React(defender,guard,hurt,tone,recoil ? hurt && !main.Critical ? 4 : 8 : 0);
                    if (recoil && main.TurnsDefender) strikeFacings[defender] = guard;
                    if (action == 4)
                        PlaySound(main.Before.HP == 0 ? 7 : (loss ? 35 : 30)+(main.Critical ? 1 : 0));
                    if (action == 7)
                    {
                        for (int i=start; i<(step == 16 ? end : start+1); i++)
                        {
                            var hit = hits[i];
                            var target = session.Actor(hit.Defender);
                            if (i != start) await Wait(0.05);
                            if (hit.Before.HP == 0) continue;
                            if (i != start)
                            {
                                if (techniqueMasked) exposedStrikeUnits.Add(target);
                                React(target,PresentedFacing(target),hit.Damage>0);
                                await Wait(0.05);
                            }
                            int amount = hit.Damage > 0 ? hit.Damage : hit.MagicLoss;
                            if (amount > 0)
                                damageNumbers[target] = (amount,hit.Damage == 0 ? 0x45 : hit.Critical ? 0x2a : 0x12,
                                    hit.Damage > 0 && hit.Critical ? 0x45 : 0x18);
                            if (i != start) PlaySound((amount > 0 ? 35 : 30)+(main.Critical ? 1 : 0));
                        }
                    }
                    break;
            }
            await Wait(0.05);
        }
    }

    private async Task ShowSpecialBuffs(IReadOnlyList<SpecialBuff> changes,Action<BattleActor> focus)
    {
        foreach (var (unit,stat,raised) in changes)
        {
            focus(unit);
            captions[unit] = (BuffNames[stat]+(raised ? "↑" : "↓"),raised ? Colors.Gold : Colors.Plum);
            await PlayEffect(raised ? BuffEffects[stat].Up : BuffEffects[stat].Down,[unit],null);
            captions.Remove(unit);
        }
    }

    private static readonly int[] FormationEffects = [8,0x19,0x1a,0x1b,0x17,0x21,0x11,10];

    internal async Task ShowCast(BattleActor caster, StrategyCast cast, BattleActor target, Action<BattleActor> focus,
        Func<int,Task> changeWeather)
    {
        presenting = true;
        try
        {
            var pass = cast.First;
            await ShowCastPass(caster,cast,pass,target,focus,changeWeather);
            if (session!.BeginRepeat(cast) is {} second)
            {
                staged.Clear();
                focus(caster);
                pass = second;
                await ShowCastPass(caster,cast,pass,target,focus,changeWeather);
            }
            if (!CellVisible(caster.Position)) focus(caster);
            var award = session.CasterAward(cast);
            int paid = Math.Max(0,caster.MP-session.StrategyCost(caster,cast.Spell,caster.Position));
            var other = pass.SettlementOrder.LastOrDefault()?.Unit ?? target;
            await ShowGauge(caster,other,caster.Reading,Math.Min(caster.MaxHP,caster.HP+cast.AbsorbedHealth),
                Math.Min(caster.MaxMP,paid+cast.AbsorbedMagic),award.Experience,award.Weapon,longHold:true);
        }
        finally { ClearPresentation(); }
    }

    private async Task ShowCastPass(BattleActor caster,StrategyCast cast,StrategyPass pass,BattleActor target,
        Action<BattleActor> focus,Func<int,Task> changeWeather)
    {
        foreach (var impact in pass.Impacts) Stand(impact.Unit,impact.Unit.Facing);
        PlaySound(8);
        int id = effects.Engine.ByteAt(0x4866c0+cast.Spell.Id);
        var first = pass.FirstTarget ?? target;
        if (cast.Spell.FocusTargetBeforeCast) focus(first);
        // 0x421A93 selects the first 64×64 attack frame for this direction.
        AttackPose(caster,caster.Facing,0);
        await Hold(0.4);
        PlaySound(39);
        strategyTitle = cast.Spell.Name;
        try { await Hold(1.0); }
        finally { strategyTitle = null; QueueRedraw(); }
        Stand(caster,caster.Facing);
        void Impact(IEnumerable<StrategyImpact> impacts)
        {
            foreach (var result in impacts)
            {
                if (result.MarksAssassination || result.Description == "未命中") continue;
                if (result.HealthChange < 0 && cast.Spell.Id != 62) React(result.Unit,result.Unit.Facing,true);
                bool magic = cast.Spell.Id is 22 or 44 or 45 or 62;
                bool regularStatChange = cast.Spell.Id != 38 && (result.RaisedStats | result.LoweredStats) != 0;
                int amount = Math.Abs(magic ? result.MagicChange : result.HealthChange);
                if (amount > 0) damageNumbers[result.Unit] = (amount,magic ? 0x45 : 0x12,0x18);
                else if (!magic && !regularStatChange && !result.Reactivates && result.ClearedStatus == 0 && result.AppliedStatus == 0 &&
                    result.Description != "血量 +0")
                    captions[result.Unit] = (result.Description,Colors.White);
            }
        }
        if (cast.Weather is {} weather)
        {
            // Weather uses the common effect player with an empty target list.
            await Hold(0.25);
            if (weather.Changed)
            {
                PlaySound(134);
                await Hold(1.5);
                if (session!.WeatherKind != weather.Kind) await changeWeather(weather.Kind);
            }
            else await PlayEffect(0x2d,[caster],null);
        }
        else if (cast.Spell.Id == 38)
        {
            focus(first);
            await PlayEffect(id,[first],null);
            await Hold(0.2);
            foreach (var group in pass.Impacts.GroupBy(hit => hit.FormationOutcome).OrderBy(g => g.Key))
                await PlayEffect(FormationEffects[group.Key],group.Select(hit => hit.Unit),() => Impact(group));
        }
        else if (id is >= 100 and <= 103)
        {
            await PlayEffect(id,[first],null);
            await Hold(0.2);
            await PlayEffect(1+2*(id-100),pass.Impacts.Select(impact => impact.Unit),() => Impact(pass.Impacts));
        }
        else
            await PlayEffect(id,pass.Impacts.Select(impact => impact.Unit),() => Impact(pass.Impacts));
        if (pass.SettlementOrder.Length > 0) await Hold(Math.Min(1,0.25+0.25*pass.SettlementOrder.Length));
        damageNumbers.Clear();
        captions.Clear();
        foreach (var hit in pass.SettlementOrder)
        {
            if (!CellVisible(hit.Unit.Position)) focus(hit.Unit);
            int resultClip = hit switch
            {
                { Description: "未命中" } => 0x2d,
                { AppliedStatus: not 0 } => AilmentEffect(hit.AppliedStatus),
                { ClearedStatus: not 0 } or { Reactivates: true } => 0x2c,
                { RaisedStats: not 0 } or { LoweredStats: not 0 } => StrategyBuffEffect(hit),
                _ => -1
            };
            if (resultClip >= 0 && hit.HealthChange == 0 && hit.MagicChange == 0)
            {
                session!.ApplyNextStrategyImpact(cast,pass);
                EndPose(hit.Unit);
                await PlayEffect(resultClip,[hit.Unit],null);
                // 0x422D51 holds for eight 50 ms beats after a result without a gauge change.
                await Hold(0.4);
                continue;
            }
            if (resultClip >= 0)
            {
                if (hit.AppliedStatus != 0) strikeStatuses[hit.Unit] = hit.Unit.Status | hit.AppliedStatus;
                await PlayEffect(resultClip,[hit.Unit],null);
            }
            var before = hit.Unit.Reading;
            int hp = Math.Clamp(before.HP+hit.HealthChange,0,before.MaxHP);
            int mp = Math.Clamp(before.MP+hit.MagicChange,0,before.MaxMP);
            int armor = session!.StrategyArmorAward(cast,hit);
            await ShowGauge(hit.Unit,caster,before,hp,mp,armor:armor,longHold:session.StrategyArea(caster,cast.Spell) == 0);
            session.ApplyNextStrategyImpact(cast,pass);
            strikeStatuses.Remove(hit.Unit);
            var after = hit.Unit.Reading;
            if (hit.BunHealing > 0)
                presentedHealth[hit.Unit] = (hp,after.MaxHP);
            EndPose(hit.Unit);
            await ShowGrowthReports(hit.Unit,before,after);
            if (hit.BunHealing > 0)
            {
                await ShowAutomaticBun(hit.Unit,after with { HP = hp, MP = mp },hit.BunHealing);
                presentedHealth.Remove(hit.Unit);
            }
        }
    }

    internal async Task ShowItem(BattleActor user, BattleActor target, int id, int type, string outcome,
        (int HP,int MP,int Level,int Sprite) before,Action focusTarget,Action? settle = null)
    {
        presenting = true;
        if (type == 76) promoting = (target,before.Sprite);
        try
        {
            await PlayItemUse(user,target,id,focusTarget);
            int effect = type switch { >=65 and <=69 => 44, 70 or 71 => 34, 72 => 35, 73 => 36, 74 => 37, _ => -1 };
            if (effect >= 0) await PlayEffect(effect,[target],null);
            if (settle != null && type is 63 or 64)
            {
                int amount = session!.ItemValue(id);
                int hp = type == 63 ? amount == 255 ? target.MaxHP : Math.Min(target.MaxHP,before.HP+amount) : before.HP;
                int mp = type == 64 ? amount == 255 ? target.MaxMP : Math.Min(target.MaxMP,before.MP+amount) : before.MP;
                if ((hp,mp) != (before.HP,before.MP))
                    await ShowGauge(target,user,before.HP,before.MP,hp,mp);
                return;
            }
            if (settle != null)
            {
                var apply = settle;
                settle = null;
                apply();
            }
            if (type == 69)
            {
                await ScriptAction(target,11,false,false);
                await ScriptAction(target,7,false,false);
            }
            else if (type == 75)
                await ShowLevelUps(target,before.Level,target.Level);
            else if (type == 76)
            {
                await ScriptAction(target,11,false,false);
                PlaySound(33);
                for (int tick = 0; tick < 16; tick++)
                {
                    staged[target] = new(UnitSheet.Special,4,false,Tone:tick/2+1);
                    await Hold(0.05);
                }
                promoting = null;
                PlaySound(12);
                for (int tick = 0; tick < 16; tick++)
                {
                    staged[target] = new(UnitSheet.Special,4,false,Tone:(16-tick)/2);
                    await Hold(0.05);
                }
            }
            else if ((before.HP,before.MP) != (target.HP,target.MP))
                await ShowGauge(target,user,before.HP,before.MP,target.HP,target.MP);
            else
            {
                captions[target] = (outcome,Colors.LightGreen);
                await Hold(0.5);
            }
        }
        finally { settle?.Invoke(); ClearPresentation(); }
    }

    private async Task ShowAutomaticBun(BattleActor unit,CombatReading before,int healing)
    {
        await PlayItemUse(unit,unit,CampaignSession.BunItem);
        await ShowGauge(unit,unit,before,before.HP+healing,before.MP,longHold:true);
        staged.Remove(unit);
    }

    private async Task PlayItemUse(BattleActor user,BattleActor target,int id,Action? focusTarget = null)
    {
        Stand(user,PresentedFacing(user));
        itemPicture = effects.Item(id);
        itemOrigin = Pixel(PresentedPosition(user))+new Vector2(8,0);
        itemAlpha = 1;
        await Hold(0.25);
        PlaySound(41);
        staged[user] = new(UnitSheet.Special,4,false);
        itemOrigin.Y -= 16;
        await Hold(0.5);
        Stand(user,PresentedFacing(user));
        focusTarget?.Invoke();
        itemOrigin = Pixel(PresentedPosition(target))+new Vector2(8,0);
        for (int i=0; i<16; i++)
        {
            itemAlpha = 1-i/16f;
            await Hold(0.05);
        }
        itemPicture = null;
    }

    private async Task RaiseItemIcon(BattleActor unit,int firstOffset,int step,int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            itemOrigin = Pixel(PresentedPosition(unit))+new Vector2(8,7-firstOffset-step*tick);
            await Hold(0.05);
        }
        await Hold(0.25);
    }

    internal async Task ShowHandover(BattleActor giver,BattleActor recipient,int id,Action focusTarget)
    {
        presenting = true;
        try
        {
            React(giver,giver.Facing,false);
            itemPicture = effects.Item(id);
            itemAlpha = 1;
            await RaiseItemIcon(giver,8,8,3);
            Stand(giver,giver.Facing);
            focusTarget();
            PlaySound(14);
            await RaiseItemIcon(recipient,0,1,8);
        }
        finally { ClearPresentation(); }
    }

    internal async Task ShowReceivedItem(BattleActor recipient, int id)
    {
        try
        {
            await ScriptAction(recipient,1,false,false);
            itemPicture = effects.Item(id);
            itemAlpha = 1;
            PlaySound(14);
            await RaiseItemIcon(recipient,0,1,8);
        }
        finally { itemPicture = null; EndPose(recipient); QueueRedraw(); }
    }

    private Task PlayEffect(int id, IEnumerable<BattleActor> targets, Action? impact) =>
        PlayCellEffect(id,targets.Select(PresentedPosition),impact);

    internal async Task ScriptCellEffect(int id,(int X,int Y) cell,bool fast)
    {
        if (SkipPresentation && id < 100) return;
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if (!CellVisible(cell)) return;
        if (id >= 100 && id != 109)
        {
            loadedMapEffect = id % 100 <= 8 ? 100+id%100 : -1;
            return;
        }
        if (id == 109)
        {
            int loaded = loadedMapEffect;
            loadedMapEffect = -1;
            if (loaded < 0 || fast || SkipPresentation) return;
            await PlayCellEffect(loaded,[cell]);
            await Hold(0.2);
        }
        else if (!fast && !SkipPresentation) await PlayCellEffect(id,[cell]);
    }

    private async Task PlayCellEffect(int id, IEnumerable<(int X,int Y)> cells, Action? impact = null)
    {
        if (SkipPresentation) { impact?.Invoke(); return; }
        // ScrollContainer applies a new scroll offset during layout. Test visibility after it moves.
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var centres = cells.Select(cell => Pixel(cell)+TileSize/2)
            .Where(p => InVisibleMap(GetGlobalTransform()*p)).ToArray();
        if (centres.Length == 0) return;
        await PlayEffectFrames(id,this,centres,impact);
    }

    internal Task ShowWeatherTransition(Control pane,int kind) =>
        PlayEffectFrames(0x34+kind,pane,[pane.Size/2],null);

    private async Task PlayEffectFrames(int id,Node parent,Vector2[] centres,Action? impact)
    {
        if (SkipPresentation) { impact?.Invoke(); return; }
        var animation = effects.Get(id);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Battle/BattleEffect.gdshader") };
        material.SetShaderParameter("palette_lookup",effects.Lookup);
        var sprites = centres.Select(p => new Sprite2D { Position=p, Material=material,
            TextureFilter=TextureFilterEnum.Nearest }).ToArray();
        TaskCompletionSource<bool>? frameWait = null;
        bool accelerated = false;
        try
        {
            foreach (var sprite in sprites) parent.AddChild(sprite);
            for (int i=0; i<animation.Frames.Length && !SkipPresentation; i++)
            {
                var frame = animation.Frames[i];
                if (frame.Control == 1) { impact?.Invoke(); impact = null; }
                material.SetShaderParameter("own_palette",frame.OwnPalette);
                material.SetShaderParameter("masked",frame.Mask != null);
                material.SetShaderParameter("mask_image",frame.Mask ?? frame.Image);
                material.SetShaderParameter("p2",(float)frame.P2);
                material.SetShaderParameter("p3",(float)frame.P3);
                foreach (var sprite in sprites) sprite.Texture = frame.Image;
                if ((i == 0 && frame.Control != 2) || frame.Control == 3)
                {
                    // Xben clears the WAV loop lock at its sound cue. MCALL respects it.
                    if (id < 100) StopSound();
                    PlaySound(animation.Sound);
                }
                QueueRedraw();
                if (accelerated)
                    // Render each remaining record, including its callbacks and sound.
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                else if (id < 100)
                {
                    frameWait = new();
                    xbenFrameWait = frameWait;
                    accelerated = !await WaitForPresentation(animation.Delay,frameWait);
                }
                else await WaitForPresentation(animation.Delay);
            }
            impact?.Invoke();
        }
        finally
        {
            if (xbenFrameWait == frameWait) xbenFrameWait = null;
            foreach (var sprite in sprites) { sprite.Hide(); sprite.QueueFree(); }
        }
    }
}
