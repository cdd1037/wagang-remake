using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Game;

public partial class GameShell
{
    private bool ChangeGameSpeed(InputEvent input,Viewport receiver)
    {
        if (input is not InputEventKey { Pressed:true, Echo:false, CtrlPressed:false, AltPressed:false,
            ShiftPressed:false, MetaPressed:false } key) return false;

        int speed = key.Keycode switch
        {
            Key.Key1 or Key.Kp1 => 1,
            Key.Key2 or Key.Kp2 => 2,
            Key.Key3 or Key.Kp3 => 3,
            Key.Key4 or Key.Kp4 => 4,
            Key.Z => SuperSpeedOption,
            _ => -1
        };
        if (speed < 0) return false;

        receiver.SetInputAsHandled();
        SelectGameSpeed(speed);
        return true;
    }

    public override void _Input(InputEvent input)
    {
        if (HandleAssistanceInput(input,GetWindow())) return;
        if (ChangeGameSpeed(input,GetViewport())) return;
        if (messages.HandleKeyboard(input)) return;
        HandleBattleOverlayInput(input);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_accept") && board.AdvanceNarration())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (storyScene != null && input.IsActionPressed("ui_cancel"))
        {
            if (!townReport)
            {
                if (townInput != null) townInput.TrySetResult(LeaveTownView);
                else fastStory = true;
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (playingIntroduction && input.IsActionPressed("ui_cancel"))
        {
            skipIntroduction = true;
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
        var selected = game.Selected;
        if (game.Input == PlayerInput.PreviewRange) board.PlaySound(1);
        game.Cancel();
        if (selected != null && game.Selected == null)
        {
            board.QueueRedraw();
            await ResolveEvents(selected);
        }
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
        if (game == null || game.Stopped || game.Phase != BattlePhase.Player) return;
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
                if (actor != null)
                {
                    board.PlaySound(0);
                    game.Select(actor);
                    officerWindow?.Follow(actor);
                }
                else await ShowTerrain(pos);
                break;
            case PlayerInput.PreviewRange:
                var preview = game.Selected!;
                string refusal = preview switch
                {
                    { Data.Slot: >= 35 } or { AiMode: not 7 } => "这是非受控部队",
                    _ when (game.LiveField(preview,31).GetValueOrDefault() & 0x80) != 0 => "这是非受控部队",
                    _ when (preview.Status & 8) != 0 => "正处于混乱状态。",
                    _ when (preview.Status & 0x40) != 0 => "正处于迷失状态。",
                    _ => "已经行动完毕。"
                };
                board.PlaySound(2);
                await Dialog("移动",refusal);
                game.Cancel();
                board.QueueRedraw();
                await ResolveEvents(preview);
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
