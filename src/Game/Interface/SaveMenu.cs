using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly string SaveFolder = UserData.GetPath("saves");
    private static readonly string AutosaveFolder = SaveFolder.PathJoin("auto");
    private readonly record struct SaveSelection(string File,int? Slot = null,bool Original = false);
    private readonly AutosaveRotation autosave = new();

    private async Task SaveCampaign()
    {
        try
        {
            var point = storyScene == null ? SavePoint.Battle : SavePoint.Town;
            if (await PickSaveSlot(point) is not {} selected) return;
            string path = ProjectSettings.GlobalizePath(selected.File);
            if (selected.Slot is int slot && File.Exists(path) &&
                !await Dialog("保存进度",$"覆盖 No.{slot} 的保存进度吗？",true)) return;
            game!.Save(path,point,ignoreSaveRestrictions);
            await Dialog("保存进度",$"已保存到 {Path.GetFileName(path)}。");
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            await Dialog("保存失败",ex.Message);
        }
    }

    private async Task<CampaignSession?> PickCampaignToLoad()
    {
        try
        {
            while (await PickSaveSlot() is {} selected)
            {
                if (selected.Original)
                {
                    try { await ImportOriginalSaves(); }
                    catch (Exception ex) when (IsSaveError(ex)) { await Dialog("导入失败",ex.Message); }
                    continue;
                }
                var saved = CampaignSession.LoadSave(directory,ProjectSettings.GlobalizePath(selected.File),rerollOnLoad);
                if ((storyScene != null || game is { Stopped:false }) &&
                    !await Dialog("读取进度",$"读取「{saved.Session.SummarizeSave(saved.Point).Description}」？当前未保存的进度将被替换。",true)) return null;
                return saved.Session;
            }
            return null;
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            await Dialog("读取失败",ex.Message);
            return null;
        }
    }

    private async Task ImportOriginalSaves()
    {
        string source = Path.GetFullPath(OriginalFiles.SaveDirectory(directory));
        var batch = new OriginalSaveBatch(source,ProjectSettings.GlobalizePath(UserData.Root));
        string quick = batch.IncludesQuickSave ? "，包括 0 号快存" : "";
        string prompt = $"{source}\n" + (batch.Count > 0 ? $"按原编号导入 {batch.Count} 个存档{quick}。\n" : "未找到编号存档，仅导入系统记录。\n") +
            (batch.HasRecords ? "合并图鉴和结局。原版部分结局标记与设置共用，可能有误差。\n" : "未找到 Niuniu.wa，保留现有图鉴和结局。\n") +
            (batch.Conflicts > 0 ? $"将覆盖 {batch.Conflicts} 个同号手动档，不备份。" : "") + "确认导入？";
        if (!await Dialog("导入原版全部存档",prompt,true)) return;

        var window = new Window { Visible = false, Exclusive = true, Transient = true, Borderless = true, Theme = Theme };
        AddChild(window);
        var status = new Label { Text = "正在导入原版存档…", HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center };
        var panel = new PanelContainer();
        window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddChild(status);
        window.PopupCenteredOnOwner(new(280,64));
        OriginalImportResult result;
        try
        {
            var progress = new Progress<int>(done =>
            {
                if (IsInstanceValid(window) && window.Visible) status.Text = $"正在导入原版存档…  {done} / {batch.Count}";
            });
            result = await Task.Run(() => batch.Run(directory,progress));
        }
        finally { window.Hide(); window.QueueFree(); }

        string summary = batch.Count > 0 ? $"已导入 {result.Imported} / {batch.Count} 个存档。" : "";
        summary += result.Added is {} added ? $"新增宝物图鉴 {added.Treasures} 条，结局 {added.Endings} 个。"
            : batch.HasRecords ? "图鉴和结局未导入。" : "未找到 Niuniu.wa，保留现有图鉴和结局。";
        if (result.Errors.Count > 0)
        {
            summary += $"\n跳过 {result.Errors.Count} 项，原有文件保留。\n{result.Errors[0]}";
            try
            {
                string log = ProjectSettings.GlobalizePath(UserData.GetPath("导入失败.txt"));
                File.WriteAllLines(log,result.Errors);
                summary += $"\n失败清单已写入 {log}";
            }
            catch (Exception ex) when (IsSaveError(ex)) { summary += $"\n未能写入失败清单。{ex.Message}"; }
        }
        await Dialog("导入完成",summary);
    }

    private static bool IsSaveError(Exception error) => IsCampaignDataError(error) || error is InvalidOperationException;

    private async Task ApplyCampaignLoad(CampaignSession saved)
    {
        if (townInput != null)
        {
            townInput.TrySetResult(new(Load:saved));
            return;
        }
        if (UserData.IsBattleTest)
        {
            await LoadBattleTestSave(saved);
            return;
        }
        await ApplyCampaignExit(await ContinueCampaign(saved));
    }

    private static string SlotPath(string folder,int slot) =>
        ProjectSettings.GlobalizePath($"{folder}/SV{slot:D2}.wgb");

    private void RequestQuickSave(bool writing)
    {
        if (townInput != null && !townReport) _ = QuickCampaignSave(writing);
        else if (!busy && game != null) Run(() => QuickCampaignSave(writing));
        else ShowAssistanceNotice("请在当前演出或操作结束后再存读档。");
    }

    private CampaignSession? ReadQuickCampaignSave()
    {
        string path = SlotPath(SaveFolder,0);
        try
        {
            if (File.Exists(path)) return CampaignSession.LoadSave(directory,path,rerollOnLoad).Session;
            ShowAssistanceNotice("手动 0 号档为空。");
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            ShowAssistanceNotice($"快读失败：{ex.Message}");
        }
        return null;
    }

    private async Task QuickCampaignSave(bool writing)
    {
        if (!writing)
        {
            if (ReadQuickCampaignSave() is {} saved) await ApplyCampaignLoad(saved);
            return;
        }
        try
        {
            string path = SlotPath(SaveFolder,0);
            var point = townInput != null ? SavePoint.Town : SavePoint.Battle;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            game!.Save(path,point,ignoreSaveRestrictions);
            ShowAssistanceNotice("已快速存档到手动 0 号档。");
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            ShowAssistanceNotice($"快存失败：{ex.Message}");
        }
    }

    private static (string Level,string Description) ReadSaveSummary(string path)
    {
        try
        {
            var summary = CampaignSaveFile.ReadSummary(path);
            return (summary.LeaderLevel is int level ? $"Lv.{level,2}" : "",summary.Description);
        }
        catch (Exception ex) when (IsCampaignDataError(ex))
        {
            return ("",ex.Message);
        }
    }

    private async Task<string?> PickNamedSave(Window owner,SavePoint? writeAt)
    {
        bool writing = writeAt.HasValue;
        bool useEditorData = UserData.IsEditor && !UserData.IsBattleTest;
        var picker = new FileDialog
        {
            Title = writing ? "保存进度" : "选择存档文件",
            Access = useEditorData ? FileDialog.AccessEnum.Userdata : FileDialog.AccessEnum.Filesystem,
            FileMode = writing ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = ["*.wgb ; 战役存档"], Transient = true, Exclusive = true
        };
        var chosen = new TaskCompletionSource<string?>();
        picker.FileSelected += path => chosen.TrySetResult(path);
        picker.Canceled += () => chosen.TrySetResult(null);
        picker.CloseRequested += () => chosen.TrySetResult(null);
        owner.AddChild(picker);
        if (!useEditorData) picker.RootSubfolder = ProjectSettings.GlobalizePath(UserData.Root);
        picker.CurrentDir = SaveFolder;
        if (writing) picker.CurrentFile = writeAt == SavePoint.Town
            ? $"R_{storyScene!.Progress.ScriptNumber/2:D2}-城镇{storyScene.Progress.Scene+1:D2}.wgb"
            : game!.Outcome == BattleOutcome.Victory ? $"{game.BattleLabel}-过关.wgb" : $"{game.BattleLabel}-回合{game.Turn:D2}.wgb";
        picker.PopupCenteredOnOwner((Vector2I)(GetWindow().GetVisibleRect().Size*0.7f));
        try { return await chosen.Task; }
        finally { picker.Hide(); picker.QueueFree(); }
    }

    private async Task<SaveSelection?> PickSaveSlot(SavePoint? writeAt = null)
    {
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(SaveFolder));
        bool writing = writeAt.HasValue;
        var art = interfaceArt!;
        var layout = art.Layout(writing ? 338 : 337);
        var listExtension = new Vector2(0,170);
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
            if (await PickNamedSave(window,writeAt) is {} file) answer.TrySetResult(new(file));
            else if (writing) Cancel();
        };
        if (!writing && !UserData.IsBattleTest)
        {
            var import = layout.Place(layout.Bounds(2) with { X = 62,Width = 88 },new Button { Text = "导入原版全部存档" });
            import.Position += listExtension;
            import.Pressed += () => answer.TrySetResult(new("",Original:true));
        }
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
                var row = DialogLayout.AddReportRow(root,count++);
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
            var summaries = await Task.Run(() => occupied.TakeWhile(_ => !answer.Task.IsCompleted)
                .Select(slot => (slot.Row, Summary: ReadSaveSummary(slot.Path))).ToArray());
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
