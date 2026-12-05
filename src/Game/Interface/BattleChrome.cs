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
    private const string SaveFolder = "user://battles";
    private const string AutosaveFolder = SaveFolder+"/auto";
    private const int SwitchSaveList = -2;
    private readonly BattleAutosave autosave = new();
    private const int PickDirectory = 50001;
    private static readonly (int Id, string Caption)[] Tools =
    [
        (104,"结束游戏"), (101,"保存"), (102,"读取"), (107,"环境设定"), (0,""),
        (105,"武将一览"), (40147,"持有道具一览"), (40150,"地形情报一览"), (40151,"历史情报"), (0,""),
        (109,"结束回合"), (106,"胜利条件"), (108,"战场缩小图"), (110,"检索未执行部队")
    ];
    private readonly Dictionary<int,Button> toolButtons = new();
    private readonly List<MenuButton> mainMenus = new();
    private static readonly string[] WeatherLabels = ["晴","阴","雨","暴雨","雪"];
    private BattleChromeArt? chromeArt;
    private Window smallWindow = null!;
    private BattleMiniature miniature = null!;
    private int weatherKind = -1, weatherFrame, readyIndex, readyTurn;
    private int? castingWeather;
    private bool autoMinimap,autoMaximize,levelDetail;
    private int dialogSkin;

    private void InitChrome()
    {
        BuildMenu("文件", [102,101,0,112,0,PickDirectory]);
        BuildMenu("功能", [107,110,109]);
        BuildMenu("情报", [105,40147,40150,40151,106,108,0,40073]);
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
        smallWindow = new Window { Title="战场缩小图", Visible=false, Transient=true, Unresizable=true,
            ForceNative=true, PopupWindow=false, ContentScaleMode=Window.ContentScaleModeEnum.CanvasItems,
            ContentScaleAspect=Window.ContentScaleAspectEnum.Keep };
        miniature = new BattleMiniature();
        smallWindow.AddChild(miniature);
        miniature.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(smallWindow);
        smallWindow.FollowOwnerScale(center: false);
        smallWindow.CloseRequested += smallWindow.Hide;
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
        if (trackPointer) DialogLayout.TrackReportPointer(tree);
        else tree.AutoTooltip = false;
        tree.AddThemeStyleboxOverride("panel",new StyleBoxEmpty());
        tree.AddThemeConstantOverride("h_separation",3);
        tree.AddThemeConstantOverride("item_margin",3);
        tree.AddThemeConstantOverride("v_separation",1);
        tree.Draw += () =>
        {
            float x = -tree.GetScroll().X;
            for (int i=0;i<tree.Columns;i++)
            {
                x += tree.GetColumnWidth(i);
                tree.DrawLine(new(x-1,0),new(x-1,tree.Size.Y),new Color(0.3f,0.3f,0.3f,0.4f));
            }
            tree.DrawRect(new(Vector2.Zero,tree.Size),Colors.DarkGray,false);
        };
    }

    private static void StripeRow(Tree tree,TreeItem row,int index)
    {
        if ((index & 1) == 0) return;
        for (int i=0;i<tree.Columns;i++) row.SetCustomBgColor(i,new Color(0,0,0,0.16f));
    }

    private static string ChromeCaption(int id) => id switch
    {
        112 => "结束游戏", 40073 => "版本情报", PickDirectory => "原版目录…",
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
        var popup=menu.GetPopup();
        popup.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=Color.Color8(240,240,240), BorderColor=Colors.Gray,
            BorderWidthLeft=1, BorderWidthTop=1, BorderWidthBottom=1, BorderWidthRight=1,
            ContentMarginLeft=2,ContentMarginTop=2,ContentMarginBottom=2,ContentMarginRight=2 });
        popup.AddThemeColorOverride("font_color",Colors.Black);
        popup.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        popup.AddThemeFontSizeOverride("font_size",14);
        GetNode<HBoxContainer>("%Menus").AddChild(menu);
        return menu;
    }

    private void BuildMenu(string title,int[] ids)
    {
        var menu = CreateMenu(title);
        var popup = menu.GetPopup();
        foreach (int id in ids)
            if (id == 0) popup.AddSeparator();
            else popup.AddItem(ChromeCaption(id),id);
        popup.IdPressed += id => InvokeChrome((int)id);
        mainMenus.Add(menu);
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
        autoMaximize = options.AutoMaximize;
        levelDetail = options.LevelDetail;
        messageSpeed = options.MessageSpeed;
        waitForDialogue = options.WaitForDialogue;
        directory = path;
        interfaceArt = art;
    }

    private void BindChrome(BattleSession battle)
    {
        chromeArt = new BattleChromeArt(directory,battle,interfaceArt!);
        board.Chrome = chromeArt;
        fieldMaterial.SetShaderParameter("palette_lookup",board.PaletteLookup);
        // Native slots 0, 10, 11 and 1: arrow, two page-advance frames, town hand.
        cursorFrames = [OriginalArt.MouseCursor(chromeArt.Engine.Read(1,9)),
            OriginalArt.MouseCursor(chromeArt.Engine.Read(1,10)),OriginalArt.MouseCursor(chromeArt.Engine.Read(1,11)),OriginalArt.MouseCursor(chromeArt.Engine.Read(1,12))];
        GetNode<StoryHeader>("%StoryHeader").BindArt(chromeArt);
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
        miniature.Bind(chromeArt,battle,viewport,board.OnPresentedMap,() => !busy && !battle.Stopped && battle.Phase == OpeningPhase.Player);
        smallWindow.Hide();
        readyTurn=-1;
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
            return townInput != null && !townReport && id is 105 or 107 or 40147 or 40150 or 40151 or 40073;
        if (busy) return false;
        if (id == 101) return game?.CanSave == true;
        if (id == 102) return directory.Length != 0 && game?.Selected == null;
        if (id == 40073) return interfaceArt != null;
        if (id is 104 or 112 or PickDirectory) return true;
        if (game == null || game.Input != PlayerInput.SelectUnit || (id==110 && game.Stopped)) return false;
        return game.Phase == OpeningPhase.Player || game.Stopped;
    }

    private void RefreshChrome()
    {
        zoomMenu.Disabled = busy;
        foreach (var (id,button) in toolButtons)
        {
            button.Disabled=!ChromeEnabled(id);
            button.TooltipText=id==109 && game?.Stopped==true ? (game.CanEnterBattle ? "进入下一战" : game.CanContinueStory ? "继续剧情" : "重新开始") : ChromeCaption(id);
        }
        foreach (var menu in mainMenus)
        {
            menu.Disabled=storyScene != null ? townInput == null || townReport : busy || game is { Selected:not null };
            var popup=menu.GetPopup();
            for (int i=0;i<popup.ItemCount;i++)
            {
                if (popup.IsItemSeparator(i)) continue;
                int id = popup.GetItemId(i);
                if (id == 109) popup.SetItemText(i,toolButtons[id].TooltipText);
                popup.SetItemDisabled(i,!ChromeEnabled(id));
            }
        }
        if (game == null || chromeArt == null) return;
        if (readyTurn != game.Turn) { readyIndex=0; readyTurn=game.Turn; }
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
            case 101: case 102: await ChooseBattleSave(id == 101); break;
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
            case 40073: await ShowReport(interfaceArt!.Layout(348)); break;
        }
    }

    private async Task ChooseBattleSave(bool writing,bool confirmReplace = true)
    {
        try
        {
            Directory.CreateDirectory(ProjectSettings.GlobalizePath(SaveFolder));
            bool automatic = false;
            int? slot;
            while ((slot = await PickSaveSlot(writing,automatic)) == SwitchSaveList) automatic = !automatic;
            if (slot == null) return;
            string folder = automatic ? AutosaveFolder : SaveFolder;
            string? file = slot < 0 ? await PickNamedSave(SaveFolder,writing) : $"{folder}/SV{slot:D2}.wgb";
            if (file == null) return;
            string path = ProjectSettings.GlobalizePath(file);
            if (writing && slot >= 0 && File.Exists(path) &&
                !await Dialog("保存进度",$"覆盖 No.{slot} 的保存进度吗？",true)) return;
            if (writing)
            {
                game!.Save(path);
                await Dialog("战场进度",$"已保存到 {Path.GetFileName(path)}。");
            }
            else
            {
                var next = BattleSession.FromSave(directory,path);
                string where = next.Aftermath.Scene > 0 ? $"战后剧情第 {next.Aftermath.Scene} 段结束处" : next.Outcome == BattleOutcome.Victory ? $"{next.BattleLabel}战果" : $"{next.BattleLabel}第 {next.Turn} 回合";
                if (confirmReplace && game != null && !game.Stopped &&
                    !await Dialog("读取战场进度",$"读取{where}？当前未保存的行动将被替换。",true)) return;
                await LoadBattle(directory,next);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog(writing ? "保存失败" : "读取失败",ex.Message);
        }
    }

    private async Task<string?> PickNamedSave(string folder,bool writing)
    {
        var picker = new FileDialog
        {
            Title = writing ? "保存战场进度" : "读取战场进度",
            Access = FileDialog.AccessEnum.Userdata,
            FileMode = writing ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = ["*.wgb ; 战场存档"], Transient = true, Exclusive = true
        };
        var chosen = new TaskCompletionSource<string?>();
        picker.FileSelected += path => chosen.TrySetResult(path);
        picker.Canceled += () => chosen.TrySetResult(null);
        AddChild(picker);
        picker.CurrentDir = folder;
        if (writing) picker.CurrentFile = game!.Aftermath.Scene > 0 ? $"盟定贾家楼-剧情{game.Aftermath.Scene:D2}.wgb" : game.Outcome == BattleOutcome.Victory
            ? $"{game.BattleLabel}-过关.wgb" : $"{game.BattleLabel}-回合{game.Turn:D2}.wgb";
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
        int slots = automatic ? BattleAutosave.SlotCount : 100;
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
                    var saved = await Task.Run(() => BattleSession.FromSave(directory,path));
                    if (answer.Task.IsCompleted) return;
                    row.SetText(1,$"Lv.{saved.Actor(saved.Opening.LeaderId).Level,2}");
                    row.SetText(2,saved.Aftermath.Scene > 0 ? $"{saved.BattleLabel} - 战后剧情 {saved.Aftermath.Scene}" :
                        saved.Outcome == BattleOutcome.Victory ? $"{saved.BattleLabel} - 战果" : $"{saved.BattleLabel} - (第{saved.Turn,2}回合)");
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

    private void OpenMinimap()
    {
        if (chromeArt==null) return;
        if (smallWindow.Visible) { smallWindow.GrabFocus(); return; }
        smallWindow.ContentScaleSize = (Vector2I)miniature.CustomMinimumSize;
        smallWindow.ShowAtTopRight(scroll,new(8,30));
        miniature.QueueRedraw();
    }

    private bool ShowChoiceMinimap()
    {
        bool visible=smallWindow.Visible;
        OpenMinimap();
        return visible;
    }

    private void RestoreChoiceMinimap(bool wasVisible)
    {
        if (!wasVisible) smallWindow.Hide();
    }

    private async Task FindReadyUnit()
    {
        var ready=game!.Actors.Where(a=>a.Available).ToArray();
        if (ready.Length==0 || game.Stopped)
        {
            if (game.Stopped) return;
            await Dialog("检索未执行部队","没有可以行动的部队。");
            await EndOrRestart();
            return;
        }
        readyIndex=(readyIndex+1)%ready.Length;
        var actor=ready[readyIndex];
        FocusCell(actor.Position);
        var center=new Vector2(actor.Position.X*48+24,actor.Position.Y*48+24);
        board.WarpMouse(center);
    }

    private readonly record struct DisplayOptions(bool WaitForDialogue,bool Sound,bool Music,bool AutoMaximize,
        bool AutoMinimap,int MoveSpeed,int MessageSpeed,bool LevelDetail,int Skin);

    private static DisplayOptions LoadDisplayOptions()
    {
        var config = new ConfigFile();
        config.Load(SettingsFile);
        bool Toggle(string key,bool fallback) => config.GetValue("display",key,fallback).AsBool();
        int Number(string key,int fallback,int max) => Math.Clamp(config.GetValue("display",key,fallback).AsInt32(),0,max);
        return new(Toggle("manual_dialogue",true),Toggle("sound",true),Toggle("music",true),
            Toggle("auto_maximize",false),Toggle("auto_minimap",false),Number("move_speed",1,2),
            Number("message_speed",1,3),Toggle("level_detail",false),Number("skin",2,4));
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
        var maximize = Check(1038,autoMaximize);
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
        dialog.PopupCenteredOnOwner();
        try
        {
            if (!await done.Task) return;
            (autoMinimap,waitForDialogue,autoMaximize,levelDetail) = (mini.ButtonPressed,manual.ButtonPressed,maximize.ButtonPressed,growth.ButtonPressed);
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
            config.SetValue("display","auto_maximize",autoMaximize);
            config.SetValue("display","auto_minimap",autoMinimap);
            config.SetValue("display","move_speed",board.MoveSpeed);
            config.SetValue("display","message_speed",messageSpeed);
            config.SetValue("display","level_detail",levelDetail);
            config.SetValue("display","skin",dialogSkin);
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

    private async Task ShowReport(DialogLayout layout,bool hasCloseButton = true)
    {
        var dialog = new Window { Visible = false, Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme);
        var done = new TaskCompletionSource();
        void Close() => done.TrySetResult();
        if (hasCloseButton) layout.Button(2,Close);
        dialog.CloseRequested += Close;
        dialog.WindowInput += ev =>
        {
            if (!ev.IsActionPressed("ui_cancel")) return;
            dialog.SetInputAsHandled();
            Close();
        };
        dialog.PopupCenteredOnOwner();
        try { await done.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }

    private async Task ShowRoster()
    {
        var layout = chromeArt!.Layout(186);
        var dialog = new Window { Visible = false, Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme);
        var close = new TaskCompletionSource<bool>();
        dialog.CloseRequested += () => close.TrySetResult(true);
        dialog.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); close.TrySetResult(true); } };
        layout.Button(2,() => close.TrySetResult(true));
        var group = new ButtonGroup();
        var own = layout.Place(layout.Bounds(1033),new CheckBox { Text = "我军",ButtonGroup = group,ButtonPressed = true });
        var enemy = layout.Place(layout.Bounds(1043),new CheckBox { Text = "敌军",ButtonGroup = group });
        var tree = layout.Place(layout.Bounds(1026),new Tree { Columns = 11, HideRoot = true, ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row, AllowRmbSelect = true, ScrollHorizontalEnabled = false });
        string[] headers = ["武将名","部队属性","Lv","Exp","HP","MP","攻击","防御","精神","反应","士气"];
        int[] weights = [95,80,32,51,76,76,49,49,49,49,49];
        for (int i=0;i<headers.Length;i++)
        {
            tree.SetColumnTitle(i,headers[i]);
            tree.SetColumnExpandRatio(i,weights[i]);
            tree.SetColumnTitleAlignment(i,i == 0 ? HorizontalAlignment.Left : i is 1 or 4 or 5 ? HorizontalAlignment.Center : HorizontalAlignment.Right);
        }
        StyleReport(tree);
        int[] families = Enumerable.Range(0,27).Select(i => (int)chromeArt.Engine.ByteAt(0x486408+i)).ToArray();
        int sortColumn = 0;
        bool reversed = false;
        int SortValue(OfficerReading a) => sortColumn switch
        {
            0 => a.Id,
            1 => Array.IndexOf(families,a.Family)*3 - (a.ClassId < 39 ? a.ClassId%3 : 0),
            2 => -a.Level, 3 => -a.Experience, 4 => -a.HP, 5 => -a.MP, _ => -a.Stat(sortColumn-6)
        };
        void Fill()
        {
            tree.Clear();
            var root = tree.CreateItem();
            var party = storyScene?.World;
            IEnumerable<OfficerReading> readings = party == null
                ? game!.Actors.Where(a => a.Active && (a.Data.Side >= 2) == enemy.ButtonPressed)
                    .Select(a => new OfficerReading(game.World,a.Data.PersonId,a))
                : party.PartyMembers().Select(id => new OfficerReading(party,id));
            var actors = readings.OrderBy(a => a.Id).OrderBy(a => reversed ? -SortValue(a) : SortValue(a)).ToArray();
            // 0x4641C4 uses MulDiv per column; column zero receives the unallocated pixels.
            int width = (int)tree.Size.X - (actors.Length > 17 ? 12 : 0);
            int remaining = width;
            for (int i=weights.Length-1;i>=0;i--)
            {
                int w = i == 0 ? remaining : Mathf.RoundToInt((float)width*weights[i]/weights.Sum());
                tree.SetColumnExpand(i,false);
                tree.SetColumnCustomMinimumWidth(i,w);
                remaining -= w;
            }
            int count = 0;
            foreach (var actor in actors)
            {
                var row = tree.CreateItem(root);
                row.SetMetadata(0,actor.Id);
                row.SetText(0,actor.Name); row.SetText(1,OfficerData.ClassName(actor.ClassId));
                row.SetText(2,actor.Level.ToString()); row.SetText(3,actor.Experience == 255 ? "MAX" : actor.Experience.ToString());
                row.SetText(4,$"{actor.HP}/{actor.MaxHP}"); row.SetText(5,$"{actor.MP}/{actor.MaxMP}");
                for (int i=0;i<5;i++)
                {
                    row.SetText(6+i,actor.Stat(i).ToString());
                    if (actor.Buff(i) != 3) row.SetCustomColor(6+i,actor.Buff(i)<3 ? Colors.Red : Colors.Blue);
                }
                if ((actor.Status & 16) != 0) row.SetCustomColor(4,Colors.Red);
                if ((actor.Status & 4) != 0) row.SetCustomColor(5,Colors.Red);
                StripeRow(tree,row,count++);
                for (int i=1;i<11;i++) row.SetTextAlignment(i,i is 1 or 4 or 5 ? HorizontalAlignment.Center : HorizontalAlignment.Right);
            }
            // The native list paints the bands and column dividers below the final occupied row.
            while (count < 17)
            {
                var empty = tree.CreateItem(root);
                for (int i=0;i<11;i++) empty.SetSelectable(i,false);
                StripeRow(tree,empty,count++);
            }
        }
        tree.ColumnTitleClicked += (column,button) =>
        {
            if (button != (long)MouseButton.Left) return;
            reversed = column == sortColumn && !reversed;
            sortColumn = (int)column;
            Fill();
        };
        own.Visible = enemy.Visible = storyScene == null;
        own.Pressed += Fill;
        enemy.Pressed += Fill;
        Fill();
        OfficerWindow? details = null;
        void InspectRow(TreeItem? row)
        {
            if (row == null || row.GetMetadata(0).VariantType == Variant.Type.Nil) return;
            int id = row.GetMetadata(0).AsInt32();
            var actor = storyScene == null ? game!.Actor(id) : null;
            if (actor != null) FocusCell(actor.Position);
            if (details == null)
            {
                details = new OfficerWindow { Visible = false, ForceNative = true };
                dialog.AddChild(details);
                details.Setup(game!,OfficerData,board,chromeArt,Theme);
            }
            details.Display(new OfficerReading(storyScene?.World ?? game!.World,id,actor));
        }
        DialogLayout.BindReportRows(tree,(row,_) => InspectRow(row));
        dialog.PopupCenteredOnOwner();
        try { await close.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }

    private async Task ShowTerrainTables()
    {
        var art=chromeArt!;
        var tabs=new TabContainer();
        var families = game!.Data.Families;
        var terrainImages=new NativeResources(OriginalFiles.Resolve(directory,"Mapatr.dll"));
        int[] ids = [0,5,15,10];
        var elements = ids.Select(id => OriginalArt.Bitmap(OfficerData.StrategyIcons.Read(2,100+2*game!.strategies[id].Icon),keyIndexZero:true)).ToArray();
        foreach(bool costs in new[]{ false,true })
        {
            var tree=new Tree { Name=costs ? "消耗机动力":"地形效果", HideRoot=true,ColumnTitlesVisible=true,Columns=28 };
            StyleReport(tree);
            for(int i=0;i<28;i++)
            {
                tree.SetColumnTitle(i,art.Engine.TextAt(0x558100+i*5));
                tree.SetColumnExpand(i,false);
                tree.SetColumnCustomMinimumWidth(i,i==0 ? 124 : 36);
            }
            var root=tree.CreateItem();
            var order = Enumerable.Range(0,24).Where(t => art.Engine.ByteAt(0x4d5fbc+t)==1).ToArray();
            var rows = new Dictionary<int,TreeItem>();
            foreach (int terrain in order)
            {
                var row=tree.CreateItem(root);
                rows.Add(terrain,row);
                StripeRow(tree,row,row.GetIndex());
                row.CustomMinimumHeight = 48;
                var terrainImage = OriginalArt.Bitmap(terrainImages.Read(2,100+terrain));
                string name = game!.World.Tables.TerrainName(terrain,TerrainNames[terrain]);
                row.SetCellMode(0,TreeItem.TreeCellMode.Custom);
                row.SetCustomDrawCallback(0,Callable.From<TreeItem,Rect2>((_,rect) =>
                {
                    var canvas = tree.GetCustomDrawingCanvasItem();
                    var origin = rect.Position;
                    terrainImage?.Draw(canvas,origin+Vector2.Right);
                    tree.GetThemeDefaultFont().DrawString(canvas,origin+new Vector2(53,19),name,fontSize:12,modulate:Colors.Black);
                    var iconAt = origin+new Vector2(50,32);
                    for (int i=0;i<ids.Length;i++)
                    {
                        if (!game.TerrainAllowsStrategy(ids[i],(byte)terrain)) continue;
                        elements[i]?.Draw(canvas,iconAt);
                        iconAt.X += 17;
                    }
                }));
                for(int family=0;family<27;family++)
                {
                    var familyData = families[family];
                    int cost=familyData[terrain+30];
                    int effect=Math.Clamp((int)familyData[terrain],8,12);
                    bool unavailable=cost==255 || (!costs && familyData[terrain]==0);
                    row.SetText(family+1,unavailable ? "--" : (costs ? cost : effect).ToString());
                    int index=unavailable ? 0x1e : costs ? cost switch
                        { 1=>0x3d, 2=>0x5b, 3=>0x26, _=>0x1e }
                        : effect switch { 12=>0x24, 11=>0x26, 10=>0x5b, 9=>0x3d, _=>0x75 };
                    row.SetCustomColor(family+1,art.PaletteColor(index));
                }
            }
            int lastColumn = 0;
            bool reverse = false;
            tree.ColumnTitleClicked += (column,button) =>
            {
                if (button != (long)MouseButton.Left) return;
                reverse = column == lastColumn && !reverse;
                lastColumn = (int)column;
                int Value(int terrain)
                {
                    if (column == 0) return terrain;
                    var familyData = families[(int)column-1];
                    return costs ? -familyData[terrain+30] : familyData[terrain+30] == 255 ? 0 : -familyData[terrain];
                }
                foreach (int terrain in order.OrderBy(t => reverse ? -Value(t) : Value(t)).Reverse())
                    if (rows[terrain] != root.GetFirstChild()) rows[terrain].MoveBefore(root.GetFirstChild());
                foreach (var row in rows.Values)
                    for (int i=0;i<tree.Columns;i++)
                    {
                        row.ClearCustomBgColor(i);
                        if ((row.GetIndex() & 1) != 0) row.SetCustomBgColor(i,new Color(0,0,0,0.16f));
                    }
            };
            tabs.AddChild(tree);
        }
        var layout = art.Layout(335);
        layout.Place(layout.Bounds(1029),tabs);
        await ShowReport(layout);
    }
}
