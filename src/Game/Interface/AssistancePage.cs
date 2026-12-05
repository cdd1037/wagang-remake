using System;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private const string AssistanceSection = "assistance";
    private const string SuppressCharacterExperienceKey = "suppress_character_experience";
    private const string IgnoreSaveRestrictionsKey = "ignore_save_restrictions";
    private const string ControlAlliesKey = "control_allies";
    private const string EnemyStatPercentKey = "enemy_stat_percent";
    private bool suppressCharacterExperience;
    private bool ignoreSaveRestrictions;
    private bool controlAllies;
    private int enemyStatPercent;
    private PanelContainer? assistanceNotice;
    private Timer? assistanceNoticeTimer;

    private void LoadAssistanceSettings()
    {
        using var config = ReadSettings();
        suppressCharacterExperience = config.GetValue(AssistanceSection,SuppressCharacterExperienceKey,false).AsBool();
        ignoreSaveRestrictions = config.GetValue(AssistanceSection,IgnoreSaveRestrictionsKey,false).AsBool();
        controlAllies = config.GetValue(AssistanceSection,ControlAlliesKey,false).AsBool();
        enemyStatPercent = (int)Math.Clamp(config.GetValue(AssistanceSection,EnemyStatPercentKey,
            CombatEngine.DefaultEnemyStatPercent).AsInt64(),CombatEngine.MinEnemyStatPercent,CombatEngine.MaxEnemyStatPercent);
    }

    private void SaveAssistanceSettings()
    {
        using var config = ReadSettings();
        config.SetValue(AssistanceSection,SuppressCharacterExperienceKey,suppressCharacterExperience);
        config.SetValue(AssistanceSection,IgnoreSaveRestrictionsKey,ignoreSaveRestrictions);
        config.SetValue(AssistanceSection,ControlAlliesKey,controlAllies);
        config.SetValue(AssistanceSection,EnemyStatPercentKey,enemyStatPercent);
        if (config.Save(SettingsFile) != Error.Ok) GD.PushWarning("无法保存辅助设置。");
    }

    private bool HandleAssistanceInput(InputEvent input,Window receiver,Action? titleQuickLoad = null)
    {
        if (input is not InputEventKey { Pressed:true, CtrlPressed:false, AltPressed:false,
            ShiftPressed:false, MetaPressed:false, Keycode:Key.Tab or Key.F1 or Key.F2 } key ||
            game == null && titleQuickLoad == null) return false;
        receiver.SetInputAsHandled();
        if (key.Echo) return true;
        if (key.Keycode == Key.Tab) ShowAssistancePage(receiver,titleQuickLoad);
        else if (key.Keycode == Key.F2 && titleQuickLoad != null) titleQuickLoad();
        else if (game != null) RequestQuickSave(writing:key.Keycode == Key.F1);
        return true;
    }

    private void ShowAssistancePage(Window owner,Action? titleQuickLoad)
    {
        var window = new Window { Name = "AssistancePage", Title = "辅助", Visible = false, Exclusive = true,
            Theme = Theme, ContentScaleSize = new(210,180) };
        owner.AddChild(window);
        var margins = new MarginContainer();
        foreach (string side in new[]{ "left", "right", "top", "bottom" })
            margins.AddThemeConstantOverride("margin_"+side,12);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation",8);
        margins.AddChild(rows);
        DialogLayout.FrameWindow(window,margins,center:true);

        CheckBox AddOption(string caption,bool enabled,Action<bool> apply,string tooltip = "")
        {
            var option = new CheckBox { Text = caption, ButtonPressed = enabled, TooltipText = tooltip };
            option.Toggled += value =>
            {
                apply(value);
                SaveAssistanceSettings();
            };
            rows.AddChild(option);
            return option;
        }

        var experience = AddOption("取消人物经验获取",suppressCharacterExperience,value =>
        {
            suppressCharacterExperience = value;
            if (game != null) game.combat.SuppressCharacterExperience = value;
        });
        AddOption("忽略存档限制",ignoreSaveRestrictions,value =>
        {
            ignoreSaveRestrictions = value;
            RefreshChrome();
        });
        AddOption("可控制友军",controlAllies,value =>
        {
            controlAllies = value;
            if (game is { Phase: BattlePhase.Player }) game.SetAllyControl(value);
            Refresh();
        },tooltip:"在我军回合手动指挥友军。");

        const string difficultyHint = "按百分比调整敌军五维。";
        var difficultyRow = new HBoxContainer();
        rows.AddChild(difficultyRow);
        difficultyRow.AddChild(new Label { Text = "敌军属性倍率", TooltipText = difficultyHint,
            MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var difficulty = new SpinBox { Name = "EnemyStatPercent", MinValue = CombatEngine.MinEnemyStatPercent,
            MaxValue = CombatEngine.MaxEnemyStatPercent, Step = 1, Value = enemyStatPercent, Suffix = "%",
            TooltipText = difficultyHint, CustomMinimumSize = new(88,0) };
        difficultyRow.AddChild(difficulty);
        difficulty.ValueChanged += value =>
        {
            enemyStatPercent = (int)value;
            if (game != null) game.combat.EnemyStatPercent = enemyStatPercent;
            SaveAssistanceSettings();
            Refresh();
        };

        void Close()
        {
            difficulty.Apply();
            window.Hide();
            window.QueueFree();
        }
        void Quick(bool writing)
        {
            Close();
            if (!writing && titleQuickLoad != null) titleQuickLoad();
            else RequestQuickSave(writing);
        }
        window.CloseRequested += Close;
        window.WindowInput += input =>
        {
            if (input is not InputEventKey { Pressed:true, CtrlPressed:false, AltPressed:false, ShiftPressed:false,
                MetaPressed:false, Keycode:Key.Tab or Key.Escape or Key.F1 or Key.F2 } key) return;
            window.SetInputAsHandled();
            if (key.Echo) return;
            if (key.Keycode is Key.Tab or Key.Escape) Close();
            else if (key.Keycode == Key.F2 || game != null) Quick(key.Keycode == Key.F1);
        };
        window.PopupCenteredOnOwner();
        experience.GrabFocus(hideFocus:true);
    }

    private void ShowAssistanceNotice(string message)
    {
        if (assistanceNotice == null)
        {
            assistanceNotice = new PanelContainer { Name = "AssistanceNotice", MouseFilter = MouseFilterEnum.Ignore };
            var style = new StyleBoxFlat { BgColor = new Color("f4f4f4"), BorderColor = Colors.Gray };
            style.SetBorderWidthAll(1);
            style.SetContentMarginAll(7);
            assistanceNotice.AddThemeStyleboxOverride("panel",style);
            var caption = new Label { MouseFilter = MouseFilterEnum.Ignore };
            caption.AddThemeColorOverride("font_color",Colors.Black);
            GetNode<CanvasLayer>("CommandLayer").AddChild(assistanceNotice);
            assistanceNotice.AddChild(caption);
            assistanceNoticeTimer = new Timer { OneShot = true, IgnoreTimeScale = true };
            assistanceNoticeTimer.Timeout += assistanceNotice.Hide;
            assistanceNotice.AddChild(assistanceNoticeTimer);
        }
        assistanceNotice.Theme = Theme;
        assistanceNotice.GetChild<Label>(0).Text = message;
        assistanceNotice.Show();
        assistanceNotice.ResetSize();
        Vector2 size = assistanceNotice.GetCombinedMinimumSize();
        assistanceNotice.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        assistanceNotice.OffsetLeft = -size.X-10;
        assistanceNotice.OffsetRight = -10;
        assistanceNotice.OffsetTop = GetNode<Control>("Top").GetGlobalRect().End.Y+8;
        assistanceNotice.OffsetBottom = assistanceNotice.OffsetTop+size.Y;
        assistanceNoticeTimer!.Start(2.5);
    }
}
