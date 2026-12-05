using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard : Control
{
    private const int Tile = BattleMap.TileSize;
    private static readonly Vector2 TileSize = new(Tile, Tile);
    private readonly record struct SheetKey(int Sprite, UnitSheet Kind = UnitSheet.Move,
        bool Acted = false, bool Poison = false, int Tone = 0, int MaskOffset = 0, bool MirrorMask = false);
    private readonly Dictionary<SheetKey, Texture2D> sheets = [];
    private readonly Dictionary<int,Texture2D> terrainPatches = [];
    private string mapDirectory = "";
    private byte[] battleAtlas = [];
    // Unit status bits, in the native emblem selection order at 0x43ECCD.
    private static readonly (int Bit, int Offset)[] StatusMarks =
        [(2,0x1a4c0), (4,0x1a3c0), (8,0x1a2c0), (0x20,0x197c0), (0x40,0x196c0)];
    private readonly Texture2D[] statusIcons = new Texture2D[StatusMarks.Length];
    private readonly Dictionary<int,(long Beat,int Status,int Icon)> visibleMarks = [];
    private bool acceptsMapInput;
    private Vector2I scrollDirection;
    private double edgeElapsed;
    private double idleElapsed;
    private long idleBeat;
    private readonly Dictionary<int, (int X, int Y)> drawnPositions = [];
    private BattleSession? session;
    private MovementSprites? movementSprites;
    private ScrollContainer? scroll;
    private int moveSpeed;
    private Texture2D cursor = null!;
    private Texture2D areaCursor = null!;
    private Texture2D attackBorder = null!;
    private Texture2D attackDots = null!;
    private Texture2D moveDots = null!;
    private (int X, int Y) hovered = (-1, -1);
    private ActorPose? animated;
    private bool goalVisible;

    public event Action<int, int, bool>? CellPressed;
    public event Action<int, int>? CellHovered;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        MouseForcePassScrollEvents = true;
        TextureFilter = TextureFilterEnum.Nearest;
        for (Node? parent = GetParent(); parent != null; parent = parent.GetParent())
        {
            if (parent is ScrollContainer container)
            {
                scroll = container;
                break;
            }
        }
        AddChild(soundPlayer);
        AddChild(musicPlayer);
    }

    internal void Bind(BattleSession session, MovementSprites sprites, string directory, int moveSpeed, bool soundEnabled)
    {
        byte[] palette = StoredArchive.ReadEntry(
            OriginalFiles.Resolve(directory, "Fei.WA"), 0, 256 * 3);
        byte[] atlas = File.ReadAllBytes(OriginalFiles.Resolve(directory, "Kao.wa"));
        if (palette.Length != 256 * 3 || atlas.Length < 0x1a4c0 + 16 * 16)
            throw new InvalidDataException("首战光标图块或色表不完整。");

        var loadedSheets = new Dictionary<int, Texture2D>();
        foreach (int sprite in session.Actors.Where(actor => actor.Active).Select(actor => actor.Data.Sprite).Distinct())
        {
            loadedSheets.Add(sprite, MakeTexture(
                MovementSprites.FrameSize, MovementSprites.SheetHeight, sprites.ReadRgba(sprite)));
        }

        mapDirectory = directory;
        terrainPatches.Clear();
        BindGaugeArt(atlas,palette);
        cursor = AtlasTile(atlas, palette, 0x1ec0);
        areaCursor = AtlasTile(atlas, palette, 0x15c0);
        attackBorder = AtlasTile(atlas, palette, 0x0cc0);
        attackDots = Dots(palette, 0x28);
        moveDots = Dots(palette, 0x3c);
        for (int i = 0; i < StatusMarks.Length; i++)
            statusIcons[i] = AtlasTile(atlas, palette, StatusMarks[i].Offset, 16);
        visibleMarks.Clear();
        idleElapsed = 0;
        idleBeat = 0;
        sheets.Clear();
        battleAtlas = atlas;
        foreach (var pair in loadedSheets)
            sheets.Add(new SheetKey(pair.Key), pair.Value);

        BindSound(directory, soundEnabled);

        drawnPositions.Clear();
        foreach (var actor in session.Actors)
            drawnPositions[actor.Data.BattleId] = actor.Position;

        this.session = session;
        this.moveSpeed = moveSpeed;
        movementSprites = sprites;
        hovered = (-1, -1);
        animated = null;
        BindPresentation(directory, palette);
        goalVisible = false;
        Size = new Vector2(session.Map.Columns * Tile, session.Map.Rows * Tile);
        QueueRedraw();
    }

    public override bool _HasPoint(Vector2 position) =>
        TryCell(position, out _) && InVisibleMap(GetGlobalTransform() * position);

    public override void _Process(double delta)
    {
        if (storyGraphics != null)
        {
            LayoutSortie();
            return;
        }
        // 0x44E230 arms four tenths, then advances the shared eight-phase counter.
        if (session != null && !session.Stopped && !presenting && animated == null)
        {
            const double beatSeconds = 0.4;
            idleElapsed += delta;
            long beats = (long)(idleElapsed / beatSeconds);
            if (beats > 0)
            {
                idleElapsed -= beats * beatSeconds;
                idleBeat += beats;
                QueueRedraw();
            }
        }
        UpdateEdgeScroll(delta);
        var cell = acceptsMapInput && GetWindow().HasFocus() && TryCell(GetLocalMousePosition(), out var position) && InVisibleMap(GetGlobalMousePosition())
            ? position
            : (-1, -1);
        SetHoveredCell(cell);
    }

    internal void SetMapInputEnabled(bool enabled)
    {
        acceptsMapInput = enabled;
        if (!enabled) SetHoveredCell((-1,-1));
    }

    private void SetHoveredCell((int X,int Y) cell)
    {
        if (cell == hovered)
            return;

        hovered = cell;
        QueueRedraw();
        CellHovered?.Invoke(cell.Item1, cell.Item2);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (HandleTownClick(@event) || AdvanceDuel(@event) || SkipRewardWait(@event))
        {
            AcceptEvent();
            return;
        }
        if (acceptsMapInput && @event is InputEventMouseButton { Pressed: true } button
            && button.ButtonIndex is MouseButton.Left or MouseButton.Right
            && TryCell(button.Position, out var cell)
            && InVisibleMap(GetGlobalTransform() * button.Position))
        {
            AcceptEvent();
            CellPressed?.Invoke(cell.X, cell.Y, button.ButtonIndex == MouseButton.Right);
        }
    }

    internal event Action? StrikeVisibilityChanged;
    internal bool OnPresentedMap(BattleActor actor) => staged.ContainsKey(actor) || animated?.PersonId == actor.Data.BattleId ||
        (strikeReadings.TryGetValue(actor,out var state) ? state.HP > 0 && actor.Presence == UnitPresence.OnMap : actor.Active);

    public override void _Draw()
    {
        if (scriptScreenVisible) { DrawScriptScreen(); return; }
        if (session == null)
            return;

        foreach (var change in session.TerrainChanges)
        {
            if (change.Patch is < 4 or 255) continue;
            if (!terrainPatches.TryGetValue(change.Patch,out var patch))
            {
                using var image = Image.CreateFromData(3*Tile,3*Tile,false,Image.Format.Rgb8,
                    session.Map.RenderPatch(mapDirectory,change.Patch));
                terrainPatches[change.Patch] = patch = ImageTexture.CreateFromImage(image);
            }
            DrawTexture(patch,Pixel(change.Cell)-TileSize);
        }
        var movement = presenting ? [] : session.MovementCells.ToArray();
        foreach (var cell in movement)
            DrawTexture(moveDots, Pixel(cell));
        if (!presenting) foreach (var cell in session.AttackCells)
            DrawTexture(movement.Length > 0 ? attackBorder : attackDots, Pixel(cell));

        if (goalVisible)
            foreach (var exit in session.ExitCells)
                DrawTexture(attackDots, Pixel(exit));
        DrawTerrainMarks(this,Vector2.Zero);
        if (dimField) DrawRect(new Rect2(Vector2.Zero,Size), new Color(0,0,0,0.55f));
        if (!presenting && animated == null && hovered.X >= 0)
            DrawMapCursor(session.StrategyCursorArea);
        foreach (var actor in session.Actors)
        {
            if (!OnPresentedMap(actor))
                continue;

            drawnPositions[actor.Data.BattleId] = actor.Position;
            DrawActor(actor);
        }

        DrawPresentation();
    }

    internal Texture2D PaletteLookup => effects.Lookup;
    internal Texture2D CellCursor => cursor;

    // Paint the selected cell without the cursor, including any scripted 3x3 terrain replacements.
    internal void DrawTerrainTile(CanvasItem target,Vector2 at,(int X,int Y) cell)
    {
        var source = new Rect2(Pixel(cell),TileSize);
        target.DrawTextureRectRegion(((TextureRect)GetParent()).Texture,new(at,TileSize),source);
        foreach (var change in session!.TerrainChanges)
        {
            if (!terrainPatches.TryGetValue(change.Patch,out var patch)) continue;
            var local = Pixel(cell)-Pixel(change.Cell)+TileSize;
            if (local.X >= 0 && local.Y >= 0 && local.X+Tile <= patch.GetWidth() && local.Y+Tile <= patch.GetHeight())
                target.DrawTextureRectRegion(patch,new(at,TileSize),new(local,TileSize));
        }
        DrawTerrainMarks(target,at-Pixel(cell),cell);
    }

    private void DrawTerrainMarks(CanvasItem target,Vector2 offset,(int X,int Y)? only = null)
    {
        foreach (var change in session!.TerrainChanges)
        {
            if (only.HasValue && only.Value != change.Cell) continue;
            var center = offset+Pixel(change.Cell)+TileSize/2;
            if (change.Patch == 0)
            {
                var pos = center-new Vector2(ThemeDB.FallbackFont.GetStringSize("火",fontSize:20).X/2,0);
                target.DrawStringOutline(ThemeDB.FallbackFont,pos,"火",fontSize:20,size:4,modulate:Colors.Black);
                target.DrawString(ThemeDB.FallbackFont,pos,"火",fontSize:20,modulate:Colors.OrangeRed);
            }
            if (change.Patch == 2)
                target.DrawColoredPolygon([center+new Vector2(0,-7),center+new Vector2(5,0),
                    center+new Vector2(0,7),center+new Vector2(-5,0)],new Color(0.93f,0.81f,0.44f));
        }
    }

    private void DrawMapCursor(int area)
    {
        // 0x451ECD: shapes 1..3 add neighbours to the cursor. All other codes mark only its centre.
        if (area is >= 1 and <= 3)
        {
            int radius = area == 3 ? 2 : 1;
            for (int y=-radius; y<=radius; y++)
            for (int x=-radius; x<=radius; x++)
            {
                int distance = Math.Abs(x) + Math.Abs(y);
                if (distance == 0 || (area != 2 && distance > radius)) continue;
                var cell = (X: hovered.X+x,Y: hovered.Y+y);
                if ((uint)cell.X < session!.Map.Columns && (uint)cell.Y < session.Map.Rows)
                    DrawTexture(areaCursor,Pixel(cell));
            }
        }
        DrawTexture(cursor,Pixel(hovered));
    }

    internal Task Walk(BattleActor actor, IReadOnlyList<(int X, int Y)> path)
    {
        var origin = drawnPositions.GetValueOrDefault(actor.Data.BattleId, actor.Position);
        return Walk(actor, path, origin);
    }

    internal async Task Walk(BattleActor actor, IReadOnlyList<(int X, int Y)> path, (int X, int Y) origin)
    {
        if (session is not {} bound || path.Count == 0) return;
        // 0x44239C uses the mounted-family table (distinct from the footstep sound table).
        bool mounted = effects.Engine.ByteAt(0x43ffc4 + actor.Data.Family) == 0;
        int stride = moveSpeed switch { 0 => Tile, 1 => mounted ? 24 : 12, _ => mounted ? 12 : 6 };
        const ulong tickUsec = 50_000;
        ulong deadline = Time.GetTicksUsec();
        var from = origin;
        foreach (var next in path)
        {
            if (bound != session)
                return;

            int facing = Direction(from, next, actor.Facing);
            Vector2 start = Pixel(from);
            Vector2 direction = (Pixel(next) - start) / Tile;
            // The native walk commits the next logical cell after drawing this entire step.
            byte terrain = bound.Map.TerrainAt(from.X,from.Y);
            for (int pixels = stride; pixels <= Tile; pixels += stride)
            {
                int frame = (pixels - 1) / (Tile / 2);
                animated = new ActorPose(actor.Data.BattleId, start + direction * pixels, facing, frame, terrain);
                QueueRedraw();
                // Keep one clock across cells so display-frame rounding cannot accumulate in the audio cadence.
                ulong now = Time.GetTicksUsec();
                if (now > deadline + tickUsec) deadline = now;
                deadline += tickUsec;
                while (Time.GetTicksUsec() < deadline)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if (bound != session) return;
                }
            }

            PlayFootstep(actor.Data.Family, bound.Map.TerrainAt(next.X, next.Y));
            from = next;
        }

        animated = null;
        QueueRedraw();
    }

    private Texture2D? ActorSheet(BattleActor actor, UnitSheet kind = UnitSheet.Move, byte terrain = 0,
        bool mirror = false, bool acted = false, bool poison = false, int tone = 0)
    {
        int width = MovementSprites.Width(kind);
        int offset = MovementSprites.MaskOffset(terrain,width);
        int sprite = promoting is {} previous && previous.Unit == actor ? previous.Sprite : actor.Data.Sprite;
        var key = new SheetKey(sprite,kind,acted,poison,tone,offset,offset != 0 && mirror);
        if (!sheets.TryGetValue(key, out var sheet))
        {
            if (movementSprites == null)
                return null;
            var mask = offset == 0 ? ReadOnlySpan<byte>.Empty : battleAtlas.AsSpan(offset,width*width);
            var pixels = movementSprites.ReadRgba(sprite,kind,mask,key.MirrorMask);
            if (acted) effects.ShiftSpritePalette(pixels,-4,-4,-4);
            if (poison) effects.ShiftSpritePalette(pixels,-6,2,-6);
            if (tone != 0) effects.TintSprite(pixels,tone);
            sheet = MakeTexture(width,MovementSprites.Height(kind),pixels);
            sheets.Add(key, sheet);
        }
        return sheet;
    }

    internal AtlasTexture? OfficerSprite(OfficerReading person)
    {
        int sprite = person.Sprite;
        var key = new SheetKey(sprite);
        if (!sheets.TryGetValue(key,out var sheet))
        {
            if (movementSprites == null) return null;
            sheets[key] = sheet = MakeTexture(Tile,MovementSprites.SheetHeight,movementSprites.ReadRgba(sprite));
        }
        int frame = (person.Unit?.Facing ?? 2) switch { 0 => 7, 1 or 3 => 8, _ => 6 };
        return sheet == null ? null : new AtlasTexture { Atlas = sheet, Region = new Rect2(0,frame*Tile,Tile,Tile) };
    }

    private void DrawActor(BattleActor actor)
    {
        if (staged.TryGetValue(actor, out var action))
        {
            DrawStagePose(actor, action);
            return;
        }
        var pose = animated is { } walking && walking.PersonId == actor.Data.BattleId
            ? walking
            : new ActorPose(actor.Data.BattleId, Pixel(PresentedPosition(actor)), actor.Facing, -1,
                session!.Map.TerrainAt(PresentedPosition(actor).X,PresentedPosition(actor).Y));
        int phase = (int)(idleBeat & 7);
        bool idle = pose.Step < 0;
        int status = strikeStatuses.TryGetValue(actor,out int displayed) ? displayed : actor.Status;
        bool poison = idle && (status & 0x10) != 0 && (phase & 2) != 0;
        int direction = pose.Facing switch { 0 => 1, 1 or 3 => 2, _ => 0 };
        bool weak = idle && (strikeReadings.TryGetValue(actor,out var reading)
            ? reading.HP < reading.MaxHP/5 : actor.HP < actor.MaxHP/5);
        bool mirror = pose.Facing == 1 && !weak;
        var sheet = ActorSheet(actor,terrain:pose.Terrain,mirror:mirror,acted:idle && actor.Acted,poison:poison);
        if (sheet == null) return;
        bool still = idle && (actor.Acted || session!.HasPendingMove(actor));
        // 0x43E572 selects the weak pair before the still/directional rows.
        int frame = weak ? 9 : still ? 6 + direction : 2 * direction;
        if (!idle) frame += pose.Step;
        else if (!still) frame += (status & 2) != 0 ? phase / 4 : phase & 1;
        var source = new Rect2(0, frame * Tile, Tile, Tile);
        if (mirror)
        {
            DrawSetTransform(pose.Pixel + new Vector2(Tile, 0), 0, new Vector2(-1, 1));
            DrawTextureRectRegion(sheet, new Rect2(Vector2.Zero, TileSize), source);
            DrawSetTransform(Vector2.Zero);
        }
        else
        {
            DrawTextureRectRegion(sheet, new Rect2(pose.Pixel, TileSize), source);
        }
        if (idle) DrawStatusMark(actor,pose.Pixel,phase,status);
    }

    private void DrawStatusMark(BattleActor actor, Vector2 origin, int phase,int status)
    {
        int id = actor.Data.BattleId;
        if (!visibleMarks.TryGetValue(id,out var mark) || mark.Beat != idleBeat || mark.Status != status)
        {
            Span<int> choices = stackalloc int[StatusMarks.Length];
            int count = 0;
            for (int i = 0; i < StatusMarks.Length; i++)
                if ((status & StatusMarks[i].Bit) != 0) choices[count++] = i;
            int icon = count switch { 0 => -1, 1 => choices[0], _ => choices[Random.Shared.Next(count)] };
            visibleMarks[id] = mark = (idleBeat,status,icon);
        }
        if (mark.Icon >= 0)
            DrawTexture(statusIcons[mark.Icon],origin + new Vector2(4 + 24 * (phase & 1),0));
    }

    private bool TryCell(Vector2 pixel, out (int X, int Y) cell)
    {
        cell = (Mathf.FloorToInt(pixel.X / Tile), Mathf.FloorToInt(pixel.Y / Tile));
        return session != null && (uint)cell.X < (uint)session.Map.Columns && (uint)cell.Y < (uint)session.Map.Rows;
    }

    internal bool InVisibleMap(Vector2 point)
    {
        if (!IsVisibleInTree())
            return false;
        if (scroll == null)
            return true;

        var horizontal = scroll.GetHScrollBar();
        var vertical = scroll.GetVScrollBar();
        return scroll.GetGlobalRect().HasPoint(point)
            && !(horizontal.Visible && horizontal.GetGlobalRect().HasPoint(point))
            && !(vertical.Visible && vertical.GetGlobalRect().HasPoint(point));
    }

    private void UpdateEdgeScroll(double delta)
    {
        Vector2I direction = default;
        var mouse = GetGlobalMousePosition();
        if (acceptsMapInput && session?.Input != PlayerInput.Command && scroll != null && GetWindow().HasFocus()
            && GetViewport().GuiGetHoveredControl() == this && InVisibleMap(mouse))
        {
            var local = scroll.GetLocalMousePosition();
            static int Axis(float point, Godot.Range bar)
            {
                if (point < Tile && bar.Value > bar.MinValue) return -1;
                if (point >= bar.Page-Tile && bar.Value < bar.MaxValue-bar.Page) return 1;
                return 0;
            }
            direction = new(Axis(local.X,scroll.GetHScrollBar()),Axis(local.Y,scroll.GetVScrollBar()));
        }
        if (direction != scrollDirection || direction == Vector2I.Zero) edgeElapsed = 0;
        scrollDirection = direction;
        if (direction == Vector2I.Zero || scroll == null) return;
        edgeElapsed += delta;
        if (edgeElapsed < 0.18) return;
        edgeElapsed = 0;
        scroll.ScrollHorizontal += direction.X*Tile;
        scroll.ScrollVertical += direction.Y*Tile;
    }

    private static int Direction((int X, int Y) from, (int X, int Y) to, int fallback)
    {
        int x = to.X - from.X;
        int y = to.Y - from.Y;
        if (x == 0 && y == 0)
            return fallback;
        if (Math.Abs(x) >= Math.Abs(y))
            return x > 0 ? 1 : 3;
        return y > 0 ? 2 : 0;
    }

    internal async Task FlashGoal()
    {
        // wagan.wa 0x45A0CE alternates ten ticks on and ten ticks off, three times.
        for (int i = 0; i < 6; i++)
        {
            goalVisible = (i & 1) == 0;
            QueueRedraw();
            await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        }
    }

    internal async Task ShowEntry(bool wait)
    {
        QueueRedraw();
        PlaySound(15);
        if (wait) await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
    }

    private static Vector2 Pixel((int X, int Y) cell) => new(cell.X * Tile, cell.Y * Tile);

    internal static Texture2D AtlasTile(byte[] atlas, byte[] palette, int offset, int size = Tile, int? height = null)
    {
        int rows = height ?? size;
        byte[] rgba = new byte[size * rows * 4];
        for (int i = 0; i < size * rows; i++)
            WriteColor(rgba, i, palette, atlas[offset + i]);
        return MakeTexture(size, rows, rgba);
    }

    private static Texture2D Dots(byte[] palette, byte index)
    {
        byte[] rgba = new byte[Tile * Tile * 4];
        for (int y = 0; y < Tile; y++)
        for (int x = y & 1; x < Tile; x += 2)
            WriteColor(rgba, y * Tile + x, palette, index);
        return MakeTexture(Tile, Tile, rgba);
    }

    private static void WriteColor(byte[] rgba, int pixel, byte[] palette, byte index)
    {
        if (index == 0)
            return;
        int color = index * 3;
        int dest = pixel * 4;
        rgba[dest] = palette[color + 1];
        rgba[dest + 1] = palette[color + 2];
        rgba[dest + 2] = palette[color];
        rgba[dest + 3] = 255;
    }

    private static Texture2D MakeTexture(int width, int height, byte[] rgba)
    {
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(image);
    }

    private readonly record struct ActorPose(int PersonId, Vector2 Pixel, int Facing, int Step, byte Terrain);
}
