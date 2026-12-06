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
        var layout = chrome.Layout(236);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme);
        var sort = layout.Place(new(178,209,88,10),new DialogComboBox { TooltipText = "候选排序" });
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
        var confirm = layout.Button(1,() => result.TrySetResult(selected.ToArray()));
        layout.Button(2,Cancel);
        var count = layout.Text(1388,"");
        Window? preview = null;
        layout.Button(1001,() =>
        {
            if (preview == null)
            {
                var image = chrome.SortieMap(OfficerData,world,mapId);
                var map = chrome.Layout(333);
                map.Size = image.GetSize();
                preview = new Window { Visible = false };
                window.AddChild(preview);
                map.SetUpWindow(preview,Theme);
                var picture = new TextureRect { Texture = image };
                map.AddChild(picture);
                picture.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left }) preview.Hide(); };
                preview.CloseRequested += preview.Hide;
                preview.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { preview.SetInputAsHandled(); preview.Hide(); } };
            }
            preview.PopupCenteredOnOwner();
        });
        var people = plan.Forced.Concat(plan.Optional).Distinct().ToDictionary(id => id,id => new OfficerReading(world,id));
        var sprites = people.ToDictionary(p => p.Key,p => board.OfficerSprite(p.Value));
        var candidates = people.Values.OrderByDescending(person => person.Level).ToArray();
        int gridHeight = Math.Max(296,8+(candidates.Length+6)/7*72);
        var grid = ArtArea(1087,3,400,296,gridHeight);
        var strip = ArtArea(1089,4,400,128);
        var tiles = new Dictionary<int,Button>();
        DialogLayout? details = null;
        void Describe(OfficerReading person)
        {
            if (details != null) { layout.RemoveChild(details); details.QueueFree(); }
            // The right pane shares its coordinates with template 236. Overlay its live controls only.
            details = chrome.Layout(236,decorate:false);
            layout.AddChild(details);
            details.Picture(1076,FaceTexture(world.Portrait(person.Id)));
            details.Text(1139,person.Name);
            details.Text(1141,OfficerData.ClassName(person.ClassId));
            details.Text(1017,person.Level.ToString());
            int[] raw = [1018,1009,1377,1378,1379], bars = [1382,1384,1383,1385,1386], values = [1006,1024,1023,1012,1007];
            for (int i=0;i<5;i++)
            {
                details.Text(raw[i],person.RawStat(i).ToString());
                details.Meter(chrome,bars[i],person.Stat(i),800,3,showNumber:false);
                details.Text(values[i],person.Stat(i).ToString());
            }
            details.Meter(chrome,1376,person.HP,person.MaxHP,2,showNumber:false);
            details.Meter(chrome,1380,person.MP,person.MaxMP,1,showNumber:false);
            details.Meter(chrome,1381,person.Experience,100,5,showNumber:false);
            details.Text(1022,person.HP.ToString()); details.Text(1011,person.MP.ToString());
            details.Text(1013,person.Experience.ToString());
            details.Text(1008,person.BaseMovement.ToString());
        }

        void Toggle(int id)
        {
            if (plan.Forced.Contains(id)) return;
            if (!selected.Remove(id) && plan.Forced.Length+selected.Count < plan.Maximum) selected.Add(id);
            RefreshSlots();
        }
        void RefreshSlots()
        {
            var slots = plan.Forced.Concat(selected).ToArray();
            count.Text = $"出阵武将　{slots.Length} / {plan.Maximum}";
            confirm.Disabled = plan.Select(selected.ToArray()) == null;
            foreach (var (id,button) in tiles)
                button.Modulate = slots.Contains(id) ? new Color(0.65f,0.65f,0.65f) : Colors.White;
            foreach (var node in strip.GetChildren()) { strip.RemoveChild(node); node.QueueFree(); }
            for (int i=0;i<plan.Maximum;i++)
            {
                Vector2 at = new(i%8*50,i/8*64);
                var frame = new TextureRect { Position = at+new Vector2(0,13),MouseFilter = MouseFilterEnum.Ignore,
                    Texture = chrome.SortieArt(OfficerData,i < plan.Forced.Length ? 2 : i < slots.Length ? 1 : 0,50,50) };
                strip.AddChild(frame);
                if (i < slots.Length) PersonButton(strip,slots[i],at,new(50,64),false);
            }
        }
        Button PersonButton(Control parent,int id,Vector2 at,Vector2 size,bool candidate)
        {
            var button = new Button { Position = at, Size = size,Flat = true };
            parent.AddChild(button);
            var sprite = new TextureRect { Position = new(1,0),Texture = sprites[id],MouseFilter = MouseFilterEnum.Ignore };
            button.AddChild(sprite);
            var label = new Label { Position = new(0,candidate ? 48 : 46),Size = new(50,16),Text = people[id].Name,
                HorizontalAlignment = HorizontalAlignment.Center,MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeColorOverride("font_color",Colors.White);
            label.AddThemeColorOverride("font_outline_color",Colors.Black);
            label.AddThemeConstantOverride("outline_size",BattleChromeArt.OnePixelOutline);
            button.AddChild(label);
            if (candidate)
            {
                var level = (Label)label.Duplicate();
                level.Position = new(0,32);
                level.Text = $"Lv. {people[id].Level}";
                button.AddChild(level);
            }
            button.MouseEntered += () => Describe(people[id]);
            button.FocusEntered += () => Describe(people[id]);
            button.Pressed += () => Toggle(id);
            button.GuiInput += ev =>
            {
                if (ev is not InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Right }) return;
                button.AcceptEvent();
                var info = new OfficerWindow { Visible = false,ForceNative = true };
                window.AddChild(info);
                info.Setup(game!,OfficerData,board,chrome,Theme);
                info.Display(people[id]);
                info.VisibilityChanged += () => { if (!info.Visible) info.QueueFree(); };
            };
            return button;
        }
        Control ArtArea(int id,int entry,int w,int h,int? displayHeight = null)
        {
            var slot = layout.Place(layout.Bounds(id),new Control { MouseFilter = MouseFilterEnum.Ignore });
            var size = new Vector2(w,displayHeight ?? h);
            var area = new TextureRect { Texture = chrome.SortieArt(OfficerData,entry,w,h),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,Size = size,MouseFilter = MouseFilterEnum.Ignore };
            float scale = Math.Min(slot.Size.X/size.X,slot.Size.Y/size.Y);
            area.Scale = Vector2.One*scale;
            area.Position = ((slot.Size-size*scale)/2).Round();
            slot.AddChild(area);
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
                var tile = tiles[candidates[i].Id];
                tile.Position = new(8+i%7*56,8+i/7*72);
                grid.MoveChild(tile,i);
            }
        }
        foreach (var person in candidates)
            tiles.Add(person.Id,PersonButton(grid,person.Id,Vector2.Zero,new(56,72),true));
        sort.ItemSelected += SortCandidates;
        SortCandidates(sort.Selected);
        RefreshSlots();
        Describe(candidates[0]);
        window.PopupCenteredOnOwner();
        try { return await result.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }
}
