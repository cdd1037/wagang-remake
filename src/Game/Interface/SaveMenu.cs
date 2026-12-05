using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private const string SaveFolder = "user://saves";
    private const string AutosaveFolder = SaveFolder+"/auto";
    private readonly record struct SaveSelection(string File,int? Slot = null);
    private readonly AutosaveRotation autosave = new();

    private async Task ChooseCampaignSave(bool writing,bool fromTitle = false)
    {
        try
        {
            var point = storyScene == null ? SavePoint.Battle : SavePoint.Town;
            Directory.CreateDirectory(ProjectSettings.GlobalizePath(SaveFolder));
            if (await PickSaveSlot(writing,point) is not {} selected) return;
            string path = ProjectSettings.GlobalizePath(selected.File);
            if (writing && selected.Slot is int slot && File.Exists(path) &&
                !await Dialog("保存进度",$"覆盖 No.{slot} 的保存进度吗？",true)) return;
            if (writing)
            {
                game!.Save(path,point,ignoreSaveRestrictions);
                await Dialog("保存进度",$"已保存到 {Path.GetFileName(path)}。");
                return;
            }
            var saved = CampaignSession.LoadSave(directory,path,rerollOnLoad);
            if (!fromTitle && (point == SavePoint.Town || game is { Stopped:false }) &&
                !await Dialog("读取进度",$"读取「{SaveDescription(saved)}」？当前未保存的进度将被替换。",true)) return;
            await ApplyCampaignLoad(saved,fromTitle);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            await Dialog(writing ? "保存失败" : "读取失败",ex.Message);
        }
    }

    private async Task ApplyCampaignLoad(LoadedCampaign saved,bool fromTitle)
    {
        if (townInput != null)
        {
            pendingTownLoad = saved;
            townInput.TrySetResult(LeaveTownView);
            return;
        }
        if (await RestoreCampaign(saved) != StoryExit.Title) return;
        if (fromTitle)
        {
            game = null;
            ShowView(GameView.Title);
        }
        else await OpenTitle(directory);
    }

    private static string SlotPath(string folder,int slot) =>
        ProjectSettings.GlobalizePath($"{folder}/SV{slot:D2}.wgb");

    private void RequestQuickSave(bool writing)
    {
        if (townInput != null && !townReport) _ = QuickCampaignSave(writing);
        else if (!busy && game != null) Run(() => QuickCampaignSave(writing));
        else ShowAssistanceNotice("请在当前演出或操作结束后再存读档。");
    }

    private async Task QuickCampaignSave(bool writing,bool fromTitle = false)
    {
        string path = SlotPath(SaveFolder,0);
        try
        {
            if (writing)
            {
                var point = townInput != null ? SavePoint.Town : SavePoint.Battle;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                game!.Save(path,point,ignoreSaveRestrictions);
                ShowAssistanceNotice("已快速存档到手动 0 号档。");
            }
            else
            {
                if (!File.Exists(path)) { ShowAssistanceNotice("手动 0 号档为空。"); return; }
                await ApplyCampaignLoad(CampaignSession.LoadSave(directory,path,rerollOnLoad),fromTitle);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            ShowAssistanceNotice($"{(writing ? "快存失败" : "快读失败")}：{ex.Message}");
        }
    }

    private static string SaveDescription(LoadedCampaign saved)
    {
        var session = saved.Session;
        if (saved.Point == SavePoint.Battle)
            return session.Outcome == BattleOutcome.Victory ? $"{session.BattleLabel} · 战果" : $"{session.BattleLabel} · 第 {session.Turn} 回合";
        var story = session.Story;
        string location = string.IsNullOrWhiteSpace(story.View?.Place) ? $"R_{(story.NextFile ?? story.ScriptNumber)/2:D2}" : story.View.Place;
        return $"{location} · 城镇";
    }

    private static (string Level,string Description) ReadSaveSummary(string directory,string path)
    {
        try
        {
            var saved = CampaignSession.LoadSave(directory,path);
            int level = saved.Session.Actor(saved.Session.Setup.LeaderId).Level;
            return ($"Lv.{level,2}",SaveDescription(saved));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return ("",ex.Message);
        }
    }

    private async Task<string?> PickNamedSave(Window owner,bool writing,SavePoint point)
    {
        var picker = new FileDialog
        {
            Title = writing ? "保存进度" : "选择存档文件",
            Access = FileDialog.AccessEnum.Userdata,
            FileMode = writing ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = ["*.wgb ; 战役存档"], Transient = true, Exclusive = true
        };
        var chosen = new TaskCompletionSource<string?>();
        picker.FileSelected += path => chosen.TrySetResult(path);
        picker.Canceled += () => chosen.TrySetResult(null);
        picker.CloseRequested += () => chosen.TrySetResult(null);
        owner.AddChild(picker);
        picker.CurrentDir = SaveFolder;
        if (writing) picker.CurrentFile = point == SavePoint.Town
            ? $"R_{storyScene!.Progress.ScriptNumber/2:D2}-城镇{storyScene.Progress.Scene+1:D2}.wgb"
            : game!.Outcome == BattleOutcome.Victory ? $"{game.BattleLabel}-过关.wgb" : $"{game.BattleLabel}-回合{game.Turn:D2}.wgb";
        picker.PopupCenteredOnOwner((Vector2I)(GetWindow().GetVisibleRect().Size*0.7f));
        try { return await chosen.Task; }
        finally { picker.Hide(); picker.QueueFree(); }
    }

    private async Task<SaveSelection?> PickSaveSlot(bool writing,SavePoint point)
    {
        var art = interfaceArt!;
        var layout = art.Layout(writing ? 338 : 337);
        var listExtension = new Vector2(0,writing ? 0 : 170);
        layout.Size += listExtension;
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme);
        var answer = new TaskCompletionSource<SaveSelection?>();
        void Cancel() => answer.TrySetResult(null);
        layout.Button(2,Cancel).Position += listExtension;
        var browse = layout.Place(layout.Bounds(2) with { X = 4 },new Button { Text = "选择文件…" });
        browse.Position += listExtension;
        browse.Pressed += async () =>
        {
            if (await PickNamedSave(window,writing,point) is {} file) answer.TrySetResult(new(file));
            else if (writing) Cancel();
        };
        window.CloseRequested += Cancel;
        window.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { window.SetInputAsHandled(); Cancel(); } };
        const int timestampColumn = 3;
        var list = layout.Place(layout.Bounds(1487),new Tree { Columns = writing ? 3 : 4,HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,ScrollHorizontalEnabled = false });
        list.Size += listExtension;
        StyleReport(list);
        void FitColumn(int column,string sample)
        {
            float width = Theme.DefaultFont.GetStringSize(sample,fontSize:Theme.DefaultFontSize).X;
            list.SetColumnExpand(column,false);
            list.SetColumnCustomMinimumWidth(column,12+Mathf.CeilToInt(width));
        }
        for (int i=0;i<2;i++) FitColumn(i,art.Engine.TextAt(0x48b518+8*i));
        if (!writing) FitColumn(timestampColumn,"8888-88-88 88:88:88");

        var root = list.CreateItem();
        var occupied = new List<(TreeItem Row,string Path)>();
        void AddSection(string title)
        {
            var row = list.CreateItem(root);
            row.SetText(0,title);
            row.SetExpandRight(0,true);
            row.SetTextAlignment(0,HorizontalAlignment.Center);
            for (int col=0;col<list.Columns;col++)
            {
                row.SetSelectable(col,false);
                row.SetCustomBgColor(col,new Color("dce3df"));
            }
        }
        void AddSlots(string folder,int slots,bool showEmpty)
        {
            string unused = art.Engine.TextAt(0x48b528);
            int count = 0;
            for (int i=0;i<slots;i++)
            {
                var file = new FileInfo(SlotPath(folder,i));
                bool exists = file.Exists;
                if (!showEmpty && !exists) continue;
                var row = list.CreateItem(root);
                row.SetText(0,$"No.{i,2}");
                row.SetText(2,exists ? file.Name : unused);
                row.SetSelectable(0,writing || exists);
                row.SetMetadata(0,i);
                row.SetMetadata(1,file.FullName);
                if (!writing)
                {
                    row.SetTextOverrunBehavior(2,TextServer.OverrunBehavior.TrimEllipsis);
                    row.SetTextAlignment(timestampColumn,HorizontalAlignment.Center);
                    if (exists) row.SetText(timestampColumn,file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
                }
                if (exists) occupied.Add((row,file.FullName));
                StripeRow(list,row,count++);
            }
            if (count == 0)
            {
                var empty = list.CreateItem(root);
                empty.SetText(2,"暂无手动槽位存档");
                empty.SetSelectable(0,false);
            }
        }
        if (!writing)
        {
            AddSection("自动存档");
            AddSlots(AutosaveFolder,AutosaveRotation.SlotCount,showEmpty:true);
            AddSection("手动存档");
        }
        AddSlots(SaveFolder,100,showEmpty:writing);
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button == MouseButton.Left && row.IsSelectable(0))
                answer.TrySetResult(new(row.GetMetadata(1).AsString(),row.GetMetadata(0).AsInt32()));
        });
        async Task ReadSummaries()
        {
            if (occupied.Count == 0) return;
            string original = directory;
            var summaries = await Task.Run(() => occupied.TakeWhile(_ => !answer.Task.IsCompleted)
                .Select(slot => (slot.Row, Summary: ReadSaveSummary(original,slot.Path))).ToArray());
            if (answer.Task.IsCompleted) return;
            foreach (var (row,summary) in summaries)
            {
                row.SetText(1,summary.Level);
                row.SetText(2,summary.Description);
                if (!writing) row.SetTooltipText(2,summary.Description);
            }
        }
        try
        {
            // Show the load list with its descriptions already in place on the first frame.
            if (!writing) await ReadSummaries();
            window.PopupCenteredOnOwner();
            list.GrabFocus();
            if (writing) _ = ReadSummaries();
            return await answer.Task;
        }
        finally { window.Hide(); window.QueueFree(); }
    }
}
