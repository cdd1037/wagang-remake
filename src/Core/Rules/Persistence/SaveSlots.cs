using System;
using System.Collections.Generic;
using System.IO;

namespace Wagang.Rules;

internal sealed record SaveSlot(int Number,bool Auto,string Path,DateTime? Modified,SaveSummary Summary)
{
    internal bool Quick => !Auto && Number == 0;
    internal string Label => Auto ? $"自动 {Number:D2}" : Quick ? "快存 00" : $"手动 {Number:D2}";
}

internal static class SaveSlots
{
    internal static string SlotPath(string folder,int number) => number == 0
        ? Path.Combine(folder,"quick.wgb") : Path.Combine(folder,"manual",$"SV{number:D2}.wgb");

    internal static SaveSummary Summary(string path)
    {
        try { return CampaignSaveFile.ReadSummary(path); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            // An unreadable file still occupies its slot and must never be offered as a new save.
            return new(null,ex.Message);
        }
    }

    internal static List<SaveSlot> Read(string folder,bool writing)
    {
        var slots = new List<SaveSlot>();
        void Add(int number,string path,bool automatic)
        {
            var file = new FileInfo(path);
            if (file.Exists)
                slots.Add(new(number,automatic,path,file.LastWriteTime,Summary(path)));
            else if (!automatic && number > 0)
                slots.Add(new(number,false,path,null,new(null,"空档位")));
        }
        for (int i=writing ? 1 : 0;i<100;i++) Add(i,SlotPath(folder,i),false);
        if (!writing)
        {
            // Preserve gaps between manual numbers without showing unused trailing slots.
            int end = slots.FindLastIndex(slot => slot.Modified.HasValue)+1;
            slots.RemoveRange(end,slots.Count-end);
            for (int i=0;i<AutosaveRotation.SlotCount;i++) Add(i,Path.Combine(folder,"auto",$"SV{i:D2}.wgb"),true);
        }
        return slots;
    }
}
