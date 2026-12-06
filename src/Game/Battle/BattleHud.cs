using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Game;

public partial class GameShell
{
    private int readyTurn, lastReadySlot = -1;

    private void OpenMinimap()
    {
        if (chromeArt==null) return;
        if (smallWindow.Visible) { smallWindow.GrabFocus(); return; }
        smallWindow.Theme = Theme;
        smallWindow.ContentScaleSize = (Vector2I)miniatureFrame.GetCombinedMinimumSize().Ceil();
        smallWindow.ShowAtTopRight(scroll,new(8,30));
        smallWindow.SetWindowsOwner(GetWindow());
        miniature.QueueRedraw();
    }

    private bool ShowChoiceMinimap()
    {
        bool visible=smallWindow.Visible;
        OpenMinimap();
        return visible;
    }

    private void RestoreChoiceMinimap(bool wasVisible)
    {
        if (!wasVisible) smallWindow.Hide();
    }

    private async Task FindReadyUnit()
    {
        var battle = game!;
        if (battle.Stopped) return;
        if (readyTurn != battle.Turn)
        {
            readyTurn = battle.Turn;
            lastReadySlot = -1;
        }
        var ready = battle.UnitsAwaitingOrders.OrderBy(unit => unit.Data.Slot).ToArray();
        if (ready.Length == 0)
        {
            if (battle.HasUnactedPlayerUnits)
            {
                await Dialog("检索未执行部队","还有未行动部队，但当前因混乱或迷失无法下令。");
                return;
            }
            await Dialog("检索未执行部队","没有可以行动的部队。");
            await EndOrRestart();
            return;
        }
        var actor = ready.FirstOrDefault(unit => unit.Data.Slot > lastReadySlot) ?? ready[0];
        lastReadySlot = actor.Data.Slot;
        FocusCell(actor.Position);
        var center = new Vector2(actor.Position.X*48+24,actor.Position.Y*48+24);
        board.WarpMouse(center);
    }
}
