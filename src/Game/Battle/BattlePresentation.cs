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
    private readonly PresentedUnits presented = new();
    internal (int X,int Y) PresentedPosition(BattleActor unit) => presented.Find(unit)?.Position ?? unit.Position;
    internal bool PresentedActed(BattleActor unit) => presented.Find(unit)?.ActionFlags is int flags ? (flags & 2) != 0 : unit.Acted;
    private int PresentedFacing(BattleActor unit) => presented.Find(unit)?.Facing ?? unit.Facing;
    private readonly Dictionary<BattleActor,(int Value,int Ink,int Edge)> damageNumbers = [];
    private readonly Dictionary<BattleActor, (string Text, Color Color)> captions = [];
    private string? strategyTitle;
    private int loadedMapEffect = -1;
    internal BattleChromeArt Chrome { get; private set; } = null!;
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

    private void BindPresentation(string directory,ReadOnlyMemory<byte> palette,NativeResources engine)
    {
        loadedMapEffect = -1;
        effects = new BattleEffects(directory,palette,engine);
        BindGaugePanel();
        ClearPresentation();
        SetBattleBlackout(false);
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
                            presented[hit.Target].Health = (hit.Target.HP-hit.Amount,hit.Target.MaxHP);
                try
                {
                    await PlayEffect(clip,targets,() =>
                    {
                        foreach (var hit in impacts)
                        {
                            if (presented.Find(hit.Target) is {} frame) frame.Health = null;
                            if (hit.Amount > 0) damageNumbers[hit.Target] = (hit.Amount,0x12,0x18);
                        }
                    });
                }
                finally
                {
                    foreach (var target in targets)
                    {
                        if (presented.Find(target) is {} frame) frame.Health = null;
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
        if (change.Effect == PhaseEffect.Poison)
            await ShowGauge(unit,unit,unit.Reading,unit.HP-change.Value,unit.MP,longHold:true);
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

    private void ClearPresentation()
    {
        staged.Clear();
        presented.Clear();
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
            headings.Draw(techniqueTitle,new(client.Position.X,client.GetCenter().Y-headings.Font.GetHeight(size)/2),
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
