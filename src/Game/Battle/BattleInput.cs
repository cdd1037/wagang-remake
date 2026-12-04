using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Game;

public partial class Battlefield
{
    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_accept") && board.AdvanceNarration())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (storyScene != null && input.IsActionPressed("ui_cancel"))
        {
            if (townInput != null) townInput.TrySetResult(LeaveTownView);
            else fastStory = true;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (playingOpening && input.IsActionPressed("ui_cancel"))
        {
            skipOpening = true;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (board.AdvanceDuel(input) || board.SkipRewardWait(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!busy && game != null && !game.Stopped && game.Selected != null && input.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Run(Cancel);
        }
    }

    private async Task Cancel()
    {
        if (await CancelCommandTarget()) return;
        pickingSiege = false;
        if (game!.Input is PlayerInput.RepeatAttack or PlayerInput.RepeatMove) { await CompleteAction(); return; }
        game.Cancel();
    }

    private Task StartSiege()
    {
        if (game!.CanSelectSiege())
        {
            game.PickAttack();
            pickingSiege = true;
        }
        return Task.CompletedTask;
    }

    private async Task OnCell(Cell pos, bool right)
    {
        if (game == null || game.Stopped || game.Phase != OpeningPhase.Player) return;
        var actor = game.At(pos);
        if (right)
        {
            if (game.Selected != null) await Cancel();
            else if (actor != null) await Inspect(actor);
            else await EndOrRestart();
            return;
        }
        if (await ResolveCommandTarget(pos)) return;
        switch (game.Input)
        {
            case PlayerInput.SelectUnit:
                if (actor?.Available == true) game.Select(actor);
                else if (actor != null) await Inspect(actor);
                else await ShowTerrain(pos);
                break;
            case PlayerInput.Move:
            case PlayerInput.RepeatMove:
                var mover = game.Selected!;
                bool movingAgain = game.Input == PlayerInput.RepeatMove;
                if (movingAgain && (mover.Status & (8|0x40)) != 0)
                {
                    board.PlaySound(2);
                    await Dialog("移动",(mover.Status & 8) != 0 ? "正处于混乱状态。" : "正处于迷失状态。");
                    await CompleteAction();
                    break;
                }
                var origin = mover.Position;
                var path = game.PickDestination(pos);
                if (path == null) break;
                await board.Walk(mover,path,origin);
                if (movingAgain) await CompleteAction();
                break;
            case PlayerInput.Target:
            case PlayerInput.RepeatAttack:
                if (!game.CanAttack(game.Selected!, actor)) break;
                if (pickingSiege && !game.CanSiege(game.Selected!, actor)) break;
                await Fight(game.Selected!, actor!,pickingSiege);
                pickingSiege = false;
                if (game.Input == PlayerInput.RepeatAttack)
                {
                    await ResolveEvents();
                    if (game.Stopped) return;
                    if (game.Selected is { Available:true } source && game.Actors.Any(t => game.CanAttack(source,t))) break;
                }
                await CompleteAction();
                break;
        }
    }
}
