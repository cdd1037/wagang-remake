using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly string SaveFolder = UserData.GetPath("saves");
    private static readonly string AutosaveFolder = SaveFolder.PathJoin("auto");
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

    private async Task<CampaignSession?> PickSaveSlot(SavePoint? writeAt,List<SaveSlot> slots)
    {
        bool writing = writeAt.HasValue;
        string section = writing ? "save_menu" : "load_menu";
        var position = ReadSaveMenuPosition(section);
        var browser = new SaveSlotBrowser(slots,writing,position);
        var window = new SaveSlotWindow { Visible = false,Exclusive = true };
        AddChild(window);
        try
        {
            window.Open(interfaceArt!,Theme,browser);
            while (true)
            {
                var (action,slot) = await window.WaitForAction();
                if (action == SaveAction.Cancel) return null;
                try
                {
                    if (action == SaveAction.Import)
                    {
                        if (await ImportOriginalSaves(window))
                        {
                            window.Reload(await ReadSaveSlots(false));
                        }
                        continue;
                    }

                    string? file = slot?.Path ?? await PickNamedSave(window,writeAt);
                    if (file == null) continue;
                    string path = ProjectSettings.GlobalizePath(file);
                    if (writeAt is {} point)
                    {
                        if (await WriteSelectedSave(window,point,slot,path)) return null;
                    }
                    else if (await ReadSelectedSave(window,slot,path) is {} saved) return saved;
                }
                catch (Exception ex) when (IsSaveError(ex))
                {
                    string title = action == SaveAction.Import ? "导入失败" : writing ? "保存失败" : "读取失败";
                    await Dialog(title,ex.Message,owner:window,rightClickCancels:true);
                }
            }
        }
        finally
        {
            if (window.Visible) window.RememberPosition();
            window.Hide();
            window.QueueFree();
            if (browser.Position != position) WriteSaveMenuPosition(section,browser.Position);
        }
    }

    private static SaveMenuPosition ReadSaveMenuPosition(string section)
    {
        using var config = ReadSettings();
        Enum.TryParse<SaveView>(config.GetValue(section,"tab","").AsString(),out var tab);
        return new(tab,config.GetValue(section,"slot",0).AsInt32(),config.GetValue(section,"offset",0).AsInt32());
    }

    private static void WriteSaveMenuPosition(string section,SaveMenuPosition position)
    {
        using var config = ReadSettings();
        config.SetValue(section,"tab",position.View.ToString());
        config.SetValue(section,"slot",position.Number);
        config.SetValue(section,"offset",position.Offset);
        if (config.Save(SettingsFile) != Error.Ok) GD.PushWarning("无法保存存读档窗口位置。");
    }

    private async Task<CampaignSession?> ReadSelectedSave(Window owner,SaveSlot? slot,string path)
    {
        var saved = CampaignSession.LoadSave(directory,path,rerollOnLoad);
        if (skipSaveLoadConfirmation || (storyScene == null && game is not { Stopped:false })) return saved.Session;

        string description = saved.Session.SaveDescription(saved.Point);
        string message = $"读取「{slot?.Label ?? Path.GetFileName(path)} · {description}」？\n当前未保存的进度将被替换。";
        return await Dialog("读取进度",message,true,owner:owner,acceptText:"确认读取",rightClickCancels:true)
            ? saved.Session : null;
    }

    private async Task<bool> WriteSelectedSave(Window owner,SavePoint point,SaveSlot? slot,string path)
    {
        if (!skipSaveLoadConfirmation && slot != null && File.Exists(path))
        {
            string previous = SaveSlots.Summary(path).Description;
            string current = game!.SaveDescription(point);
            string message = $"覆盖「{slot.Label}」吗？\n原进度　{previous}\n新进度　{current}";
            if (!await Dialog("保存进度",message,true,owner:owner,acceptText:"确认覆盖",rightClickCancels:true)) return false;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        game!.Save(path,point,ignoreSaveRestrictions);
        ShowAssistanceNotice($"已保存到 {slot?.Label ?? Path.GetFileName(path)}。");
        return true;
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
}
