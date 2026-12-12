using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;
using Cell = (int X,int Y);

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly Color UnitReportLabelColor = new("5ad2ee");
    private ColorRect forecastPanel = null!;
    private BattleActor? hoveredUnit;
    private BattleActor? forecastSource;
    private BattleForecast? forecast;
    private (int X,int Y) forecastCell = (-1,-1);
    private CanvasLayer reportLayer = null!;
    private TaskCompletionSource<bool>? closeTerrain;
    private TaskCompletionSource<bool>? actionPreviewWait;
    private Font sceneFont => chromeArt!.SceneFont;
    private ShaderMaterial fieldMaterial = null!;

    private void InitForecast()
    {
        reportLayer = new CanvasLayer();
        AddChild(reportLayer);
        fieldMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Battle/FieldPanel.gdshader") };
        InitHoverDetails();
        forecastPanel = FieldPanel(new(192,96),DrawForecast);
        forecastPanel.Name = "UnitReport";
        forecastPanel.Hide();
    }

    private ColorRect FieldPanel(Vector2 size,Action<Control> draw)
    {
        var panel = new ColorRect { Size = size, Material = fieldMaterial, MouseFilter = MouseFilterEnum.Ignore };
        var ink = new Control { Size = size, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest };
        reportLayer.AddChild(panel);
        panel.AddChild(ink);
        ink.Draw += () =>
        {
            chromeArt!.DrawFieldBorder(ink,ink.Size);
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
            art.DrawSceneText(ink,value,new(x,y),art.PaletteColor(color),edge is int e ? art.PaletteColor(e) : null);

        var officer = new OfficerReading(game.World,unit.Data.PersonId,unit);
        int side = unit.Data.Side;
        Text(8,4,officer.Name,side == 0 && unit.Acted ? 0x18 : 0x12,BattleChromeArt.FactionColorIndex(side));
        Text(80,4,$"{OfficerData.ClassName(unit.Data.ClassId)} Lv{unit.Level,2}");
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
            if (action.PhysicalDetails is {} details)
            {
                Percent(16,98,"连击",details.SecondStrikeChance);
                Percent(104,98,"暴击",details.CriticalChance);
                Percent(16,120,"克制",details.MatchupPercent);
                Percent(104,120,"被克",details.ReverseMatchupPercent);
            }
        }
        else
        {
            if (side == 0)
            {
                Text(16,75,"Exp");
                Text(56,75,unit.Experience == 255 ? "MAX" : $"{unit.Experience,3}");
            }
            else
            {
                string? policy = showAiPolicy && !game.AcceptsPlayerOrders(unit) ? unit.AiMode switch
                {
                    0 => "进军",
                    1 => "出击",
                    2 => "坚守",
                    3 => "待敌",
                    4 => "逃跑",
                    _ => null
                } : null;
                if (policy != null) art.DrawSceneText(ink,policy,new(16,75),UnitReportLabelColor);
                else if (unit.Data.Slot < 35) Text(16,75,"友军",0x24);
                else Text(16,75,"敌军",0x35);
            }
            string terrain = TerrainName(unit.Position);
            Text(96,75,terrain,0x53);
            Text(96+BattleChromeArt.TextWidth(terrain),75,$"{game.TerrainPercent(unit),4}%");
        }

        void Percent(int x,int y,string label,int value)
        {
            art.DrawSceneText(ink,label,new(x,y),UnitReportLabelColor);
            Text(x+40,y,$"{value,3}%");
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
        if (actionPreviewWait != null) return;
        if (busy || storyScene != null || game is not { Stopped:false, Phase:BattlePhase.Player } || forecastCell.X < 0)
        {
            ShowForecast(null);
            return;
        }
        var unit = game.At(forecastCell);
        var action = unit != null && (!pickingSiege || game.CanSiege(game.Selected!,unit))
            ? game.ForecastAt(forecastCell,showAttackForecastDetails) : null;
        if (game.Input == PlayerInput.Command && action == null) unit = null;
        var area = showAttackArea && !pickingSiege && game.ShowsPhysicalRange && game.Selected is {} attacker
            ? game.PreviewPhysicalArea(attacker,forecastCell) : [];
        ShowForecast(unit,action,action == null ? null : game.Selected,area);
    }

    private void ShowForecast(BattleActor? unit,BattleForecast? action = null,BattleActor? source = null,
        IReadOnlyList<Cell>? area = null)
    {
        board.SetPhysicalArea(area ?? []);
        hoveredUnit = unit;
        forecast = action;
        forecastSource = source;
        forecastPanel.Visible = hoveredUnit != null;
        PositionForecast();
        if (hoveredUnit != null) forecastPanel.GetChild<Control>(0).QueueRedraw();
    }

    private void PositionForecast()
    {
        if (hoveredUnit is not {} unit)
        {
            hoverDetails.Hide();
            board.SetFieldReportBounds(null,null);
            return;
        }
        int rows = forecast?.PhysicalDetails != null ? 3 : 2;
        var bounds = board.UnitPanelBounds(unit,forecastSource,rows);
        var transform = board.GetGlobalTransform();
        forecastPanel.Size = bounds.Size;
        forecastPanel.GetChild<Control>(0).Size = bounds.Size;
        forecastPanel.Position = transform*bounds.Position;
        forecastPanel.Scale = board.Scale;
        PositionHoverDetails(unit);
        board.SetFieldReportBounds(bounds,hoverDetails.Visible ? transform.AffineInverse()*hoverDetails.GetGlobalRect() : null);
    }

    private async Task ShowActionPreview(CampaignSession battle,BattleActor actor,
        IReadOnlyCollection<Cell>? movement = null,BattleActor? target = null,bool moved = false)
    {
        if (board.SkipPresentation) return;
        var range = battle.AiPreviewRange(actor).ToArray();
        int? facing = target != null && battle.PlannedStrategy == null
            ? BattleActor.Direction(actor.Position,target.Position,actor.Facing) : null;
        try
        {
            board.SetActionPreview(actor,range:target != null ? range : null,facing:facing);
            if (!moved) ShowForecast(actor);
            if (!await WaitForActionPreview()) return;

            if (target == null) board.SetActionPreview(actor,movement,range);
            else
            {
                if (!board.CellVisible(target.Position)) viewport.BringCellIntoView(target.Position);
                board.SetActionPreview(actor,range:[target.Position],facing:facing);
                var action = battle.ForecastAiAction(actor,target,showAttackForecastDetails);
                var area = showAttackArea && action != null && battle.PlannedStrategy == null && !battle.CanAiSiege(actor,target)
                    ? battle.PreviewPhysicalArea(actor,target.Position) : [];
                ShowForecast(target,action,actor,area);
            }
            await WaitForActionPreview();
        }
        finally
        {
            board.SetActionPreview(null);
            ShowForecast(null);
        }
    }

    private async Task<bool> WaitForActionPreview()
    {
        actionPreviewWait = new();
        try { return await board.WaitForPresentation(0.4,actionPreviewWait); }
        finally { actionPreviewWait = null; }
    }

    private async Task ShowTerrain((int X,int Y) cell)
    {
        byte terrain = game!.Terrain(cell);
        string effect = terrain is >= 18 and <= 22 ? "可以恢复" :
            terrain is 5 or 6 or 11 or 12 or 14 or 15 or 17 or >= 25 ? "无法移动" : "";
        var cursor = new TextureRect { Texture = board.CellCursor,MouseFilter = MouseFilterEnum.Ignore };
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
        void PositionReport()
        {
            var area = viewport.VisibleBoard;
            var pixel = new Vector2(cell.X*48,cell.Y*48);
            int half = (int)area.Size.X/96;
            var local = (pixel-area.Position)/48;
            var position = (pixel+new Vector2(Mathf.CeilToInt(local.X) < half ? 48 : -144,
                Mathf.CeilToInt(local.Y) < half ? 0 : -48)).Clamp(area.Position,(area.End-card.Size).Max(area.Position));
            cursor.Scale = card.Scale = board.Scale;
            cursor.Position = board.GetGlobalTransform()*pixel;
            card.Position = board.GetGlobalTransform()*position;
        }
        PositionReport();
        viewport.CameraChanged += PositionReport;
        closeTerrain = new();
        try { await closeTerrain.Task; }
        finally
        {
            viewport.CameraChanged -= PositionReport;
            closeTerrain = null;
            card.Hide(); cursor.Hide();
            card.QueueFree(); cursor.QueueFree();
        }
    }

    private void HandleBattleOverlayInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right })
        {
            if (actionPreviewWait is {} wait)
            {
                GetViewport().SetInputAsHandled();
                wait.TrySetResult(false);
                return;
            }
            if (closeTerrain == null && board != null && board.AccelerateXben())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (closeTerrain == null) return;
        if (input is InputEventMouseButton { Pressed:true } || input.IsActionPressed("ui_cancel") || input.IsActionPressed("ui_accept"))
        {
            GetViewport().SetInputAsHandled();
            closeTerrain.TrySetResult(true);
        }
    }
}
