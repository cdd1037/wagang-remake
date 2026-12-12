using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly string SettingsFile = UserData.GetPath("settings.cfg");
    private const string MusicVolumeKey = "music_volume";
    private const string SoundVolumeKey = "sound_volume";
    private const string OverallScaleKey = "overall_scale";
    private static readonly int[] OverallScaleLevels = [100,125,150,175,200];
    private const string AutoFitBattleWindowKey = "auto_maximize"; // Keep the existing preference on upgrade.
    private const string RerollOnLoadKey = "reroll_on_load";
    private const string SkipSaveLoadConfirmationKey = "skip_save_load_confirmation";
    private const string UnitHealthBarsKey = "show_unit_health_bars";
    private const string MovementCellDetailsKey = "show_movement_cell_details";
    private const string AttackForecastDetailsKey = "show_attack_forecast_details";
    private const string AttackAreaKey = "show_attack_area";
    private const string AiPolicyKey = "show_ai_policy";
    private const string UnitBuffArrowsKey = "show_unit_buff_arrows";
    private const string FutureStrategiesKey = "show_future_strategies";
    private bool rerollOnLoad;
    private bool skipSaveLoadConfirmation;
    private bool showAttackForecastDetails;
    private bool showAttackArea;
    private bool showAiPolicy;
    private bool showFutureStrategies;
    private int overallScalePercent;

    private readonly record struct DisplayOptions(bool WaitForDialogue,int SoundVolume,int MusicVolume,bool AutoFitBattleWindow,
        bool AutoMinimap,int MoveSpeed,int MessageSpeed,bool LevelDetail,int Skin,bool RerollOnLoad,
        bool SkipSaveLoadConfirmation,bool ShowUnitHealthBars,
        bool ShowMovementCellDetails,bool ShowAttackForecastDetails,bool ShowAttackArea,bool ShowAiPolicy,bool ShowUnitBuffArrows,
        bool ShowFutureStrategies);

    private static ConfigFile ReadSettings()
    {
        var config = new ConfigFile();
        config.Load(SettingsFile);
        return config;
    }

    private void InitDisplaySettings()
    {
        using var config = ReadSettings();
        int defaultScale = OverallScaleLevels[0];
        int savedScale = config.GetValue("display",OverallScaleKey,defaultScale).AsInt32();
        SetOverallScale(OverallScaleLevels.Contains(savedScale) ? savedScale : defaultScale);
        int speed = Math.Clamp(config.GetValue("display",GameSpeedKey,1).AsInt32(),1,4);
        ApplyGameSpeed(speed,config.GetValue("display",SuperSpeedKey,false).AsBool());
    }

    private void SetOverallScale(int percent)
    {
        overallScalePercent = percent;
        windowSizing.SetScale(percent/100f);
    }

    private static DisplayOptions LoadDisplayOptions()
    {
        using var config = ReadSettings();
        bool Toggle(string key,bool fallback = true) => config.GetValue("display",key,fallback).AsBool();
        int Number(string key,int fallback,int max) => Math.Clamp(config.GetValue("display",key,fallback).AsInt32(),0,max);
        return new(Toggle("manual_dialogue"),Number(SoundVolumeKey,100,100),Number(MusicVolumeKey,100,100),
            Toggle(AutoFitBattleWindowKey),Toggle("auto_minimap"),Number("move_speed",1,2),
            Number("message_speed",1,3),Toggle("level_detail"),Number("skin",2,4),Toggle(RerollOnLoadKey),
            Toggle(SkipSaveLoadConfirmationKey,false),Toggle(UnitHealthBarsKey),Toggle(MovementCellDetailsKey),Toggle(AttackForecastDetailsKey),
            Toggle(AttackAreaKey),Toggle(AiPolicyKey,Toggle("show_enemy_ai_policy")),Toggle(UnitBuffArrowsKey),
            Toggle(FutureStrategiesKey));
    }

    private static void EnableSettingsResize(Window dialog,DialogLayout layout)
    {
        dialog.Unresizable = false;
        dialog.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
        var workArea = WindowLayout.WorkArea(dialog.GetParent().GetWindow());
        dialog.MinSize = WindowLayout.ScaledClientSize(dialog,dialog.ContentScaleSize,1,workArea);
        layout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center,Control.LayoutPresetMode.KeepSize);

        var grip = new Control { Size = new(16,16),MouseDefaultCursorShape = Control.CursorShape.Fdiagsize,
            TooltipText = "拖动调整窗口大小" };
        layout.GetParent().AddChild(grip);
        grip.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight,Control.LayoutPresetMode.KeepSize);
        grip.Draw += () =>
        {
            for (int i=4;i<=12;i+=4) grip.DrawLine(new(14-i,14),new(14,14-i),Colors.Gray);
        };
        grip.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { ButtonIndex:MouseButton.Left,Pressed:true }) return;
            grip.AcceptEvent();
            dialog.StartResize(DisplayServer.WindowResizeEdge.BottomRight);
        };
    }

    private async Task ShowDisplaySettings()
    {
        var art = interfaceArt!;
        var bytes = art.Engine.Read(5,"KANKYOU") ?? throw new InvalidDataException("缺少环境设定模板。");
        const short left = 10, right = 140, width = 116, labelWidth = 40, rowHeight = 10, step = 12;
        const short top = 6, first = top+13, middle = first+6*step+3, second = middle+13;
        const short footer = second+4*step+4;
        var layout = new DialogLayout(new DialogTemplate(bytes),decorate:false)
        {
            Size = (new Vector2(right+width+left,footer+20)*DialogLayout.Unit).Round()
        };
        var dialog = new Window { Visible = false,Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme,useTemplateFont:false);
        EnableSettingsResize(dialog,layout);
        var done = new TaskCompletionSource<bool>();
        void Cancel() => done.TrySetResult(false);
        dialog.CloseRequested += Cancel;
        dialog.WindowInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel")) return;
            dialog.SetInputAsHandled();
            Cancel();
        };

        void Section(short x,short y,string title)
        {
            var heading = layout.TextAt(new(x,y,width,rowHeight),title);
            heading.AddThemeFontSizeOverride("font_size",14);
            heading.AddThemeColorOverride("font_color",new Color("763c28"));
            heading.Draw += () =>
            {
                float start = heading.GetThemeFont("font").GetStringSize(title,fontSize:14).X+8;
                float center = Mathf.Floor(heading.Size.Y/2);
                heading.DrawLine(new(start,center),new(heading.Size.X,center),new Color("bca696"));
            };
        }

        CheckBox Check(short x,short y,string caption,bool value,string hint = "",short length = width) =>
            layout.Place(new(x,y,length,rowHeight),new CheckBox { Text = caption,ButtonPressed = value,TooltipText = hint });

        DialogComboBox Combo(short y,string caption)
        {
            layout.TextAt(new(left,y,labelWidth,rowHeight),caption);
            return layout.Place(new(left+labelWidth,y,width-labelWidth,rowHeight),new DialogComboBox { AccessibilityName = caption });
        }

        CheckBox[] Speed(short y,string caption,int current)
        {
            layout.TextAt(new(left,y,labelWidth,rowHeight),caption);
            var group = new ButtonGroup();
            CheckBox Choice(short offset,short length,string label,int value) =>
                layout.Place(new((short)(left+offset),y,length,rowHeight),new CheckBox
                {
                    Text = label,AccessibilityName = caption+label,ButtonGroup = group,ButtonPressed = value == current
                });
            // Both settings store fast as 0 and slow as 2. Keep the array in save order.
            var slow = Choice(labelWidth,23,"慢",2);
            var normal = Choice(64,29,"普通",1);
            var fast = Choice(96,20,"快",0);
            return [fast,normal,slow];
        }

        HSlider Volume(short y,string caption,int current,Action<int> preview)
        {
            const short nameWidth = 22, percentWidth = 24;
            layout.TextAt(new(left,y,nameWidth,rowHeight),caption);
            var slider = layout.Place(new(left+nameWidth,y,width-nameWidth-percentWidth,rowHeight),
                new HSlider { AccessibilityName = caption,MinValue = 0,MaxValue = 100,Step = 1,Value = current });
            var percent = layout.TextAt(new(left+width-percentWidth,y,percentWidth,rowHeight),
                $"{current}%",align:HorizontalAlignment.Right);
            slider.ValueChanged += value =>
            {
                percent.Text = $"{(int)value}%";
                preview((int)value);
            };
            return slider;
        }

        Section(left,top,"常规");
        int originalMusic = board.MusicVolume, originalSound = board.SoundVolume;
        var music = Volume(first,"音乐",originalMusic,value => board.MusicVolume = value);
        var sound = Volume(first+step,"音效",originalSound,value => board.SoundVolume = value);
        sound.DragEnded += changed => { if (changed) board.PlaySound(0); };
        var overallScale = Combo(first+2*step,"界面缩放");
        foreach (int percent in OverallScaleLevels) overallScale.AddItem($"{percent}%",percent);
        overallScale.Select(Array.IndexOf(OverallScaleLevels,overallScalePercent));
        var skin = Combo(first+3*step,"对话框花色");
        foreach (string name in new[]{"花色１","花色２","花色３","花色４","无"}) skin.AddItem(name);
        skin.Select(dialogSkin);
        skin.ItemSelected += i => dialog.Theme = DialogLayout.PaperTheme(art.Graphics,(int)i);
        var fitBattleWindow = Check(left,first+4*step,"窗口适应地图",autoFitBattleWindow,
            "进入战斗时，根据地图大小自动调整窗口。");
        var skipConfirmation = Check(left,first+5*step,"跳过存读档确认",skipSaveLoadConfirmation,
            "覆盖已有档位和读取进度时不再询问。读档会丢失未保存的进度。",length:64);
        var reroll = Check(left+66,first+5*step,"读档随机",rerollOnLoad,"战斗读档后，命中等结果可能变化。",length:50);

        Section(left,middle,"速度与对话");
        var gameSpeed = Combo(second,"游戏速度");
        gameSpeed.TooltipText = "数字键 1–4 调整速度，Z 切换超级加速。";
        for (int speed=1;speed<=4;speed++) gameSpeed.AddItem($"{speed}×",speed);
        gameSpeed.AddItem("超级加速 (Z)",SuperSpeedOption);
        gameSpeed.Select(gameSpeed.GetItemIndex(board.SkipPresentation ? SuperSpeedOption : (int)Engine.TimeScale));
        var speeds = Speed(second+step,"消息速度",Math.Min(2,messageSpeed));
        var moves = Speed(second+2*step,"移动速度",board.MoveSpeed);
        var manual = Check(left,second+3*step,"手动推进对话",waitForDialogue,"对话和旁白会等待点击后再继续。");

        Section(right,top,"战场显示");
        var mini = Check(right,first,"自动打开小地图",autoMinimap,"进入战斗时自动打开战场缩小图。");
        var healthBars = Check(right,first+step,"单位血条",board.ShowUnitHealthBars);
        var buffArrows = Check(right,first+2*step,"能力升降箭头",board.ShowUnitBuffArrows);
        var movementDetails = Check(right,first+3*step,"移动消耗与地形适性",board.ShowMovementCellDetails,
            "在移动范围内标出进入每格的移动力消耗和地形适性。");
        var attackArea = Check(right,first+4*step,"普攻波及范围",showAttackArea,
            "鼠标移到普攻射程内的任意格子时，用绿框标出波及范围。");

        Section(right,middle,"简报与提示");
        var aiPolicy = Check(right,second,"行动方针",showAiPolicy,"鼠标悬停在敌军或自动行动的友军上时，简报会显示其行动方针。");
        var attackDetails = Check(right,second+step,"连击、暴击与克制",showAttackForecastDetails,
            "在攻击简报中显示连击率、暴击率和双方的克制倍率。");
        var growth = Check(right,second+2*step,"升级成长详情",levelDetail,"升级时显示五维、血量与 MP 上限的增量。");
        var futureStrategies = Check(right,second+3*step,"预览未习得策略",showFutureStrategies,
            "武将情报的策略页会列出当前兵种可习得的策略和所需等级。");

        void ActionButton(int id,short x,Action action)
        {
            var button = layout.Place(layout.Bounds(id) with { X = x,Y = footer },new Button { Text = layout.Item(id).Caption });
            button.Pressed += action;
        }
        ActionButton(1,78,() => done.TrySetResult(true));
        ActionButton(2,138,Cancel);
        dialog.PopupCenteredOnOwner();
        music.GrabFocus(hideFocus:true);
        try
        {
            if (!await done.Task)
            {
                board.MusicVolume = originalMusic;
                board.SoundVolume = originalSound;
                return;
            }
            (autoMinimap,waitForDialogue,autoFitBattleWindow,levelDetail) = (mini.ButtonPressed,manual.ButtonPressed,fitBattleWindow.ButtonPressed,growth.ButtonPressed);
            rerollOnLoad = reroll.ButtonPressed;
            skipSaveLoadConfirmation = skipConfirmation.ButtonPressed;
            board.ShowUnitHealthBars = healthBars.ButtonPressed;
            board.ShowMovementCellDetails = movementDetails.ButtonPressed;
            showAttackForecastDetails = attackDetails.ButtonPressed;
            showAttackArea = attackArea.ButtonPressed;
            showAiPolicy = aiPolicy.ButtonPressed;
            board.ShowUnitBuffArrows = buffArrows.ButtonPressed;
            showFutureStrategies = futureStrategies.ButtonPressed;
            board.QueueRedraw();
            messageSpeed = Array.FindIndex(speeds,b => b.ButtonPressed);
            board.MoveSpeed = Array.FindIndex(moves,b => b.ButtonPressed);
            dialogSkin = skin.Selected;
            Theme = dialog.Theme;
            if (officerWindow != null)
            {
                officerWindow.Theme = Theme;
                officerWindow.ShowFutureStrategies = showFutureStrategies;
            }
            SetOverallScale(overallScale.GetSelectedId());
            using var config = ReadSettings();
            config.SetValue("display","manual_dialogue",waitForDialogue);
            config.SetValue("display",SoundVolumeKey,board.SoundVolume);
            config.SetValue("display",MusicVolumeKey,board.MusicVolume);
            config.SetValue("display",AutoFitBattleWindowKey,autoFitBattleWindow);
            config.SetValue("display","auto_minimap",autoMinimap);
            config.SetValue("display","move_speed",board.MoveSpeed);
            config.SetValue("display","message_speed",messageSpeed);
            config.SetValue("display","level_detail",levelDetail);
            config.SetValue("display","skin",dialogSkin);
            config.SetValue("display",RerollOnLoadKey,rerollOnLoad);
            config.SetValue("display",SkipSaveLoadConfirmationKey,skipSaveLoadConfirmation);
            config.SetValue("display",UnitHealthBarsKey,board.ShowUnitHealthBars);
            config.SetValue("display",MovementCellDetailsKey,board.ShowMovementCellDetails);
            config.SetValue("display",AttackForecastDetailsKey,showAttackForecastDetails);
            config.SetValue("display",AttackAreaKey,showAttackArea);
            config.SetValue("display",AiPolicyKey,showAiPolicy);
            config.SetValue("display",UnitBuffArrowsKey,board.ShowUnitBuffArrows);
            config.SetValue("display",FutureStrategiesKey,showFutureStrategies);
            config.SetValue("display",OverallScaleKey,overallScalePercent);
            int speedChoice = gameSpeed.GetSelectedId();
            bool superSpeed = speedChoice == SuperSpeedOption;
            SetGameSpeed(config,superSpeed ? (int)Engine.TimeScale : speedChoice,superSpeed);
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
