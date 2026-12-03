using Godot;
using Wagang.Rules;
using System.Threading.Tasks;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private PanelContainer forecastPanel = null!;
    private Label forecastName = null!, forecastEffect = null!;
    private ProgressBar forecastHp = null!, forecastMp = null!;
    private Label forecastHpText = null!, forecastMpText = null!;
    private (int X, int Y) forecastCell = (-1,-1);
    private CanvasLayer reportLayer = null!;
    private TaskCompletionSource<bool>? closeTerrain;

    private void InitForecast()
    {
        reportLayer = new CanvasLayer();
        AddChild(reportLayer);
        forecastPanel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(184,0) };
        reportLayer.AddChild(forecastPanel);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        forecastPanel.AddChild(column);
        forecastName = new Label();
        column.AddChild(forecastName);
        (forecastHp,forecastHpText) = ForecastBar(column,Colors.ForestGreen);
        (forecastMp,forecastMpText) = ForecastBar(column,Colors.DarkGoldenrod);
        forecastEffect = new Label();
        column.AddChild(forecastEffect);
    }

    private static (ProgressBar,Label) ForecastBar(Control column,Color color)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(172,20),
            MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("fill",new StyleBoxFlat { BgColor = color });
        column.AddChild(bar);
        var label = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        bar.AddChild(label);
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return (bar,label);
    }

    private void UpdateForecast()
    {
        var preview = !busy && game != null && forecastCell.X >= 0 ? game.ForecastAt(forecastCell) : null;
        forecastPanel.Visible = preview != null;
        if (preview == null) return;
        var target = preview.Target;
        forecastName.Text = $"{target.Data.Name}　Lv {target.Level}";
        forecastEffect.Text = preview.Effect;
        SetForecastBar(forecastHp,forecastHpText,"HP",target.HP,target.MaxHP,preview.HealthChange);
        SetForecastBar(forecastMp,forecastMpText,"MP",target.MP,target.MaxMP,preview.MagicChange);
        forecastPanel.ResetSize();
        var bounds = scroll.GetGlobalRect();
        var center = board.GetGlobalTransform() * new Vector2(48*forecastCell.X+24,48*forecastCell.Y+24);
        float left = center.X < bounds.GetCenter().X ? bounds.End.X - forecastPanel.Size.X - 8 : bounds.Position.X + 8;
        forecastPanel.Position = new Vector2(left,bounds.Position.Y+8);
    }

    private static void SetForecastBar(ProgressBar bar,Label label,string prefix,int value,int max,int delta)
    {
        bar.MaxValue = System.Math.Max(1,max);
        bar.Value = value + delta;
        label.Text = delta == 0 ? $"{prefix}  {value}/{max}" : $"{prefix}  {value} → {value+delta} / {max}";
    }

    private async Task ShowTerrain((int X,int Y) cell)
    {
        var area = scroll.GetGlobalRect();
        var pixel = board.GetGlobalTransform() * new Vector2(cell.X*48,cell.Y*48);
        var card = new PanelContainer { CustomMinimumSize = new Vector2(144,96) };
        var contents = new VBoxContainer();
        card.AddChild(contents);
        var row = new HBoxContainer();
        contents.AddChild(row);
        var mapTile = new AtlasTexture { Atlas = GetNode<TextureRect>("%MapImage").Texture,
            Region = new Rect2(cell.X*48,cell.Y*48,48,48) };
        row.AddChild(new TextureRect { Texture = mapTile });
        byte terrain = game!.Terrain(cell);
        string effect = terrain is >= 18 and <= 22 ? "可以恢复" :
            terrain is 5 or 6 or 11 or 12 or 14 or 15 or 17 or >= 25 ? "无法移动" : "";
        row.AddChild(new Label { Text = TerrainName(cell) + "\n" + effect });
        var elements = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        contents.AddChild(elements);
        foreach (var (name,id) in new[] { ("火",0),("水",5),("地",15),("风",10) })
        {
            var label = new Label { Text = name };
            if (!game.TerrainAllowsStrategy(id,terrain)) label.Modulate = Colors.DimGray;
            elements.AddChild(label);
        }
        reportLayer.AddChild(card);
        var size = card.GetCombinedMinimumSize();
        float x = pixel.X < area.GetCenter().X ? pixel.X+48 : pixel.X-size.X;
        float y = pixel.Y-area.Position.Y < area.Size.X/2 ? pixel.Y+48 : pixel.Y-size.Y;
        card.Position = new Vector2(x,y).Clamp(area.Position,(area.End-size).Max(area.Position));
        var dismissed = new TaskCompletionSource<bool>();
        closeTerrain = dismissed;
        await dismissed.Task;
        closeTerrain = null;
        card.Hide();
        card.QueueFree();
    }

    public override void _Input(InputEvent input)
    {
        if (closeTerrain == null) return;
        if (input is InputEventMouseButton { Pressed: true } || input.IsActionPressed("ui_cancel") || input.IsActionPressed("ui_accept"))
        {
            GetViewport().SetInputAsHandled();
            closeTerrain.TrySetResult(true);
        }
    }
}
