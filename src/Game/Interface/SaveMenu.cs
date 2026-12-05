using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private const string SaveFolder = "user://saves";
    private const string AutosaveFolder = SaveFolder+"/auto";
    private const int SwitchSaveList = -2;
    private readonly AutosaveRotation autosave = new();

    private async Task ChooseCampaignSave(bool writing,bool fromTitle = false)
    {
        try
        {
            var point = storyScene == null ? SavePoint.Battle : SavePoint.Town;
            Directory.CreateDirectory(ProjectSettings.GlobalizePath(SaveFolder));
            bool automatic = false;
            int? slot;
            while ((slot = await PickSaveSlot(writing,automatic)) == SwitchSaveList) automatic = !automatic;
            if (slot == null) return;
            string folder = automatic ? AutosaveFolder : SaveFolder;
            string? file = slot < 0 ? await PickNamedSave(folder,writing,point) : $"{folder}/SV{slot:D2}.wgb";
            if (file == null) return;
            string path = ProjectSettings.GlobalizePath(file);
            if (writing && slot >= 0 && File.Exists(path) &&
                !await Dialog("保存进度",$"覆盖 No.{slot} 的保存进度吗？",true)) return;
            if (writing)
            {
                game!.Save(path,point);
                await Dialog("保存进度",$"已保存到 {Path.GetFileName(path)}。");
            }
            else
            {
                var saved = CampaignSession.LoadSave(directory,path);
                if (!fromTitle && (point == SavePoint.Town || game is { Stopped:false }) &&
                    !await Dialog("读取进度",$"读取「{SaveDescription(saved)}」？当前未保存的进度将被替换。",true)) return;
                if (point == SavePoint.Town)
                {
                    pendingTownLoad = saved;
                    townInput!.TrySetResult(LeaveTownView);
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
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            await Dialog(writing ? "保存失败" : "读取失败",ex.Message);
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

    private async Task<string?> PickNamedSave(string folder,bool writing,SavePoint point)
    {
        var picker = new FileDialog
        {
            Title = writing ? "保存进度" : "读取进度",
            Access = FileDialog.AccessEnum.Userdata,
            FileMode = writing ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = ["*.wgb ; 战役存档"], Transient = true, Exclusive = true
        };
        var chosen = new TaskCompletionSource<string?>();
        picker.FileSelected += path => chosen.TrySetResult(path);
        picker.Canceled += () => chosen.TrySetResult(null);
        AddChild(picker);
        picker.CurrentDir = folder;
        if (writing) picker.CurrentFile = point == SavePoint.Town
            ? $"R_{storyScene!.Progress.ScriptNumber/2:D2}-城镇{storyScene.Progress.Scene+1:D2}.wgb"
            : game!.Outcome == BattleOutcome.Victory ? $"{game.BattleLabel}-过关.wgb" : $"{game.BattleLabel}-回合{game.Turn:D2}.wgb";
        picker.PopupCenteredOnOwner((Vector2I)(GetWindow().GetVisibleRect().Size*0.7f));
        try { return await chosen.Task; }
        finally { picker.Hide(); picker.QueueFree(); }
    }

    private async Task<int?> PickSaveSlot(bool writing,bool automatic)
    {
        var art = interfaceArt!;
        var layout = art.Layout(writing ? 338 : 337);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme,automatic ? "读取自动存档" : null);
        var answer = new TaskCompletionSource<int?>();
        void Cancel() => answer.TrySetResult(null);
        layout.Button(2,Cancel);
        var browse = layout.Place(layout.Bounds(2) with { X = 4 },new Button { Text = "选择文件…" });
        browse.Pressed += () => answer.TrySetResult(-1);
        if (!writing)
        {
            var bounds = layout.Bounds(2);
            var toggle = layout.Place(bounds with { X = (short)(bounds.Width+8) },new Button { Text = automatic ? "手动存档" : "自动存档" });
            toggle.Pressed += () => answer.TrySetResult(SwitchSaveList);
        }
        window.CloseRequested += Cancel;
        window.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { window.SetInputAsHandled(); Cancel(); } };
        var list = layout.Place(layout.Bounds(1487),new Tree { Columns = 3,HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,ScrollHorizontalEnabled = false });
        StyleReport(list);
        var font = Theme.DefaultFont;
        for (int i=0;i<2;i++)
        {
            list.SetColumnExpand(i,false);
            list.SetColumnCustomMinimumWidth(i,12+Mathf.CeilToInt(font.GetStringSize(art.Engine.TextAt(0x48b518+8*i),
                fontSize:Theme.DefaultFontSize).X));
        }
        var root = list.CreateItem();
        var occupied = new List<(TreeItem Row,string Path)>();
        string folder = automatic ? AutosaveFolder : SaveFolder;
        int slots = automatic ? AutosaveRotation.SlotCount : 100;
        for (int i=0;i<slots;i++)
        {
            var row = list.CreateItem(root);
            row.SetMetadata(0,i);
            row.SetText(0,$"No.{i,2}");
            string path = ProjectSettings.GlobalizePath($"{folder}/SV{i:D2}.wgb");
            bool exists = File.Exists(path);
            row.SetMetadata(1,writing || exists);
            row.SetText(2,exists ? Path.GetFileName(path) : art.Engine.TextAt(0x48b528));
            if (exists) occupied.Add((row,path));
            StripeRow(list,row,i);
        }
        void Pick(TreeItem? row)
        {
            if (row != null && row.GetMetadata(1).AsBool()) answer.TrySetResult(row.GetMetadata(0).AsInt32());
        }
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button == MouseButton.Left) Pick(row);
        });
        window.PopupCenteredOnOwner();
        list.GrabFocus();
        // Populate occupied slots off the UI thread. A damaged slot must not prevent opening the others.
        async Task ReadSummaries()
        {
            foreach (var (row,path) in occupied)
            {
                try
                {
                    var saved = await Task.Run(() => CampaignSession.LoadSave(directory,path));
                    if (answer.Task.IsCompleted) return;
                    row.SetText(1,$"Lv.{saved.Session.Actor(saved.Session.Setup.LeaderId).Level,2}");
                    row.SetText(2,SaveDescription(saved));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    if (answer.Task.IsCompleted) return;
                    row.SetText(2,ex.Message);
                }
            }
        }
        _ = ReadSummaries();
        try { return await answer.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }
}
