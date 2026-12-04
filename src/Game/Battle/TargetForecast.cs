using System;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class Battlefield
{
    private ColorRect forecastPanel = null!;
    private BattleActor? hoveredUnit;
    private BattleForecast? forecast;
    private (int X,int Y) forecastCell = (-1,-1);
    private CanvasLayer reportLayer = null!;
    private TaskCompletionSource<bool>? closeTerrain;
    private readonly Font sceneFont = new FontVariation {
        BaseFont = new SystemFont { FontNames = ["SimSun","宋体","Noto Serif CJK SC"] }, VariationEmbolden = 0.8f };
    private ShaderMaterial fieldMaterial = null!;

    private void InitForecast()
    {
        reportLayer = new CanvasLayer();
        AddChild(reportLayer);
        fieldMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Battle/FieldPanel.gdshader") };
        forecastPanel = FieldPanel(new(192,96),DrawForecast);
        forecastPanel.Name = "UnitReport";
        forecastPanel.Hide();
        scroll.GetHScrollBar().ValueChanged += _ => PositionForecast();
        scroll.GetVScrollBar().ValueChanged += _ => PositionForecast();
        scroll.Resized += PositionForecast;
    }

    private ColorRect FieldPanel(Vector2 size,Action<Control> draw)
    {
        var panel = new ColorRect { Size = size, Material = fieldMaterial, MouseFilter = MouseFilterEnum.Ignore };
        var ink = new Control { Size = size, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest };
        reportLayer.AddChild(panel);
        panel.AddChild(ink);
        ink.Draw += () =>
        {
            for (int i=0;i<3;i++)
            {
                var edge = chromeArt!.PaletteColor(0x1d+i);
                ink.DrawRect(new Rect2(0,size.Y-3+i,size.X,1),edge);
                ink.DrawRect(new Rect2(size.X-3+i,0,1,size.Y),edge);
            }
            var light = chromeArt!.PaletteColor(0x18);
            ink.DrawRect(new(0,0,size.X-1,1),light);
            ink.DrawRect(new(0,0,1,size.Y-1),light);
            draw(ink);
        };
        return panel;
    }

    private void SceneText(Control ink,Vector2 at,string text,Color color)
    {
        ink.DrawString(sceneFont,at+new Vector2(0,Mathf.Round(sceneFont.GetAscent(16))),text,fontSize:16,modulate:color);
    }

    private void DrawForecast(Control ink)
    {
        if (hoveredUnit is not {} unit || game == null || chromeArt == null) return;
        var art = chromeArt;
        void Text(int x,int y,string value,int color = 0x12,int? edge = null) =>
            art.DrawCells(ink,sceneFont,value,new(x,y),art.PaletteColor(color),edge is int e ? art.PaletteColor(e) : null);

        var officer = new OfficerReading(game.World,unit.Data.PersonId,unit);
        int side = unit.Data.Side;
        Text(8,4,officer.Name,side == 0 && unit.Acted ? 0x18 : 0x12,side switch { 0 => 0x2a, 1 => 0xad, _ => 0xac });
        Text(80,4,$"{OfficerData.ClassName(officer.ClassId)} Lv{unit.Level,2}");
        DrawBar(24,0,unit.HP,unit.MaxHP,forecast?.HealthChange ?? 0);
        DrawBar(48,1,unit.MP,unit.MaxMP,forecast?.MagicChange ?? 0);
        if (forecast is {} action)
        {
            Text(16,75,action.Effect,action.Support ? 0x35 : 0x24);
            if (action.Amount is int amount)
                Text(action.Support ? 24+BattleChromeArt.TextWidth(action.Effect) : 56,75,$"{amount,3}");
            if (action.HitChance is int chance)
            {
                Text(104,75,"命中",0x43);
                Text(144,75,$"{chance,3}%");
            }
        }
        else
        {
            if (side == 0)
            {
                Text(16,75,"Exp");
                Text(56,75,unit.Experience == 255 ? "MAX" : $"{unit.Experience,3}");
            }
            else if (unit.Data.Slot < 35) Text(16,75,"友军",0x24);
            else Text(16,75,"敌军",0x35);
            string terrain = TerrainName(unit.Position);
            Text(96,75,terrain,0x53);
            Text(96+BattleChromeArt.TextWidth(terrain),75,$"{game.TerrainPercent(unit),4}%");
        }

        void DrawBar(int y,int resource,int value,int max,int change)
        {
            int Width(int v) => max <= 0 ? 0 : Math.Clamp(v,0,max)*100/max*128/100;
            ink.DrawTexture(board.ResourceIcon(resource),new(16,y));
            ink.DrawRect(new(48,y+8,128,8),art.PaletteColor(0x1f));
            void Layer(int v,int tile)
            {
                int width = Width(v);
                if (width > 0) ink.DrawTextureRect(art.Bars[tile],new(48,y+8,width,8),true);
            }
            if (change != 0) Layer(Math.Max(value,value+change),change > 0 ? 4 : 0);
            Layer(Math.Min(value,value+change),resource == 0 ? 2 : 1);
            Text(72,y,$"{value,4} /{max,4}",0x12,0x1f);
        }
    }

    private void UpdateForecast()
    {
        hoveredUnit = !busy && storyScene == null && game is { Stopped:false, Phase:OpeningPhase.Player }
            && game.Input != PlayerInput.Command && forecastCell.X >= 0 ? game.At(forecastCell) : null;
        forecast = hoveredUnit != null && (!pickingSiege || game!.CanSiege(game.Selected!,hoveredUnit))
            ? game!.ForecastAt(forecastCell) : null;
        forecastPanel.Visible = hoveredUnit != null;
        if (hoveredUnit == null) return;
        PositionForecast();
        forecastPanel.GetChild<Control>(0).QueueRedraw();
    }

    private void PositionForecast()
    {
        if (hoveredUnit != null)
            forecastPanel.Position = board.GlobalPosition + board.UnitPanelBounds(hoveredUnit,forecast == null ? null : game!.Selected,2).Position;
    }

    private async Task ShowTerrain((int X,int Y) cell)
    {
        var area = board.MessageField();
        var pixel = board.GlobalPosition+new Vector2(cell.X*48,cell.Y*48);
        byte terrain = game!.Terrain(cell);
        string effect = terrain is >= 18 and <= 22 ? "可以恢复" :
            terrain is 5 or 6 or 11 or 12 or 14 or 15 or 17 or >= 25 ? "无法移动" : "";
        var cursor = new TextureRect { Texture = board.CellCursor,Position = pixel,MouseFilter = MouseFilterEnum.Ignore };
        reportLayer.AddChild(cursor);
        var card = FieldPanel(new(144,96),ink =>
        {
            board.DrawTerrainTile(ink,new(8,8),cell);
            SceneText(ink,new(64,12),TerrainName(cell),chromeArt!.PaletteColor(0x12));
            if (effect.Length != 0) SceneText(ink,new(64,40),effect,chromeArt.PaletteColor(terrain is >= 18 and <= 22 ? 0x35 : 0x15));
            int[] spells = [0,5,15,10];
            for (int i=0;i<4;i++)
                ink.DrawTexture(chromeArt.Elements[i,game.TerrainAllowsStrategy(spells[i],terrain) ? 1 : 0],new(16+i*32,68));
        });
        // 0x45576D uses the visible column count for BOTH comparisons and shifts up by one cell.
        int half = (int)area.Size.X/96;
        var local = (pixel-area.Position)/48;
        card.Position = (pixel+new Vector2(Mathf.CeilToInt(local.X) < half ? 48 : -144,
            Mathf.CeilToInt(local.Y) < half ? 0 : -48)).Clamp(area.Position,(area.End-card.Size).Max(area.Position));
        closeTerrain = new();
        try { await closeTerrain.Task; }
        finally
        {
            closeTerrain = null;
            card.Hide(); cursor.Hide();
            card.QueueFree(); cursor.QueueFree();
        }
    }

    public override void _Input(InputEvent input)
    {
        if (closeTerrain == null) return;
        if (input is InputEventMouseButton { Pressed:true } || input.IsActionPressed("ui_cancel") || input.IsActionPressed("ui_accept"))
        {
            GetViewport().SetInputAsHandled();
            closeTerrain.TrySetResult(true);
        }
    }
}
