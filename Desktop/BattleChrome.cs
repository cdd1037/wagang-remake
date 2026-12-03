using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private const string DisplaySettings = "user://battle-display.cfg";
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
    private bool autoMinimap;

    private void InitChrome()
    {
        BuildMenu("文件", [102,101,0,112,0,PickDirectory]);
        BuildMenu("功能", [107,110,109]);
        BuildMenu("情报", [105,40147,40150,40151,106,108,0,40073]);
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
            button.AddThemeColorOverride("icon_disabled_color",new Color(1,1,1,0.35f));
            button.Pressed += () => InvokeChrome(id);
            rail.AddChild(button);
            toolButtons.Add(id,button);
        }
        smallWindow = new Window { Title="战场缩小图", Visible=false, Transient=true, Unresizable=true,
            ForceNative=true, PopupWindow=false };
        miniature = new BattleMiniature();
        smallWindow.AddChild(miniature);
        miniature.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(smallWindow);
        smallWindow.CloseRequested += smallWindow.Hide;
        board.StrikeVisibilityChanged += miniature.QueueRedraw;
        scroll.GetHScrollBar().ValueChanged += _ => miniature.QueueRedraw();
        scroll.GetVScrollBar().ValueChanged += _ => miniature.QueueRedraw();
        scroll.Resized += miniature.QueueRedraw;
        scroll.Resized += board.QueueRedraw;
        var timer = new Timer { WaitTime=0.5, Autostart=true };
        timer.Timeout += SyncWindowDpi;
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

    private static void StyleReport(Tree tree)
    {
        tree.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=Colors.White });
        tree.AddThemeColorOverride("font_color",Colors.Black);
        tree.AddThemeFontSizeOverride("font_size",14);
    }

    private static string ChromeCaption(int id) => id switch
    {
        112 => "结束游戏", 40073 => "版本情报", PickDirectory => "原版目录…",
        _ => Tools.First(t => t.Id == id).Caption
    };

    private void BuildMenu(string title,int[] ids)
    {
        var menu = new MenuButton { Text=title, SwitchOnHover=true, Flat=true };
        menu.AddThemeColorOverride("font_color",Colors.Black);
        menu.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        menu.AddThemeFontSizeOverride("font_size",13);
        var menuStyle = new StyleBoxFlat { BgColor=Colors.Transparent,
            ContentMarginTop=0,ContentMarginBottom=0,ContentMarginLeft=6,ContentMarginRight=6 };
        menu.AddThemeStyleboxOverride("normal",menuStyle);
        menu.AddThemeStyleboxOverride("disabled",menuStyle);
        foreach (string state in new[] { "hover", "pressed", "hover_pressed" })
        {
            if (!menu.HasThemeStylebox(state)) continue;
            var style = (StyleBox)menu.GetThemeStylebox(state).Duplicate();
            foreach (Side side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom })
                style.SetContentMargin(side,menuStyle.GetContentMargin(side));
            menu.AddThemeStyleboxOverride(state,style);
        }
        var popup=menu.GetPopup();
        popup.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=Color.Color8(240,240,240), BorderColor=Colors.Gray,
            BorderWidthLeft=1, BorderWidthTop=1, BorderWidthBottom=1, BorderWidthRight=1,
            ContentMarginLeft=2,ContentMarginTop=2,ContentMarginBottom=2,ContentMarginRight=2 });
        popup.AddThemeColorOverride("font_color",Colors.Black);
        popup.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        popup.AddThemeFontSizeOverride("font_size",14);
        foreach (int id in ids)
            if (id == 0) popup.AddSeparator();
            else popup.AddItem(ChromeCaption(id),id);
        popup.IdPressed += id => InvokeChrome((int)id);
        GetNode<HBoxContainer>("%Menus").AddChild(menu);
        mainMenus.Add(menu);
    }

    private void BindChrome(string path,BattleSession battle,bool defaultMinimap)
    {
        chromeArt = new BattleChromeArt(path,battle);
        // Native slots 0, 10 and 11 are the field arrow and the two page-advance frames.
        cursorFrames = [OriginalArt.MouseCursor(chromeArt.Engine.Read(1,9)),
            OriginalArt.MouseCursor(chromeArt.Engine.Read(1,10)),OriginalArt.MouseCursor(chromeArt.Engine.Read(1,11))];
        SetTownChrome(false);
        GetNode<Label>("%MapTitle").Text = battle.BattleLabel;
        var commands = GetNode<HBoxContainer>("%TownCommandRow");
        foreach (var (name,id) in new[]{ ("出征",341),("装备",344),("买进",343),("卖出",342) })
        {
            var button = name == "出征" ? GetNode<Button>("%TownSortie") : commands.GetNodeOrNull<Button>(name);
            if (button == null)
            {
                button = new Button { Name = name,Disabled = true,TooltipText = $"{name}（尚未接入）" };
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
        miniature.Bind(chromeArt,battle,scroll,board.OnPresentedMap,() => !busy && !battle.Stopped && battle.Phase == OpeningPhase.Player);
        smallWindow.Hide();
        var settings=new ConfigFile();
        settings.Load(DisplaySettings);
        autoMinimap=settings.GetValue("display","auto_minimap",defaultMinimap).AsBool();
        messageSpeed=Math.Clamp(settings.GetValue("display","message_speed",messageSpeed).AsInt32(),0,3);
        waitForDialogue=settings.GetValue("display","manual_dialogue",waitForDialogue).AsBool();
        if (autoMinimap) Callable.From(() => OpenMinimap()).CallDeferred();
        readyTurn=-1;
        weatherKind=-1;
        UpdateWeather();
    }

    private void UpdateWeather()
    {
        if (game == null || chromeArt == null) return;
        if (weatherKind!=game.WeatherKind)
        {
            weatherKind=game.WeatherKind;
            weatherFrame=0;
        }
        var weather=GetNode<TextureRect>("%Weather");
        weather.Texture=chromeArt.WeatherFrame(weatherKind,weatherFrame);
        weather.TooltipText=WeatherLabels[weatherKind];
    }

    private bool ChromeEnabled(int id)
    {
        if (storyScene != null)
            return townInput != null && !townReport && id is 107 or 40147 or 40150 or 40151 or 40073;
        if (busy) return false;
        if (id == 101) return game?.CanSave == true;
        if (id == 102) return directory.Length != 0 && game?.Selected == null;
        if (id is 104 or 112 or PickDirectory or 40073) return true;
        if (game == null || game.Input != PlayerInput.SelectUnit || (id==110 && game.Stopped)) return false;
        return game.Phase == OpeningPhase.Player || game.Stopped;
    }

    private void RefreshChrome()
    {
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
            var button = toolButtons[id];
            button.Visible = !town || slot < 8;
            var texture = town ? chromeArt!.TownToolbar : chromeArt!.Toolbar;
            button.Icon = texture == null || !button.Visible ? null : new AtlasTexture
                { Atlas = texture, Region = new Rect2(slot*24,0,24,town ? 28 : 24) };
            slot++;
        }
        foreach (string node in new[]{"Weather","TitleBand","RoundBand","TurnProgress","MapTitle","Cell","Round"})
            GetNode<Control>("%"+node).Visible = !town;
        GetNode<Control>("Top").CustomMinimumSize = new(0,town ? 34 : 56);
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
            case 40073: await Dialog("版本情报","兴唐传·瓦岗山异闻录【归唐之章完结篇】\n轩辕学院 2005–2024\n桌面独立重制"); break;
        }
    }

    private async Task ChooseBattleSave(bool writing)
    {
        const string folder = "user://battles";
        try
        {
            Directory.CreateDirectory(ProjectSettings.GlobalizePath(folder));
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
            picker.PopupCenteredRatio(0.7f);
            string? file;
            try { file = await chosen.Task; }
            finally { picker.Hide(); picker.QueueFree(); }
            if (file == null) return;
            string path = ProjectSettings.GlobalizePath(file);
            if (writing)
            {
                game!.Save(path);
                await Dialog("战场进度",$"已保存到 {Path.GetFileName(path)}。");
            }
            else
            {
                var next = BattleSession.FromSave(directory,path);
                string where = next.Aftermath.Scene > 0 ? $"战后剧情第 {next.Aftermath.Scene} 段结束处" : next.Outcome == BattleOutcome.Victory ? $"{next.BattleLabel}战果" : $"{next.BattleLabel}第 {next.Turn} 回合";
                if (game != null && !game.Stopped &&
                    !await Dialog("读取战场进度",$"读取{where}？当前未保存的行动将被替换。",true)) return;
                await Load(directory,false,next);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog(writing ? "保存失败" : "读取失败",ex.Message);
        }
    }

    private void OpenMinimap()
    {
        if (chromeArt==null) return;
        if (smallWindow.Visible) { smallWindow.GrabFocus(); return; }
        ScaleNativeWindow(smallWindow,desktopScale,miniature.CustomMinimumSize);
        var transform = scroll.GetScreenTransform();
        var rightEdge = transform * new Vector2(scroll.Size.X - 8,30);
        var leftEdge = transform * Vector2.Zero;
        smallWindow.Position = new Vector2I(Mathf.RoundToInt(Mathf.Max(leftEdge.X,rightEdge.X-smallWindow.Size.X)),
            Mathf.RoundToInt(rightEdge.Y));
        smallWindow.Show();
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

    private async Task ShowDisplaySettings()
    {
        var box = new VBoxContainer();
        var row = new HBoxContainer();
        box.AddChild(row);
        row.AddChild(new Label { Text="讯息显示速度" });
        var speed = new OptionButton();
        foreach (string caption in new[]{"快","普通","慢"}) speed.AddItem(caption);
        speed.Select(Math.Min(messageSpeed,2));
        row.AddChild(speed);
        var manual = new CheckButton { Text="会话窗口不自动关闭", ButtonPressed=waitForDialogue };
        box.AddChild(manual);
        var option=new CheckButton { Text="战斗时，自动显示战场缩小图", ButtonPressed=autoMinimap };
        box.AddChild(option);
        if (!await ShowChromePanel("环境设定",box,new Vector2I(320,192))) return;
        autoMinimap=option.ButtonPressed;
        waitForDialogue=manual.ButtonPressed;
        messageSpeed=speed.Selected;
        var config=new ConfigFile();
        config.Load(DisplaySettings);
        config.SetValue("display","auto_minimap",autoMinimap);
        config.SetValue("display","message_speed",messageSpeed);
        config.SetValue("display","manual_dialogue",waitForDialogue);
        if (config.Save(DisplaySettings)!=Error.Ok) GD.PushWarning("战场显示设置保存失败。");
    }

    private async Task<bool> ShowChromePanel(string title,Control body,Vector2I size)
    {
        var dialog=new AcceptDialog { Title=title, OkButtonText="确定",Transient=true,Exclusive=true };
        var done=new TaskCompletionSource<bool>();
        dialog.Confirmed+=()=>done.TrySetResult(true);
        dialog.Canceled+=()=>done.TrySetResult(false);
        dialog.AddChild(body);
        AddChild(dialog);
        dialog.PopupCentered(size.Min((Vector2I)GetViewportRect().Size));
        bool accepted=await done.Task;
        dialog.Hide();
        dialog.QueueFree();
        return accepted;
    }

    private async Task ShowRoster()
    {
        var box=new VBoxContainer();
        var side=new OptionButton();
        side.AddItem("我军");
        side.AddItem("敌军");
        var tree=new Tree { Columns=11, HideRoot=true,ColumnTitlesVisible=true,
            SizeFlagsVertical=SizeFlags.ExpandFill, CustomMinimumSize=new Vector2(0,200) };
        StyleReport(tree);
        string[] headers=["武将名","部队属性","Lv","Exp","HP","MP","攻击","防御","精神","反应","士气"];
        for(int i=0;i<headers.Length;i++)
        {
            tree.SetColumnTitle(i,headers[i]);
            tree.SetColumnCustomMinimumWidth(i,i<2 || i is 4 or 5 ? 68 : 38);
        }
        box.AddChild(side); box.AddChild(tree);
        void Fill()
        {
            tree.Clear();
            var root=tree.CreateItem();
            foreach(var a in game!.Actors.Where(a=>a.Active && (a.Data.Side==2)==(side.Selected==1)).OrderBy(a=>a.Data.PersonId))
            {
                var row=tree.CreateItem(root);
                row.SetMetadata(0,a.Data.PersonId);
                row.SetText(0,a.Data.Name);
                row.SetText(1,chromeArt!.Engine.TextAt(chromeArt.Engine.IntAt(0x48bea8+4*a.Data.ClassId)));
                row.SetText(2,a.Level.ToString());
                row.SetText(3,a.Experience.ToString());
                row.SetText(4,$"{a.HP}/{a.MaxHP}");
                row.SetText(5,$"{a.MP}/{a.MaxMP}");
                for (int i=0;i<5;i++) row.SetText(6+i,a.Stat(i).ToString());
            }
        }
        Fill();
        side.ItemSelected+=_=>Fill();
        var dialog=new AcceptDialog { Title="部队情报一览",OkButtonText="确定",Transient=true,Exclusive=true };
        var close=new TaskCompletionSource<bool>();
        dialog.Confirmed+=()=>close.TrySetResult(true);
        dialog.Canceled+=()=>close.TrySetResult(false);
        dialog.AddChild(box); AddChild(dialog);
        tree.ItemSelected+=async ()=>
        {
            if (tree.GetSelected() is not {} row) return;
            var actor=game!.Actor(row.GetMetadata(0).AsInt32());
            FocusCell(actor.Position);
            dialog.Hide();
            await Inspect(actor);
            if (officerWindow is { Visible:true } details) await ToSignal(details,Window.SignalName.VisibilityChanged);
            if (IsInsideTree()) dialog.PopupCentered(new Vector2I(650,335).Min((Vector2I)GetViewportRect().Size));
        };
        dialog.PopupCentered(new Vector2I(650,335).Min((Vector2I)GetViewportRect().Size));
        await close.Task;
        dialog.Hide(); dialog.QueueFree();
    }

    private async Task ShowTerrainTables()
    {
        var art=chromeArt!;
        var tabs=new TabContainer();
        var terrainImages=new Wagang.Original.NativeResources(Path.Combine(directory,"Mapatr.dll"));
        foreach(bool costs in new[]{ false,true })
        {
            var tree=new Tree { Name=costs ? "消耗机动力":"地形效果", HideRoot=true,ColumnTitlesVisible=true,Columns=28 };
            StyleReport(tree);
            for(int i=0;i<28;i++)
            {
                tree.SetColumnTitle(i,art.Engine.TextAt(0x558100+i*5));
                tree.SetColumnCustomMinimumWidth(i,i==0 ? 146 : 52);
            }
            var root=tree.CreateItem();
            for(int terrain=0;terrain<24;terrain++)
            {
                if (art.Engine.ByteAt(0x4d5fbc+terrain)!=1) continue;
                var row=tree.CreateItem(root);
                string elements = "";
                if (terrain is 0 or 1 or 2 or 8 or 16 or >=18 and <=24) elements += "火";
                if (terrain is >=7 and <=10 or 13) elements += "水";
                if (terrain is 3 or 4) elements += "地";
                if (terrain is 0 or 1 or 3 or 4 or >=7 and <=10 or 13) elements += "风";
                row.SetText(0,$"{game!.World.Tables.TerrainName(terrain,TerrainNames[terrain])}　{elements}");
                row.SetIcon(0,OriginalArt.Bitmap(terrainImages.Read(2,100+terrain)));
                for(int family=0;family<27;family++)
                {
                    int offset=family*60+terrain;
                    int cost=art.Families[offset+30];
                    int effect=Math.Clamp((int)art.Families[offset],8,12);
                    bool unavailable=cost==255 || (!costs && art.Families[offset]==0);
                    row.SetText(family+1,unavailable ? "--" : (costs ? cost : effect).ToString());
                    int index=unavailable ? 0x1e : costs ? cost switch
                        { 1=>0x3d, 2=>0x5b, 3=>0x26, _=>0x1e }
                        : effect switch { 12=>0x24, 11=>0x26, 10=>0x5b, 9=>0x3d, _=>0x75 };
                    row.SetCustomColor(family+1,art.PaletteColor(index));
                }
            }
            tabs.AddChild(tree);
        }
        await ShowChromePanel("地形情报一览",tabs,new Vector2I(615,360));
    }
}
