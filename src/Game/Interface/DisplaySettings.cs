using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Game;

public partial class GameShell
{
    private const string AutoFitBattleWindowKey = "auto_maximize"; // Keep the existing preference on upgrade.
    private const string RerollOnLoadKey = "reroll_on_load";
    private bool rerollOnLoad;

    private readonly record struct DisplayOptions(bool WaitForDialogue,bool Sound,bool Music,bool AutoFitBattleWindow,
        bool AutoMinimap,int MoveSpeed,int MessageSpeed,bool LevelDetail,int Skin,bool RerollOnLoad);

    private static DisplayOptions LoadDisplayOptions()
    {
        var config = new ConfigFile();
        config.Load(SettingsFile);
        bool Toggle(string key,bool fallback) => config.GetValue("display",key,fallback).AsBool();
        int Number(string key,int fallback,int max) => Math.Clamp(config.GetValue("display",key,fallback).AsInt32(),0,max);
        return new(Toggle("manual_dialogue",true),Toggle("sound",true),Toggle("music",true),
            Toggle(AutoFitBattleWindowKey,false),Toggle("auto_minimap",false),Number("move_speed",1,2),
            Number("message_speed",1,3),Toggle("level_detail",false),Number("skin",2,4),Toggle(RerollOnLoadKey,true));
    }

    private async Task ShowDisplaySettings()
    {
        var art = interfaceArt!;
        var bytes = art.Engine.Read(5,"KANKYOU") ?? throw new InvalidDataException("缺少环境设定模板。");
        var layout = new DialogLayout(new Wagang.Original.DialogTemplate(bytes));
        var dialog = new Window { Visible = false,Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme);
        var done = new TaskCompletionSource<bool>();
        layout.Button(1,() => done.TrySetResult(true));
        layout.Button(2,() => done.TrySetResult(false));
        dialog.CloseRequested += () => done.TrySetResult(false);
        dialog.WindowInput += e => { if (e.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); done.TrySetResult(false); } };
        CheckBox Check(int id,bool value,ButtonGroup? group = null)
        {
            var item = layout.Item(id);
            return layout.Place(item.Rect,new CheckBox { Text = item.Caption,ButtonGroup = group,ButtonPressed = value });
        }
        var music = Check(1036,board.MusicEnabled);
        var sound = Check(1037,board.SoundEffectsEnabled);
        var fitBattleWindow = Check(1038,autoFitBattleWindow);
        fitBattleWindow.Text = "战斗时，窗口自动适应地图";
        var mini = Check(1005,autoMinimap);
        var manual = Check(1006,waitForDialogue);
        var growth = Check(1008,levelDetail);
        layout.Frame(layout.Bounds(1016),layout.Item(1016).Caption);
        var msgGroup = new ButtonGroup();
        var moveGroup = new ButtonGroup();
        var speeds = Enumerable.Range(0,3).Select(i => Check(art.Engine.IntAt(0x48b4f8+i*4),i == Math.Min(2,messageSpeed),msgGroup)).ToArray();
        var moves = Enumerable.Range(0,3).Select(i => Check(art.Engine.IntAt(0x48b508+i*4),i == board.MoveSpeed,moveGroup)).ToArray();
        var bounds = layout.Bounds(1488);
        var skin = layout.Place(bounds with { Height = 9 },new DialogComboBox());
        foreach (string name in new[]{"花色１","花色２","花色３","花色４","无"}) skin.AddItem(name);
        skin.Select(dialogSkin);
        skin.ItemSelected += i => dialog.Theme = DialogLayout.PaperTheme(art.Graphics,(int)i);
        var reroll = layout.Place(new(9,198,144,9),new CheckBox
        {
            Text = "读档随机",ButtonPressed = rerollOnLoad,
            TooltipText = "战斗读档后，命中等结果可能变化。"
        });
        dialog.PopupCenteredOnOwner();
        try
        {
            if (!await done.Task) return;
            (autoMinimap,waitForDialogue,autoFitBattleWindow,levelDetail) = (mini.ButtonPressed,manual.ButtonPressed,fitBattleWindow.ButtonPressed,growth.ButtonPressed);
            rerollOnLoad = reroll.ButtonPressed;
            messageSpeed = Array.FindIndex(speeds,b => b.ButtonPressed);
            board.MoveSpeed = Array.FindIndex(moves,b => b.ButtonPressed);
            board.SetAudioOptions(sound.ButtonPressed,music.ButtonPressed);
            dialogSkin = skin.Selected;
            Theme = dialog.Theme;
            if (officerWindow != null) officerWindow.Theme = Theme;
            using var config = new ConfigFile();
            config.Load(SettingsFile);
            config.SetValue("display","manual_dialogue",waitForDialogue);
            config.SetValue("display","sound",board.SoundEffectsEnabled);
            config.SetValue("display","music",board.MusicEnabled);
            config.SetValue("display",AutoFitBattleWindowKey,autoFitBattleWindow);
            config.SetValue("display","auto_minimap",autoMinimap);
            config.SetValue("display","move_speed",board.MoveSpeed);
            config.SetValue("display","message_speed",messageSpeed);
            config.SetValue("display","level_detail",levelDetail);
            config.SetValue("display","skin",dialogSkin);
            config.SetValue("display",RerollOnLoadKey,rerollOnLoad);
            var error = config.Save(SettingsFile);
            if (error != Error.Ok) throw new IOException($"无法保存环境设定（{error}）。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            dialog.Hide();
            await Dialog("环境设定保存失败",ex.Message);
        }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }
}
