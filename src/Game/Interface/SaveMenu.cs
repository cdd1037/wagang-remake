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
    private enum SaveAction { Cancel, Select, Browse, Import }
    private readonly record struct SaveCursor(int Number,bool Auto,int Offset);
    private readonly AutosaveRotation autosave = new();

    private Task SaveCampaign() => ShowSaveMenu(storyScene == null ? SavePoint.Battle : SavePoint.Town);

    private Task<CampaignSession?> PickCampaignToLoad() => ShowSaveMenu(null);

    private async Task<CampaignSession?> ShowSaveMenu(SavePoint? writeAt)
    {
        try
        {
            Directory.CreateDirectory(ProjectSettings.GlobalizePath(SaveFolder));
            var slots = await ReadSaveSlots(writeAt.HasValue);
            return await PickSaveSlot(writeAt,slots);
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            await Dialog(writeAt.HasValue ? "保存失败" : "读取失败",ex.Message);
            return null;
        }
    }

    private async Task<bool> ImportOriginalSaves(Window owner)
    {
        string source = Path.GetFullPath(OriginalFiles.SaveDirectory(directory));
        var batch = new OriginalSaveBatch(source,ProjectSettings.GlobalizePath(UserData.Root));
        string quick = batch.IncludesQuickSave ? "，包括 0 号快存" : "";
        string prompt = $"{source}\n" + (batch.Count > 0 ? $"按原编号导入 {batch.Count} 个存档{quick}。\n" : "未找到编号存档，仅导入系统记录。\n") +
            (batch.HasRecords ? "合并图鉴和结局。原版部分结局标记与设置共用，可能有误差。\n" : "未找到 Niuniu.wa，保留现有图鉴和结局。\n") +
            (batch.Conflicts > 0 ? $"将覆盖 {batch.Conflicts} 个同号存档，不备份。" : "") + "确认导入？";
        if (!await Dialog("导入原版全部存档",prompt,true,owner:owner,acceptText:"确认导入",rightClickCancels:true)) return false;

        var window = new Window { Visible = false, Exclusive = true, Transient = true, Borderless = true, Theme = Theme };
        owner.AddChild(window);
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
        await Dialog("导入完成",summary,owner:owner);
        return true;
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

    private static string QuickSavePath => SaveSlots.SlotPath(ProjectSettings.GlobalizePath(SaveFolder),0);

    private void RequestQuickSave(bool writing)
    {
        if (townInput != null && !townReport) _ = QuickCampaignSave(writing);
        else if (!busy && game != null) Run(() => QuickCampaignSave(writing));
        else ShowAssistanceNotice("请在当前演出或操作结束后再存读档。");
    }

    private CampaignSession? ReadQuickCampaignSave()
    {
        string path = QuickSavePath;
        try
        {
            if (File.Exists(path)) return CampaignSession.LoadSave(directory,path,rerollOnLoad).Session;
            ShowAssistanceNotice("暂无快速存档。");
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
            string path = QuickSavePath;
            var point = townInput != null ? SavePoint.Town : SavePoint.Battle;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            game!.Save(path,point,ignoreSaveRestrictions);
            ShowAssistanceNotice("已快速存档。");
        }
        catch (Exception ex) when (IsSaveError(ex))
        {
            ShowAssistanceNotice($"快存失败：{ex.Message}");
        }
    }

    private static Task<List<SaveSlot>> ReadSaveSlots(bool writing)
    {
        string folder = ProjectSettings.GlobalizePath(SaveFolder);
        return Task.Run(() => SaveSlots.Read(folder,writing));
    }

    private static string SaveTime(DateTime time,DateTime today)
    {
        string format = time.Date == today ? "今天 HH:mm" : time.Date == today.AddDays(-1) ? "昨天 HH:mm" :
            time.Year == today.Year ? "MM-dd HH:mm" : "yyyy-MM-dd HH:mm";
        return time.ToString(format,CultureInfo.InvariantCulture);
    }

    private async Task<string?> PickNamedSave(Window owner,SavePoint? writeAt)
    {
        bool writing = writeAt.HasValue;
        var picker = new FileDialog
        {
            ModeOverridesTitle = false,
            Title = writing ? "保存进度" : "选择存档文件",
            UseNativeDialog = true,
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = writing ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = ["*.wgb ; 战役存档"], Transient = true, Exclusive = true
        };
        // Let the native dialog restore focus to the slot window before a selection closes it.
        var chosen = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        picker.FileSelected += path => chosen.TrySetResult(path);
        picker.Canceled += () => chosen.TrySetResult(null);
        picker.CloseRequested += () => chosen.TrySetResult(null);
        owner.AddChild(picker);
        picker.CurrentDir = ProjectSettings.GlobalizePath(SaveFolder);
        if (writing) picker.CurrentFile = writeAt == SavePoint.Town
            ? $"R_{storyScene!.Progress.ScriptNumber/2:D2}-城镇{storyScene.Progress.Scene+1:D2}.wgb"
            : game!.Outcome == BattleOutcome.Victory ? $"{game.BattleLabel}-过关.wgb" : $"{game.BattleLabel}-回合{game.Turn:D2}.wgb";
        picker.PopupCenteredOnOwner((Vector2I)(GetWindow().GetVisibleRect().Size*0.7f));
        try { return await chosen.Task; }
        finally { picker.Hide(); picker.QueueFree(); }
    }

    private static (SaveView View,SaveCursor Cursor) ReadSaveMenuState(bool writing)
    {
        using var config = ReadSettings();
        string section = writing ? "save_menu" : "load_menu";
        string tab = config.GetValue(section,"tab","").AsString();
        SaveView view = tab switch
        {
            nameof(SaveView.Number) when writing => SaveView.Number,
            nameof(SaveView.Manual) when !writing => SaveView.Manual,
            nameof(SaveView.Auto) when !writing => SaveView.Auto,
            nameof(SaveView.Quick) when !writing => SaveView.Quick,
            _ => SaveView.Recent
        };
        return (view,new(config.GetValue(section,"slot",0).AsInt32(),false,config.GetValue(section,"offset",0).AsInt32()));
    }

    private static void WriteSaveMenuState(bool writing,SaveView view,SaveCursor cursor)
    {
        using var config = ReadSettings();
        string section = writing ? "save_menu" : "load_menu";
        config.SetValue(section,"tab",view.ToString());
        config.SetValue(section,"slot",cursor.Number);
        config.SetValue(section,"offset",cursor.Offset);
        if (config.Save(SettingsFile) != Error.Ok) GD.PushWarning("无法保存存读档窗口位置。");
    }

    private static void PopulateSaveRows(Tree list,SaveSlot[] visible,SaveView view)
    {
        list.Clear();
        var root = list.CreateItem();
        DateTime today = DateTime.Today;
        foreach (var slot in visible)
        {
            var row = root.CreateChild();
            bool create = !slot.Modified.HasValue && view == SaveView.Recent;
            bool disabled = !slot.Modified.HasValue && view == SaveView.Manual;
            string label = view switch
            {
                SaveView.Recent => create ? $"新建 {slot.Number:D2}" : slot.Label,
                SaveView.Quick => "快存",
                _ => $"No.{slot.Number:D2}"
            };
            for (int col=0;col<list.Columns;col++)
            {
                DialogLayout.StyleListCellInk(list,row,col,disabled ? DialogLayout.DisabledText : null);
                if (col != 2) row.SetTextAlignment(col,HorizontalAlignment.Center);
                if (disabled) row.SetSelectable(col,false);
            }
            row.SetText(0,label);
            row.SetText(1,slot.Summary.LeaderLevel is int level ? $"Lv.{level}" : "");
            row.SetText(2,create ? "保存到首个空档位" : slot.Summary.Description);
            row.SetTextOverrunBehavior(2,TextServer.OverrunBehavior.TrimEllipsis);
            if (slot.Modified is {} time)
            {
                row.SetText(3,SaveTime(time,today));
                row.SetTooltipText(3,time.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
            }
        }
        if (visible.Length == 0)
        {
            var empty = list.CreateItem(root);
            empty.SetText(2,view switch
            {
                SaveView.Manual => "暂无手动存档",
                SaveView.Auto => "暂无自动存档",
                SaveView.Quick => "暂无快速存档",
                _ => "暂无存档"
            });
            for (int i=0;i<list.Columns;i++) empty.SetSelectable(i,false);
        }
    }

    private async Task<bool> WriteSelectedSave(Window owner,SavePoint point,SaveSlot? slot,string path)
    {
        if (slot != null && File.Exists(path))
        {
            string previous = SaveSlots.Summary(path).Description;
            string current = game!.SummarizeSave(point).Description;
            string message = $"覆盖「{slot.Label}」吗？\n原进度　{previous}\n新进度　{current}";
            if (!await Dialog("保存进度",message,true,owner:owner,acceptText:"确认覆盖",rightClickCancels:true)) return false;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        game!.Save(path,point,ignoreSaveRestrictions);
        ShowAssistanceNotice($"已保存到 {slot?.Label ?? Path.GetFileName(path)}。");
        return true;
    }

    private async Task<CampaignSession?> PickSaveSlot(SavePoint? writeAt,List<SaveSlot> slots)
    {
        bool writing = writeAt.HasValue;
        var layout = interfaceArt!.Layout(writing ? 338 : 337,decorate:false);
        const int visibleRows = 20, rowHeight = 21;
        const int listTop = 38, listHeight = visibleRows*rowHeight;
        const int footerTop = listTop+listHeight+8;
        layout.Size = new(548,footerTop+34);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme);

        var top = new HBoxContainer { Position = new(10,7),Size = new(528,24) };
        var list = new Tree { Position = new(10,listTop),Size = new(528,listHeight),Columns = 4,HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,ScrollHorizontalEnabled = false };
        var bottom = new HBoxContainer { Position = new(10,footerTop),Size = new(528,27) };
        layout.AddChild(top);
        layout.AddChild(list);
        layout.AddChild(bottom);
        DialogLayout.StyleReport(list,trackPointer:false,separatorAlpha:0.21f,drawBorder:false);
        // Keep the recessed edge outside the Tree's clip rect and all 20 rows.
        layout.Draw += () =>
        {
            var frame = list.GetRect().Grow(1);
            var shadow = new Color("808080");
            var light = new Color("d4d4d4");
            layout.DrawRect(new(frame.Position,new(frame.Size.X,1)),shadow);
            layout.DrawRect(new(frame.Position,new(1,frame.Size.Y)),shadow);
            layout.DrawRect(new(frame.Position.X+1,frame.End.Y-1,frame.Size.X-1,1),light);
            layout.DrawRect(new(frame.End.X-1,frame.Position.Y+1,1,frame.Size.Y-1),light);
        };
        list.AddThemeConstantOverride("v_separation",2);
        list.AddThemeConstantOverride("draw_guides",0);
        list.AddThemeStyleboxOverride("focus",new StyleBoxEmpty());
        // Hover changes the active row for Enter, but walking across the list must not replace the bookmark.
        int rememberedIndex = -1;
        bool hovering = false;
        list.ItemSelected += () =>
        {
            if (!hovering && list.GetSelected() is {} row) rememberedIndex = row.GetIndex();
        };
        list.GuiInput += input =>
        {
            if (input is not InputEventMouseMotion motion || list.GetItemAtPosition(motion.Position) is not {} row ||
                !row.IsSelectable(0) || row.IsSelected(0)) return;
            hovering = true;
            try { row.Select(0); }
            finally { hovering = false; }
        };
        foreach (var (column,width) in new[]{ (0,62),(1,44),(3,113) })
        {
            list.SetColumnExpand(column,false);
            list.SetColumnCustomMinimumWidth(column,width);
        }

        TaskCompletionSource<(SaveAction,SaveSlot?)> action = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void Cancel() => action.TrySetResult((SaveAction.Cancel,null));
        window.CloseRequested += Cancel;
        window.WindowInput += ev =>
        {
            if (!ev.IsActionPressed("ui_cancel") &&
                ev is not InputEventMouseButton { ButtonIndex:MouseButton.Right,Pressed:true }) return;
            window.SetInputAsHandled();
            Cancel();
        };

        var tabs = new ButtonGroup();
        var numbered = writing ? SaveView.Number : SaveView.Manual;
        var savedState = ReadSaveMenuState(writing);
        var view = savedState.View;
        // Only numbered lists keep their position between windows. Other tabs start fresh on reopen.
        var cursors = new Dictionary<SaveView,SaveCursor> { [numbered] = savedState.Cursor };
        var visible = Array.Empty<SaveSlot>();
        void Tab(SaveView target,string text)
        {
            var tab = new Button { Text = text,ToggleMode = true,ButtonGroup = tabs,
                ButtonPressed = target == view,CustomMinimumSize = new(62,0) };
            DialogLayout.StyleButtonInk(tab);
            top.AddChild(tab);
            tab.Pressed += () =>
            {
                if (target != view)
                {
                    RememberCursor();
                    view = target;
                    RefreshList();
                }
                list.GrabFocus();
            };
        }

        if (writing || UserData.IsBattleTest)
        {
            var browse = new Button { Text = writing ? "另存为…" : "选择文件…",CustomMinimumSize = new(80,0) };
            bottom.AddChild(browse);
            DialogLayout.StyleButtonInk(browse);
            browse.Pressed += () => action.TrySetResult((SaveAction.Browse,null));
        }
        else
        {
            var more = new MenuButton { Text = "更多 ▾",Flat = false,CustomMinimumSize = new(74,0) };
            bottom.AddChild(more);
            var popup = more.GetPopup();
            StyleMenuPopup(popup);
            popup.AddItem("选择文件…",(int)SaveAction.Browse);
            popup.AddSeparator();
            popup.AddItem("导入原版全部存档…",(int)SaveAction.Import);
            popup.IdPressed += id => action.TrySetResult(((SaveAction)id,null));
        }
        bottom.AddSpacer(false);
        var cancel = new Button { Text = "取消",CustomMinimumSize = new(76,0) };
        bottom.AddChild(cancel);
        DialogLayout.StyleButtonInk(cancel);
        cancel.Pressed += Cancel;
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button != MouseButton.Left || !row.IsSelectable(0)) return;
            if (!row.IsSelected(0)) row.Select(0);
            rememberedIndex = row.GetIndex();
            action.TrySetResult((SaveAction.Select,visible[rememberedIndex]));
        });
        Tab(SaveView.Recent,"最近");
        if (writing) Tab(SaveView.Number,"按编号");
        else
        {
            Tab(SaveView.Manual,"手动");
            Tab(SaveView.Auto,"自动");
            Tab(SaveView.Quick,"快存");
        }

        void RememberCursor()
        {
            if (visible.Length == 0) return;
            int scroll = Mathf.RoundToInt(list.GetScroll().Y);
            int index = rememberedIndex;
            // Scrolling without moving the pointer can leave the selection outside the viewport.
            if (index < 0 || index >= visible.Length || (index+1)*rowHeight <= scroll || index*rowHeight >= scroll+listHeight)
                index = Math.Min((scroll+rowHeight-1)/rowHeight,visible.Length-1);
            var slot = visible[index];
            cursors[view] = new(slot.Number,slot.Auto,index*rowHeight-scroll);
        }

        void RefreshList()
        {
            visible = SaveSlots.Visible(slots,view,writing).ToArray();
            PopulateSaveRows(list,visible,view);
            if (visible.Length == 0) return;
            int index = cursors.TryGetValue(view,out var cursor)
                ? Array.FindIndex(visible,s => s.Number == cursor.Number && s.Auto == cursor.Auto) : -1;
            var root = list.GetRoot();
            if (index < 0 || !root.GetChild(index).IsSelectable(0))
            {
                int start = Math.Max(0,index);
                index = Array.FindIndex(visible,start,s => writing || s.Modified.HasValue);
                cursor = default;
            }
            var row = root.GetChild(index);
            rememberedIndex = index;
            row.Select(0);
            list.ScrollToItem(row);
            // Tree exposes no pixel scroll setter. Preserve the row's vertical offset even if earlier slots changed.
            if (list.GetChildren(true).OfType<VScrollBar>().FirstOrDefault() is {} bar)
                bar.Value = index*rowHeight-Math.Clamp(cursor.Offset,1-rowHeight,listHeight-1);
            var font = list.GetThemeFont("font");
            int size = list.GetThemeFontSize("font_size");
            int width = list.GetColumnWidth(2)-list.GetThemeConstant("h_separation")*2;
            foreach (var item in root.GetChildren())
            {
                string description = item.GetText(2);
                if (font.GetStringSize(description,fontSize:size).X > width) item.SetTooltipText(2,description);
            }
        }

        try
        {
            RefreshList();
            window.PopupCenteredOnOwner();
            while (true)
            {
                list.GrabFocus();
                var (choice,slot) = await action.Task;
                if (choice == SaveAction.Cancel) return null;
                try
                {
                    if (choice == SaveAction.Import)
                    {
                        if (await ImportOriginalSaves(window))
                        {
                            RememberCursor();
                            slots = await ReadSaveSlots(false);
                            RefreshList();
                        }
                        continue;
                    }
                    string? file = slot?.Path ?? await PickNamedSave(window,writeAt);
                    if (file == null) continue;
                    string path = ProjectSettings.GlobalizePath(file);
                    if (writeAt is {} at)
                    {
                        if (await WriteSelectedSave(window,at,slot,path)) return null;
                        continue;
                    }
                    var saved = CampaignSession.LoadSave(directory,path,rerollOnLoad);
                    if (storyScene != null || game is { Stopped:false })
                    {
                        string description = saved.Session.SummarizeSave(saved.Point).Description;
                        string message = $"读取「{slot?.Label ?? Path.GetFileName(path)} · {description}」？\n当前未保存的进度将被替换。";
                        if (!await Dialog("读取进度",message,true,owner:window,acceptText:"确认读取",rightClickCancels:true)) continue;
                    }
                    return saved.Session;
                }
                catch (Exception ex) when (IsSaveError(ex))
                {
                    string title = choice == SaveAction.Import ? "导入失败" : writing ? "保存失败" : "读取失败";
                    await Dialog(title,ex.Message,owner:window,rightClickCancels:true);
                }
                finally { action = new(TaskCreationOptions.RunContinuationsAsynchronously); }
            }
        }
        finally
        {
            RememberCursor();
            window.Hide();
            window.QueueFree();
            if ((view,cursors[numbered]) != savedState) WriteSaveMenuState(writing,view,cursors[numbered]);
        }
    }
}
