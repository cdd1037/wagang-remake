using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private sealed class Figure(int sprite,int x,int y,int facing,int pose)
    {
        public int Sprite = sprite, X = x, Y = y, Facing = facing & 3, Pose = pose, WalkFrame;
    }

    private StoryGraphics? storyGraphics;
    private StoryGrid? storyGrid;
    private Texture2D? storyBackground;
    private readonly Dictionary<int,Figure> figures = [];
    private readonly Dictionary<(int Sprite,bool Back),Texture2D> figureSheets = [];
    private readonly Dictionary<int,(Texture2D Texture,Vector2 Position)> portraits = [];
    private string place = "", title = "", caption = "";
    private float fade;
    private byte[] figurePalette = [];
    private static readonly Vector2I[] StorySteps = [Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left];

    internal void BeginStoryView(string path)
    {
        storyGraphics = new(path);
        figurePalette = storyGraphics.FigurePalette();
        fade = 1;
        presenting = true;
        QueueRedraw();
    }

    internal void EndStoryView()
    {
        storyGraphics = null;
        storyBackground = null;
        storyGrid = null;
        title = place = caption = "";
        figures.Clear();
        portraits.Clear();
        figureSheets.Clear();
        ScriptSound(0,255);
        PlayMusic(255);
        ClearPresentation();
    }

    private Texture2D FigureSheet(Figure f,bool back)
    {
        if (figureSheets.TryGetValue((f.Sprite,back),out var sheet)) return sheet;
        var raw = storyGraphics!.Figure(f.Sprite,back);
        var rgba = new byte[48*64*20*4];
        for (int i=0; i<rgba.Length/4; i++) WriteColor(rgba,i,figurePalette,raw[i]);
        return figureSheets[(f.Sprite,back)] = MakeTexture(48,64*20,rgba);
    }

    private void DrawStory()
    {
        var view = VisibleField;
        DrawRect(view,Colors.Black);
        float scale = Math.Min(view.Size.X/640,view.Size.Y/440);
        if (scale <= 0) return;
        var origin = (view.GetCenter()-new Vector2(320,200)*scale).Round();
        void Canvas() => DrawSetTransform(origin,0,Vector2.One*scale);
        Canvas();
        if (storyBackground != null) DrawTexture(storyBackground,Vector2.Zero);
        foreach (var f in figures.Values.OrderBy(f => f.X+f.Y).ThenBy(f => f.Y))
        {
            if (f.Pose == 18) continue;
            int frame = f.Pose is >= 1 and <= 17 ? f.Pose+2 : f.WalkFrame;
            bool back = f.Facing is 0 or 3, mirror = f.Facing is 1 or 3;
            var position = new Vector2(8*(f.X-f.Y)+312,4*(f.X+f.Y)-192-64);
            var rect = new Rect2(position,new Vector2(48,64));
            var clipped = rect.Intersection(new Rect2(0,0,640,400));
            if (!clipped.HasArea()) continue;
            var source = clipped.Position-position;
            if (mirror) source.X = 48-source.X-clipped.Size.X;
            var start = clipped.Position + new Vector2(mirror ? clipped.Size.X : 0,0);
            DrawSetTransform(origin+start*scale,0,new Vector2(mirror ? -scale : scale,scale));
            DrawTextureRectRegion(FigureSheet(f,back),new Rect2(Vector2.Zero,clipped.Size),
                new Rect2(source+new Vector2(0,frame*64),clipped.Size));
        }
        Canvas();
        foreach (var p in portraits.Values)
            DrawTextureRect(p.Texture,new Rect2(p.Position,new Vector2(80,80)),false);
        var font = ThemeDB.FallbackFont;
        DrawString(font,new Vector2(6,-4),title,fontSize:17);
        DrawString(font,new Vector2(6,419),place,fontSize:16);
        if (caption.Length != 0)
        {
            DrawRect(new Rect2(0,288,640,112),new Color(0,0,0,0.65f));
            DrawMultilineString(font,new Vector2(18,314),caption,HorizontalAlignment.Left,604,17,4);
        }
        if (fade > 0) DrawRect(new Rect2(0,-20,640,440),new Color(0,0,0,fade));
        DrawSetTransform(Vector2.Zero);
    }

    internal async Task WalkFigures(IReadOnlyList<EexInstruction> moves,Func<bool> fast)
    {
        var paths = new List<(Figure Figure,int EndFacing,List<int> Steps)>();
        foreach (var op in moves)
        {
            int[] a = op.Args;
            if (!figures.TryGetValue(a[1],out var f)) continue;
            var path = storyGrid?.Route(f.X,f.Y,a[3],a[4]);
            if (path != null) paths.Add((f,a[5],path));
        }
        int length = paths.Count == 0 ? 0 : paths.Max(p => p.Steps.Count);
        for (int step = 0; step < length; step++)
        {
            foreach (var (f,end,path) in paths)
            {
                if (step >= path.Count) continue;
                f.Facing = path[step];
                var delta = StorySteps[f.Facing];
                f.X += delta.X;
                f.Y += delta.Y;
                f.WalkFrame = (step%4) switch { 1 => 1, 3 => 2, _ => 0 };
                if (step+1 == path.Count) { f.WalkFrame = 0; f.Facing = end < 4 ? end : 0; }
            }
            if (!fast()) await Hold(0.055);
        }
        foreach (var (f,end,path) in paths)
            if (path.Count == 0) f.Facing = end < 4 ? end : 0;
        QueueRedraw();
    }

    internal async Task StoryCommand(EexInstruction op,Func<bool> fast,Func<int,Texture2D?> face,Func<int,int> graphic)
    {
        int[] a = op.Args;
        switch (op.Code)
        {
            case 0x27:
                int img = a[1+a[0]], entry = img + (a[0] switch { 0 => 0, 1 => 114, 2 => 40, _ => throw BattleScript.Unsupported(op) });
                using (var image = Image.CreateFromData(640,400,false,Image.Format.Rgb8,storyGraphics!.Background(entry)))
                    storyBackground = ImageTexture.CreateFromImage(image);
                storyGrid = a[0] == 2 ? storyGraphics.Grid(img) : null;
                if (a[0] == 1) portraits.Clear();
                place = caption = "";
                break;
            case 0x30:
                var figure = new Figure(graphic(a[0]),a[1],a[2],a[3],a[4]);
                FigureSheet(figure,false);
                FigureSheet(figure,true);
                figures[a[0]] = figure;
                break;
            case 0x33: case 0x34:
                if (!figures.TryGetValue(a[0],out var f)) break;
                if (a[1] != 0xffff) f.Pose = a[1];
                if (op.Code == 0x33 && a[2] != 0xffff) f.Facing = a[2]&3;
                break;
            case 0x31 when a[0] == 0: figures.Remove(a[1]); break;
            case 0x2f: figures.Clear(); break;
            case 0x29:
                if (face(a[0]) is {} portrait) portraits[a[0]] = (portrait,new(a[1],a[2]));
                break;
            case 0x2a:
                if (portraits.TryGetValue(a[0],out var p))
                {
                    var target = new Vector2(a[1],a[2]);
                    var distance = (target-p.Position).Abs();
                    int ticks = (int)Math.Ceiling(Math.Max(distance.X,distance.Y)/4);
                    for (int i = 1; i < ticks && !fast(); i++)
                    {
                        portraits[a[0]] = (p.Texture,p.Position.Lerp(target,(float)i/ticks));
                        await Hold(0.05);
                    }
                    portraits[a[0]] = (p.Texture,target);
                }
                break;
            case 0x2b: portraits.Remove(a[0]); break;
            case 0x17: place = op.Text; break;
            case 0x18: title = op.Text; break;
            case 0x2c:
                if (a[1] == 0 || (a[2] != 0 && caption.Count(c => c == '\n') >= 3)) caption = "";
                else if (a[2] != 0 && caption.Length != 0) caption += "\n";
                caption += op.Text;
                if (!fast()) await Hold(Math.Clamp(op.Text.Length*0.05,0.2,2)+(a[3] == 1 ? 1.2 : 0));
                break;
            case 0x24: PlayMusic(a[0]); break;
            case 0x23: ScriptSound(a[0],a[1]); break;
            case 0x09:
                if (!fast() && a[0] > 0) await Hold(a[0]*0.1);
                break;
            case 0x1e: break; // Contiguous movement commands were joined before reaching this barrier.
            case 0x1c: case 0x1d:
                for (int i = 1; i <= 6; i++)
                {
                    fade = op.Code == 0x1d ? i/6f : 1-i/6f;
                    if (!fast()) await Hold(0.05);
                }
                break;
            default: throw BattleScript.Unsupported(op);
        }
        QueueRedraw();
    }
}
