using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private const string SettingsFile = "user://settings.cfg";
    private const string MapZoomKey = "map_zoom";
    private const string GameSpeedKey = "game_speed";
    private const string SuperSpeedKey = "super_speed";
    private const int PickDirectory = 50001;
    private const int AffectionReport = 50002;
    private const int MapZoomMenuIndex = 0;
    private const int SuperSpeedOption = 0;
    private static readonly int[] MapZoomLevels = [100,125,150,200];
    private static readonly (int Id, string Caption)[] Tools =
    [
        (104,"结束游戏"), (101,"保存"), (102,"读取"), (107,"环境设定"), (0,""),
        (105,"武将一览"), (40147,"持有道具一览"), (40150,"地形情报一览"), (40151,"历史情报"), (0,""),
        (109,"结束回合"), (106,"胜利条件"), (108,"战场缩小图"), (110,"检索未执行部队")
    ];
    private readonly Dictionary<int,Button> toolButtons = new();
    private readonly List<MenuButton> mainMenus = new();
    private MenuButton extensionsButton = null!;
    private PopupMenu speedOptions = null!;
    private static readonly string[] WeatherLabels = ["晴","阴","雨","暴雨","雪"];
    private BattleChromeArt? chromeArt;
    private Window smallWindow = null!;
    private PanelContainer miniatureFrame = null!;
    private BattleMiniature miniature = null!;
    private int weatherKind = -1, weatherFrame;
    private int? castingWeather;
    private bool autoMinimap,autoFitBattleWindow,levelDetail;
    private int dialogSkin;

    private void InitChrome()
    {
        BuildMenu("文件", [102,101,0,112,0,PickDirectory]);
        BuildMenu("功能", [107,110,109]);
        BuildMenu("情报", [105,40147,40150,40151,AffectionReport,106,108,0,40073]);
        var storyHeader = GetNode<StoryHeader>("%StoryHeader");
        storyHeader.BindActions(GetNode<Control>("%TownActions"));
        board.StoryHeaderChanged += storyHeader.SetContent;
        var rail = GetNode<HBoxContainer>("%Tools");
        var raised=ChromeBevel(false);
        var pressed=ChromeBevel(true);
        foreach (var (id,caption) in Tools)
        {
            if (id == 0)
            {
                rail.AddChild(new Control { CustomMinimumSize = new Vector2(8,1) });
                continue;
            }
            var button = new Button { TooltipText=caption, CustomMinimumSize=new Vector2(31,30),
                IconAlignment=HorizontalAlignment.Center, FocusMode=FocusModeEnum.None,
                TextureFilter=TextureFilterEnum.Nearest };
            button.AddThemeStyleboxOverride("normal",raised);
            button.AddThemeStyleboxOverride("hover",raised);
            button.AddThemeStyleboxOverride("disabled",raised);
            button.AddThemeStyleboxOverride("pressed",pressed);
            button.AddThemeStyleboxOverride("hover_pressed",pressed);
            button.AddThemeColorOverride("icon_disabled_color",new Color(1,1,1,0.35f));
            button.Pressed += () => InvokeChrome(id);
            rail.AddChild(button);
            toolButtons.Add(id,button);
        }
        smallWindow = new Window { Title="战场缩略图", Visible=false, PopupWindow=false,
            ContentScaleAspect=Window.ContentScaleAspectEnum.Keep };
        miniature = new BattleMiniature { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        AddChild(smallWindow);
        miniatureFrame = DialogLayout.FrameWindow(smallWindow,miniature,center: false,clipTitle: false);
        smallWindow.CloseRequested += smallWindow.Hide;
        smallWindow.WindowInput += input =>
        {
            if (!HandleAssistanceInput(input,smallWindow)) ChangeGameSpeed(input,smallWindow);
        };
        board.StrikeVisibilityChanged += miniature.QueueRedraw;
        var timer = new Timer { WaitTime=0.5, Autostart=true };
        timer.Timeout += () =>
        {
            if (game == null || chromeArt == null) return;
            weatherFrame=(weatherFrame+1)%4;
            UpdateWeather();
        };
        AddChild(timer);
    }

    private static StyleBoxTexture ChromeBevel(bool pushed)
    {
        // The original icons sit on system-colour raised Win32 toolbar buttons.
        using var img = Image.CreateEmpty(5,5,false,Image.Format.Rgb8);
        var face = Color.Color8(192,192,192);
        var hi = Colors.White;
        var low = Color.Color8(125,125,125);
        var edge = Color.Color8(69,69,69);
        for (int y=0; y<5; y++)
        for (int x=0; x<5; x++)
        {
            Color color = x==4 || y==4 ? (pushed ? hi : edge)
                : x==0 || y==0 ? (pushed ? edge : hi)
                : x==3 || y==3 ? (pushed ? face : low) : face;
            img.SetPixel(x,y,color);
        }
        var style = new StyleBoxTexture { Texture=ImageTexture.CreateFromImage(img) };
        foreach (Side side in new[] {Side.Left,Side.Right,Side.Top,Side.Bottom})
        {
            style.SetTextureMargin(side,2);
            style.SetContentMargin(side,2);
        }
        return style;
    }

    private void StyleReport(Tree tree,bool trackPointer = true)
    {
        tree.Theme = Theme;
        DialogLayout.StyleReport(tree,trackPointer);
    }

    private static void StripeRow(Tree tree,TreeItem row,int index) => DialogLayout.StripeRow(tree,row,index);

    private static string ChromeCaption(int id) => id switch
    {
        112 => "结束游戏", 40073 => "版本情报", PickDirectory => "原版目录…", AffectionReport => "好感度",
        _ => Tools.First(t => t.Id == id).Caption
    };

    private MenuButton CreateMenu(string title)
    {
        var menu = new MenuButton { Text=title, SwitchOnHover=true, Flat=true };
        menu.AddThemeColorOverride("font_color",Colors.Black);
        menu.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        menu.AddThemeFontSizeOverride("font_size",13);
        var menuStyle = new StyleBoxFlat { BgColor=Colors.Transparent,
            ContentMarginTop=0,ContentMarginBottom=0,ContentMarginLeft=6,ContentMarginRight=6 };
        menu.AddThemeStyleboxOverride("normal",menuStyle);
        menu.AddThemeStyleboxOverride("disabled",menuStyle);
        var active = (StyleBoxFlat)menuStyle.Duplicate();
        active.BgColor = new Color(0,0,0,0.12f);
        foreach (string state in new[] { "hover", "pressed", "hover_pressed" })
        {
            menu.AddThemeStyleboxOverride(state,active);
            menu.AddThemeColorOverride("font_"+state+"_color",Colors.Black);
        }
        var popup = menu.GetPopup();
        StyleMenuPopup(popup);
        GetNode<HBoxContainer>("%Menus").AddChild(menu);
        mainMenus.Add(menu);
        popup.VisibilityChanged += RefreshMapInput;
        return menu;
    }

    private static void StyleMenuPopup(PopupMenu popup)
    {
        popup.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=Color.Color8(240,240,240), BorderColor=Colors.Gray,
            BorderWidthLeft=1, BorderWidthTop=1, BorderWidthBottom=1, BorderWidthRight=1,
            ContentMarginLeft=2,ContentMarginTop=2,ContentMarginBottom=2,ContentMarginRight=2 });
        popup.AddThemeColorOverride("font_color",Colors.Black);
        popup.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        popup.AddThemeFontSizeOverride("font_size",14);
    }

    private void BuildMenu(string title,int[] ids)
    {
        var popup = CreateMenu(title).GetPopup();
        foreach (int id in ids)
            if (id == 0) popup.AddSeparator();
            else popup.AddItem(ChromeCaption(id),id);
        popup.IdPressed += id => InvokeChrome((int)id);
    }

    private void InitExtensionsMenu()
    {
        extensionsButton = CreateMenu("拓展配置");
        var menu = extensionsButton.GetPopup();
        menu.WindowInput += input => ChangeGameSpeed(input,menu);

        using var settings = ReadSettings();
        var zoomOptions = AddExtensionSubmenu(menu,"地图缩放倍率");
        foreach (int percent in MapZoomLevels) zoomOptions.AddRadioCheckItem($"{percent}%",percent);
        void ApplyZoom(int percent)
        {
            CheckMenuSelection(zoomOptions,percent);
            viewport.SetZoom(percent/100f);
        }
        int savedZoom = settings.GetValue("display",MapZoomKey,MapZoomLevels[0]).AsInt32();
        ApplyZoom(MapZoomLevels.Contains(savedZoom) ? savedZoom : MapZoomLevels[0]);
        zoomOptions.IdPressed += id =>
        {
            ApplyZoom((int)id);
            SaveExtensionSettings("无法保存地图倍率。",(MapZoomKey,(int)id));
        };

        speedOptions = AddExtensionSubmenu(menu,"游戏速度");
        for (int speed=1;speed<=4;speed++) speedOptions.AddRadioCheckItem($"{speed}×",speed);
        speedOptions.AddRadioCheckItem("超级加速 (Z)",SuperSpeedOption);
        int savedSpeed = Math.Clamp(settings.GetValue("display",GameSpeedKey,1).AsInt32(),1,4);
        bool savedSuperSpeed = settings.GetValue("display",SuperSpeedKey,false).AsBool();
        ApplyGameSpeed(savedSpeed,savedSuperSpeed);
        speedOptions.IdPressed += id => SelectGameSpeed((int)id);
    }

    private void SelectGameSpeed(int option)
    {
        int speed = option == SuperSpeedOption ? (int)Engine.TimeScale : option;
        bool superSpeed = option == SuperSpeedOption && !board.SkipPresentation;
        SaveExtensionSettings("无法保存游戏速度。",(GameSpeedKey,speed),(SuperSpeedKey,superSpeed));
        ApplyGameSpeed(speed,superSpeed);
        if (superSpeed) messages.SkipPresentation();
    }

    private static ConfigFile ReadSettings()
    {
        var config = new ConfigFile();
        config.Load(SettingsFile);
        return config;
    }

    private static void SaveExtensionSettings(string warning,params (string Key, Variant Value)[] values)
    {
        using var config = ReadSettings();
        foreach (var (key,value) in values) config.SetValue("display",key,value);
        if (config.Save(SettingsFile) != Error.Ok) GD.PushWarning(warning);
    }

    private void ApplyGameSpeed(int speed,bool superSpeed)
    {
        Engine.TimeScale = speed;
        CheckMenuSelection(speedOptions,superSpeed ? SuperSpeedOption : speed);
        board.SetSkipPresentation(superSpeed);
    }

    private PopupMenu AddExtensionSubmenu(PopupMenu menu,string title)
    {
        var popup = new PopupMenu();
        StyleMenuPopup(popup);
        menu.AddSubmenuNodeItem(title,popup);
        popup.WindowInput += input => ChangeGameSpeed(input,popup);
        return popup;
    }

    private static void CheckMenuSelection(PopupMenu popup,long id)
    {
        for (int i=0;i<popup.ItemCount;i++) popup.SetItemChecked(i,popup.GetItemId(i) == id);
    }

    private void UpdateExtensionAvailability()
    {
        extensionsButton.Disabled = currentView == GameView.Title;
        extensionsButton.GetPopup().SetItemDisabled(MapZoomMenuIndex,currentView != GameView.Battle || busy);
    }

    private InterfaceArt? interfaceArt;

    private void BindInterface(string path,DisplayOptions options)
    {
        var art = directory == path && interfaceArt != null ? interfaceArt : new InterfaceArt(path);
        if (art.ApplicationIcon is {} appIcon)
        {
            using var image = appIcon.GetImage();
            DisplayServer.SetIcon(image);
        }
        int slot = 0;
        foreach (var (id,_) in Tools)
        {
            if (id == 0) continue;
            toolButtons[id].Icon = art.Toolbar == null ? null : new AtlasTexture
                { Atlas = art.Toolbar, Region = new Rect2(slot*24,0,24,24) };
            slot++;
        }
        dialogSkin = options.Skin;
        Theme = DialogLayout.PaperTheme(art.Graphics,dialogSkin);
        autoMinimap = options.AutoMinimap;
        autoFitBattleWindow = options.AutoFitBattleWindow;
        levelDetail = options.LevelDetail;
        messageSpeed = options.MessageSpeed;
        waitForDialogue = options.WaitForDialogue;
        rerollOnLoad = options.RerollOnLoad;
        board.ShowUnitHealthBars = options.ShowUnitHealthBars;
        board.ShowMovementCellDetails = options.ShowMovementCellDetails;
        showAttackForecastDetails = options.ShowAttackForecastDetails;
        board.ShowUnitBuffArrows = options.ShowUnitBuffArrows;
        directory = path;
        interfaceArt = art;
    }

    private void BindChrome(CampaignSession battle)
    {
        chromeArt = new BattleChromeArt(directory,battle,interfaceArt!);
        board.Chrome = chromeArt;
        fieldMaterial.SetShaderParameter("palette_lookup",board.PaletteLookup);
        // Native slots 0, 10, 11 and 1: arrow, two page-advance frames, town hand.
        cursorFrames = [OriginalArt.MouseCursor(chromeArt.Engine.Read(1,9)),
            OriginalArt.MouseCursor(chromeArt.Engine.Read(1,10)),OriginalArt.MouseCursor(chromeArt.Engine.Read(1,11)),OriginalArt.MouseCursor(chromeArt.Engine.Read(1,12))];
        scaledCursorFrames = null;
        GetNode<StoryHeader>("%StoryHeader").BindArt(chromeArt);
        foreach (string name in new[]{"MapTitle","Cell","Round"})
        {
            var label = GetNode<Label>("%"+name);
            label.AddThemeFontOverride("font",chromeArt.SceneFont);
            label.AddThemeFontSizeOverride("font_size",16);
            label.AddThemeColorOverride("font_color",BattleChromeArt.SceneWhite);
            label.ClipText = true;
        }
        GetNode<Label>("%MapTitle").Text = battle.BattleLabel;
        var commands = GetNode<HBoxContainer>("%TownCommandRow");
        foreach (var (name,id) in new[]{ ("出征",341),("装备",344),("买进",343),("卖出",342) })
        {
            var button = name == "出征" ? GetNode<Button>("%TownSortie") : commands.GetNodeOrNull<Button>(name);
            if (button == null)
            {
                int action = name switch { "买进" => BuyAction,"卖出" => SellAction,_ => EquipAction };
                button = new Button { Name = name,TooltipText = name };
                button.Pressed += () => townInput?.TrySetResult(action);
                commands.AddChild(button);
            }
            button.CustomMinimumSize = new(50,50);
            button.Icon = OriginalArt.Bitmap(chromeArt.Engine.Read(2,id));
            button.Text = button.Icon == null ? name : "";
            button.IconAlignment = HorizontalAlignment.Center;
            button.TextureFilter = TextureFilterEnum.Nearest;
            var style = new StyleBoxFlat { BgColor = Colors.Silver };
            foreach (Side side in Enum.GetValues<Side>()) style.SetContentMargin(side,1);
            foreach (string state in new[]{"normal","hover","disabled"}) button.AddThemeStyleboxOverride(state,style);
            button.ExpandIcon = true;
        }
        GetNode<TextureRect>("%TitleBand").Texture=chromeArt.TitleBand;
        GetNode<TextureRect>("%RoundBand").Texture=chromeArt.TitleBand;
        GetNode<TextureRect>("%TurnProgress").Texture=chromeArt.ProgressBand;
        miniature.Bind(chromeArt,battle,viewport,board.OnPresentedMap,() => !busy && !battle.Stopped && battle.Phase == BattlePhase.Player);
        smallWindow.Hide();
        weatherKind=-1;
        UpdateWeather();
    }

    private void UpdateWeather()
    {
        if (game == null || chromeArt == null) return;
        int kind = castingWeather ?? game.WeatherKind;
        if (weatherKind!=kind)
        {
            weatherKind=kind;
            weatherFrame=0;
        }
        var weather=GetNode<TextureRect>("%Weather");
        weather.Texture=chromeArt.WeatherFrame(weatherKind,weatherFrame);
        weather.TooltipText=WeatherLabels[weatherKind];
    }

    private bool ChromeEnabled(int id)
    {
        if (storyScene != null)
            return townInput != null && !townReport && (id == 101 ? game?.CanSaveAt(SavePoint.Town,ignoreSaveRestrictions) == true :
                id is 102 or 104 or 105 or 107 or 112 or 40147 or 40150 or 40151 or 40073 or AffectionReport);
        if (busy) return false;
        if (id == 101) return game?.CanSaveAt(SavePoint.Battle,ignoreSaveRestrictions) == true;
        if (id == 102) return directory.Length != 0 && game?.Selected == null;
        if (id == 40073) return interfaceArt != null;
        if (id is 104 or 112 or PickDirectory) return true;
        if (game == null || game.Input != PlayerInput.SelectUnit || (id==110 && game.Stopped)) return false;
        return game.Phase == BattlePhase.Player || game.Stopped;
    }

    private void RefreshChrome()
    {
        UpdateExtensionAvailability();
        foreach (var (id,button) in toolButtons)
        {
            button.Disabled=!ChromeEnabled(id);
            button.TooltipText=id==109 && game?.Stopped==true ? (game.CanEnterBattle ? "进入下一战" : game.CanContinueStory ? "继续剧情" : "重新开始") : ChromeCaption(id);
        }
        foreach (var menu in mainMenus)
        {
            if (menu == extensionsButton) continue;
            var popup=menu.GetPopup();
            menu.Disabled=storyScene != null ? townInput == null || townReport : busy || game is { Selected:not null };
            for (int i=0;i<popup.ItemCount;i++)
            {
                if (popup.IsItemSeparator(i)) continue;
                int id = popup.GetItemId(i);
                if (id == 109) popup.SetItemText(i,toolButtons[id].TooltipText);
                popup.SetItemDisabled(i,!ChromeEnabled(id));
            }
        }
        if (game == null || chromeArt == null) return;
        // 0x47631D uses MulDiv(turn,128,limit) and clips the result to the 122-pixel child.
        int limit=Math.Max(game.TurnLimit,1);
        int fill=Math.Clamp((128*game.Turn + limit/2)/limit,0,122);
        GetNode<TextureRect>("%TurnProgress").Size=new Vector2(fill,17);
        GetNode<Label>("%Round").Text=$"回合数 {game.Turn,3}/{game.TurnLimit,2}";
        miniature.QueueRedraw();
        UpdateWeather();
    }

    private void SetTownChrome(bool town)
    {
        int slot = 0;
        foreach (var (id,_) in Tools)
        {
            if (id == 0) continue;
            toolButtons[id].Visible = !town || slot < 8;
            slot++;
        }
        foreach (string node in new[]{"Weather","TitleBand","RoundBand","TurnProgress","MapTitle","Cell","Round"})
            GetNode<Control>("%"+node).Visible = !town;
        GetNode<Control>("%StoryHeader").Visible = town;
    }

    private bool townReport;
    private async void InvokeChrome(int id)
    {
        if (!ChromeEnabled(id)) return;
        if (storyScene == null) { Run(() => ChromeCommand(id)); return; }
        townReport = true;
        RefreshChrome();
        try { await ChromeCommand(id); }
        finally { townReport = false; RefreshChrome(); }
    }

    private async Task ChromeCommand(int id)
    {
        switch (id)
        {
            case 101: case 102: await ChooseCampaignSave(id == 101); break;
            case 104: case 112:
                if (await Dialog("瓦岗山异闻录","结束「瓦岗山异闻录」么？",true)) GetTree().Quit();
                break;
            case PickDirectory: GetNode<FileDialog>("%Folder").PopupCenteredRatio(0.7f); break;
            case 107: await ShowDisplaySettings(); break;
            case 109: await EndOrRestart(); break;
            case 106: await ShowConditions(); break;
            case 108: OpenMinimap(); break;
            case 110: await FindReadyUnit(); break;
            case 105: await ShowRoster(); break;
            case 40147: await ShowHoldings(); break;
            case 40150: await ShowTerrainTables(); break;
            case 40151: await ShowChronicle(); break;
            case AffectionReport: await ShowAffection(); break;
            case 40073: await ShowReport(interfaceArt!.Layout(348)); break;
        }
    }
}
