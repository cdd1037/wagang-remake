using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly Vector2 HoverDetailsSize = new(296,138);
    private static readonly string[] HoverStats = ["攻击","防御","精神","反应","士气","移动"];
    private static readonly Color HoverLabelColor = new("efae58");
    private static readonly Color HoverBuffColor = new("82e2db");
    private static readonly Color HoverDebuffColor = new("ffad7e");
    private ColorRect hoverDetails = null!;

    private void InitHoverDetails()
    {
        hoverDetails = FieldPanel(HoverDetailsSize,DrawHoverDetails);
        hoverDetails.Name = "HoverDetails";
        hoverDetails.Hide();
    }

    private void PositionHoverDetails(BattleActor unit)
    {
        if (busy || currentView != GameView.Battle) { hoverDetails.Hide(); return; }

        var transform = board.GetGlobalTransform();
        var field = viewport.DrawableBounds.Grow(-1);
        var forecastBounds = forecastPanel.GetGlobalRect();
        Rect2 UnitBounds(BattleActor actor) => transform*new Rect2(
            new Vector2(actor.Position.X,actor.Position.Y)*BattleMap.TileSize,Vector2.One*BattleMap.TileSize);
        var targetBounds = UnitBounds(unit);
        Rect2? sourceBounds = game?.Selected is { Active:true } source ? UnitBounds(source) : null;
        var first = field.Position.Ceil();
        var last = (field.End-HoverDetailsSize).Floor();
        Vector2[] corners = [new(first.X,last.Y),last,first,new(last.X,first.Y)];

        foreach (var corner in corners)
        {
            var bounds = new Rect2(corner,HoverDetailsSize);
            if (!field.Encloses(bounds) || bounds.Intersects(forecastBounds) || bounds.Intersects(targetBounds) ||
                (sourceBounds is {} selected && bounds.Intersects(selected))) continue;
            hoverDetails.Position = corner;
            hoverDetails.Show();
            hoverDetails.GetChild<Control>(0).QueueRedraw();
            return;
        }
        hoverDetails.Hide();
    }

    private void DrawHoverDetails(Control ink)
    {
        if (hoveredUnit is not {} unit || game == null || chromeArt is not {} art) return;
        var records = OfficerData;
        var white = BattleChromeArt.SceneWhite;
        var outline = art.PaletteColor(0x1f);
        void Text(string text,int x,int y,int width,Color color,bool alignRight = false)
        {
            if (BattleChromeArt.TextWidth(text) > width && width >= BattleChromeArt.CellWidth('…'))
                text = BattleChromeArt.FitText(text,width-BattleChromeArt.CellWidth('…')).ToString()+"…";
            if (alignRight) x += width-BattleChromeArt.TextWidth(text);
            art.DrawSceneText(ink,text,new(x,y),color,outline);
        }

        const int equipmentRowHeight = 28;
        const int equipmentIconSize = 24;
        const int equipmentIconInset = (equipmentRowHeight-equipmentIconSize)/2;
        const int equipmentNameX = 36;
        const int levelWidth = 32;
        int glyphWidth = BattleChromeArt.CellWidth('武');
        int equipmentNameWidth = 5*glyphWidth;
        int levelX = equipmentNameX+equipmentNameWidth+2;
        int effectX = levelX+levelWidth+2;
        for (int slot=0;slot<3;slot++)
        {
            int y = 5+slot*equipmentRowHeight;
            int id = unit.Equipment(slot);
            if ((uint)id >= game.Data.Items.Count) continue;

            if (art.EquipmentIcon(records,id) is {} icon)
                ink.DrawTextureRect(icon,new Rect2(5+equipmentIconInset,y+equipmentIconInset,equipmentIconSize,equipmentIconSize),false);
            int nameWidth = slot < 2 ? equipmentNameWidth : equipmentNameWidth+glyphWidth;
            Text(records.ItemName(id),equipmentNameX,y+6,nameWidth,white);

            int level = unit.EquipmentLevel(slot);
            bool showLevel = slot < 2 && level != 255;
            if (showLevel) Text($"Lv{level}",levelX,y+6,levelWidth,white);
            string effect = records.ItemSecondaryEffect(id,level);
            if (effect.Length == 0) effect = records.ItemPrimaryEffect(id,level);
            Text(effect,effectX,y+6,(int)HoverDetailsSize.X-effectX-8,white);
        }

        for (int i=0;i<HoverStats.Length;i++)
        {
            int x = 8+i%3*94;
            int y = 96+i/3*20;
            bool movement = i == 5;
            bool paralyzed = movement && (unit.Status & 2) != 0;
            int buff = unit.Buff(i);
            Text(HoverStats[i],x,y,32,HoverLabelColor);
            string value = (movement ? unit.Movement : unit.Stat(i)).ToString();
            var color = paralyzed || buff < 3 ? HoverDebuffColor : buff > 3 ? HoverBuffColor : white;
            Text(value,x+39,y,paralyzed ? 12 : 32,color,alignRight:true);
            if (paralyzed) Text("麻痹",x+56,y,32,color);
            else if (buff != 3) Text(buff > 3 ? "↑" : "↓",x+75,y,16,color);
        }
    }
}
