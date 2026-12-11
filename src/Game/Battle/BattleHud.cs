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
        LayoutMinimap(place:false);
        smallWindow.Show();
        smallWindow.SetWindowsOwner(GetWindow());
        miniature.QueueRedraw();
    }

    private void LayoutMinimap(bool place)
    {
        var owner = GetWindow();
        var workArea = WindowLayout.WorkArea(owner);
        smallWindow.Theme = Theme;
        smallWindow.ContentScaleSize = (Vector2I)miniatureFrame.GetCombinedMinimumSize().Ceil();
        smallWindow.Size = WindowLayout.ClientSize(smallWindow,owner,workArea);
        if (!place) return;

        if (smallWindow.IsEmbedded())
        {
            smallWindow.Position = new(Mathf.Max(0,(int)owner.GetVisibleRect().Size.X-smallWindow.Size.X),0);
            return;
        }

        // The borderless minimap uses its outer top-left on the owner's client edge (wagan.wa 0x44A971).
        var position = owner.Position + new Vector2I(owner.Size.X,0);
        if (workArea.HasArea()) position.X = Mathf.Min(position.X,workArea.End.X-smallWindow.Size.X);
        smallWindow.Position = position;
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
            await ConfirmEndTurn();
            return;
        }
        var actor = ready.FirstOrDefault(unit => unit.Data.Slot > lastReadySlot) ?? ready[0];
        lastReadySlot = actor.Data.Slot;
        FocusCell(actor.Position);
        var center = new Vector2(actor.Position.X*48+24,actor.Position.Y*48+24);
        board.WarpMouse(center);
    }
}
