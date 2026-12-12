using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal enum SaveView { Recent, Manual, Auto, Quick, Number }

internal readonly record struct SaveMenuPosition(SaveView View,int Number,int Offset);

// Each tab has a cursor while the menu is open. Only the numbered list's cursor survives a restart.
internal sealed class SaveSlotBrowser
{
    private readonly record struct Cursor(int Number,bool Auto,int Offset);
    private readonly Dictionary<SaveView,Cursor> cursors = new();
    private readonly SaveView numbered;
    private List<SaveSlot> slots;

    internal bool Writing { get; }
    internal IReadOnlyList<SaveView> Tabs { get; }
    internal SaveView View { get; private set; }
    internal SaveSlot[] Rows { get; private set; } = [];
    internal int SelectedIndex { get; set; }
    internal int Offset { get; private set; }
    internal SaveMenuPosition Position
    {
        get
        {
            var cursor = cursors[numbered];
            return new(View,cursor.Number,cursor.Offset);
        }
    }

    internal SaveSlotBrowser(List<SaveSlot> slots,bool writing,SaveMenuPosition position = default)
    {
        this.slots = slots;
        Writing = writing;
        numbered = writing ? SaveView.Number : SaveView.Manual;
        Tabs = writing ? [SaveView.Recent,numbered] : [SaveView.Recent,numbered,SaveView.Auto,SaveView.Quick];
        cursors[numbered] = new(position.Number,false,position.Offset);
        Show(Tabs.Contains(position.View) ? position.View : SaveView.Recent);
    }

    internal bool CanSelect(SaveSlot slot) => Writing || slot.Modified.HasValue;

    internal void Remember(int index,int offset)
    {
        var slot = Rows[index];
        cursors[View] = new(slot.Number,slot.Auto,offset);
    }

    internal void Reload(List<SaveSlot> updated)
    {
        slots = updated;
        Show(View);
    }

    internal void Show(SaveView view)
    {
        View = view;
        Rows = VisibleSlots().ToArray();
        SelectedIndex = cursors.TryGetValue(view,out var cursor)
            ? Array.FindIndex(Rows,s => s.Number == cursor.Number && s.Auto == cursor.Auto) : -1;
        if (SelectedIndex >= 0 && CanSelect(Rows[SelectedIndex]))
        {
            Offset = cursor.Offset;
            return;
        }
        // If a remembered manual slot is now empty, continue with the next occupied number.
        SelectedIndex = Array.FindIndex(Rows,Math.Max(0,SelectedIndex),CanSelect);
        Offset = 0;
    }

    private IEnumerable<SaveSlot> VisibleSlots()
    {
        if (View == SaveView.Number) return slots;
        if (View == SaveView.Manual) return slots.Where(s => !s.Auto && !s.Quick);
        if (View == SaveView.Quick) return slots.Where(s => s.Quick);
        var recent = slots.Where(s => s.Modified.HasValue).OrderByDescending(s => s.Modified);
        if (View == SaveView.Auto) return recent.Where(s => s.Auto);
        return Writing && slots.FirstOrDefault(s => !s.Modified.HasValue) is {} empty ? recent.Prepend(empty) : recent;
    }
}
