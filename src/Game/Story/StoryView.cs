using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private sealed class Figure(int sprite,int x,int y,int facing,int pose)
    {
        public int Sprite = sprite, X = x, Y = y, Facing = facing & 3, Pose = pose, WalkFrame;
    }

    private static readonly Vector2 StoryFigureSize = new(48,64);
    private StoryGraphics? storyGraphics;
    private StoryGrid? storyGrid;
    private Texture2D? storyBackground;
    private readonly Dictionary<int,Figure> figures = [];
    private KeyValuePair<int,Figure>[]? storyPaintOrder;
    private readonly Dictionary<(int Sprite,bool Back),Texture2D> figureSheets = [];
    private readonly Dictionary<int,Texture2D> classicFaces = [];
    private int fadingPortrait = -1;
    private float portraitAlpha = 1;
    private readonly Dictionary<int,(Texture2D Texture,Vector2 Position)> portraits = [];
    private string place = "", title = "", caption = "";
    private (string Name,Vector2 Origin)? townHoverLabel;
    private float fade;
    private int townAlignment, captionClicks;
    private RouteMeterFlash meterFlash;
    private bool readingCaption, dimNextCaption;
    private ulong? captionWaitStarted;
    internal int NarrationCursorFrame => ScriptTextTiming.WaitCursorFrame(captionWaitStarted);
    private float captionShade;
    private Texture2D[] meterTiles = [];
    private HBoxContainer? townCommands;
    private byte[] figurePalette = [];
    private static readonly Vector2I[] StorySteps = [Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left];

    private int backgroundKind = -1, backgroundImage, storyMusic = 255;
    internal Action<int>? TownClicked { get; set; }
    internal Action<int>? TownOfficerClicked { get; set; }
    internal event Action<StoryHeaderContent?>? StoryHeaderChanged;

    internal void BeginStoryView(string path,TownView? view,Func<int,int> face,int alignment)
    {
        storyGraphics = new(path);
        figurePalette = storyGraphics.FigurePalette();
        meterTiles = new[]{0,0x40,0xc0}.Select(at => AtlasTile(battleAtlas,figurePalette,at,8)).ToArray();
        townAlignment = alignment;
        townCommands = GetNode<HBoxContainer>("%TownCommandRow");
        fade = 1;
        presenting = true;
        if (view != null)
        {
            if (view.BackgroundKind >= 0) SetStoryBackground(view.BackgroundKind,view.Image);
            title = view.Title; place = view.Place; caption = view.Caption;
            dimNextCaption = backgroundKind == 1 && caption.Length == 0;
            captionShade = caption.Length == 0 ? 0 : 0.72f;
            fade = view.Dark ? 1 : 0;
            foreach (var f in view.Figures) figures[f.Person] = new(f.Sprite,f.X,f.Y,f.Facing,f.Pose);
            storyPaintOrder = null;
            if (backgroundKind == 1)
                foreach (var p in view.Portraits)
                    portraits[p.Person] = (ClassicFace(face(p.Person)),new(p.X,p.Y));
            storyMusic = view.Music;
            PlayMusic(storyMusic);
        }
        UpdateStoryHeader();
        QueueRedraw();
    }

    internal void EndStoryView()
    {
        backgroundKind = -1;
        backgroundImage = 0;
        storyMusic = 255;
        TownClicked = null;
        TownOfficerClicked = null;
        townHoverLabel = null;
        townCommands?.Hide();
        townCommands = null;
        meterFlash = RouteMeterFlash.None;
        dimNextCaption = false;
        captionShade = 0;
        storyGraphics = null;
        StoryHeaderChanged?.Invoke(null);
        storyBackground = null;
        storyGrid = null;
        title = place = caption = "";
        figures.Clear();
        storyPaintOrder = null;
        portraits.Clear();
        figureSheets.Clear();
        classicFaces.Clear();
        fadingPortrait = -1;
        ScriptSound(0,255);
        PlayMusic(255);
        ClearPresentation();
    }

    internal TownView CaptureTown() => new(backgroundKind,backgroundImage,title,place,caption,storyMusic,fade >= 1,
        figures.Select(p => new TownFigure(p.Key,p.Value.Sprite,p.Value.X,p.Value.Y,p.Value.Facing,p.Value.Pose)).ToArray(),
        portraits.Select(p => new TownPortrait(p.Key,(int)p.Value.Position.X,(int)p.Value.Position.Y)).ToArray());

    private void SetStoryBackground(int kind,int img)
    {
        int entry = img + (kind switch { 0 => 0, 1 => 114, 2 => 40, _ => throw new System.IO.InvalidDataException("据点背景类型无效。") });
        using var image = Image.CreateFromData(StoryGraphics.Width,StoryGraphics.Height,false,Image.Format.Rgb8,storyGraphics!.Background(entry));
        storyBackground = ImageTexture.CreateFromImage(image);
        storyGrid = kind == 2 ? storyGraphics.Grid(img) : null;
        // A new background replaces the small portraits drawn into the previous scene.
        portraits.Clear();
        backgroundKind = kind;
        backgroundImage = img;
    }

    private static Vector2 FigurePosition(Figure f) => new(8*(f.X-f.Y)+312,4*(f.X+f.Y)-256);

    internal Rect2 MessageField() => GetGlobalTransform()*VisibleField;

    internal (Vector2 Position,int? Facing)? SpeakerPosition(int person)
    {
        if (storyGraphics != null)
        {
            if (figures.TryGetValue(person,out var f) && f.Pose != 18)
                return (GetGlobalTransform()*FigurePosition(f),f.Facing);
            return null;
        }
        return session?.ScriptActor(person) is { Presence:UnitPresence.OnMap } actor
            ? (GetGlobalTransform()*(Pixel(actor.Position)+TileSize/2),null) : null;
    }

    private bool HandleTownClick(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed:true } click) return storyGraphics != null;
        if (click.ButtonIndex is MouseButton.Left or MouseButton.Right && AdvanceNarration()) return true;
        if (storyGraphics == null) return false;
        var action = click.ButtonIndex switch
        {
            MouseButton.Left => TownClicked,
            MouseButton.Right => TownOfficerClicked,
            _ => null
        };
        if (action != null && TownFigureAt(click.Position) is {} figure)
        {
            SetTownHoverLabel();
            action(figure.Person);
        }
        return true;
    }

    internal (int Person,Vector2 Position)? TownFigureAt(Vector2 boardPosition)
    {
        if (backgroundKind != 2) return null;
        var pos = boardPosition.Floor();
        if (!new Rect2(Vector2.Zero,GameLayout.StorySize).HasPoint(pos)) return null;

        // 0x429D71 walks the paint list backwards and includes both far edges.
        var paintOrder = OrderedStoryFigures();
        for (int i=paintOrder.Length-1;i>=0;i--)
        {
            var (id,f) = paintOrder[i];
            if (f.Pose == 18 || (id & 0x3000) == 0x3000) continue;
            var position = FigurePosition(f);
            var delta = pos-position;
            if (delta.X >= 0 && delta.X <= StoryFigureSize.X && delta.Y >= 0 && delta.Y <= StoryFigureSize.Y)
                return (id,position);
        }
        return null;
    }

    internal void SetTownHoverLabel(string name = "",Vector2 origin = default)
    {
        (string Name,Vector2 Origin)? label = name.Length == 0 ? null : (name,origin);
        if (townHoverLabel == label) return;
        townHoverLabel = label;
        QueueRedraw();
    }

    internal void ShowTownCommands(bool visible,bool canSortie,IReadOnlySet<int> flags)
    {
        int townActionX = 590;
        foreach (var (name,flag) in new[]{ ("卖出",0xf3),("买进",0xf2),("装备",0xf1) })
        {
            var button = townCommands!.GetNode<Button>(name);
            button.Visible = !flags.Contains(flag);
            if (button.Visible) townActionX -= 50;
        }
        townCommands!.ResetSize();
        townCommands.GetNode<Button>("%TownSortie").Disabled = !canSortie;
        townCommands.Visible = visible;
        townCommands.Position = new(townActionX,350);
    }

    internal bool AdvanceNarration()
    {
        if (scriptScreenVisible) { screenClicks++; return true; }
        if (!readingCaption) return false;
        captionClicks++;
        return true;
    }

    internal async Task ShowNarration(EexInstruction op,Func<bool> fast,int speed,bool manual)
    {
        if (dimNextCaption)
        {
            dimNextCaption = false;
            for (int step = 1; step <= 5; step++)
            {
                captionShade = 0.72f*step/5;
                if (!fast()) await Hold(0.1);
            }
        }
        bool Flag(int index) => op.Args[index] is not (0 or 0xffff);
        if (!Flag(1) || Flag(2) && caption.Count(c => c == '\n') >= 2) caption = "";
        else if (Flag(2)) caption += "\n";
        readingCaption = true;
        try
        {
            string[] parts = op.Text.Replace("\r","").Split('\n');
            for (int line=0;line<parts.Length;line++)
            {
                if (line > 0) caption += "\n";
                int clicks = captionClicks;
                string text = parts[line];
                char following = line+1 < parts.Length ? '\n' : '\0';
                for (int i=0;i<text.Length;i++)
                {
                    if (!fast() && clicks == captionClicks) await Hold(ScriptTextTiming.TickSeconds);
                    char ch = text[i];
                    caption += ch;
                    char next = i+1 < text.Length ? text[i+1] : following;
                    int pause = ScriptTextTiming.PauseTicksAfter(ch,next);
                    if (pause != 0 && !fast() && clicks == captionClicks)
                        await Hold(pause*ScriptTextTiming.TickSeconds);
                }
            }
            QueueRedraw();
            if (!Flag(3) || fast()) return;
            int initial = captionClicks;
            if (manual)
            {
                captionWaitStarted = Time.GetTicksMsec();
                while (!fast() && initial == captionClicks)
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            else
            {
                int ticks = speed switch { 0 => 5, 1 => 10, _ => 20 };
                while (!fast() && initial == captionClicks && ticks-- > 0) await Hold(0.1);
            }
        }
        finally
        {
            captionWaitStarted = null;
            readingCaption = false;
        }
    }

    internal async Task ShowAlignment(int value,int mode)
    {
        bool animate = mode is 1 or 2;
        if (animate)
        {
            int start = townAlignment, step = (value-start)/5;
            RouteMeterFlash end = mode == 1 ? RouteMeterFlash.Left : RouteMeterFlash.Right;
            // 0x40D2A9 / 0x40D3AE start with the old value and apply the remainder on the final frame.
            for (int i=0;i<5;i++)
            {
                townAlignment = start+i*step;
                meterFlash = i%2 == 0 ? end : RouteMeterFlash.None;
                UpdateStoryHeader();
                await Hold(0.15);
            }
        }
        townAlignment = value;
        meterFlash = RouteMeterFlash.None;
        UpdateStoryHeader();
        if (animate) await Hold(0.05);
    }

    private void UpdateStoryHeader() =>
        StoryHeaderChanged?.Invoke(new StoryHeaderContent(title,place,townAlignment,meterFlash,meterTiles));

    private Texture2D FigureSheet(Figure f,bool back)
    {
        if (figureSheets.TryGetValue((f.Sprite,back),out var sheet)) return sheet;
        var raw = storyGraphics!.Figure(f.Sprite,back);
        var rgba = new byte[48*64*20*4];
        for (int i=0; i<rgba.Length/4; i++) WriteColor(rgba,i,figurePalette,raw[i]);
        return figureSheets[(f.Sprite,back)] = MakeTexture(48,64*20,rgba);
    }

    private KeyValuePair<int,Figure>[] OrderedStoryFigures()
    {
        if (storyPaintOrder != null) return storyPaintOrder;
        var order = figures.ToArray();
        // 0x427C37's exchanges also determine the order of stacked actors sharing a cell.
        static (int Diagonal,int Y) Order(Figure f) => (f.X+f.Y,f.Y);
        for (int i=0;i<order.Length;i++)
        for (int j=i+1;j<order.Length;j++)
        {
            if (Order(order[j].Value).CompareTo(Order(order[i].Value)) < 0)
                (order[i],order[j]) = (order[j],order[i]);
        }
        return storyPaintOrder = order;
    }

    private void DrawStory()
    {
        var view = VisibleField;
        DrawRect(view,Colors.Black);
        if (storyBackground != null) DrawTexture(storyBackground,Vector2.Zero);
        foreach (var (_,f) in OrderedStoryFigures())
        {
            if (f.Pose == 18) continue;
            int frame = f.Pose is >= 1 and <= 17 ? f.Pose+2 : f.WalkFrame;
            bool back = f.Facing is 0 or 3, mirror = f.Facing is 1 or 3;
            var position = FigurePosition(f);
            // 0x42A2C4 subtracts 0xFFFF from a negative 16-bit X for drawing.
            // The pointer still uses the saved, unadjusted origin.
            if (position.X < 0) position.X++;
            var rect = new Rect2(position,StoryFigureSize);
            var clipped = rect.Intersection(new Rect2(Vector2.Zero,GameLayout.StorySize));
            if (!clipped.HasArea()) continue;
            var source = clipped.Position-position;
            if (mirror) source.X = StoryFigureSize.X-source.X-clipped.Size.X;
            var start = clipped.Position + new Vector2(mirror ? clipped.Size.X : 0,0);
            DrawSetTransform(start,0,new Vector2(mirror ? -1 : 1,1));
            DrawTextureRectRegion(FigureSheet(f,back),new Rect2(Vector2.Zero,clipped.Size),
                new Rect2(source+new Vector2(0,frame*StoryFigureSize.Y),clipped.Size));
        }
        DrawSetTransform(Vector2.Zero);
        foreach (var (id,p) in portraits)
            DrawTexture(p.Texture,p.Position,new Color(1,1,1,id == fadingPortrait ? portraitAlpha : 1));
        if (captionShade > 0) DrawRect(new Rect2(0,320,640,80),new Color(0,0,0,captionShade));
        if (caption.Length != 0 && !SkipPresentation)
        {
            int y = 328;
            foreach (string line in caption.Split('\n'))
            {
                if (y >= 400) break;
                Chrome.DrawSceneText(this,BattleChromeArt.FitText(line,576),new Vector2(64,y),BattleChromeArt.SceneWhite);
                y += 24;
            }
        }
        if (fade > 0) DrawRect(new Rect2(Vector2.Zero,GameLayout.StorySize),new Color(0,0,0,fade));
        if (townHoverLabel is {} label && fade == 0) DrawTownHoverLabel(view,label.Name,label.Origin);
    }

    private void DrawTownHoverLabel(Rect2 field,string name,Vector2 origin)
    {
        var padding = new Vector2(8,2);
        var size = new Vector2(BattleChromeArt.TextWidth(name),16)+2*padding;
        if (size.X > field.Size.X || size.Y > field.Size.Y) return;

        // 0x460936 positions the label by the actor, flipping it to the left near the right edge.
        float x = origin.X+32;
        if (x+size.X >= field.End.X) x = origin.X-size.X-8;
        var position = new Vector2(x,origin.Y-8).Clamp(field.Position,field.End-size).Floor();
        var box = new Rect2(position,size);
        DrawRect(box,Chrome.PaletteColor(0x3a));
        DrawRect(box.Grow(-1),Chrome.PaletteColor(0x12));
        Chrome.DrawSceneText(this,name,position+padding,Chrome.PaletteColor(0x1f));
    }

    internal async Task WalkFigures(IReadOnlyList<EexInstruction> moves,Func<bool> fast)
    {
        var paths = new List<(Figure Figure,int EndFacing,List<int> Steps)>();
        foreach (var op in moves)
        {
            int[] a = op.Args;
            if (!figures.TryGetValue(a[1],out var f)) continue;
            var path = storyGrid?.Route(f.X,f.Y,a[3],a[4]);
            if (path == null || paths.Count == 32 || paths.Any(p => p.Figure == f)) continue;
            f.Pose = 0;
            paths.Add((f,a[5],path));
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
            storyPaintOrder = null;
            if (fast()) continue;
            // 0x429908 uses 50 ms ticks and adds no timed wait at speed 0.
            int speed = MoveSpeed;
            if (speed > 0) await Hold(speed*0.05);
            else
            {
                QueueRedraw();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
        }
        foreach (var (f,end,path) in paths)
            if (path.Count == 0) f.Facing = end < 4 ? end : 0;
        QueueRedraw();
    }

    private Texture2D ClassicFace(int face)
    {
        if (classicFaces.TryGetValue(face,out var cached)) return cached;
        using var image = Image.CreateFromData(64,80,false,Image.Format.Rgb8,storyGraphics!.Portrait(face));
        return classicFaces[face] = ImageTexture.CreateFromImage(image);
    }

    private async Task FadePortrait(int id,int ticks,bool appear,Func<bool> fast)
    {
        fadingPortrait = id;
        try
        {
            for (int i = 0; i < ticks && !fast(); i++)
            {
                portraitAlpha = appear ? (i+1f)/ticks : 1-(i+1f)/ticks;
                await Hold(0.05);
            }
        }
        finally { fadingPortrait = -1; }
    }

    internal async Task StoryCommand(EexInstruction op,Func<bool> fast,Func<int,int> face,Func<int,int> graphic)
    {
        int[] a = op.Args;
        switch (op.Code)
        {
            case 0x27:
                SetStoryBackground(a[0],a[1+a[0]]);
                captionShade = 0;
                if (a[0] == 1) dimNextCaption = true;
                place = caption = "";
                UpdateStoryHeader();
                break;
            case 0x30:
                if (figures.ContainsKey(a[0]) || figures.Count >= 128) break;
                var figure = new Figure(graphic(a[0]),(ushort)a[1],(ushort)a[2],a[3],(uint)a[4] <= 18 ? a[4] : 0);
                FigureSheet(figure,false);
                FigureSheet(figure,true);
                figures[a[0]] = figure;
                storyPaintOrder = null;
                break;
            case 0x33: case 0x34:
                if (!figures.TryGetValue(a[0],out var f)) break;
                if (a[1] != 0xffff) f.Pose = a[1];
                if (op.Code == 0x33 && a[2] != 0xffff) f.Facing = a[2]&3;
                break;
            case 0x31:
                if (figures.Remove(a[1] & 0xfff)) storyPaintOrder = null;
                break;
            case 0x2f:
                figures.Clear();
                storyPaintOrder = null;
                break;
            case 0x29:
                if ((uint)a[0] >= 1024) break;
                portraits[a[0]] = (ClassicFace(face(a[0])),new(a[1],a[2]));
                if (fade < 1) await FadePortrait(a[0],15,true,fast);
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
            case 0x2b:
                if (portraits.ContainsKey(a[0])) await FadePortrait(a[0],16,false,fast);
                portraits.Remove(a[0]);
                break;
            case 0x17:
                place = op.Text.Split("\n&",2)[0];
                UpdateStoryHeader();
                break;
            case 0x18:
                title = op.Text;
                UpdateStoryHeader();
                break;
            case 0x24: storyMusic = a[0]; PlayMusic(storyMusic); break;
            case 0x23: ScriptSound(a[0],a[1]); break;
            case 0x09:
                if (!fast() && a[0] > 0) await Hold(a[0]*0.1);
                break;
            case 0x1e: break; // Contiguous movement commands were joined before reaching this barrier.
            case 0x1c when fade == 0:
                // Redraw the lit scene and hold for the original three 50 ms ticks.
                if (!fast()) await Hold(0.15);
                break;
            case 0x1d when fade == 1:
                // Consecutive fades to black can span a duel and the following scene.
                break;
            case 0x1c: case 0x1d:
                float startFade = fade;
                float endFade = op.Code == 0x1d ? 1 : 0;
                for (int i = 1; i <= 6; i++)
                {
                    fade = Mathf.Lerp(startFade,endFade,i/6f);
                    if (!fast()) await Hold(0.05);
                }
                break;
            default: throw BattleScript.Unsupported(op);
        }
        QueueRedraw();
    }
}
