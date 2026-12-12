using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

internal enum SaveAction { Cancel, Select, Browse, Import }

internal partial class SaveSlotWindow : Window
{
    private const int Width = 528, ListTop = 38, RowHeight = 21, ListHeight = 20*RowHeight;
    private const int FooterTop = ListTop+ListHeight+8;
    private readonly Tree list = new()
    {
        Position = new(10,ListTop), Size = new(Width,ListHeight), Columns = 4, HideRoot = true,
        SelectMode = Tree.SelectModeEnum.Row, ScrollHorizontalEnabled = false, AutoTooltip = false
    };
    private SaveSlotBrowser browser = null!;
    private TaskCompletionSource<(SaveAction,SaveSlot?)>? pending;
    private bool hovering;

    internal void Open(InterfaceArt art,Theme theme,SaveSlotBrowser slots)
    {
        browser = slots;
        var layout = art.Layout(browser.Writing ? 338 : 337,decorate:false);
        layout.Size = new(Width+20,FooterTop+34);
        layout.SetUpWindow(this,theme);

        var top = new HBoxContainer { Position = new(10,7),Size = new(Width,24) };
        var bottom = new HBoxContainer { Position = new(10,FooterTop),Size = new(Width,27) };
        layout.AddChild(top);
        layout.AddChild(list);
        layout.AddChild(bottom);
        SaveListStyle.Apply(layout,list,browser.Writing);
        BuildTabs(top);
        ConfigureList();
        BuildFooter(bottom);
        CloseRequested += Cancel;
        WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel") &&
                input is not InputEventMouseButton { ButtonIndex:MouseButton.Right,Pressed:true }) return;
            SetInputAsHandled();
            Cancel();
        };
        RefreshRows();
        this.PopupCenteredOnOwner();
    }

    internal Task<(SaveAction,SaveSlot?)> WaitForAction()
    {
        pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        list.GrabFocus();
        return pending.Task;
    }

    private void Submit(SaveAction action,SaveSlot? slot = null) => pending?.TrySetResult((action,slot));
    private void Cancel() => Submit(SaveAction.Cancel);

    private void BuildTabs(HBoxContainer top)
    {
        var group = new ButtonGroup();
        foreach (var view in browser.Tabs)
        {
            string text = view switch
            {
                SaveView.Recent => "最近", SaveView.Number => "按编号", SaveView.Manual => "手动",
                SaveView.Auto => "自动", SaveView.Quick => "快存", _ => throw new ArgumentOutOfRangeException()
            };
            var tab = new Button { Text = text,ToggleMode = true,ButtonGroup = group,
                ButtonPressed = view == browser.View,CustomMinimumSize = new(62,0) };
            DialogLayout.StyleButtonInk(tab);
            top.AddChild(tab);
            tab.Pressed += () =>
            {
                if (view != browser.View)
                {
                    RememberPosition();
                    browser.Show(view);
                    RefreshRows();
                }
                list.GrabFocus();
            };
        }
    }

    private void BuildFooter(HBoxContainer bottom)
    {
        bool writing = browser.Writing;
        if (writing || UserData.IsBattleTest)
        {
            var browse = new Button { Text = writing ? "另存为…" : "选择文件…",CustomMinimumSize = new(80,0) };
            bottom.AddChild(browse);
            DialogLayout.StyleButtonInk(browse);
            browse.Pressed += () => Submit(SaveAction.Browse);
        }
        else
        {
            var more = new MenuButton { Text = "更多 ▾",Flat = false,CustomMinimumSize = new(74,0) };
            bottom.AddChild(more);
            var popup = more.GetPopup();
            DialogLayout.StyleMenuPopup(popup);
            popup.AddItem("选择文件…",(int)SaveAction.Browse);
            popup.AddSeparator();
            popup.AddItem("导入原版全部存档…",(int)SaveAction.Import);
            popup.IdPressed += id => Submit((SaveAction)id);
        }
        bottom.AddSpacer(false);
        var cancel = new Button { Text = "取消",CustomMinimumSize = new(76,0) };
        bottom.AddChild(cancel);
        DialogLayout.StyleButtonInk(cancel);
        cancel.Pressed += Cancel;
    }

    private void ConfigureList()
    {
        foreach (var (column,width) in new[]{ (0,62),(1,44),(3,113) })
        {
            list.SetColumnExpand(column,false);
            list.SetColumnCustomMinimumWidth(column,width);
        }
        // Hover changes the active row for Enter without overwriting the user's bookmark.
        list.ItemSelected += () =>
        {
            if (!hovering && list.GetSelected() is {} row) browser.SelectedIndex = row.GetIndex();
        };
        list.GuiInput += input =>
        {
            if (input is not InputEventMouseMotion motion || list.GetItemAtPosition(motion.Position) is not {} row ||
                !row.IsSelectable(0) || row.IsSelected(0)) return;
            hovering = true;
            try { row.Select(0); }
            finally { hovering = false; }
        };
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button != MouseButton.Left || !row.IsSelectable(0)) return;
            if (!row.IsSelected(0)) row.Select(0);
            browser.SelectedIndex = row.GetIndex();
            Submit(SaveAction.Select,browser.Rows[browser.SelectedIndex]);
        });
    }

    internal void RememberPosition()
    {
        if (browser.Rows.Length == 0) return;
        int scroll = Mathf.RoundToInt(list.GetScroll().Y);
        int index = browser.SelectedIndex;
        // Scrolling alone can leave the selection outside the viewport.
        if ((index+1)*RowHeight <= scroll || index*RowHeight >= scroll+ListHeight)
            index = Math.Min((scroll+RowHeight-1)/RowHeight,browser.Rows.Length-1);
        browser.Remember(index,index*RowHeight-scroll);
    }

    internal void Reload(List<SaveSlot> slots)
    {
        RememberPosition();
        browser.Reload(slots);
        RefreshRows();
    }

    private void RefreshRows()
    {
        list.Clear();
        var root = list.CreateItem();
        if (browser.Rows.Length == 0)
        {
            var empty = root.CreateChild();
            empty.SetText(2,browser.View switch
            {
                SaveView.Manual => "暂无手动存档",
                SaveView.Auto => "暂无自动存档",
                SaveView.Quick => "暂无快速存档",
                _ => "暂无存档"
            });
            for (int i=0;i<list.Columns;i++) empty.SetSelectable(i,false);
            return;
        }

        DateTime today = DateTime.Today;
        foreach (var slot in browser.Rows) FillRow(root.CreateChild(),slot,today);
        var row = root.GetChild(browser.SelectedIndex);
        row.Select(0);
        list.ScrollToItem(row);
        // Tree exposes no pixel scroll setter. Preserve the bookmarked row's offset.
        if (list.GetChildren(true).OfType<VScrollBar>().FirstOrDefault() is {} bar)
            bar.Value = browser.SelectedIndex*RowHeight-Math.Clamp(browser.Offset,1-RowHeight,ListHeight-1);

        var font = list.GetThemeFont("font");
        int size = list.GetThemeFontSize("font_size");
        int width = list.GetColumnWidth(2)-list.GetThemeConstant("h_separation")*2;
        foreach (var item in root.GetChildren())
        {
            string description = item.GetText(2);
            if (font.GetStringSize(description,fontSize:size).X > width) item.SetTooltipText(2,description);
        }
    }

    private void FillRow(TreeItem row,SaveSlot slot,DateTime today)
    {
        bool create = !slot.Modified.HasValue && browser.View == SaveView.Recent;
        bool disabled = !browser.CanSelect(slot);
        for (int col=0;col<list.Columns;col++)
        {
            DialogLayout.StyleListCellInk(list,row,col,disabled ? SaveListStyle.DisabledInk : null);
            if (col != 2) row.SetTextAlignment(col,HorizontalAlignment.Center);
            if (disabled) row.SetSelectable(col,false);
        }
        row.SetText(0,browser.View switch
        {
            SaveView.Recent => create ? $"新建 {slot.Number:D2}" : slot.Label,
            SaveView.Quick => "快存",
            _ => $"No.{slot.Number:D2}"
        });
        row.SetText(1,slot.Summary.AverageLevel is int level ? $"Lv.{level}" : "");
        row.SetText(2,create ? "保存到首个空档位" : slot.Summary.Description);
        row.SetTextOverrunBehavior(2,TextServer.OverrunBehavior.TrimEllipsis);
        if (slot.Modified is {} time)
        {
            row.SetText(3,SaveTime(time,today));
            row.SetTooltipText(3,time.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
        }
    }

    private static string SaveTime(DateTime time,DateTime today)
    {
        string format = time.Date == today ? "今天 HH:mm" : time.Date == today.AddDays(-1) ? "昨天 HH:mm" :
            time.Year == today.Year ? "MM-dd HH:mm" : "yyyy-MM-dd HH:mm";
        return time.ToString(format,CultureInfo.InvariantCulture);
    }
}
