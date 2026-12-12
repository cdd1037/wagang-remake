using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private sealed class TownOfficerPanel
    {
        private static readonly string[] GearNames = ["武器","护具","辅助"];
        private static readonly int[] StatKinds = [5,6,0,1,2,3,4,7];
        private readonly GameShell shell;
        private readonly ScriptWorld world;
        private readonly SortiePlan? sortie;
        private readonly TownOfficerSelector selector = new();
        private readonly Button previous = new() { Text = "上一武将" }, next = new() { Text = "下一武将" };
        private readonly Label level = new() { CustomMinimumSize = new(48,0),
            HorizontalAlignment = HorizontalAlignment.Center,VerticalAlignment = VerticalAlignment.Center };
        private readonly TextureRect portrait = new() { CustomMinimumSize = new(120,120),
            MouseFilter = Control.MouseFilterEnum.Stop,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        private OfficerWindow? details;
        private readonly GearSlot[] gear = new GearSlot[3];
        private readonly Label[] values = new Label[8], deltas = new Label[8];
        private readonly VBoxContainer panel;
        private bool enabled = true;
        private int hoveredSlot = -1;
        internal OfficerReading? Officer { get; private set; }
        internal event Action? PersonChanged;
        internal Action<int>? TakeOff { get; set; }

        internal TownOfficerPanel(GameShell shell,HBoxContainer parent,ScriptWorld world,DialogLayout layout,SortiePlan? sortie = null)
        {
            this.shell = shell;
            this.world = world;
            this.sortie = sortie;
            panel = new VBoxContainer { CustomMinimumSize = new(274,0) };
            panel.AddThemeConstantOverride("separation",8);
            parent.AddChild(panel);
            var heading = new HBoxContainer();
            heading.AddThemeConstantOverride("separation",8);
            panel.AddChild(heading);
            heading.AddChild(selector);
            heading.AddChild(level);
            foreach (int id in world.EquipmentParty())
            {
                var p = new OfficerReading(world,id);
                selector.AddOfficer(id,p.Name,shell.OfficerData.ClassName(p.ClassId),CannotSortie(id));
            }

            var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation",10);
            panel.AddChild(columns);
            var stats = new VBoxContainer { CustomMinimumSize = new(100,0) };
            columns.AddChild(stats);
            stats.AddChild(portrait);
            portrait.GuiInput += input =>
            {
                if (!enabled || Officer is not {} officer ||
                    input is not InputEventMouseButton { ButtonIndex:MouseButton.Right,Pressed:false } click ||
                    !new Rect2(Vector2.Zero,portrait.Size).HasPoint(click.Position)) return;
                portrait.AcceptEvent();
                Inspect(officer.Id);
            };
            selector.InspectRequested += Inspect;
            stats.AddChild(new Control { CustomMinimumSize = new(0,18) });
            var grid = new GridContainer { Columns = 3,SizeFlagsVertical = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("v_separation",7);
            stats.AddChild(grid);
            var inset = new StyleBoxFlat { BgColor = new Color(1,1,1,0.35f), BorderColor = new Color("a5a5a5"),
                BorderWidthLeft = 1,BorderWidthTop = 1,ContentMarginRight = 4,ContentMarginTop = 2 };
            string[] names = ["HP","MP","攻击","防御","精神","反应","士气","机动"];
            const Control.SizeFlags StatRow = Control.SizeFlags.Expand | Control.SizeFlags.ShrinkCenter;
            Label StatCell(int width)
            {
                var label = new Label { CustomMinimumSize = new(width,0),ClipText = true,
                    HorizontalAlignment = HorizontalAlignment.Right,VerticalAlignment = VerticalAlignment.Center,
                    SizeFlagsVertical = StatRow };
                label.AddThemeStyleboxOverride("normal",inset);
                label.Ready += () => label.CustomMinimumSize = new(width,label.GetMinimumSize().Y);
                grid.AddChild(label);
                return label;
            }
            for (int i=0;i<names.Length;i++)
            {
                grid.AddChild(new Label { Text = names[i],CustomMinimumSize = new(28,0),SizeFlagsVertical = StatRow });
                values[i] = StatCell(40);
                deltas[i] = StatCell(36);
            }

            float equipmentTop = layout.PixelBounds(1424).Position.Y;
            float equipmentHeight = layout.PixelBounds(1426).End.Y-equipmentTop;
            var equipment = new Control { CustomMinimumSize = new(133,equipmentHeight),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,MouseFilter = Control.MouseFilterEnum.Ignore };
            columns.AddChild(equipment);
            for (int slot=0;slot<gear.Length;slot++)
            {
                int index = slot;
                var entry = gear[slot] = new GearSlot(equipment,shell.chromeArt!,layout,slot,equipmentTop);
                var card = entry.Hit;
                card.MouseEntered += () =>
                {
                    hoveredSlot = index;
                    UpdateSlotHover();
                };
                card.MouseExited += () =>
                {
                    if (hoveredSlot != index) return;
                    hoveredSlot = -1;
                    UpdateSlotHover();
                };
                card.Pressed += () => TakeOff?.Invoke(index);
                card.GuiInput += input =>
                {
                    if (!enabled || Officer is not {} p || p.Equipment(index) >= 255 ||
                        input is not InputEventMouseButton { ButtonIndex:MouseButton.Right,Pressed:false }) return;
                    card.AcceptEvent();
                    shell.TownItemDetails(card.GetWindow(),world,world.WornItem(p.Id,index));
                };
            }

            var navigation = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            panel.AddChild(navigation);
            foreach (var button in new[]{previous,next})
            {
                DialogLayout.StyleButtonInk(button);
                button.CustomMinimumSize = new(68,25);
                navigation.AddChild(button);
            }
            previous.Pressed += () => selector.Choose(selector.Selected-1);
            next.Pressed += () => selector.Choose(selector.Selected+1);
            selector.ItemSelected += () => PersonChanged?.Invoke();
            selector.SoundRequested += shell.board.PlaySoundIfIdle;
        }

        private bool CannotSortie(int id) => sortie != null && !sortie.Forced.Contains(id) && !sortie.Optional.Contains(id);

        private void Inspect(int id)
        {
            if (details == null)
            {
                details = shell.CreateOfficerWindow(panel.GetWindow());
                details.Exclusive = true;
            }
            details.Display(new OfficerReading(world,id));
        }

        internal void SetEnabled(bool value)
        {
            if (enabled == value) return;
            enabled = value;
            panel.Modulate = value ? Colors.White : new Color(1,1,1,0.55f);
            Refresh();
        }

        internal void Refresh()
        {
            Officer = selector.SelectedId >= 0 ? new OfficerReading(world,selector.SelectedId) : null;
            selector.Disabled = !enabled || Officer == null;
            previous.Disabled = !enabled || selector.Selected <= 0;
            next.Disabled = !enabled || selector.Selected < 0 || selector.Selected+1 >= selector.ItemCount;
            bool canPromote = Officer is { ClassId:< 39 } promotable && promotable.ClassId%3 < 2 &&
                promotable.Level >= 20*(1+promotable.ClassId%3);
            bool cannotSortie = Officer is {} selected && CannotSortie(selected.Id);
            selector.ShowSelection(Officer?.Name ?? "",Officer is {} p ? shell.OfficerData.ClassName(p.ClassId) : "",
                canPromote && enabled ? DialogLayout.ReportDarkRed : Colors.Black,cannotSortie);
            level.Text = Officer is {} current ? $"Lv {current.Level}" : "Lv";
            portrait.Texture = enabled && Officer is {} officer ? shell.FaceTexture(world.Portrait(officer.Id),keyBlack:false) : null;
            portrait.TooltipText = enabled && Officer != null ? "右键查看武将情报" : "";
            bool full = TakeOff != null && world.Inventory.Equipment.Count() >= PartyInventory.Capacity;
            for (int slot=0;slot<gear.Length;slot++)
            {
                var piece = Officer == null ? StoredItem.Empty : world.WornItem(Officer.Id,slot);
                bool empty = piece.Id == 255;
                var entry = gear[slot];
                var card = entry.Hit;
                entry.Title.Text = GearNames[slot]+"∶ "+(empty ? "无" : shell.OfficerData.ItemName(piece.Id));
                entry.Picture.Texture = empty ? null : shell.chromeArt!.EquipmentIcon(shell.OfficerData,piece.Id);
                entry.Effect.Text = empty ? "" : shell.OfficerData.ItemPrimaryEffect(piece.Id,piece.Level);
                if (entry.Special is {} special)
                    special.Text = empty ? "" : shell.OfficerData.ItemSecondaryEffect(piece.Id,piece.Level);
                entry.UpdateExperience(piece,Officer,slot);
                card.Disabled = !enabled || empty || full || TakeOff == null;
            }
            UpdateSlotHover();
        }

        private void UpdateSlotHover()
        {
            int hovered = enabled && TakeOff != null ? hoveredSlot : -1;
            for (int i=0;i<gear.Length;i++)
            {
                var entry = gear[i];
                bool highlighted = i == hovered;
                entry.Highlight.Visible = highlighted;
                var title = entry.Title;
                title.AddThemeColorOverride("font_color",i == 2 && Officer?.Id == 11 ? Colors.DimGray :
                    highlighted ? title.GetThemeColor("selection_text","OfficerEquipment") : Colors.Black);
            }
            Preview(hovered >= 0 && Officer?.Equipment(hovered) < 255 ? hovered : -1,StoredItem.Empty);
        }

        internal void BindListPreview(Tree list,Func<TreeItem,StoredItem> read,Func<int,StoredItem,bool> canWear)
        {
            bool previewing = false;
            void Clear()
            {
                if (!previewing) return;
                previewing = false;
                Preview();
            }
            list.ItemSelected += () =>
            {
                if (Officer is not {} p || list.GetSelected() is not {} row) { Clear(); return; }
                var piece = read(row);
                if (!canWear(p.Id,piece)) { Clear(); return; }
                previewing = true;
                Preview(world.ItemSlot(piece.Id),piece);
            };
            // Deselecting rows under the header or empty space does not emit ItemSelected.
            list.GuiInput += input =>
            {
                if (input is InputEventMouseMotion motion && list.GetItemAtPosition(motion.Position) == null)
                    Clear();
            };
            list.MouseExited += Clear;
        }

        private void Preview(int slot = -1,StoredItem piece = default)
        {
            var p = Officer;
            int[]? current = p == null ? null : [p.MaxHP,p.MaxMP,p.Stat(0),p.Stat(1),p.Stat(2),p.Stat(3),p.Stat(4),p.BaseMovement];
            for (int i=0;i<values.Length;i++)
            {
                int delta = p == null || !enabled || slot < 0 ? 0 : p.EquipmentChange(slot,piece,StatKinds[i]);
                // 0x468EBE writes the projected value as well as the signed difference.
                SetStatText(values[i],current == null ? "" : StatText(current[i]+delta));
                SetStatText(deltas[i],delta == 0 ? "" : StatText(delta,"+0;-0"));
                if (delta != 0) deltas[i].AddThemeColorOverride("font_color",delta > 0 ? Colors.Blue : Colors.Red);
            }
        }

        private static string StatText(int value,string? format = null) =>
            value is < -9999 or > 9999 ? "…" : value.ToString(format);

        private static void SetStatText(Label label,string text)
        {
            label.Text = text;
            if (!label.IsInsideTree()) return;
            int usualSize = label.GetThemeDefaultFontSize(), size = usualSize;
            if (text.Length >= 4)
            {
                var font = label.GetThemeFont("font");
                float available = label.CustomMinimumSize.X-label.GetThemeStylebox("normal").GetMinimumSize().X;
                while (size > 1 && font.GetStringSize(text,fontSize:size).X > available) size--;
            }
            if (size == usualSize) label.RemoveThemeFontSizeOverride("font_size");
            else if (label.GetThemeFontSize("font_size") != size) label.AddThemeFontSizeOverride("font_size",size);
        }

        private sealed class GearSlot
        {
            internal readonly Button Hit = new() { Flat = true };
            internal readonly Label Title = new() { ClipText = true };
            internal readonly Label Effect = new() { ClipText = true };
            internal readonly Label? Special;
            internal readonly TextureRect Picture = new() { Size = new(32,32),MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            internal readonly Control Highlight;
            private readonly (Control Detail,Label Level,Action<int,int> SetExperience)? progress;

            internal GearSlot(Control equipment,BattleChromeArt chrome,DialogLayout layout,int index,float equipmentTop)
            {
                bool grows = index < 2;
                var frame = layout.PixelBounds(1424+index);
                var slot = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
                equipment.AddChild(slot);
                // Keep the frames and effect rows at the template's vertical positions.
                slot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
                slot.OffsetTop = frame.Position.Y-equipmentTop;
                slot.OffsetBottom = frame.End.Y-equipmentTop;
                var card = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
                slot.AddChild(card);
                card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                var surface = new StyleBoxFlat { BgColor = new Color(1,1,1,0.23f),BorderColor = new Color("a5a5a5") };
                surface.SetBorderWidthAll(1);
                card.AddThemeStyleboxOverride("panel",surface);
                T Place<T>(int id,T control,Control parent) where T : Control
                {
                    var bounds = layout.PixelBounds(id);
                    parent.AddChild(control);
                    DialogLayout.SetControlBounds(control,new Rect2(bounds.Position-frame.Position,bounds.Size));
                    return control;
                }
                Label PlaceText(int id,Label label,Control parent)
                {
                    label.ClipText = true;
                    label.VerticalAlignment = VerticalAlignment.Center;
                    return Place(id,label,parent);
                }
                Label PlaceEffect(int id,Label label)
                {
                    PlaceText(id,label,slot);
                    label.AnchorRight = 1;
                    label.OffsetRight = -2;
                    return label;
                }
                PlaceText(1391+index*3,Title,slot);
                Highlight = DialogLayout.AddEquipmentTitleHighlight(Title);
                var icon = Place(1410+index,new Panel { MouseFilter = Control.MouseFilterEnum.Ignore },slot);
                // 0x46337D resizes the icon control to the bitmap plus its sunken edges.
                icon.Size = new(34,34);
                icon.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor = Colors.Transparent,
                    BorderColor = new Color("a5a5a5"),BorderWidthLeft = 1,BorderWidthTop = 1 });
                icon.AddChild(Picture);
                Picture.Position = Vector2.One;
                PlaceEffect(index switch { 0 => 1401, 1 => 1400, _ => 1402 },Effect);
                if (grows)
                {
                    Special = PlaceEffect(1416+index,new Label());
                    var detail = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
                    slot.AddChild(detail);
                    PlaceText(1418+index*2,new Label { Text = "Lv" },detail);
                    var level = PlaceText(1392+index*3,new Label(),detail);
                    PlaceText(1419+index*2,new Label { Text = "Exp" },detail);
                    Place(1422+index,DialogLayout.CreateMeter(chrome,5,out var update,experience:true),detail);
                    progress = (detail,level,update);
                }
                // 0x469B7E tests the entire slot frame, while 0x46BDAC colors only the name.
                slot.AddChild(Hit);
                Hit.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                foreach (string state in new[]{"hover","pressed","hover_pressed","disabled"})
                    Hit.AddThemeStyleboxOverride(state,new StyleBoxEmpty());
            }

            internal void UpdateExperience(StoredItem piece,OfficerReading? officer,int slot)
            {
                if (progress is not {} controls) return;
                controls.Detail.Visible = officer != null && piece.Id != 255;
                if (!controls.Detail.Visible) return;
                controls.Level.Text = piece.Level.ToString();
                controls.SetExperience(piece.Experience,officer!.EquipmentNextLevel(slot));
            }
        }
    }
}
