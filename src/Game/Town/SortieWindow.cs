using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private async Task<int[]?> ChooseSortie(SortiePlan plan,ScriptWorld world,int mapId)
    {
        if (plan.Optional.Length == 0) return [];
        var chrome = chromeArt!;
        var layout = chrome.Layout(236,decorate:false);
        var people = plan.Forced.Concat(plan.Optional).Distinct().ToDictionary(id => id,id => new OfficerReading(world,id));
        var sprites = people.ToDictionary(p => p.Key,p => board.OfficerSprite(p.Value).Texture);
        var candidates = people.Values.OrderByDescending(person => person.Level).ToArray();
        const int areaWidth = 400, candidateHeight = 296, slotHeight = 128;
        int gridHeight = Math.Max(candidateHeight,8+(candidates.Length+6)/7*72);
        int extraHeight = gridHeight-candidateHeight;
        layout.Size += new Vector2(0,extraHeight);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme,useTemplateFont:false);
        // Labels clamp to their font's minimum height, so size the fixed and live text under the same theme.
        layout.AddTemplateDecoration();
        // The original repositions the left-hand canvases after instantiating template 236.
        var grid = ArtArea(3,new(4,31),areaWidth,candidateHeight,gridHeight);
        var strip = ArtArea(4,new(4,341+extraHeight),areaWidth,slotHeight,slotHeight);
        var sort = new DialogComboBox { TooltipText = "候选排序",Size = new(86,20) };
        if (candidates.Length <= 26)
        {
            grid.AddChild(sort);
            sort.Position = new(302,267);
        }
        else
        {
            layout.AddChild(sort);
            sort.Position = new(307,7);
        }
        foreach (string label in new[] {"按兵种","按等级","按攻击","按精神","按防御"}) sort.AddItem(label);
        sort.Select(0);
        var result = new TaskCompletionSource<int[]?>();
        void Cancel() => result.TrySetResult(null);
        window.CloseRequested += Cancel;
        window.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel")) return;
            window.SetInputAsHandled();
            if (sort.GetPopup().Visible) sort.GetPopup().Hide();
            else Cancel();
        };
        var selected = new List<int>();
        var confirm = layout.Button(1,() =>
        {
            board.PlaySound(5);
            result.TrySetResult(selected.ToArray());
        });
        var cancel = layout.Button(2,Cancel);
        var count = layout.Text(1388,"");
        count.Position = new(4,326+extraHeight);
        var mainWindow = GetWindow();
        Window? preview = null;
        var positionButton = layout.Button(1001,() =>
        {
            if (preview == null)
            {
                var image = chrome.SortieMap(OfficerData,world,mapId);
                var map = chrome.Layout(333);
                map.Size = image.GetSize();
                preview = new Window { Visible = false };
                window.AddChild(preview);
                map.SetUpWindow(preview,Theme,centerOnFrame:mainWindow);
                var picture = new TextureRect { Texture = image,MouseFilter = MouseFilterEnum.Ignore };
                map.AddChild(picture);
                preview.CloseRequested += preview.Hide;
                preview.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { preview.SetInputAsHandled(); preview.Hide(); } };
            }
            preview.PopupCenteredOnOwner(centerOnFrame:mainWindow);
        });
        foreach (var button in new[] {confirm,cancel,positionButton}) button.Position += new Vector2(0,extraHeight);
        var tiles = new Dictionary<int,(Button Button,TextureRect Sprite,Label Caption,Label Level)>();
        var forced = plan.Forced.ToHashSet();
        var hoverEdge = new Color("d53434");
        var quietButton = new StyleBoxEmpty();
        (Button Source,int Person)? hovered = null;
        var current = candidates[0];
        var portrait = layout.Picture(1076,null);
        var name = layout.Text(1139,"");
        var unitClass = layout.Text(1141,"");
        var level = layout.Text(1017,"");
        Label NumberAt(int id,short width = 21)
        {
            var bounds = layout.Bounds(id);
            return layout.TextAt(bounds with { X = (short)(bounds.X+bounds.Width-width),Width = width },"",
                align:HorizontalAlignment.Right);
        }
        (int Ability,int Value,int Meter)[] statIds =
        [
            (1018,1006,1382), (1009,1024,1384), (1377,1023,1383), (1378,1012,1385), (1379,1007,1386)
        ];
        Control AddMeter(int id,int maximum,int tile,Func<int> readValue) =>
            layout.MeterBar(chrome,id,maximum,tile,readValue,null,recessed:true);
        var stats = statIds.Select((ids,i) => (Ability:NumberAt(ids.Ability,16),Value:NumberAt(ids.Value),
            Meter:AddMeter(ids.Meter,800,3,() => current.Stat(i)))).ToArray();
        Control[] resourceMeters =
        [
            AddMeter(1376,1000,2,() => current.MaxHP),
            AddMeter(1380,255,1,() => current.MaxMP),
            AddMeter(1381,100,5,() => current.Experience)
        ];
        var hp = NumberAt(1022);
        var mp = NumberAt(1011);
        var experience = NumberAt(1013);
        var movement = NumberAt(1008);
        void Describe(OfficerReading person)
        {
            current = person;
            portrait.Texture = FaceTexture(world.Portrait(person.Id),keyBlack:false);
            name.Text = person.Name;
            unitClass.Text = OfficerData.ClassName(person.ClassId);
            level.Text = person.Level.ToString();
            for (int i=0;i<stats.Length;i++)
            {
                var (ability,value,meter) = stats[i];
                ability.Text = person.RawStat(i).ToString();
                value.Text = person.Stat(i).ToString();
                meter.QueueRedraw();
            }
            hp.Text = person.MaxHP.ToString();
            mp.Text = person.MaxMP.ToString();
            experience.Text = person.Experience == 255 ? "MAX" : person.Experience.ToString();
            movement.Text = person.BaseMovement.ToString();
            foreach (var meter in resourceMeters) meter.QueueRedraw();
        }

        static Vector2 SlotPosition(int index) => new(index%8*50,index/8*64);
        for (int i=0;i<plan.Maximum;i++)
        {
            int art = i < plan.Forced.Length ? 2 : i < plan.Maximum*2/3 ? 1 : 0;
            strip.AddChild(new TextureRect { Position = SlotPosition(i)+new Vector2(0,13),MouseFilter = MouseFilterEnum.Ignore,
                Texture = chrome.SortieArt(OfficerData,art,50,50) });
        }
        void Toggle(int id)
        {
            if (forced.Contains(id)) return;
            if (selected.Remove(id)) board.PlaySound(1);
            else
            {
                if (plan.Forced.Length+selected.Count >= plan.Maximum) return;
                selected.Add(id);
                board.PlaySound(15);
            }
            RefreshSlots();
        }
        void RefreshSlots()
        {
            var slots = plan.Forced.Concat(selected).ToArray();
            count.Text = $"出阵武将  - {slots.Length}/{plan.Maximum}";
            confirm.Disabled = plan.Select(selected.ToArray()) == null;
            foreach (var (id,(button,sprite,_,levelLabel)) in tiles)
            {
                bool required = forced.Contains(id);
                bool chosen = slots.Contains(id);
                sprite.SelfModulate = required ? new Color(0.70f,0.70f,0.70f,0.55f) : chosen ? new Color(1,1,1,0.55f) : Colors.White;
                levelLabel.AddThemeColorOverride("font_outline_color",required ? hoverEdge : chosen ? Colors.Black : chrome.PaletteColor(0x3a));
                string state = required ? "必选出阵" : chosen ? "已选出阵" : "可选";
                button.AccessibilityName = $"{people[id].Name}，{state}";
            }
            if (hovered is { } hover && hover.Source.GetParent() == strip) SetHovered(null);
            foreach (var button in strip.GetChildren().OfType<Button>()) { strip.RemoveChild(button); button.QueueFree(); }
            for (int i=0;i<slots.Length;i++)
                PersonButton(strip,slots[i],SlotPosition(i),new(50,64),false);
        }
        void SetHovered((Button Source,int Person)? next)
        {
            if (hovered is { } previous)
                tiles[previous.Person].Caption.AddThemeConstantOverride("outline_size",0);
            hovered = next;
            if (next is { } currentHover)
                tiles[currentHover.Person].Caption.AddThemeConstantOverride("outline_size",BattleChromeArt.OnePixelOutline);
        }
        void PersonButton(Control parent,int id,Vector2 at,Vector2 size,bool candidate)
        {
            var person = people[id];
            var button = new Button { Position = at, Size = size,Flat = true,AccessibilityName = person.Name };
            parent.AddChild(button);
            foreach (string state in new[] {"hover","pressed","hover_pressed"}) button.AddThemeStyleboxOverride(state,quietButton);
            var sprite = new TextureRect { Position = candidate ? Vector2.Zero : Vector2.One,Texture = sprites[id],MouseFilter = MouseFilterEnum.Ignore };
            button.AddChild(sprite);
            if (candidate)
            {
                float nameWidth = chrome.SceneFont.GetStringSize(person.Name,fontSize:16).X;
                int nameSize = Math.Clamp(Mathf.FloorToInt(52*16/Math.Max(1,nameWidth)),12,16);
                var caption = TileLabel(person.Name,new(2,48),new(52,18),nameSize,HorizontalAlignment.Center);
                caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                caption.AddThemeColorOverride("font_outline_color",hoverEdge);
                caption.AddThemeConstantOverride("outline_size",0);
                button.AddChild(caption);
                var levelLabel = TileLabel($"Lv. {person.Level,2}",new(0,32),new(54,16),16,HorizontalAlignment.Left);
                button.AddChild(levelLabel);
                tiles.Add(id,(button,sprite,caption,levelLabel));
            }
            else if (forced.Contains(id)) sprite.SelfModulate = new Color(0.70f,0.70f,0.70f);
            button.MouseEntered += () => { SetHovered((button,id)); Describe(person); };
            button.MouseExited += () => { if (hovered?.Source == button) SetHovered(null); };
            button.FocusEntered += () => Describe(person);
            button.Pressed += () => Toggle(id);
            button.GuiInput += ev =>
            {
                if (ev is not InputEventMouseButton { Pressed:false,ButtonIndex:MouseButton.Right } click ||
                    !new Rect2(Vector2.Zero,button.Size).HasPoint(click.Position)) return;
                button.AcceptEvent();
                var info = new OfficerWindow { Visible = false,ForceNative = true };
                window.AddChild(info);
                info.Setup(game!,OfficerData,board,chrome,Theme);
                info.Display(person);
                info.VisibilityChanged += () => { if (!info.Visible) info.QueueFree(); };
            };
        }
        Label TileLabel(string text,Vector2 position,Vector2 size,int fontSize,HorizontalAlignment align)
        {
            var label = new Label { Text = text,Position = position,Size = size,ClipText = true,
                HorizontalAlignment = align,VerticalAlignment = VerticalAlignment.Center,MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font",chrome.SceneFont);
            label.AddThemeFontSizeOverride("font_size",fontSize);
            label.AddThemeColorOverride("font_color",BattleChromeArt.SceneWhite);
            label.AddThemeColorOverride("font_outline_color",Colors.Black);
            label.AddThemeConstantOverride("outline_size",BattleChromeArt.OnePixelOutline);
            return label;
        }
        Control ArtArea(int entry,Vector2 position,int width,int height,int displayHeight)
        {
            var size = new Vector2(width,displayHeight);
            var frame = new Panel { Position = position,Size = size+new Vector2(2,2),MouseFilter = MouseFilterEnum.Ignore };
            var border = new StyleBoxFlat { DrawCenter = false,BorderColor = new Color("a3a3a3") };
            border.SetBorderWidthAll(1);
            frame.AddThemeStyleboxOverride("panel",border);
            layout.AddChild(frame);
            var area = new TextureRect { Texture = chrome.SortieArt(OfficerData,entry,width,height),
                Position = Vector2.One,Size = size,ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Tile,MouseFilter = MouseFilterEnum.Ignore };
            frame.AddChild(area);
            return area;
        }

        void SortCandidates(long key)
        {
            candidates = candidates.OrderByDescending(person => key switch
            {
                0 => person.ClassSortWeight, 1 => person.Level,
                2 => person.Stat(0), 3 => person.Stat(2), _ => person.Stat(1)
            }).ToArray();
            for (int i=0;i<candidates.Length;i++)
            {
                var tile = tiles[candidates[i].Id].Button;
                tile.Position = new(8+i%7*56,8+i/7*72);
                grid.MoveChild(tile,i);
            }
        }
        foreach (var person in candidates)
            PersonButton(grid,person.Id,Vector2.Zero,new(56,72),true);
        sort.ItemSelected += SortCandidates;
        SortCandidates(sort.Selected);
        RefreshSlots();
        Describe(candidates[0]);
        window.PopupCenteredOnOwner();
        try { return await result.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }
}
