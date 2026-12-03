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
    private readonly record struct StagePose(UnitSheet Sheet, int Frame, bool Mirror, int Tone = 0);
    private readonly Dictionary<BattleActor, StagePose> staged = [];
    private readonly HashSet<BattleActor> awaitingStrike = [];
    private readonly Dictionary<BattleActor, (string Text, Color Color)> captions = [];
    private BattleEffects effects = null!;
    private string soundDirectory = "";
    private bool presenting, dimField;
    private string banner = "";
    private Texture2D? itemPicture;
    private Vector2 itemOrigin;
    private float itemAlpha;

    private void BindPresentation(string directory, byte[] palette)
    {
        effects = new BattleEffects(directory,palette);
        soundDirectory = directory;
        ClearPresentation();
    }

    private void ClearPresentation()
    {
        staged.Clear();
        awaitingStrike.Clear();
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

    private void PlaySound(int number)
    {
        if (footstepPlayer == null) return;
        if (!footsteps.TryGetValue(number,out var sound))
        {
            string name = number >= 100 ? $"Se_m_{number-100:D2}.wav" : $"Se{number:D2}.wav";
            string path = Path.Combine(soundDirectory,name);
            if (!File.Exists(path)) return;
            sound = AudioStreamWav.LoadFromFile(path);
            if (sound == null) return;
            footsteps.Add(number,sound);
        }
        footstepPlayer.Stop();
        footstepPlayer.Stream = sound;
        footstepPlayer.Play();
    }

    private void DrawStagePose(BattleActor actor, StagePose pose)
    {
        int width = MovementSprites.Width(pose.Sheet);
        byte terrain = session!.Map.TerrainAt(actor.Position.X,actor.Position.Y);
        var sheet = ActorSheet(actor,pose.Sheet,terrain,pose.Mirror,tone:pose.Tone);
        if (sheet == null) return;
        var origin = Pixel(actor.Position) + Vector2.One * ((Tile-width)/2);
        if (pose.Mirror) origin.X += width;
        DrawSetTransform(origin,0,new Vector2(pose.Mirror ? -1 : 1,1));
        DrawTextureRectRegion(sheet,new Rect2(0,0,width,width),new Rect2(0,pose.Frame*width,width,width));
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
        if (itemPicture != null)
            DrawTexture(itemPicture,itemOrigin,new Color(1,1,1,itemAlpha));
        foreach (var (actor,caption) in captions)
        {
            var point = Pixel(actor.Position) + new Vector2(Tile/2,6);
            DrawCaption(caption.Text,point,16,caption.Color);
        }
        if (banner.Length > 0)
        {
            var viewport = scroll == null ? new Rect2(Vector2.Zero,Size) :
                new Rect2(scroll.ScrollHorizontal,scroll.ScrollVertical,(float)scroll.GetHScrollBar().Page,
                    (float)scroll.GetVScrollBar().Page);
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
                awaitingStrike.Add(session.Actor(hit.Attacker));
                awaitingStrike.Add(session.Actor(hit.Defender));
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
                awaitingStrike.Clear();
                for (int i=end; i<hits.Count; i++)
                {
                    awaitingStrike.Add(session.Actor(hits[i].Attacker));
                    awaitingStrike.Add(session.Actor(hits[i].Defender));
                }
                start=end;
            }
        }
        finally { ClearPresentation(); }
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
        Stand(defender,guard);
        for (int step=0; step<23; step++)
        {
            int action = step<22 ? effects.Engine.ByteAt(table+step) : 9;
            switch (action)
            {
                case 0: case 8:
                    Stand(attacker,facing);
                    Stand(defender,guard);
                    if (action == 8)
                    {
                        captions.Clear();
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
                            if (hit.Damage > 0) captions[target] = ($"−{hit.Damage}",hit.Critical ? Colors.Gold : Colors.White);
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

    internal async Task ShowCast(BattleActor caster, StrategyCast cast, Action focusTarget)
    {
        presenting = true;
        try
        {
            foreach (var impact in cast.Impacts) Stand(impact.Unit,impact.Unit.Facing);
            staged[caster] = new(UnitSheet.Special,4,false);
            captions[caster] = (cast.Spell.Name,Colors.White);
            await Hold(0.5);
            captions.Clear();
            Stand(caster,caster.Facing);
            focusTarget();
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
        }
        finally { ClearPresentation(); }
    }

    internal async Task ShowItem(BattleActor user, BattleActor target, int id, int type, string outcome, Action focusTarget)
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
            captions[target] = (outcome,Colors.LightGreen);
            await Hold(0.5);
        }
        finally { ClearPresentation(); }
    }

    private async Task PlayEffect(int id, IEnumerable<BattleActor> targets, Action? impact)
    {
        var centres = targets.Select(unit => Pixel(unit.Position)+TileSize/2)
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
