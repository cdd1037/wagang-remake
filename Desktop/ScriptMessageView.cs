using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Desktop;

// Draw in logical pixels over the scene. The same transform is used for pointer hit testing.
internal partial class ScriptMessageView : Control
{
    private const int FontSize = 16;
    private readonly List<string> lines = [];
    private readonly Color ink = new("ffffeb"), accent = new("ffe28b");
    private TaskCompletionSource<int>? pending;
    private string[] options = [];
    private Texture2D? face, leftMark, rightMark;
    private string speaker = "", skipCaption = "";
    private bool top, right, notice;
    private int lineStart, selected, pageChars;
    private double shown, hold, elapsed;
    private bool instant;
    internal Func<Rect2> Field { get; set; } = null!;
    internal Action? Skip { get; set; }
    private int Rows => speaker.Length == 0 ? 4 : 3;
    private bool Choosing => options.Length != 0;
    private Font Font => GetThemeDefaultFont();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.Nearest;
        Hide();
        SetProcess(false);
    }

    internal void SetMarks(Texture2D? left,Texture2D? rightMarkTexture)
        => (leftMark,rightMark) = (left,rightMarkTexture);

    internal Task<int> Talk(string name,string body,Texture2D? portrait,bool atTop,bool onRight,
        bool immediate,double pageHold,string skip,bool isNotice = false)
    {
        (speaker,face,top,right,instant,hold,skipCaption,notice) =
            (name,portrait,atTop,onRight,immediate,pageHold,skip,isNotice);
        options = [];
        lines.Clear();
        int width = face != null ? 288 : 424;
        foreach (string paragraph in body.Replace("\r","").TrimEnd('\n').Split('\n'))
        {
            string line = "";
            foreach (char ch in paragraph)
            {
                if (line.Length > 0 && Measure(line+ch) > width)
                {
                    lines.Add(line);
                    line = "";
                }
                line += ch;
            }
            lines.Add(line);
        }
        lineStart = 0;
        BeginPage();
        return Open();
    }

    internal Task<int> Choose(string text,Texture2D? portrait)
    {
        options = text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries).Take(3).ToArray();
        if (options.Length == 0) throw new System.IO.InvalidDataException("剧本选项为空。");
        selected = 0;
        face = portrait;
        skipCaption = "";
        return Open();
    }

    private Task<int> Open()
    {
        pending = new();
        Show();
        SetProcess(true);
        QueueRedraw();
        return pending.Task;
    }

    private void Finish(int value)
    {
        var answer = pending;
        pending = null;
        Hide();
        SetProcess(false);
        answer?.TrySetResult(value);
    }

    private float Measure(string s) => Font.GetStringSize(s,fontSize:FontSize).X;

    private void BeginPage()
    {
        pageChars = lines.Skip(lineStart).Take(Rows).Sum(s => s.Length);
        shown = instant ? pageChars : 0;
        elapsed = 0;
    }

    private void Advance()
    {
        if (shown < pageChars) shown = pageChars;
        else if (lineStart + Rows < lines.Count)
        {
            lineStart += Rows;
            BeginPage();
        }
        else { Finish(0); return; }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Choosing) return;
        if (shown < pageChars)
        {
            shown = Math.Min(pageChars,shown+delta*20);
            QueueRedraw();
        }
        else if (hold >= 0 && (elapsed += delta) >= hold) Advance();
    }

    private (Vector2 Origin,float Scale) Layout()
    {
        var field = Field();
        float scale = Mathf.Max(0.001f,Mathf.Min(field.Size.X/640,field.Size.Y/400));
        var origin = (field.GetCenter()-new Vector2(320,200)*scale).Round();
        return (origin,scale);
    }

    private Rect2 Box()
    {
        if (Choosing) return new(80,136,480,128);
        if (notice) return new(96,144,448,112);
        float x = face == null ? 88 : right ? 165 : 12;
        return new(x,top ? 0 : 264,464,128);
    }

    private Rect2 OptionRect(int index) => new(234,200-options.Length*10+20*index,288,18);
    private Rect2 SkipRect() => new(Box().End.X-96,Box().Position.Y < 136 ? Box().End.Y+3 : Box().Position.Y-26,96,23);
    private void Surface(Rect2 rect)
    {
        DrawRect(rect,new Color("201e19f5"));
        DrawRect(rect,new Color("a8946d"),false);
    }

    public override void _Draw()
    {
        if (pending == null) return;
        var (origin,scale) = Layout();
        DrawSetTransform(origin,0,Vector2.One*scale);
        var box = Box();
        Surface(box);
        bool mirrored = !Choosing && right;
        var facePos = box.Position + new Vector2(mirrored ? box.Size.X-124 : 4,4);
        if (face != null) DrawTextureRect(face,new Rect2(facePos,new Vector2(120,120)),false);
        if (Choosing)
        {
            for (int i=0;i<options.Length;i++)
            {
                var row = OptionRect(i);
                if (i == selected) DrawRect(row,new Color("685635"));
                DrawString(Font,row.Position+new Vector2(2,15),$"{i+1}.{options[i]}",width:286,fontSize:FontSize,
                    modulate:i == selected ? accent : ink);
            }
            return;
        }
        float x = box.Position.X+12;
        if (face != null)
        {
            var mark = facePos+new Vector2(mirrored ? -335 : 136,29);
            if (leftMark != null) DrawTexture(leftMark,mark);
            if (rightMark != null) DrawTexture(rightMark,mark+new Vector2(mirrored ? 313 : 312,0));
            x = mark.X+12;
        }
        float baseline = box.Position.Y+29;
        if (speaker.Length != 0)
        {
            DrawString(Font,new(x,baseline),speaker,fontSize:FontSize,modulate:accent);
            baseline += 24;
        }
        int remaining = (int)shown;
        for (int i=lineStart;i<Math.Min(lines.Count,lineStart+Rows);i++)
        {
            var line = lines[i];
            int count = Math.Min(remaining,line.Length);
            DrawString(Font,new(x,baseline),line[..count],fontSize:FontSize,modulate:ink);
            remaining -= count;
            baseline += 24;
        }
        if (skipCaption.Length != 0)
        {
            var skip = SkipRect();
            Surface(skip);
            DrawString(Font,skip.Position+new Vector2(0,17),skipCaption,HorizontalAlignment.Center,skip.Size.X,14,ink);
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (pending == null) return;
        AcceptEvent();
        var (origin,scale) = Layout();
        if (input is not InputEventMouse mouse) return;
        var pos = (mouse.Position-origin)/scale;
        bool left = input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left };
        if (Choosing)
        {
            for (int i=0;i<options.Length;i++)
                if (OptionRect(i).HasPoint(pos))
                {
                    selected = i;
                    QueueRedraw();
                    if (left) Finish(i+1);
                    return;
                }
        }
        else if (left && skipCaption.Length != 0 && SkipRect().HasPoint(pos))
        {
            Skip?.Invoke();
            Finish(0);
        }
        else if (left || input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Right }) Advance();
    }

    public override void _Input(InputEvent input)
    {
        if (pending == null || input is not (InputEventKey or InputEventJoypadButton)) return;
        GetViewport().SetInputAsHandled();
        if (Choosing)
        {
            if (input.IsActionPressed("ui_up")) selected = (selected+options.Length-1)%options.Length;
            if (input.IsActionPressed("ui_down")) selected = (selected+1)%options.Length;
            if (input.IsActionPressed("ui_accept")) Finish(selected+1);
            QueueRedraw();
        }
        else if (input.IsActionPressed("ui_cancel") && skipCaption.Length != 0)
        {
            Skip?.Invoke();
            Finish(0);
        }
        else if (input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel")) Advance();
    }
}
