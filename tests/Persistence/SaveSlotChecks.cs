using Wagang.Rules;
using static BattleFixture;

internal static class SaveSlotChecks
{
    internal static void Run()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Check(SaveSlots.Read(root,false).Count == 0,"do not list empty load slots");
            Directory.CreateDirectory(Path.Combine(root,"manual"));
            Directory.CreateDirectory(Path.Combine(root,"auto"));
            void Write(string path,int minute)
            {
                CampaignSaveFile.Write(path,new(3,"城镇"),writer => writer.Write(1));
                File.SetLastWriteTimeUtc(path,new DateTime(2026,1,1,0,minute,0,DateTimeKind.Utc));
            }
            Write(SaveSlots.SlotPath(root,0),2);
            Write(SaveSlots.SlotPath(root,1),1);
            Write(SaveSlots.SlotPath(root,4),4);
            Write(Path.Combine(root,"auto","SV00.wgb"),5);
            Write(Path.Combine(root,"auto","SV19.wgb"),3);
            var load = SaveSlots.Read(root,false);
            Check(SaveSlots.Visible(load,SaveView.Recent).Select(s => s.Number).SequenceEqual([0,4,19,0,1]) &&
                SaveSlots.Visible(load,SaveView.Auto).Select(s => s.Number).SequenceEqual([0,19]) &&
                SaveSlots.Visible(load,SaveView.Quick).Single().Quick &&
                SaveSlots.Visible(load,SaveView.Manual).ToArray() is
                    [{ Number:1 },{ Number:2,Modified:null },{ Number:3,Modified:null },{ Number:4 }],
                "order saves by time, separate quick and automatic slot zero, and retain manual numbers");
            File.WriteAllText(SaveSlots.SlotPath(root,2),"damaged");
            var write = SaveSlots.Read(root,true);
            var recent = SaveSlots.Visible(write,SaveView.Recent,writing:true).ToArray();
            Check(recent.Length == 4 && recent[0] is { Number:3,Modified:null } &&
                recent.Skip(1).All(s => s.Modified.HasValue && !s.Auto && !s.Quick) &&
                SaveSlots.Visible(write,SaveView.Number).Select(s => s.Number).SequenceEqual(Enumerable.Range(1,99)),
                "suggest the first gap, keep damaged files occupied, and offer all 99 manual numbers");
            for (int i=3;i<=99;i++) Write(SaveSlots.SlotPath(root,i),0);
            var full = SaveSlots.Visible(SaveSlots.Read(root,true),SaveView.Recent,writing:true).ToArray();
            Check(full.Length == 99 && full.All(s => s.Modified.HasValue),"do not suggest a new slot when full");
        }
        finally { Directory.Delete(root,true); }
    }
}
