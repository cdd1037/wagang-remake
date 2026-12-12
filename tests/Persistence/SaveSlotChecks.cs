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
            CheckLoadTabs(SaveSlots.Read(root,false));

            File.WriteAllText(SaveSlots.SlotPath(root,2),"damaged");
            var write = new SaveSlotBrowser(SaveSlots.Read(root,true),true,new(SaveView.Auto,3,42));
            Check(write.View == SaveView.Recent && write.Rows.Length == 4 && write.Rows[0] is { Number:3,Modified:null } &&
                write.Rows.Skip(1).All(s => s.Modified.HasValue && !s.Auto && !s.Quick),
                "ignore invalid tabs, suggest the first gap and keep damaged files occupied");
            write.Show(SaveView.Number);
            Check(write.Rows.Select(s => s.Number).SequenceEqual(Enumerable.Range(1,99)) &&
                write.SelectedIndex == 2 && write.Offset == 42 && write.CanSelect(write.Rows[2]),
                "offer all manual slots and restore the bookmarked empty slot when saving");
            for (int i=3;i<=99;i++) Write(SaveSlots.SlotPath(root,i),0);
            var full = new SaveSlotBrowser(SaveSlots.Read(root,true),true).Rows;
            Check(full.Length == 99 && full.All(s => s.Modified.HasValue),"do not suggest a new slot when full");
        }
        finally { Directory.Delete(root,true); }
    }

    private static void CheckLoadTabs(List<SaveSlot> slots)
    {
        var load = new SaveSlotBrowser(slots,false);
        Check(load.View == SaveView.Recent && load.Rows.Select(s => s.Number).SequenceEqual([0,4,19,0,1]),
            "open on the most recent save by default");
        load.Remember(3,42);
        load.Show(SaveView.Auto);
        Check(load.Rows.Select(s => s.Number).SequenceEqual([0,19]),"order autosaves by time");
        load.Show(SaveView.Quick);
        Check(load.Rows.Single().Quick,"only show the quick save");
        load.Show(SaveView.Recent);
        Check(load.SelectedIndex == 3 && load.Offset == 42 && load.Rows[3].Quick,
            "distinguish quick and automatic slot zero when returning to a tab");

        load.Show(SaveView.Manual);
        Check(load.Rows is [{ Number:1 },{ Number:2,Modified:null },{ Number:3,Modified:null },{ Number:4 }] &&
            !load.CanSelect(load.Rows[1]),"retain gaps without allowing empty slots to load");
        load.Remember(3,63);
        load.Show(SaveView.Recent);

        var reopened = new SaveSlotBrowser(slots,false,load.Position);
        Check(reopened.View == SaveView.Recent && reopened.SelectedIndex == 0 && reopened.Offset == 0,
            "reopen recent at the newest save");
        reopened.Show(SaveView.Manual);
        Check(reopened.SelectedIndex == 3 && reopened.Offset == 63,"persist the manual bookmark across reopen");
        reopened.Reload([]);
        Check(reopened.Rows.Length == 0 && reopened.SelectedIndex == -1,"an empty tab has no selection");
        reopened.Reload(slots);
        Check(reopened.SelectedIndex == 3,"refreshing the slot list restores the manual bookmark");

        var gap = new SaveSlotBrowser(slots,false,new(SaveView.Manual,2,21));
        Check(gap.SelectedIndex == 3 && gap.Offset == 0,"skip empty slots after a bookmarked file disappears");
    }
}
