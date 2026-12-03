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
    private Texture2D? face;
    private string speaker = "", skipCaption = "";
    private bool notice, story, left;
    private int person = -1;
    private int lineStart, selected, pageChars;
    private double shown, hold, elapsed;
    private bool instant;
    private Texture2D[] dialogueCursors = [];
    private int cursorFrame = -1;
    internal Func<Rect2> Field { get; set; } = null!;
    internal Action? Skip { get; set; }
    private int Rows => Named ? 3 : 4;
    private bool Choosing => options.Length != 0;
    private bool Named => person is >= 0 and < 1024 && !Choosing;
    private Font Font => GetThemeDefaultFont();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.Nearest;
        MouseForcePassScrollEvents = false;
        Hide();
        SetProcess(false);
    }

    internal Task<int> Talk(string body,bool immediate,double pageHold,string skip,bool isNotice = false,
        int person = -1,string name = "",Texture2D? portrait = null,bool story = false)
    {
        (this.person,speaker,face,this.story,instant,hold,skipCaption,notice) =
            (person,name,portrait,story,immediate,pageHold,skip,isNotice);
        options = [];
        if (Named) left = (story ? storySpeakers : battleSpeakers).Place(person);
        else if (!isNotice) storySpeakers.Place(-1);
        lines.Clear();
        foreach (string paragraph in body.Replace("\r","").TrimEnd('\n').Split('\n'))
        {
            string line = "";
            int cells = 0;
            foreach (char ch in paragraph)
            {
                if (line.Length > 0 && (Named ? cells+CellWidth(ch) > 288 : Measure(line+ch) > 424))
                {
                    lines.Add(line);
                    line = "";
                    cells = 0;
                }
                line += ch;
                cells += CellWidth(ch);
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
        UpdateDialogueCursor();
        SetProcess(true);
        QueueRedraw();
        return pending.Task;
    }

    private void Finish(int value)
    {
        var answer = pending;
        pending = null;
        SetDialogueCursor(-1);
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
        if (shown < pageChars)
        {
            int end = 0;
            foreach (var line in lines.Skip(lineStart).Take(Rows))
            {
                end += line.Length;
                if (Named && end > shown) break;
            }
            shown = end;
        }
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
        else
        {
            elapsed += delta;
            if (hold >= 0 && elapsed >= hold) Advance();
        }
        UpdateDialogueCursor();
    }

    private void UpdateDialogueCursor()
    {
        if (pending == null || !Named || dialogueCursors.Length == 0) SetDialogueCursor(-1);
        else if (shown < pageChars || hold >= 0) SetDialogueCursor(0);
        else SetDialogueCursor(1 + (int)(elapsed / 0.3) % 2);
    }

    private void SetDialogueCursor(int frame)
    {
        if (frame == cursorFrame) return;
        cursorFrame = frame;
        Input.SetCustomMouseCursor(frame < 0 ? null : dialogueCursors[frame],Input.CursorShape.Help);
    }

    public override int _GetCursorShape(Vector2 atPosition) =>
        (int)(cursorFrame >= 0 && Field().HasPoint(atPosition) ? CursorShape.Help : CursorShape.Arrow);

    public override void _ExitTree() => SetDialogueCursor(-1);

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
        return new(88,264,464,128);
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
        if (Named)
        {
            DrawPortraitDialogue();
            return;
        }
        var (origin,scale) = Layout();
        DrawSetTransform(origin,0,Vector2.One*scale);
        var box = Box();
        Surface(box);
        var facePos = box.Position + new Vector2(4,4);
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
        float baseline = box.Position.Y+29;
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
        else if (left && !Named && skipCaption.Length != 0 && SkipRect().HasPoint(pos))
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
