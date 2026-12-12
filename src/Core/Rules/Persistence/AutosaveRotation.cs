using System.IO;

namespace Wagang.Rules;

internal sealed class AutosaveRotation
{
    internal const int SlotCount = 20;
    private int nextSlot;

    internal void SavePlayerPhase(CampaignSession battle,string folder)
    {
        if (!battle.CanAutosave || battle.AwaitingProgressAfterLoad) return;
        Directory.CreateDirectory(folder);
        battle.Save(Path.Combine(folder,$"SV{nextSlot:D2}.wgb"));
        nextSlot = (nextSlot+1)%SlotCount;
    }
}
