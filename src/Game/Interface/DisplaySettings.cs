using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly string SettingsFile = UserData.GetPath("settings.cfg");
    private const string OverallScaleKey = "overall_scale";
    private static readonly int[] OverallScaleLevels = [100,125,150,175,200];
    private const string AutoFitBattleWindowKey = "auto_maximize"; // Keep the existing preference on upgrade.
    private const string RerollOnLoadKey = "reroll_on_load";
    private const string UnitHealthBarsKey = "show_unit_health_bars";
    private const string MovementCellDetailsKey = "show_movement_cell_details";
    private const string AttackForecastDetailsKey = "show_attack_forecast_details";
    private const string AttackAreaKey = "show_attack_area";
    private const string AiPolicyKey = "show_ai_policy";
    private const string UnitBuffArrowsKey = "show_unit_buff_arrows";
    private const string FutureStrategiesKey = "show_future_strategies";
    private bool rerollOnLoad;
    private bool showAttackForecastDetails;
    private bool showAttackArea;
    private bool showAiPolicy;
    private bool showFutureStrategies;
    private int overallScalePercent;

    private readonly record struct DisplayOptions(bool WaitForDialogue,bool Sound,bool Music,bool AutoFitBattleWindow,
        bool AutoMinimap,int MoveSpeed,int MessageSpeed,bool LevelDetail,int Skin,bool RerollOnLoad,bool ShowUnitHealthBars,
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
        bool Toggle(string key,bool fallback) => config.GetValue("display",key,fallback).AsBool();
        int Number(string key,int fallback,int max) => Math.Clamp(config.GetValue("display",key,fallback).AsInt32(),0,max);
        return new(Toggle("manual_dialogue",true),Toggle("sound",true),Toggle("music",true),
            Toggle(AutoFitBattleWindowKey,false),Toggle("auto_minimap",false),Number("move_speed",1,2),
            Number("message_speed",1,3),Toggle("level_detail",false),Number("skin",2,4),Toggle(RerollOnLoadKey,true),
            Toggle(UnitHealthBarsKey,true),Toggle(MovementCellDetailsKey,false),Toggle(AttackForecastDetailsKey,false),
            Toggle(AttackAreaKey,true),Toggle(AiPolicyKey,Toggle("show_enemy_ai_policy",false)),Toggle(UnitBuffArrowsKey,false),
            Toggle(FutureStrategiesKey,false));
    }

    private async Task ShowDisplaySettings()
    {
        var art = interfaceArt!;
        var bytes = art.Engine.Read(5,"KANKYOU") ?? throw new InvalidDataException("缺少环境设定模板。");
        const short rowHeight = 10, rowStep = 13;
        const short generalY = 6, messageSpeedY = 87, moveSpeedY = 112, appearanceY = 140;
        const short footerY = appearanceY+10*rowStep+5;
        var layout = new DialogLayout(new Wagang.Original.DialogTemplate(bytes),decorate: false);
        layout.Size = new(layout.Size.X,Mathf.Round((footerY+layout.Bounds(1).Height+9)*DialogLayout.Unit.Y));
        var dialog = new Window { Visible = false,Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme,useTemplateFont:false);
        var done = new TaskCompletionSource<bool>();
        void Cancel() => done.TrySetResult(false);
        var confirmButton = layout.Button(1,() => done.TrySetResult(true));
        var cancelButton = layout.Button(2,Cancel);
        float footerTop = Mathf.Round(footerY*DialogLayout.Unit.Y);
        confirmButton.Position = new(confirmButton.Position.X,footerTop);
        cancelButton.Position = new(cancelButton.Position.X,footerTop);
        dialog.CloseRequested += Cancel;
        dialog.WindowInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel")) return;
            dialog.SetInputAsHandled();
            Cancel();
        };
        CheckBox Check(int id,bool value,short y,ButtonGroup? group = null)
        {
            var item = layout.Item(id);
            return layout.Place(item.Rect with { Y = y,Height = rowHeight },new CheckBox
            {
                Text = item.Caption,ButtonGroup = group,ButtonPressed = value
            });
        }
        var music = Check(1036,board.MusicEnabled,generalY);
        var sound = Check(1037,board.SoundEffectsEnabled,generalY+rowStep);
        var fitBattleWindow = Check(1038,autoFitBattleWindow,generalY+2*rowStep);
        fitBattleWindow.Text = "战斗时，窗口自动适应地图";
        var mini = Check(1005,autoMinimap,generalY+3*rowStep);
        var manual = Check(1006,waitForDialogue,generalY+4*rowStep);
        var growth = Check(1008,levelDetail,generalY+5*rowStep);

        layout.Frame(new(9,messageSpeedY,144,21),"讯息显示速度");
        layout.Frame(new(9,moveSpeedY,144,21),layout.Item(1016).Caption);
        var msgGroup = new ButtonGroup();
        var moveGroup = new ButtonGroup();
        var speeds = Enumerable.Range(0,3).Select(i => Check(art.Engine.IntAt(0x48b4f8+i*4),
            i == Math.Min(2,messageSpeed),messageSpeedY+9,msgGroup)).ToArray();
        var moves = Enumerable.Range(0,3).Select(i => Check(art.Engine.IntAt(0x48b508+i*4),
            i == board.MoveSpeed,moveSpeedY+9,moveGroup)).ToArray();

        var comboBounds = layout.Bounds(1488) with { Height = rowHeight };
        DialogComboBox Combo(string caption,short y)
        {
            layout.TextAt(new(9,y,(short)(comboBounds.X-9),rowHeight),caption);
            return layout.Place(comboBounds with { Y = y },new DialogComboBox { AccessibilityName = caption });
        }
        var skin = Combo("对话框花色",appearanceY);
        foreach (string name in new[]{"花色１","花色２","花色３","花色４","无"}) skin.AddItem(name);
        skin.Select(dialogSkin);
        skin.ItemSelected += i => dialog.Theme = DialogLayout.PaperTheme(art.Graphics,(int)i);
        var reroll = layout.Place(new(9,appearanceY+rowStep,66,rowHeight),new CheckBox
        {
            Text = "读档随机",ButtonPressed = rerollOnLoad,
            TooltipText = "战斗读档后，命中等结果可能变化。"
        });
        var healthBars = layout.Place(new(79,appearanceY+rowStep,74,rowHeight),new CheckBox
        {
            Text = "显示单位血条",ButtonPressed = board.ShowUnitHealthBars
        });
        var movementDetails = layout.Place(new(9,appearanceY+2*rowStep,144,rowHeight),new CheckBox
        {
            Text = "显示移动格消耗与适性",ButtonPressed = board.ShowMovementCellDetails
        });
        var attackDetails = layout.Place(new(9,appearanceY+3*rowStep,144,rowHeight),new CheckBox
        {
            Text = "简报显示连击、暴击与克制",ButtonPressed = showAttackForecastDetails
        });
        var attackArea = layout.Place(new(9,appearanceY+4*rowStep,144,rowHeight),new CheckBox
        {
            Text = "显示普攻波及范围",ButtonPressed = showAttackArea,
            TooltipText = "鼠标移到普攻射程内的任意格子时，用绿框标出波及范围。"
        });
        var aiPolicy = layout.Place(new(9,appearanceY+5*rowStep,144,rowHeight),new CheckBox
        {
            Text = "简报显示行动方针",ButtonPressed = showAiPolicy
        });
        var buffArrows = layout.Place(new(9,appearanceY+6*rowStep,144,rowHeight),new CheckBox
        {
            Text = "地图显示单位能力升降",ButtonPressed = board.ShowUnitBuffArrows
        });
        var futureStrategies = layout.Place(new(9,appearanceY+7*rowStep,144,rowHeight),new CheckBox
        {
            Text = "预览未习得策略",ButtonPressed = showFutureStrategies,
            TooltipText = "武将情报的策略页会列出当前兵种升级后可习得的策略，并用暗红色标出所需等级。"
        });
        var overallScale = Combo("缩放倍率",appearanceY+8*rowStep);
        foreach (int percent in OverallScaleLevels) overallScale.AddItem($"{percent}%",percent);
        overallScale.Select(Array.IndexOf(OverallScaleLevels,overallScalePercent));
        var gameSpeed = Combo("游戏速度",appearanceY+9*rowStep);
        gameSpeed.TooltipText = "数字键 1–4 调整速度，Z 切换超级加速。";
        for (int speed=1;speed<=4;speed++) gameSpeed.AddItem($"{speed}×",speed);
        gameSpeed.AddItem("超级加速 (Z)",SuperSpeedOption);
        gameSpeed.Select(gameSpeed.GetItemIndex(board.SkipPresentation ? SuperSpeedOption : (int)Engine.TimeScale));
        dialog.PopupCenteredOnOwner();
        try
        {
            if (!await done.Task) return;
            (autoMinimap,waitForDialogue,autoFitBattleWindow,levelDetail) = (mini.ButtonPressed,manual.ButtonPressed,fitBattleWindow.ButtonPressed,growth.ButtonPressed);
            rerollOnLoad = reroll.ButtonPressed;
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
            board.SetAudioOptions(sound.ButtonPressed,music.ButtonPressed);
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
            config.SetValue("display","sound",board.SoundEffectsEnabled);
            config.SetValue("display","music",board.MusicEnabled);
            config.SetValue("display",AutoFitBattleWindowKey,autoFitBattleWindow);
            config.SetValue("display","auto_minimap",autoMinimap);
            config.SetValue("display","move_speed",board.MoveSpeed);
            config.SetValue("display","message_speed",messageSpeed);
            config.SetValue("display","level_detail",levelDetail);
            config.SetValue("display","skin",dialogSkin);
            config.SetValue("display",RerollOnLoadKey,rerollOnLoad);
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
