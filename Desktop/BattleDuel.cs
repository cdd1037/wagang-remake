using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private sealed class DuelFighter(BattleActor actor, Texture2D? portrait, int side)
    {
        public readonly BattleActor Actor = actor;
        public readonly Texture2D? Portrait = portrait;
        public int X = side == 0 ? 168 : 360;
        public int Direction = side == 0 ? 1 : -1;
        public UnitSheet Sheet = UnitSheet.Move;
        public int Frame = 8, Bright, Offset;
        public bool Visible, Grey, FaceForward = true;
        public string Speech = "";
        public readonly List<(int X,int Frame)> Trail = [];
        public void Pose(UnitSheet sheet,int frame,bool directional = true)
        {
            Sheet = sheet;
            Frame = frame;
            FaceForward = directional;
        }
    }

    private DuelFighter[] duelists = [];
    private Texture2D? duelBackdrop;
    private int previousTrack, frontFighter, duelClicks;
    private string duelBanner = "";

    internal async Task OpenDuel(BattleActor left,BattleActor right,Texture2D? leftFace,Texture2D? rightFace,int backdrop)
    {
        duelBackdrop = effects.DuelBackdrop(backdrop);
        duelists = [new(left,leftFace,0),new(right,rightFace,1)];
        previousTrack = currentTrack;
        PlayMusic(8);
        presenting = true;
        frontFighter = 1;
        duelBanner = "单挑";
        await Hold(1.25);
        duelBanner = "";
    }

    internal void CloseDuel()
    {
        if (duelists.Length == 0) return;
        duelists = [];
        duelBackdrop = null;
        duelBanner = "";
        presenting = false;
        PlayMusic(previousTrack);
        QueueRedraw();
    }

    internal bool AdvanceDuel(InputEvent input)
    {
        if (duelists.Length == 0 || !(input.IsActionPressed("ui_accept") ||
            input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right })) return false;
        duelClicks++;
        return true;
    }

    internal async Task PlayDuel(SceneStep step,Func<bool> skipping)
    {
        if (step.Kind == SceneOp.DuelStart)
        {
            foreach (var u in duelists) u.Speech = "";
            duelBanner = "胜 负";
            await Hold(1);
            duelBanner = "";
            return;
        }
        int side = step.X;
        var fighter = duelists[side];
        switch (step.Kind)
        {
            case SceneOp.DuelEnter:
                fighter.Visible = true;
                for (int i = 15; i >= 0 && !skipping(); i--)
                {
                    fighter.Bright = i;
                    await Hold(0.05);
                }
                fighter.Bright = 0;
                if (skipping()) return;
                await DuelAction(side,step.Value);
                goto case SceneOp.DuelSpeech;
            case SceneOp.DuelSpeech:
                string line = step.Text.Split("\n&",2)[0].Trim().Replace("\r","");
                int clicks = duelClicks;
                for (int i = 1; i <= line.Length && clicks == duelClicks && !skipping(); i++)
                {
                    fighter.Speech = line[..i];
                    await Hold(0.05);
                }
                fighter.Speech = line;
                if ((step.Value != 0 || step.Kind == SceneOp.DuelEnter) && !skipping()) await Hold(0.6);
                break;
            case SceneOp.DuelAction:
                await DuelAction(side,step.Value);
                break;
            case SceneOp.DuelDash:
                await DuelDash(side,step.Value);
                break;
            case SceneOp.DuelWin:
                await Hold(1);
                duelists[1-side].Grey = true;
                foreach (var unit in duelists) unit.Speech = "";
                break;
        }
        QueueRedraw();
    }

    private async Task DuelAction(int side,int action)
    {
        var f = duelists[side];
        frontFighter = side;
        switch (action)
        {
            case 0: f.Pose(UnitSheet.Move,8); break;
            case 1: f.Direction = -f.Direction; f.Pose(UnitSheet.Move,8); break;
            case 2:
                for (int i = 0; i < 4; i++)
                {
                    f.X += 24*f.Direction;
                    f.Pose(UnitSheet.Move,4+i/2);
                    PlayFootstep(f.Actor.Data.Family,0);
                    await Hold(0.05);
                }
                return;
            case 6: f.Pose(UnitSheet.Special,2); break;
            case 8: f.Pose(UnitSheet.Attack,8); break;
            case 9:
                PlaySound(7);
                for (int i = 8; i < 12; i++) { f.Pose(UnitSheet.Attack,i); await Hold(0.05); }
                return;
            case 11: f.Pose(UnitSheet.Move,9,false); break;
            default: throw new System.IO.InvalidDataException($"未支持的单挑动作 {action}。");
        }
        PlaySound(action == 1 ? 6 : 8);
        QueueRedraw();
    }

    private async Task DuelDash(int side,int guarded)
    {
        frontFighter = side;
        var f = duelists[side];
        var target = duelists[1-side];
        int stride = 32*f.Direction;
        for (int tick = 0; tick < 8; tick++)
        {
            if (tick < 3)
            {
                f.Trail.Add((f.X,8+tick));
                f.Trail.Add((f.X+stride,8+tick));
                f.X += 2*stride;
            }
            if (tick == 2)
            {
                target.Pose(UnitSheet.Special,guarded == 0 ? 3 : 2,guarded != 0);
                target.Bright = guarded == 0 ? 12 : 0;
                target.Offset = stride;
                PlaySound(guarded == 0 ? 36 : 31);
            }
            if (tick == 3) f.Trail.RemoveRange(0,4);
            if (tick == 4) { f.Trail.Clear(); target.Bright = target.Offset = 0; }
            f.Pose(UnitSheet.Attack,8+Math.Min(3,tick));
            await Hold(0.05);
        }
    }

    private void DrawDuel()
    {
        var view = VisibleField;
        DrawRect(view,new Color(0,0,0,0.55f));
        float scale = Math.Min(1,Math.Min(view.Size.X/624,view.Size.Y/384));
        if (scale <= 0) return;
        var origin = (view.GetCenter()-new Vector2(312,192)*scale).Round();
        void Canvas() => DrawSetTransform(origin,0,Vector2.One*scale);
        Canvas();
        DrawTexture(duelBackdrop!,Vector2.Zero);
        DrawRect(new Rect2(0,0,624,384),Colors.Silver,false,2);
        for (int pass = 0; pass < 2; pass++)
        {
            var f = duelists[pass == 0 ? 1-frontFighter : frontFighter];
            if (!f.Visible) continue;
            void Sprite(UnitSheet kind,int frame,int x, float alpha)
            {
                int width = MovementSprites.Width(kind);
                bool mirror = f.FaceForward && f.Direction > 0;
                var sheet = ActorSheet(f.Actor,kind,mirror:mirror,acted:f.Grey,tone:f.Bright);
                if (sheet == null) return;
                int offset = width-Tile;
                var position = new Vector2(x-offset+(mirror ? 2*width : 0),144-offset);
                DrawSetTransform(origin+position*scale,0,new Vector2(mirror ? -2 : 2,2)*scale);
                DrawTextureRectRegion(sheet,new Rect2(0,0,width,width),new Rect2(0,frame*width,width,width),new Color(1,1,1,alpha));
            }
            foreach (var ghost in f.Trail) Sprite(UnitSheet.Attack,ghost.Frame,ghost.X,0.65f);
            Sprite(f.Sheet,f.Frame,f.X+f.Offset,1);
        }
        Canvas();
        for (int side = 0; side < 2; side++)
        {
            var f = duelists[side];
            var face = side == 0 ? new Vector2(16,24) : new Vector2(526,280);
            if (f.Portrait != null) DrawTextureRect(f.Portrait,new Rect2(face,Vector2.One*80),false);
            DrawCaption(f.Actor.Data.Name,face+new Vector2(40,96),16,Colors.White);
            if (f.Speech.Length == 0) continue;
            var bubble = side == 0 ? new Vector2(120,32) : new Vector2(184,288);
            DrawRect(new Rect2(bubble,new Vector2(320,64)),Colors.White);
            DrawMultilineString(ThemeDB.FallbackFont,bubble+new Vector2(12,21),f.Speech,
                HorizontalAlignment.Left,296,16,3,Colors.Black);
        }
        if (duelBanner.Length != 0) DrawCaption(duelBanner,new Vector2(312,215),64,Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
}
