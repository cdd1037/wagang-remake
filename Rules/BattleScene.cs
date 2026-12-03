namespace Wagang.Rules;

internal enum SceneOp
{
    Say, Reveal, Revive, Move, Retire, Face, Focus, SetAi, SetFlag, ClearFlag, TurnLimit,
    Conditions, Goal, Mark, FlashArea, Choice, FadeToBlack, Victory, Reward, RestoreParty, ResultBonus, Spoils,
    AddVariable, SetVariable, ReadPortrait, WritePortrait, Chronicle, Delay, Music, Action,
    TreasureMark, Sound, Defeat, StageDamage, BattleStart, DuelSetup, DuelEnter, DuelSpeech, DuelStart, DuelAction, DuelDash, DuelWin, DuelClose
}

internal sealed record SceneStep(SceneOp Kind, int Person = -1, int X = -1, int Y = -1,
    int Value = 0, string Text = "", int[]? Items = null);
