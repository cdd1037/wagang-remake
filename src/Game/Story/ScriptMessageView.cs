using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Game;

// Draw in logical pixels over the scene. The same transform is used for pointer hit testing.
internal partial class ScriptMessageView : Control
{
    private const int FontSize = 16;
    private readonly List<string> lines = [];
    private readonly Color ink = new("ffffeb");
    private readonly Control canvas = new()
    {
        MouseFilter = MouseFilterEnum.Ignore,
        TextureFilter = TextureFilterEnum.Nearest,
        OversamplingWithScale = OversamplingWithScaleEnum.Enabled
    };
    private Rect2 messageField;
    private TaskCompletionSource<int>? pending;
    private const double ChoiceRowDelay = 10*0.05; // 0x42DFEB waits ten 50 ms engine ticks after each row.
    private double choiceTime;
    private int choiceRows;
    private string[] options = [];
    private Texture2D? face;
    private string speaker = "", skipCaption = "";
    private bool notice, story, left;
    private int person = -1;
    private int lineStart, selected, pageChars;
    private double shown, hold, elapsed;
    private bool instant;
    internal int CursorFrame => pending != null && Named && shown >= pageChars && hold < 0
        ? 1 + (int)(elapsed / 0.3) % 2 : 0;
    internal Func<float> MapScale { get; set; } = null!;
    internal Func<Rect2> Field { get; set; } = null!;
    internal Func<bool> FastForwarding { private get; set; } = null!;
    internal Action? Skip { get; set; }
    private int Rows => Named ? 3 : 4;
    private bool Choosing => options.Length != 0;
    private bool Named => person is >= 0 and < 1024 && !Choosing;
    private Font Font => portraitArt.SceneFont;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseForcePassScrollEvents = false;
        AddChild(canvas);
        canvas.Draw += DrawMessage;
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
        if (FastForwarding()) return Task.FromResult(0);
        lines.Clear();
        foreach (string paragraph in body.Replace("\r","").TrimEnd('\n').Split('\n'))
        {
            string line = "";
            int cells = 0;
            foreach (char ch in paragraph)
            {
                int width = BattleChromeArt.CellWidth(ch);
                if (line.Length > 0 && (Named ? cells+width > 288 : Measure(line+ch) > 424))
                {
                    lines.Add(line);
                    line = "";
                    cells = 0;
                }
                line += ch;
                cells += width;
            }
            lines.Add(line);
        }
        lineStart = 0;
        BeginPage();
        return Open();
    }

    internal Task<int> Choose(string text,Texture2D? portrait)
    {
        options = text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries).Take(3).Select((line,i) => $"{i+1}.{line}").ToArray();
        if (options.Length == 0) throw new System.IO.InvalidDataException("剧本选项为空。");
        selected = -1;
        choiceRows = 1;
        choiceTime = 0;
        face = portrait;
        skipCaption = "";
        if (FastForwarding()) RevealChoices();
        return Open();
    }

    internal void SkipPresentation()
    {
        if (pending == null) return;
        if (Choosing) RevealChoices();
        else Finish(0);
    }

    private void RevealChoices()
    {
        choiceRows = options.Length;
        choiceTime = choiceRows * ChoiceRowDelay;
        canvas.QueueRedraw();
    }

    private Task<int> Open()
    {
        pending = new();
        Show();
        SetProcess(true);
        UpdateCanvas(Field());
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
        canvas.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var field = Field();
        if (field != messageField) UpdateCanvas(field);
        if (Choosing)
        {
            choiceTime += delta;
            int visible = Math.Min(options.Length,1+(int)(choiceTime/ChoiceRowDelay));
            if (visible != choiceRows) { choiceRows = visible; canvas.QueueRedraw(); }
            return;
        }
        if (shown < pageChars)
        {
            shown = Math.Min(pageChars,shown+delta*20);
            canvas.QueueRedraw();
        }
        else
        {
            elapsed += delta;
            if (hold >= 0 && elapsed >= hold) Advance();
        }
    }

    private void UpdateCanvas(Rect2 field)
    {
        messageField = field;
        canvas.Visible = field.HasArea();
        if (!canvas.Visible) return;

        var size = field.Size;
        float scale = Named && !story ? Math.Min(1,Math.Min(size.X/456,size.Y/120)) :
            Math.Min(1,Math.Min(size.X/640,size.Y/400));
        canvas.Position = Named ? field.Position : (field.GetCenter()-new Vector2(320,200)*scale).Round();
        canvas.Scale = Vector2.One*scale;
        canvas.QueueRedraw();
    }

    private Rect2 Box()
    {
        if (notice)
        {
            int bytes = lines.Skip(lineStart).Take(Rows).Max(s => Wagang.Original.OriginalText.Gbk.GetByteCount(s));
            int cells = (bytes+1)/2;
            int width = Math.Max(2,cells/3+(cells%3 == 2 ? 2 : 1))*48;
            int count = Math.Min(Rows,lines.Count-lineStart);
            return new(320-width/2,story ? 160 : 152,width,count == 1 ? 48 : 48*Mathf.CeilToInt((count*20+22)/48f));
        }
        return new(88,264,464,128);
    }

    private Rect2 OptionRect(int index) => new(216,181+20*index,288,18);
    private Rect2 SkipRect() => new(Box().End.X-96,Box().Position.Y < 136 ? Box().End.Y+3 : Box().Position.Y-26,96,23);
    private void Surface(Rect2 rect)
    {
        canvas.DrawRect(rect,new Color("201e19f5"));
        canvas.DrawRect(rect,new Color("a8946d"),false);
    }

    private void DrawMessage()
    {
        if (pending == null) return;
        if (Named)
        {
            DrawPortraitDialogue();
            return;
        }
        if (Choosing)
        {
            // 0x42DFEB: centred in the view, independently positioned portrait, tail and patterned borders.
            if (face != null) canvas.DrawTexture(face,new(59,132));
            canvas.DrawRect(new(216,178,288,64),BattleChromeArt.SceneWhite);
            canvas.DrawTexture(portraitArt.LeftDialogueTail,new(184,212));
            canvas.DrawTexture(portraitArt.ChoiceLeft,new(200,178));
            canvas.DrawTexture(portraitArt.ChoiceRight,new(504,178));
            for (int i=0;i<choiceRows;i++)
            {
                var row = OptionRect(i);
                if (i == selected) canvas.DrawRect(row,portraitArt.PaletteColor(0x3a));
                DrawCells(options[i],row.Position+Vector2.Down,
                    i == selected ? BattleChromeArt.SceneWhite : portraitArt.PaletteColor(0x1f));
            }
            return;
        }
        var box = Box();
        if (notice)
        {
            portraitArt.DrawTiledPanel(canvas,box);
            for (int i=lineStart;i<Math.Min(lines.Count,lineStart+Rows);i++)
            {
                int cells = (Wagang.Original.OriginalText.Gbk.GetByteCount(lines[i])+1)/2;
                float inset = (cells%3) switch { 0 => 24, 1 => 16, _ => 32 };
                DrawCells(lines[i],box.Position+new Vector2(inset,16+(i-lineStart)*20),portraitArt.PaletteColor(0xac));
            }
        }
        else Surface(box);
        float x = box.Position.X+12;
        float baseline = box.Position.Y+29;
        int remaining = (int)shown;
        for (int i=lineStart;!notice && i<Math.Min(lines.Count,lineStart+Rows);i++)
        {
            var line = lines[i];
            int count = Math.Min(remaining,line.Length);
            canvas.DrawString(Font,new(x,baseline),line[..count],fontSize:FontSize,modulate:ink);
            remaining -= count;
            baseline += 24;
        }
        if (skipCaption.Length != 0)
        {
            var skip = SkipRect();
            Surface(skip);
            canvas.DrawString(Font,skip.Position+new Vector2(0,17),skipCaption,HorizontalAlignment.Center,skip.Size.X,14,ink);
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (pending == null) return;
        AcceptEvent();
        if (input is not InputEventMouse mouse) return;
        var pos = canvas.GetTransform().AffineInverse()*mouse.Position;
        bool left = input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left };
        if (Choosing)
        {
            if (choiceTime < options.Length*ChoiceRowDelay) return;
            for (int i=0;i<options.Length;i++)
                if (OptionRect(i).HasPoint(pos))
                {
                    selected = i;
                    canvas.QueueRedraw();
                    if (left) Finish(i+1);
                    return;
                }
            selected = -1;
            canvas.QueueRedraw();
        }
        else if (left && !Named && skipCaption.Length != 0 && SkipRect().HasPoint(pos))
        {
            Skip?.Invoke();
            Finish(0);
        }
        else if (left || input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Right }) Advance();
    }

    internal bool HandleKeyboard(InputEvent input)
    {
        if (pending == null || input is not (InputEventKey or InputEventJoypadButton)) return false;
        GetViewport().SetInputAsHandled();
        if (Choosing)
        {
            if (choiceTime < options.Length*ChoiceRowDelay) return true;
            if (input.IsActionPressed("ui_up")) selected = (Math.Max(selected,0)+options.Length-1)%options.Length;
            if (input.IsActionPressed("ui_down")) selected = (selected+1)%options.Length;
            if (input.IsActionPressed("ui_accept")) Finish(Math.Max(0,selected)+1);
            canvas.QueueRedraw();
        }
        else if (input.IsActionPressed("ui_cancel") && (story || skipCaption.Length != 0))
        {
            Skip?.Invoke();
            Finish(0);
        }
        else if (input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel")) Advance();
        return true;
    }
}
