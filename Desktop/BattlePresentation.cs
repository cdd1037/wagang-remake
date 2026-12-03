using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private readonly record struct StagePose(UnitSheet Sheet, int Frame, bool Mirror, int Tone = 0, int ClipHeight = int.MaxValue, float Alpha = 1, int OffsetY = 0);
    private readonly Dictionary<BattleActor, StagePose> staged = [];
    private readonly Dictionary<BattleActor,CombatReading> strikeReadings = [];
    private readonly List<BattleActor> hitBars = [];
    private readonly Dictionary<BattleActor, (string Text, Color Color)> captions = [];
    private int loadedMapEffect = -1;
    private BattleEffects effects = null!;
    private string soundDirectory = "";
    private bool presenting, dimField;
    private string banner = "";
    private Texture2D? itemPicture;
    private Vector2 itemOrigin;
    private float itemAlpha;

    private AudioStreamPlayer? scriptLoop;
    internal void ScriptSound(int number,int mode)
    {
        if (mode is 0 or 255)
        {
            scriptLoop?.Stop();
            soundPlayer.Stop();
        }
        if (!soundEnabled || mode == 255) return;
        if (mode != 0) { PlaySound(number); return; }
        // Loop settings belong to this playback, not to the cached one-shot stream.
        if (Sound(number)?.Duplicate() is not AudioStreamWav wave) return;
        if (scriptLoop == null) { scriptLoop = new AudioStreamPlayer(); AddChild(scriptLoop); }
        wave.LoopEnd = Math.Max(0,(int)Math.Round(wave.GetLength()*wave.MixRate)-1);
        wave.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        scriptLoop.Stream = wave;
        scriptLoop.Play();
    }

    private readonly AudioStreamPlayer musicPlayer = new();
    private int currentTrack = 255;
    private string[] tracks = [];

    public override void _ExitTree() => PlayMusic(255);

    internal void BindMusic(string directory, bool enabled, int openingTrack)
    {
        if (musicPlayer.GetParent() == null) AddChild(musicPlayer);
        string list = Path.Combine(directory,"mp3list.txt");
        tracks = enabled && AudioServer.GetDriverName() != "Dummy" && File.Exists(list) ? File.ReadAllLines(list,System.Text.Encoding.GetEncoding(936))
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToArray() : [];
        PlayMusic(openingTrack);
    }

    internal void PlayMusic(int id)
    {
        currentTrack = id;
        musicPlayer.Stop();
        musicPlayer.Stream = null;
        if (id is 255 or 0xffff || (uint)id >= tracks.Length) return;
        string path = Path.Combine(soundDirectory,tracks[id].Replace('\\',Path.DirectorySeparatorChar));
        if (!File.Exists(path) || AudioStreamMP3.LoadFromFile(path) is not {} song) return;
        song.Loop = true;
        musicPlayer.Stream = song;
        musicPlayer.Play();
    }

    internal void EndPose(BattleActor unit) => staged.Remove(unit);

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
                for (int i = 0; i < 32; i++)
                {
                    staged[unit] = pose with { Tone = Math.Min(15,i+1), Alpha = Math.Min(1,(31-i)/16f) };
                    await Hold(0.05);
                }
            }
            else
            {
                Stand(unit,unit.Facing);
                var pose = staged[unit];
                PlaySound(16);
                for (int i = 0; i < 2; i++)
                {
                    staged[unit] = pose with { ClipHeight = 0 };
                    await Hold(0.15);
                    staged[unit] = pose;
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
                EndPose(unit);
                break;
            case 8:
                foreach (int facing in new[] {1,3,0,2})
                {
                    if (facing is 1 or 0) PlaySound(6);
                    for (int beat = 0; beat < 4; beat++)
                    {
                        staged[unit] = new(UnitSheet.Move,(facing switch { 0 => 2, 2 => 0, _ => 4 }) + beat%2,facing == 1);
                        await Hold(0.1);
                    }
                }
                EndPose(unit);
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
        QueueRedraw();
        if (post && kind is not (0 or 11)) await Hold(0.4);
    }

    private void BindPresentation(string directory, byte[] palette)
    {
        loadedMapEffect = -1;
        effects = new BattleEffects(directory,palette);
        scriptLoop?.Stop();
        soundDirectory = directory;
        ClearPresentation();
    }

    internal void FinishOpening()
    {
        CloseDuel();
        ClearPresentation();
    }

    internal static readonly (int Bit,string Name)[] StatusNames =
        [(8,"混乱"),(2,"麻痹"),(64,"迷失"),(32,"怯力"),(16,"中毒"),(4,"穷计")];
    private static readonly string[] BuffNames = ["攻击","防御","精神","反应","士气","移动"];

    internal async Task ShowPhaseChange(PhaseChange change)
    {
        var unit = change.Actor;
        if (change.AuraTargets is {} targets)
        {
            bool attack = change.Value == 0;
            await PlayEffect(attack ? 0x11 : 0x10,targets,null);
            await PlayEffect(attack ? 0x22 : 0x25,targets,null);
            foreach (var target in targets) captions[target] = (BuffNames[change.Value]+"上升",Colors.LightGreen);
            try { await Hold(0.45); }
            finally { foreach (var target in targets) captions.Remove(target); QueueRedraw(); }
            return;
        }
        string caption = change.Effect switch
        {
            PhaseEffect.Poison => $"中毒 −{change.Value-unit.HP}",
            PhaseEffect.TerrainHealing => $"地形恢复 +{unit.HP-change.Value}",
            PhaseEffect.BuffExpired => string.Join("、",BuffNames.Where((_,i) => (change.Value & (1<<i)) != 0))+"复原",
            _ => string.Join("、",StatusNames.Where(s => (change.Value & s.Bit) != 0).Select(s => s.Name))+"解除"
        };
        captions[unit] = (caption,change.Effect == PhaseEffect.Poison ? Colors.LightSalmon : Colors.LightGreen);
        try
        {
            if (change.Effect is PhaseEffect.Poison or PhaseEffect.TerrainHealing)
                await ShowScriptDamage(unit,change.Value);
            else await Hold(0.45);
        }
        finally { captions.Remove(unit); QueueRedraw(); }
    }

    internal Task ShowScriptDamage(BattleActor unit,int before) => ShowGauge(unit,unit,before,unit.MP,unit.HP,unit.MP);

    // 0x43E69F chooses one Xben clip per change. Each clip carries its sound and trigger frame.
    private static readonly (int Down,int Up)[] BuffEffects =
        [(0x27,0x22),(0x28,0x23),(0x27,0x22),(0x29,0x24),(0x2a,0x25),(0x2f,0x2e)];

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
        int effect = bits switch
        {
            _ when (bits & 0x80) != 0 => 0x2c,
            _ when (bits & 16) != 0 => 0x31,
            _ when (bits & 8) != 0 => 0x30,
            _ when (bits & 4) != 0 => 0x33,
            _ when (bits & 2) != 0 => 0x32,
            _ => -1
        };
        if (effect >= 0) await PlayEffect(effect,[unit],null);
    }

    internal async Task ShowOpeningBanner(string text)
    {
        banner = text;
        try { await Hold(1); }
        finally { banner = ""; QueueRedraw(); }
    }

    private void ClearPresentation()
    {
        staged.Clear();
        strikeReadings.Clear();
        hitBars.Clear();
        captions.Clear();
        banner = "";
        dimField = presenting = false;
        itemPicture = null;
        QueueRedraw();
    }

    private async Task Hold(double seconds)
    {
        QueueRedraw();
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private AudioStreamWav? Sound(int number)
    {
        if (sounds.TryGetValue(number,out var cached)) return cached;
        string name = number >= 200 ? $"Se_e_{number-200:D2}.wav" :
            number >= 100 ? $"Se_m_{number-100:D2}.wav" : $"Se{number:D2}.wav";
        string path = Path.Combine(soundDirectory,name);
        if (!File.Exists(path) || AudioStreamWav.LoadFromFile(path) is not {} sound) return null;
        sounds.Add(number,sound);
        return sound;
    }

    internal void PlaySound(int number, bool restart = true)
    {
        if (!soundEnabled || scriptLoop?.Playing == true || Sound(number) is not {} sound) return;
        if (!restart && soundPlayer.Playing && soundPlayer.Stream == sound) return;
        soundPlayer.Stream = sound;
        soundPlayer.Play();
    }

    private void DrawStagePose(BattleActor actor, StagePose pose)
    {
        int width = MovementSprites.Width(pose.Sheet);
        int height = Math.Min(width,pose.ClipHeight);
        if (height <= 0) return;
        byte terrain = session!.Map.TerrainAt(actor.Position.X,actor.Position.Y);
        var sheet = ActorSheet(actor,pose.Sheet,terrain,pose.Mirror,tone:pose.Tone);
        if (sheet == null) return;
        var origin = Pixel(actor.Position) + Vector2.One * ((Tile-width)/2);
        origin.Y += pose.OffsetY;
        if (pose.Mirror) origin.X += width;
        DrawSetTransform(origin,0,new Vector2(pose.Mirror ? -1 : 1,1));
        DrawTextureRectRegion(sheet,new Rect2(0,0,width,height),new Rect2(0,pose.Frame*width,width,height),new Color(1,1,1,pose.Alpha));
        DrawSetTransform(Vector2.Zero);
    }

    private void Stand(BattleActor unit, int facing) =>
        staged[unit] = new(UnitSheet.Move, facing switch { 0 => 7, 2 => 6, _ => 8 }, facing == 1);

    private void AttackPose(BattleActor unit, int facing, int frame, int tone = 0) =>
        staged[unit] = new(UnitSheet.Attack, (facing switch { 0 => 4, 2 => 0, _ => 8 })+frame,
            facing == 1,tone);

    private void React(BattleActor unit, int facing, bool hurt, int tone = 0) =>
        staged[unit] = new(UnitSheet.Special,hurt ? 3 : facing switch { 0 => 1, 2 => 0, _ => 2 },
            !hurt && facing == 1,tone);

    private void DrawPresentation()
    {
        if (storyGraphics != null) { DrawStory(); return; }
        if (session?.Outcome == BattleOutcome.Victory) { DrawVictorySummary(); return; }
        if (battleFade > 0) { DrawRect(VisibleField,new Color(0,0,0,battleFade)); return; }
        if (duelists.Length != 0) { DrawDuel(); return; }
        if (itemPicture != null)
            DrawTexture(itemPicture,itemOrigin,new Color(1,1,1,itemAlpha));
        foreach (var (actor,caption) in captions)
        {
            var point = Pixel(actor.Position) + new Vector2(Tile/2,6);
            DrawCaption(caption.Text,point,16,caption.Color);
        }
        foreach (var unit in hitBars) DrawHitBar(unit,strikeReadings[unit]);
        if (gauge != null) DrawGauge(gauge);
        if (spoils != null) DrawSpoils(spoils);
        if (banner.Length > 0)
        {
            var viewport = VisibleField;
            int fontSize = viewport.Size.X >= 720 ? 64 : 48;
            DrawCaption(banner,viewport.GetCenter()+new Vector2(0,fontSize/3),fontSize,Colors.White);
        }
    }

    private void DrawCaption(string text, Vector2 center, int size, Color color)
    {
        var font = ThemeDB.FallbackFont;
        center.X -= font.GetStringSize(text,fontSize:size).X/2;
        DrawStringOutline(font,center,text,fontSize:size,size:4,modulate:Colors.Black);
        DrawString(font,center,text,fontSize:size,modulate:color);
    }

    internal async Task ShowStrikes(IReadOnlyList<CombatHit> hits, Action<CombatHit> focus,
        string technique = "", Func<CombatHit,Task>? beforeStrike = null)
    {
        if (session == null || hits.Count == 0) return;
        presenting = true;
        try
        {
            foreach (var hit in hits)
            {
                strikeReadings.TryAdd(session.Actor(hit.Defender),hit.Before);
                if (hit.Growth is {} growth)
                    foreach (var change in growth) strikeReadings.TryAdd(session.Actor(change.Person),change.Before);
            }
            for (int start=0; start<hits.Count;)
            {
                int end=start+1;
                while (end<hits.Count && hits[end].Secondary) end++;
                var main = hits[start];
                focus(main);
                if (start == 0 && technique.Length != 0)
                {
                    dimField = true;
                    banner = technique;
                    await Hold(1.0);
                    banner = "";
                }
                if (beforeStrike != null) await beforeStrike(main);
                await StrikeSteps(hits,start,end);
                staged.Clear();
                captions.Clear();
                if (hits[end-1].Growth is {} growth)
                {
                    foreach (var change in growth) strikeReadings[session.Actor(change.Person)] = change.After;
                    await ShowGrowth(growth,session.Actor(main.Defender));
                }
                StrikeVisibilityChanged?.Invoke();
                start=end;
            }
        }
        finally { ClearPresentation(); StrikeVisibilityChanged?.Invoke(); }
    }

    private async Task StrikeSteps(IReadOnlyList<CombatHit> hits, int start, int end)
    {
        var main = hits[start];
        var attacker = session!.Actor(main.Attacker);
        var defender = session.Actor(main.Defender);
        int facing = Direction(attacker.Position,defender.Position,attacker.Facing);
        int guard = Direction(defender.Position,attacker.Position,defender.Facing);
        int table = main.Attacker is 0 or 204 ? 0x42bef2 : 0x40572e;
        int family = attacker.Data.Family;
        int swing = (uint)family < 27 ? effects.Engine.ByteAt(0x4400df+family) : 0;
        bool hurt = main.Damage > 0;
        int impactFrame = -1;
        Stand(defender,guard);
        for (int step=0; step<23; step++)
        {
            int action = step<22 ? effects.Engine.ByteAt(table+step) : 9;
            if (action == 4)
            {
                impactFrame = step;
                for (int i = start; i < end; i++) hitBars.Add(session.Actor(hits[i].Defender));
            }
            if (impactFrame >= 0)
            {
                int elapsed = Math.Min(4,step-impactFrame+1);
                for (int i = start; i < end; i++)
                {
                    var hit = hits[i];
                    strikeReadings[session.Actor(hit.Defender)] = hit.Before with { HP = hit.Before.HP-hit.Damage*elapsed/4 };
                }
            }
            switch (action)
            {
                case 0: case 8:
                    Stand(attacker,facing);
                    Stand(defender,guard);
                    if (action == 8)
                    {
                        captions.Clear();
                        hitBars.Clear();
                        for (int i=start+1; i<end; i++) staged.Remove(session.Actor(hits[i].Defender));
                    }
                    break;
                case 1: case 3:
                    AttackPose(attacker,facing,action == 1 ? 0 : 1);
                    break;
                case 10:
                    PlaySound(37-swing);
                    break;
                case 2:
                    int frame = swing == 0 ? 1 : 0;
                    AttackPose(attacker,facing,frame);
                    if (main.Critical)
                    {
                        PlaySound(33);
                        for (int tick=0; tick<6; tick++)
                        {
                            AttackPose(attacker,facing,frame,1+tick/2);
                            await Hold(0.05);
                        }
                        AttackPose(attacker,facing,frame);
                    }
                    if (swing == 0) await Hold(0.4);
                    break;
                case 4: case 5: case 6: case 7:
                    AttackPose(attacker,facing,action == 4 ? 2 : 3);
                    int tone = hurt && action == 4 ? 12 : hurt && action == 5 && main.Critical ? -1 : 0;
                    React(defender,guard,hurt,tone);
                    if (action == 4) PlaySound((hurt ? 35 : 30)+(main.Critical ? 1 : 0));
                    if (action == 7)
                    {
                        for (int i=start; i<end; i++)
                        {
                            var hit = hits[i];
                            var target = session.Actor(hit.Defender);
                            if (i != start)
                            {
                                React(target,Direction(target.Position,attacker.Position,target.Facing),hit.Damage>0);
                                PlaySound((hit.Damage>0 ? 35 : 30)+(main.Critical ? 1 : 0));
                            }
                            captions[target] = (hit.Damage > 0 ? $"−{hit.Damage}" : "格挡",hit.Critical ? Colors.Gold : Colors.White);
                        }
                    }
                    break;
            }
            await Hold(0.05);
        }
    }

    internal async Task ShowAttackChange(BattleActor unit, bool increase)
    {
        presenting = true;
        try
        {
            captions[unit] = increase ? ("攻击↑",Colors.Gold) : ("攻击↓",Colors.Plum);
            await PlayEffect(increase ? 0x22 : 0x27,[unit],null);
        }
        finally { ClearPresentation(); }
    }

    internal async Task ShowCast(BattleActor caster, StrategyCast cast, BattleActor target, Action<BattleActor> focus)
    {
        presenting = true;
        try
        {
            foreach (var impact in cast.Impacts) Stand(impact.Unit,impact.Unit.Facing);
            staged[caster] = new(UnitSheet.Special,4,false);
            PlaySound(8);
            await Hold(0.4);
            PlaySound(39);
            captions[caster] = (cast.Spell.Name,Colors.White);
            await Hold(1.0);
            captions.Clear();
            Stand(caster,caster.Facing);
            focus(target);
            void Impact()
            {
                foreach (var result in cast.Impacts)
                {
                    if (result.HealthChange < 0) React(result.Unit,result.Unit.Facing,true);
                    captions[result.Unit] = (result.Description,result.HealthChange > 0 ? Colors.LightGreen : Colors.White);
                }
            }
            int id = effects.Engine.ByteAt(0x4866c0+cast.Spell.Id);
            await PlayEffect(id,cast.Impacts.Select(impact => impact.Unit),Impact);
            await Hold(0.35);
            captions.Clear();
            foreach (var hit in cast.SettlementOrder)
            {
                if (hit.HealthChange == 0) continue;
                if (!CellVisible(hit.Unit.Position)) focus(hit.Unit);
                await ShowGauge(hit.Unit,caster,hit.Unit.HP,hit.Unit.MP,hit.Unit.HP+hit.HealthChange,hit.Unit.MP);
            }
            if (!CellVisible(caster.Position)) focus(caster);
            int casterHP = caster.HP + (cast.Impacts.FirstOrDefault(hit => hit.Unit == caster)?.HealthChange ?? 0);
            await ShowGauge(caster,target,casterHP,caster.MP,Math.Min(caster.MaxHP,casterHP+cast.AbsorbedHealth),
                Math.Max(0,caster.MP-cast.Spell.Mp));
        }
        finally { ClearPresentation(); }
    }

    internal async Task ShowItem(BattleActor user, BattleActor target, int id, int type, string outcome,
        (int HP,int MP) before, Action focusTarget)
    {
        presenting = true;
        try
        {
            Stand(user,user.Facing);
            itemPicture = effects.Item(id);
            itemOrigin = Pixel(user.Position)+new Vector2(8,0);
            itemAlpha = 1;
            await Hold(0.25);
            PlaySound(41);
            staged[user] = new(UnitSheet.Special,4,false);
            itemOrigin.Y -= 16;
            await Hold(0.5);
            Stand(user,user.Facing);
            focusTarget();
            itemOrigin = Pixel(target.Position)+new Vector2(8,-16);
            for (int i=1; i<=16; i++)
            {
                itemAlpha = i/16f;
                await Hold(0.05);
            }
            itemPicture = null;
            int effect = type switch { >=65 and <=68 => 44, 70 or 71 => 34, 72 => 35, 73 => 36, 74 => 37, _ => -1 };
            if (effect >= 0) await PlayEffect(effect,[target],null);
            if (before != (target.HP,target.MP))
                await ShowGauge(target,user,before.HP,before.MP,target.HP,target.MP);
            else
            {
                captions[target] = (outcome,Colors.LightGreen);
                await Hold(0.5);
            }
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
            for (int tick = 0; tick < 8; tick++)
            {
                itemOrigin = Pixel(recipient.Position)+new Vector2(8,7-tick);
                await Hold(0.05);
            }
            await Hold(0.25);
        }
        finally { itemPicture = null; EndPose(recipient); QueueRedraw(); }
    }

    private Task PlayEffect(int id, IEnumerable<BattleActor> targets, Action? impact) =>
        PlayCellEffect(id,targets.Select(unit => unit.Position),impact);

    internal async Task ScriptCellEffect(int id,(int X,int Y) cell,bool fast)
    {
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
            if (loaded < 0 || fast) return;
            await PlayCellEffect(loaded,[cell]);
            await Hold(0.2);
        }
        else if (!fast) await PlayCellEffect(id,[cell]);
    }

    private async Task PlayCellEffect(int id, IEnumerable<(int X,int Y)> cells, Action? impact = null)
    {
        // ScrollContainer applies a new scroll offset during layout. Test visibility after it moves.
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var centres = cells.Select(cell => Pixel(cell)+TileSize/2)
            .Where(p => InVisibleMap(GetGlobalTransform()*p)).ToArray();
        if (centres.Length == 0) return;
        var animation = effects.Get(id);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Desktop/BattleEffect.gdshader") };
        material.SetShaderParameter("palette_lookup",effects.Lookup);
        var sprites = centres.Select(p => new Sprite2D { Position=p, Material=material,
            TextureFilter=TextureFilterEnum.Nearest }).ToArray();
        try
        {
            foreach (var sprite in sprites) AddChild(sprite);
            for (int i=0; i<animation.Frames.Length; i++)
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
                    PlaySound(animation.Sound);
                await Hold(animation.Delay);
            }
            impact?.Invoke();
        }
        finally
        {
            foreach (var sprite in sprites) { sprite.Hide(); sprite.QueueFree(); }
        }
    }
}
