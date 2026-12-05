using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Game;

public partial class GameShell
{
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
        var ready=game!.Actors.Where(a=>a.Available).ToArray();
        if (ready.Length==0 || game.Stopped)
        {
            if (game.Stopped) return;
            await Dialog("检索未执行部队","没有可以行动的部队。");
            await EndOrRestart();
            return;
        }
        readyIndex=(readyIndex+1)%ready.Length;
        var actor=ready[readyIndex];
        FocusCell(actor.Position);
        var center=new Vector2(actor.Position.X*48+24,actor.Position.Y*48+24);
        board.WarpMouse(center);
    }
}
