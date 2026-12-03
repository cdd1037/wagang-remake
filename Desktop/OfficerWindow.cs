using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

// Dialog 166 is modeless. A live window follows the hovered unit and remembers its selected page.
internal partial class OfficerWindow : Window
{
    private BattleSession battle = null!;
    private OfficerRecords records = null!;
    private BattleBoard board = null!;
    private BattleActor officer = null!;
    private VBoxContainer primary = null!, details = null!, content = null!;
    private Button previous = null!, next = null!;
    private readonly List<Button> tabs = new();
    private int page;
    private readonly Dictionary<(string Kind, int Id), Texture2D?> art = new();
    private readonly string[] statNames = ["攻击", "防御", "精神", "反应", "士气"];

    internal void Setup(BattleSession session, OfficerRecords data, BattleBoard mapBoard)
    {
        battle = session;
        records = data;
        board = mapBoard;
        Title = "武将情报";
        Transient = true;
        Exclusive = false;
        Size = new Vector2I(676, 500);
        CloseRequested += Hide;
        WindowInput += input => { if (input.IsActionPressed("ui_cancel")) { SetInputAsHandled(); Hide(); } };
        var ground = new ColorRect { Color = Color.Color8(240, 240, 240) };
        AddChild(ground);
        ground.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (records.DialogPattern() is { } pattern)
        {
            using var image = Image.CreateFromData(48, 48, false, Image.Format.L8, pattern);
            var paper = new TextureRect { Texture = ImageTexture.CreateFromImage(image),
                StretchMode = TextureRect.StretchModeEnum.Tile, TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            ground.AddChild(paper);
            paper.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        var outer = new VBoxContainer { Theme = PaperTheme() };
        ground.AddChild(outer);
        outer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        outer.OffsetLeft = outer.OffsetTop = 8;
        outer.OffsetRight = outer.OffsetBottom = -8;
        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 12);
        outer.AddChild(columns);
        primary = Column(columns, 150);
        var middle = Column(columns, 186);
        var navigation = new GridContainer { Columns = 2 };
        middle.AddChild(navigation);
        foreach (string name in new[] {"能力", "装备", "策略", "兵种"})
        {
            int index = tabs.Count;
            var tab = new Button { Text = name, ToggleMode = true, CustomMinimumSize = new Vector2(84, 25) };
            tab.Pressed += () => { page = index; FillPage(); };
            navigation.AddChild(tab);
            tabs.Add(tab);
        }
        var list = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        middle.AddChild(list);
        content = Column(list, 0);
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var side = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        columns.AddChild(side);
        details = Column(side, 0);
        details.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        outer.AddChild(buttons);
        previous = AddButton(buttons, "上一武将", () => Step(-1));
        next = AddButton(buttons, "下一武将", () => Step(1));
        AddButton(buttons, "确定", Hide);
    }

    private static Theme PaperTheme()
    {
        var theme = new Theme { DefaultFontSize = 14 };
        var text = Color.Color8(27, 27, 27);
        theme.SetColor("font_color", "Label", text);
        foreach (string state in new[] {"font_color","font_hover_color","font_pressed_color","font_focus_color"})
            theme.SetColor(state, "Button", text);
        theme.SetColor("font_disabled_color", "Button", Colors.DimGray);
        foreach (var (state, color) in new[] { ("normal", (byte)244), ("hover", (byte)232), ("pressed", (byte)209), ("disabled", (byte)235) })
        {
            var box = new StyleBoxFlat { BgColor = Color.Color8(color,color,color), BorderColor = Colors.DarkGray,
                ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 3, ContentMarginBottom = 3 };
            box.SetBorderWidthAll(1);
            theme.SetStylebox(state, "Button", box);
        }
        return theme;
    }

    private static VBoxContainer Column(Control parent, int width)
    {
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(width,0) };
        parent.AddChild(column);
        return column;
    }

    private static void Clear(Control parent)
    {
        foreach (Node child in parent.GetChildren()) { parent.RemoveChild(child); child.QueueFree(); }
    }

    private static Label Line(Control parent, string text, bool wrap = false)
    {
        var label = new Label { Text = text, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off };
        parent.AddChild(label);
        return label;
    }

    private static void Heading(Control parent, string text)
    {
        Line(parent, text);
        parent.AddChild(new HSeparator());
    }

    private static Button AddButton(Control parent, string text, Action action)
    {
        var button = new Button { Text = text };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private Texture2D? Texture(string group, int id, Func<Texture2D?> load)
    {
        if (!art.TryGetValue((group,id), out var texture)) art[(group,id)] = texture = load();
        return texture;
    }

    private static void Picture(Control parent, Texture2D? texture, int width, int height)
    {
        if (texture == null) return;
        parent.AddChild(new TextureRect { Texture = texture, CustomMinimumSize = new Vector2(width,height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
    }

    private static void Bar(Control parent, string name, int value, int maximum, Color color, bool withMax = true, string? caption = null)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        Line(row,name).CustomMinimumSize = new Vector2(35,0);
        var bar = new ProgressBar { MaxValue = Math.Max(1,maximum), Value = value, ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(64,18) };
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Colors.WhiteSmoke });
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = color });
        row.AddChild(bar);
        var number = Line(bar, caption ?? (withMax ? $"{value}/{maximum}" : value.ToString()));
        number.HorizontalAlignment = HorizontalAlignment.Right;
        number.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private BattleActor[] Roster() => battle.Actors.Where(a => a.Active && (a.Data.Side == 2) == (officer.Data.Side == 2))
        .OrderBy(a => a.Data.PersonId).ToArray();

    private void Step(int delta)
    {
        var list = Roster();
        int index = Array.IndexOf(list, officer) + delta;
        if ((uint)index < list.Length) Display(list[index]);
    }

    internal void Follow(BattleActor? actor)
    {
        if (Visible && actor != null && actor != officer) Display(actor);
    }

    internal void RefreshOfficer()
    {
        if (!Visible) return;
        if (!officer.Active) Hide();
        else Display(officer);
    }

    internal void Display(BattleActor actor)
    {
        officer = actor;
        int id = actor.Data.PersonId;
        var list = Roster();
        int index = Array.IndexOf(list,actor);
        previous.Disabled = index <= 0;
        next.Disabled = index < 0 || index + 1 >= list.Length;
        Clear(primary);
        Clear(details);
        int face = OfficerRecords.Portrait(id,actor.Portrait);
        Picture(primary, Texture("face",face,() => OriginalArt.Bitmap(records.Faces.Read(2,301+face))),120,120);
        string name = string.Concat(actor.Data.Name.Where(c => c is < '0' or > '9'));
        string side = actor.Data.Side switch { 0 => "我军", 1 => "友军", _ => "敌军" };
        Line(primary,$"{name}　〔{side}〕");
        Heading(primary,"部队属性");
        Line(primary,$"{records.ClassName(actor.Data.ClassId)}　Lv {actor.Level}");
        Bar(primary,"Exp",actor.Experience,100,Colors.Orchid,caption:actor.Experience == 255 ? "MAX" : null);
        Heading(primary,"状态");
        Bar(primary,"HP",actor.HP,actor.MaxHP,(actor.Status & 16) != 0 ? Colors.Orchid : Colors.LimeGreen);
        Bar(primary,"MP",actor.MP,actor.MaxMP,(actor.Status & 4) != 0 ? Colors.Orchid : Colors.Gold);
        var status = new List<string>();
        foreach (var (bit,title) in new[] {(8,"混乱"),(2,"麻痹"),(64,"迷失"),(32,"怯力"),(16,"中毒"),(4,"穷计")})
            if ((actor.Status & bit) != 0) status.Add(title);
        foreach (int i in new[] {0,2,1,3,4})
            if (actor.Buff(i) != 3) status.Add(statNames[i] + (actor.Buff(i) > 3 ? "增加" : "减少"));
        if (status.Count == 0) status.Add("正常");
        if (actor.Acted) status.Add("行动完毕");
        Line(primary,string.Join("　",status),true);
        if (id == 0) Line(primary,$"现金　{battle.Gold}");
        Heading(details,"基本能力");
        string[] names = ["武艺","统制","智谋","感知","胆魄"];
        for (int i = 0; i < 5; i += 2)
            Line(details,$"{names[i]}　{actor.RawStat(i)}" + (i == 4 ? "" : $"　　 {names[i+1]}　{actor.RawStat(i+1)}"));
        if (id < 210)
        {
            details.AddChild(new HSeparator());
            Line(details,records.Text(922 + id),true);
            var skill = records.Skill(id);
            Heading(details,skill.Name);
            if (skill.Text.Length > 0) Line(details,skill.Text,true);
        }
        FillPage();
        if (!Visible) PopupCentered();
    }

    private void FillPage()
    {
        Clear(content);
        for (int i = 0; i < tabs.Count; i++) tabs[i].SetPressedNoSignal(i == page);
        int cls = officer.Data.ClassId;
        switch (page)
        {
            case 0:
                for (int i = 0; i < 5; i++)
                    Bar(content,statNames[i],officer.Stat(i),800,officer.Buff(i) < 3 ? Colors.Salmon : Colors.DeepSkyBlue,false,
                        officer.Buff(i) == 3 ? null : $"{officer.Stat(i)}/{officer.BaseStat(i)}");
                int moveBonus = Math.Sign(officer.Buff(5)-3)*2;
                Line(content,$"机动　{officer.Data.Movement+moveBonus}" + (moveBonus == 0 ? "" : $" ({moveBonus:+0;-0})"));
                break;
            case 1:
                string[] slots = ["武器","护具","辅助"];
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    int id = officer.Equipment(slot);
                    Heading(content,slots[slot]);
                    if (id < 0 || id == 255) { Line(content,"无"); continue; }
                    int icon = records.ItemIcon(id);
                    var button = AddButton(content,records.ItemName(id),() => BattleDetail.Item(this,records,id));
                    button.Icon = Texture("item",icon,() => OriginalArt.Bitmap(records.ItemIcons.Read(2,101 + 2*icon),keyIndexZero:true));
                    if (slot < 2)
                    {
                        Line(content,$"Lv {officer.EquipmentLevel(slot)}");
                        int experience = officer.EquipmentExperience(slot);
                        Bar(content,"Exp",experience,officer.EquipmentNextLevel(slot),Colors.Orchid,caption:experience == 255 ? "MAX":null);
                    }
                }
                break;
            case 2:
                foreach (var spell in battle.LearnedStrategies(officer))
                {
                    var button = AddButton(content,$"{spell.Name}　{spell.Mp} MP",() => BattleDetail.Strategy(this,records,spell,battle.Opening.MapId));
                    int icon = records.StrategyIcon(spell.Id);
                    button.Icon = Texture("strategy",icon,() => OriginalArt.Bitmap(records.StrategyIcons.Read(2,100+2*icon)));
                }
                if (content.GetChildCount() == 0) Line(content,"尚未习得策略");
                break;
            case 3:
                Picture(content,board.OfficerSprite(officer),48,48);
                Line(content,records.ClassName(cls));
                string[] kinds = ["近战系","突刺系","远射系","劈斫系","重击系","计略系","法术系"];
                string weapon = "--";
                for (int i = 0; i < kinds.Length; i++) if (records.ClassValue(cls,9+i*2) != 0) { weapon = kinds[i]; break; }
                Line(content,$"武器　{weapon}");
                Line(content,"护具　" + (records.ClassValue(cls,23) != 0 ? "铠甲" : records.ClassValue(cls,25) != 0 ? "衣服" : "--"));
                for (int i = 0; i < 5; i++) Line(content,$"{statNames[i]}　{"EDCBASX"[Math.Min(6,records.ClassValue(cls,2+i))]}");
                Line(content,$"机动　{records.ClassValue(cls,0)}");
                int shape = records.ClassValue(cls,1);
                Picture(content,Texture("range",shape,() => BattleDetail.DiagramTexture(records,"Jiqi.wa",shape,battle.Opening.MapId)),64,64);
                Line(content,records.Text(350+cls),true);
                break;
        }
    }

}
