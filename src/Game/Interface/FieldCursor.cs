using System;
using System.Linq;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

public partial class GameShell
{
    private const int TownHandCursorFrame = 3;
    private Image[] cursorFrames = [];
    private Image[]? scaledCursorFrames;
    private Image? activeCursor;
    private bool pointerInWindow;
    private bool refreshHoverAfterDialogue;

    private void AttachFieldCursor(Window window)
    {
        window.MouseEntered += PointerEntered;
        window.MouseExited += PointerExited;
        window.FocusExited += ResetFieldCursor;
        pointerInWindow = window.GuiGetHoveredControl() != null ||
            DisplayServer.GetWindowAtScreenPosition(DisplayServer.MouseGetPosition()) == window.GetWindowId();
    }

    private void DetachFieldCursor(Window window)
    {
        window.MouseEntered -= PointerEntered;
        window.MouseExited -= PointerExited;
        window.FocusExited -= ResetFieldCursor;
        ResetFieldCursor();
    }

    private void BindFieldCursorArt(NativeResources engine)
    {
        // Arrow, two page-advance frames, town hand, then the eight edge scroll arrows in resource order.
        cursorFrames = [
            OriginalArt.MouseCursor(engine.Read(1,9)),
            OriginalArt.MouseCursor(engine.Read(1,10)),
            OriginalArt.MouseCursor(engine.Read(1,11)),
            OriginalArt.MouseCursor(engine.Read(1,12)),
            ..Enumerable.Range(1,8).Select(resource => OriginalArt.MouseCursor(engine.Read(1,resource)))
        ];
        scaledCursorFrames = null;
    }

    public override void _Process(double delta)
    {
        var hovered = GetFieldHover();
        if (hovered != board && hovered != messages)
        {
            ResetFieldCursor();
            return;
        }

        bool townHand = UpdateTownHover(hovered == board);
        int narrationFrame = board.NarrationCursorFrame;
        int frame = narrationFrame == 0 ? messages.CursorFrame : narrationFrame;
        if (townHand) frame = TownHandCursorFrame;
        else if (frame == 0 && hovered == board)
            frame = EdgeCursorFrame(board.EdgeScrollDirection(GetGlobalMousePosition()));
        ApplyFieldCursor(CursorImage(frame));
    }

    private static int EdgeCursorFrame(Vector2I direction)
    {
        int resource = (direction.X,direction.Y) switch
        {
            (0,1) => 1,
            (-1,1) => 2,
            (-1,-1) => 3,
            (-1,0) => 4,
            (1,1) => 5,
            (1,-1) => 6,
            (1,0) => 7,
            (0,-1) => 8,
            _ => 0
        };
        return resource == 0 ? 0 : TownHandCursorFrame + resource;
    }

    private Control? GetFieldHover()
    {
        var window = GetWindow();
        bool refreshHover = refreshHoverAfterDialogue;
        refreshHoverAfterDialogue = false;
        // The root viewport can still report the board under an embedded menu.
        if (!pointerInWindow || !window.HasFocus() || game == null || cursorFrames.Length == 0 ||
            MainMenuOpen || !board.InVisibleMap(GetGlobalMousePosition()))
            return null;

        var hovered = window.GuiGetHoveredControl();
        if (hovered != null || !refreshHover) return hovered;

        // Hiding the dialogue clears Godot's hover until the next pointer event.
        var position = window.GetMousePosition();
        using var motion = new InputEventMouseMotion
        {
            WindowId = window.GetWindowId(),
            Position = position,
            GlobalPosition = position,
            ButtonMask = Input.GetMouseButtonMask()
        };
        window.PushInput(motion, inLocalCoords:true);
        return window.GuiGetHoveredControl();
    }

    private Image CursorImage(int frame)
    {
        Image original = cursorFrames[frame];
        // Windows takes a physical-pixel bitmap. macOS and Wayland scale logical cursor sizes.
        if (!OperatingSystem.IsWindows()) return original;

        int originalSize = original.GetWidth();
        int size = Math.Min(256, Mathf.RoundToInt(originalSize * windowSizing.DisplayScale));
        if (size == originalSize) return original;
        if (scaledCursorFrames == null || scaledCursorFrames[frame].GetWidth() != size)
        {
            scaledCursorFrames = cursorFrames.Select(image =>
            {
                var scaled = (Image)image.Duplicate();
                scaled.Resize(size, size, Image.Interpolation.Nearest);
                return scaled;
            }).ToArray();
        }
        return scaledCursorFrames[frame];
    }

    private void PointerEntered() => pointerInWindow = true;

    private void PointerExited()
    {
        pointerInWindow = false;
        ResetFieldCursor();
    }

    private void ResetFieldCursor()
    {
        board.SetTownHoverLabel();
        ApplyFieldCursor(null);
    }

    private void ApplyFieldCursor(Image? cursor)
    {
        if (activeCursor == cursor) return;
        Input.SetCustomMouseCursor(cursor, Input.CursorShape.Arrow, Vector2.Zero);
        activeCursor = cursor;
    }
}
