using System.Collections.Generic;

namespace Wagang.Rules;

internal sealed record ChronicleEntry(int Id,byte Category,string Text)
{
    internal static ChronicleEntry FromScript(int category,string text)
    {
        int digits = 0;
        while (digits < text.Length && char.IsAsciiDigit(text[digits])) digits++;
        int id = int.TryParse(text[..digits],out int parsed) ? parsed : -1;
        return new(id,(byte)category,text[digits..]);
    }

    internal void ApplyTo(List<ChronicleEntry> records)
    {
        if (Category != 255) { records.Add(this); return; }
        int index = Id < 0 ? -1 : records.FindIndex(e => e.Id == Id);
        if (index < 0) return;
        if (Text.Length == 0) records.RemoveAt(index);
        else records[index] = this with { Category = records[index].Category };
    }
}

internal enum SceneOp
{
    Say, Reveal, Revive, Move, Retire, Face, Focus, SetAi, SetFlag, ClearFlag, TurnLimit,
    Conditions, Goal, FlashArea, Choice, FadeFromBlack, FadeToBlack, Victory, Reward, RestoreParty, ResultBonus, Spoils,
    Chronicle, Delay, Music, Action, Notice, Information, FinishAttack,
    ChangeTerrain, DrawTerrainPatch, CellEffect, Sound, TerrainSound, TerrainDelay, SoundDelay, Defeat, StageDamage, BattleMapCard, BattleStart, DuelSetup, DuelEnter, DuelSpeech, DuelStart, DuelAction, DuelBlow, DuelSpecial, DuelWin, DuelClose
}

internal readonly record struct TerrainEdit(byte Patch,byte Terrain,bool Undo,bool WriteOnUndo);

internal sealed record SceneStep(SceneOp Kind, int Person = -1, int X = -1, int Y = -1,
    int Value = 0, string Text = "", int[]? Items = null,TerrainEdit? TerrainEdit = null,
    int ItemLevel = 0,BattleSpoils? Spoils = null);
