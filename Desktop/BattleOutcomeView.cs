using System;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private sealed record Gauge(BattleActor Unit, Rect2 Bounds, int HP, int MP);
    private Gauge? gauge;
    private Texture2D[] gaugeIcons = [], gaugeFills = [], equipmentIcons = [];

    private BattleSpoils? spoils;
    private float wipe;
    private bool showFee, showLoot;
    private int revealedItems;
    private TaskCompletionSource? rewardWait;

    private Rect2 VisibleField => scroll == null ? new Rect2(Vector2.Zero,Size) :
        new Rect2(scroll.ScrollHorizontal,scroll.ScrollVertical,(float)scroll.GetHScrollBar().Page,
            (float)scroll.GetVScrollBar().Page);

    private void BindGaugeArt(byte[] atlas, byte[] palette)
    {
        gaugeIcons = [AtlasTile(atlas,palette,0x180,24), AtlasTile(atlas,palette,0x3c0,24),
            AtlasTile(atlas,palette,0x600,24)];
        gaugeFills = [AtlasTile(atlas,palette,0x80,8), AtlasTile(atlas,palette,0x40,8),
            AtlasTile(atlas,palette,0x140,8)];
        equipmentIcons = [AtlasTile(atlas,palette,0x1a9c0,16), AtlasTile(atlas,palette,0x1aac0,16)];
    }

    private void DrawPanel(Rect2 rect)
    {
        DrawRect(rect,Color.Color8(28,43,57,245));
        DrawRect(rect,Color.Color8(176,172,143),false,2);
    }

    private Rect2 GaugeBounds(BattleActor unit, BattleActor other)
    {
        var view = VisibleField;
        var tile = Pixel(unit.Position);
        var size = new Vector2(4*Tile,unit.Data.Side == 0 ? 3*Tile : 2*Tile);
        bool right = tile.X < view.GetCenter().X;
        float above = tile.Y+Tile-size.Y;
        float y = tile.Y < view.GetCenter().Y ? tile.Y : above;
        Rect2 Place(float x,float top) => new(new Vector2(
            Math.Clamp(x,view.Position.X,Math.Max(view.Position.X,view.End.X-size.X)),
            Math.Clamp(top,view.Position.Y,Math.Max(view.Position.Y,view.End.Y-size.Y))),size);
        var preferred = Place(right ? tile.X+Tile : tile.X-size.X,y);
        if (unit == other) return preferred;
        var otherTile = new Rect2(Pixel(other.Position),TileSize);
        if (!preferred.Intersects(otherTile)) return preferred;
        var alternate = Place(right ? tile.X-size.X : tile.X+Tile,y);
        if (!alternate.Intersects(otherTile) && !alternate.Intersects(new Rect2(tile,TileSize))) return alternate;
        var below = Place(preferred.Position.X,otherTile.End.Y);
        return below.Intersects(otherTile) ? Place(preferred.Position.X,otherTile.Position.Y-size.Y) : below;
    }

    private async Task ShowGauge(BattleActor unit, BattleActor other, int hp, int mp, int nextHP, int nextMP)
    {
        if (hp == nextHP && mp == nextMP) return;
        var bounds = GaugeBounds(unit,other);
        try
        {
            gauge = new(unit,bounds,hp,mp);
            for (int remaining = 4; remaining >= 0; remaining--)
            {
                await Hold(0.05);
                gauge = new(unit,bounds,nextHP + (hp-nextHP)/4*remaining,nextMP + (mp-nextMP)/4*remaining);
            }
            await Hold(unit.Data.Side == 0 ? 0.2 : 0.1);
        }
        finally { gauge = null; QueueRedraw(); }
    }

    private void DrawGauge(Gauge box)
    {
        DrawPanel(box.Bounds);
        var unit = box.Unit;
        var pos = box.Bounds.Position + new Vector2(8,8);
        var font = ThemeDB.FallbackFont;
        var color = unit.Data.Side switch { 0 => Colors.Gold, 1 => Colors.LightGreen, _ => Colors.LightSalmon };
        DrawString(font,pos+new Vector2(0,14),unit.Data.Name,width:71,fontSize:14,modulate:color);
        DrawString(font,pos+new Vector2(72,14),$"Lv{unit.Level,2}",fontSize:14);
        string cls = effects.Engine.TextAt(effects.Engine.IntAt(0x48bea8+4*unit.Data.ClassId));
        DrawString(font,pos+new Vector2(112,14),cls,width:65,fontSize:14);
        Bar(0,box.HP,unit.MaxHP);
        Bar(1,box.MP,unit.MaxMP);
        if (unit.Data.Side != 0) return;
        Bar(2,unit.Experience,100);
        for (int slot = 0; slot < 2; slot++)
        {
            if (unit.Equipment(slot) < 0) continue;
            var icon = pos + new Vector2(16+slot*88,112);
            DrawTexture(equipmentIcons[slot],icon);
            int exp = unit.EquipmentExperience(slot);
            DrawString(font,icon+new Vector2(24,13),exp == 255 ? "MAX" : exp.ToString(),fontSize:13);
        }

        void Bar(int row,int value,int max)
        {
            var origin = pos + new Vector2(8,32+row*24);
            DrawTexture(gaugeIcons[row],origin);
            var bar = new Rect2(origin+new Vector2(32,8),new Vector2(128,8));
            DrawRect(bar,Colors.Black);
            bool full = row == 2 && value == 255;
            int percent = full ? 100 : Math.Clamp(value*100/Math.Max(1,max),0,100);
            int fill = percent*128/100;
            if (fill > 0) DrawTextureRect(gaugeFills[row],new Rect2(bar.Position,new Vector2(fill,8)),true);
            DrawString(font,origin+new Vector2(56,7),full ? "MAX" : $"{value} / {max}",fontSize:11);
        }
    }

    internal bool SkipRewardWait(InputEvent input)
    {
        if (rewardWait == null) return false;
        if (input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right }
            || input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel"))
        {
            rewardWait.TrySetResult();
            return true;
        }
        return false;
    }

    private async Task WaitRewardPage()
    {
        var wait = new TaskCompletionSource();
        var timer = GetTree().CreateTimer(3.0);
        void Finish() => wait.TrySetResult();
        timer.Timeout += Finish;
        rewardWait = wait;
        try { await wait.Task; }
        finally { rewardWait = null; timer.Timeout -= Finish; }
    }

    internal async Task ShowSpoils(BattleSpoils award)
    {
        presenting = true;
        spoils = award;
        wipe = 0;
        showFee = showLoot = false;
        revealedItems = 0;
        try
        {
            for (int i = 1; i <= 8; i++)
            {
                wipe = i/8f;
                await Hold(0.05);
            }
            PlayMusic(7); // Script id 7 selects original CD track 9.
            await Hold(1.0);
            showFee = true;
            await Hold(1.0);
            await WaitRewardPage();
            if (award.Items.Length == 0) return;
            showLoot = true;
            for (int i = 0; i < award.Items.Length; i++)
            {
                await Hold(1.0);
                revealedItems++;
            }
            await Hold(1.0);
            await WaitRewardPage();
        }
        finally { spoils = null; ClearPresentation(); }
    }

    private void DrawSpoils(BattleSpoils award)
    {
        var view = VisibleField;
        float width = view.Size.X*wipe/2;
        var shade = new Color(0,0,0,0.9f);
        DrawRect(new Rect2(view.Position,new Vector2(width,view.Size.Y)),shade);
        DrawRect(new Rect2(view.End.X-width,view.Position.Y,width,view.Size.Y),shade);
        if (wipe < 1) return;
        var center = view.GetCenter();
        if (!showLoot)
        {
            DrawCaption("作战结束",center-new Vector2(0,44),48,Colors.White);
            if (showFee) DrawCaption($"酬金　{award.Gold}",center+new Vector2(0,42),36,Colors.Gold);
            return;
        }
        float gap = Math.Min(92,(view.Size.Y-56)/(award.Items.Length+1));
        float top = center.Y-gap*award.Items.Length/2;
        DrawCaption("战利品",new Vector2(center.X,top),36,Colors.White);
        for (int i = 0; i < revealedItems; i++)
        {
            int id = award.Items[i];
            var rect = new Rect2(center.X-120,top+gap*(i+1)-32,240,48);
            DrawPanel(rect);
            DrawTexture(effects.Item(id),rect.Position+new Vector2(16,8));
            DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(72,30),session!.ItemName(id),fontSize:16);
        }
    }
}
