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
    // Translucent ranges keep the terrain visible at fractional display scales.
    // The original alternated transparent and opaque pixels across each 48×48 cell.
    private const int RangeRadius = 3;
    private readonly StyleBoxFlat moveRange = RangeStyle(Color.Color8(132, 76, 139, 140),
        Color.Color8(199, 152, 214), 1);
    private readonly StyleBoxFlat nonPlayerMoveRange = RangeStyle(Color.Color8(205, 193, 171, 80),
        Color.Color8(222, 211, 191, 195), 1);
    private readonly StyleBoxFlat attackPreview = RangeStyle(Colors.Transparent, Color.Color8(214, 30, 12), 2);
    private readonly StyleBoxFlat attackPreviewInner = RangeStyle(Colors.Transparent, Color.Color8(255, 111, 42), 2, inset: 2);
    private readonly StyleBoxFlat attackRim = RangeStyle(Colors.Transparent, Color.Color8(244, 117, 98), 1);
    private readonly StyleBoxFlat attackRange = RangeStyle(Color.Color8(240, 38, 28, 128),
        Color.Color8(142, 40, 22), 1, inset: 1);
    private readonly StyleBoxFlat strategyAreaCursor = RangeStyle(Colors.Transparent, Color.Color8(18, 142, 64), 2);
    private readonly StyleBoxFlat strategyAreaCursorInner = RangeStyle(Colors.Transparent, Color.Color8(109, 241, 144), 2, inset: 2);
    private static readonly Color MovementLabelColor = new("f6c66b");
    private static readonly Color FavorableTerrainColor = new("82e2db");
    private static readonly Color UnfavorableTerrainColor = new("ff7066");
    private readonly record struct SheetKey(int Sprite, UnitSheet Kind = UnitSheet.Move,
        bool Darkened = false, bool Poison = false, int Tone = 0, int MaskOffset = 0, bool MirrorMask = false);
    private readonly record struct BoatPose(Texture2D Hull, int MaskOffset, bool Mirror);
    // Kao.wa pairs selected by 0x45137C, in up, down, and left order. Right mirrors left.
    private static readonly (int Hull, int Mask48, int Mask64)[] RiverBoatOffsets =
        [(0xd3c0,0x109c0,0x14dc0), (0xc1c0,0xf7c0,0x12dc0), (0xe5c0,0x11bc0,0x16dc0)];
    private readonly Texture2D[,] riverBoatHulls = new Texture2D[RiverBoatOffsets.Length,2];
    private sealed record ActionPreview(BattleActor Actor, IReadOnlyCollection<(int X,int Y)>? Movement,
        IReadOnlyList<(int X,int Y)>? Range, int? Facing);
    private readonly Dictionary<SheetKey, Texture2D> sheets = [];
    private readonly Dictionary<(byte Patch,bool Undo),Texture2D> terrainPatches = [];
    private Texture2D[][] terrainMarkFrames = [];
    private string mapDirectory = "";
    private byte[] battleAtlas = [];
    private const int AssassinationEmblem = 0x100;
    private const int AssassinationIconOffset = 0x1c7e0;
    // 0x43ECCD lists the five ailments, then adds the separate assassination countdown.
    private static readonly (int Bit, int Offset)[] StatusMarks =
        [(2,0x1a4c0), (4,0x1a3c0), (8,0x1a2c0), (0x20,0x197c0), (0x40,0x196c0),
         (AssassinationEmblem,AssassinationIconOffset)];
    private readonly Texture2D[] statusIcons = new Texture2D[StatusMarks.Length];
    private readonly Dictionary<int,(long Beat,int Marks,int Icon)> visibleMarks = [];
    // Sampled from the indexed Xben buff animations, in the same order as BuffEffects.
    private static readonly (Vector2 Offset,int PaletteIndex)[] BuffMarks =
        [(new(0,2),0x23),(new(0,17),0x35),(new(0,31),0x23),
         (new(35,2),0x47),(new(35,17),0x72),(new(35,31),0x88)];
    private const float BuffArrowRasterScale = 4;
    private (Texture2D Up,Texture2D Down)? buffArrows;
    private const ulong EdgeScrollTickMs = 50;
    private bool acceptsMapInput;
    private ulong nextEdgeScrollAt;
    private double idleElapsed;
    private long idleBeat;
    private readonly Dictionary<int, (int X, int Y)> drawnPositions = [];
    private CampaignSession? session;
    private MovementSprites? movementSprites;
    internal BattleViewport? Camera { private get; set; }
    private Rect2 VisibleField => Camera?.VisibleBoard ?? new Rect2(Vector2.Zero, Size);
    private int moveSpeed;
    private Texture2D cursor = null!;
    private (int X, int Y) hovered = (-1, -1);
    private ActorPose? animated;
    private ActionPreview? actionPreview;
    private bool goalVisible;
    private Rect2? unitReportBounds, hoverDetailsBounds;

    private IEnumerable<(int X,int Y)>? MovementOverlayCells
    {
        get
        {
            if (actionPreview != null) return actionPreview.Movement;
            return session is { ShowsMovementRange: true } ? session.MovementCells : null;
        }
    }

    internal bool ShowMovementCellDetails { get; set; }
    internal bool ShowUnitBuffArrows { get; set; }

    public event Action<int, int, bool>? CellPressed;
    public event Action<int, int>? CellHovered;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        MouseForcePassScrollEvents = true;
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(soundPlayer);
        AddChild(musicPlayer);
    }

    internal void Bind(CampaignSession session, string directory, int moveSpeed, bool soundEnabled,NativeResources engine)
    {
        byte[] palette = StoredArchive.ReadEntry(
            OriginalFiles.Resolve(directory, "Fei.WA"), session.Setup.MapId, 256 * 3);
        byte[] atlas = File.ReadAllBytes(OriginalFiles.Resolve(directory, "Kao.wa"));
        if (atlas.Length < AssassinationIconOffset + 16 * 16)
            throw new InvalidDataException("战场图块不完整。");

        var sprites = MovementSprites.Open(directory,palette);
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
        // 0x452744 selects these Kao.wa frames with the shared idle animation counter.
        terrainMarkFrames = [LoadFrames(0x8bc0,4),LoadFrames(0xafc0,2),LoadFrames(0x1b5e0,2),[cursor]];
        Texture2D[] LoadFrames(int offset,int count) => Enumerable.Range(0,count)
            .Select(frame => AtlasTile(atlas,palette,offset+frame*Tile*Tile)).ToArray();
        for (int i = 0; i < StatusMarks.Length; i++)
            statusIcons[i] = AtlasTile(atlas, palette, StatusMarks[i].Offset, 16);
        for (int direction = 0; direction < RiverBoatOffsets.Length; direction++)
            for (int frame = 0; frame < 2; frame++)
                riverBoatHulls[direction,frame] = AtlasTile(atlas,palette,RiverBoatOffsets[direction].Hull + frame*Tile*Tile);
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
        actionPreview = null;
        BindPresentation(directory,palette,engine);
        goalVisible = false;
        QueueRedraw();
    }

    public override bool _HasPoint(Vector2 position) =>
        (scriptScreenVisible || storyGraphics != null || TryCell(position, out _)) && VisibleField.HasPoint(position);

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || storyGraphics != null) return;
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
        var mouse = GetGlobalMousePosition();
        bool overBoard = acceptsMapInput && GetWindow().HasFocus() && GetViewport().GuiGetHoveredControl() == this
            && InVisibleMap(mouse);
        var edgeDirection = overBoard ? EdgeScrollDirection(mouse) : Vector2I.Zero;
        var cell = overBoard && edgeDirection == Vector2I.Zero && TryCell(GetLocalMousePosition(), out var position)
            ? position
            : (-1, -1);
        SetHoveredCell(cell);
        UpdateEdgeScroll(edgeDirection);
    }

    internal void SetMapInputEnabled(bool enabled)
    {
        acceptsMapInput = enabled;
        if (!enabled)
        {
            nextEdgeScrollAt = 0;
            SetHoveredCell((-1,-1));
        }
    }

    private void SetHoveredCell((int X,int Y) cell)
    {
        if (cell == hovered)
            return;

        hovered = cell;
        QueueRedraw();
        CellHovered?.Invoke(cell.Item1, cell.Item2);
    }

    internal void SetActionPreview(BattleActor? actor, IReadOnlyCollection<(int X,int Y)>? movement = null,
        IReadOnlyList<(int X,int Y)>? range = null,int? facing = null)
    {
        actionPreview = actor == null ? null : new(actor,movement,range,facing);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (HandleTownClick(@event) || AdvanceDuel(@event) || SkipRewardWait(@event))
        {
            AcceptEvent();
            return;
        }
        if (!acceptsMapInput || @event is not InputEventMouseButton { Pressed: true } button
            || button.ButtonIndex is not (MouseButton.Left or MouseButton.Right)
            || !TryCell(button.Position, out var cell)) return;

        var point = GetGlobalTransform() * button.Position;
        if (!InVisibleMap(point)) return;
        AcceptEvent();
        bool right = button.ButtonIndex == MouseButton.Right;
        if (!right && EdgeScrollDirection(point) != Vector2I.Zero) return;
        CellPressed?.Invoke(cell.X, cell.Y, right);
    }

    internal event Action? StrikeVisibilityChanged;
    internal bool OnPresentedMap(BattleActor actor) => actor.Presence == UnitPresence.OnMap ||
        staged.ContainsKey(actor) || animated?.PersonId == actor.Data.BattleId;

    public override void _Draw()
    {
        headingCount = 0;
        DrawBoard();
        for (int i=headingCount;i<headingLabels.Count;i++) headingLabels[i].Hide();
    }

    private void DrawBoard()
    {
        if (scriptScreenVisible) { DrawScriptScreen(); return; }
        if (session == null)
            return;

        var visible = VisibleField;
        foreach (var (cell,picture) in session.TerrainPatches.Pictures)
        {
            var rect = new Rect2(Pixel(cell),TileSize);
            if (visible.Intersects(rect)) DrawTerrainPicture(this,rect,picture);
        }
        var movement = MovementOverlayCells;
        if (!presenting)
        {
            var movementStyle = actionPreview != null ||
                (session.Selected is { Data.Side: not 0, AiMode: not 7 } actor && !session.AcceptsPlayerOrders(actor))
                ? nonPlayerMoveRange : moveRange;
            foreach (var cell in movement ?? [])
                DrawStyleBox(movementStyle, RangeRect(cell));

            var range = actionPreview == null ? session.AttackCells : actionPreview.Range ?? [];
            foreach (var cell in range)
            {
                var rect = RangeRect(cell);
                if (movement != null)
                {
                    DrawStyleBox(attackPreview, rect);
                    DrawStyleBox(attackPreviewInner, rect.Grow(-2));
                }
                else
                {
                    DrawStyleBox(attackRim, rect);
                    DrawStyleBox(attackRange, rect.Grow(-1));
                }
            }
        }

        DrawTerrainMarks(this,Vector2.Zero);
        if (goalVisible)
        {
            var stipple = Chrome.Dither(0x28);
            foreach (var exit in session.ExitCells)
                DrawTextureRect(stipple,new(Pixel(exit),TileSize),true);
        }
        if (!presenting && animated == null)
        {
            if (actionPreview is {} preview) DrawTexture(cursor,Pixel(preview.Actor.Position));
            else if (hovered.X >= 0) DrawMapCursor(session.StrategyCursorArea);
        }
        ClearScrolledTitleShade();
        var movingAboveShade = techniqueMasked && animated is {} walk ? session.Actor(walk.PersonId) : null;
        foreach (var actor in session.Actors)
        {
            if (!OnPresentedMap(actor))
                continue;

            drawnPositions[actor.Data.BattleId] = actor.Position;
            if (!exposedStrikeUnits.Contains(actor) && actor != movingAboveShade)
                DrawActor(actor);
        }

        if (ShowMovementCellDetails && !presenting && animated == null && movement != null &&
            (actionPreview?.Actor ?? session.Selected) is {} mover)
            DrawMovementCellDetails(session,mover,movement);

        DrawTechniqueShade();
        if (movingAboveShade != null) DrawActor(movingAboveShade);
        DrawPresentation();
    }

    internal void SetFieldReportBounds(Rect2? report,Rect2? details)
    {
        if (unitReportBounds == report && hoverDetailsBounds == details) return;
        (unitReportBounds,hoverDetailsBounds) = (report,details);
        if (ShowUnitBuffArrows || (ShowMovementCellDetails && MovementOverlayCells != null)) QueueRedraw();
    }

    private bool CoveredByReport(Rect2 bounds) =>
        unitReportBounds?.Intersects(bounds) == true || hoverDetailsBounds?.Intersects(bounds) == true;

    private void DrawMovementCellDetails(CampaignSession battle,BattleActor actor,IEnumerable<(int X,int Y)> cells)
    {
        const int fontSize = 16;
        var font = Chrome.SceneFont;
        var visible = VisibleField;
        foreach (var (cell,entryCost,terrainPercent) in battle.MovementCellDetails(actor,cells))
        {
            if (!visible.Intersects(RangeRect(cell))) continue;
            var origin = Pixel(cell);
            if (entryCost is int cost && cost != 1)
                DrawValue(origin+new Vector2(5,22),cost.ToString(),MovementLabelColor);
            if (terrainPercent != 100)
            {
                var color = terrainPercent > 100 ? FavorableTerrainColor : UnfavorableTerrainColor;
                int x = ShowUnitBuffArrows && entryCost == null ? 9 : 5;
                DrawValue(origin+new Vector2(x,39),$"{terrainPercent}%",color);
            }
        }

        void DrawValue(Vector2 baseline,string value,Color color)
        {
            if (unitReportBounds.HasValue || hoverDetailsBounds.HasValue)
            {
                var top = baseline-new Vector2(0,font.GetAscent(fontSize));
                var bounds = new Rect2(top,font.GetStringSize(value,fontSize:fontSize)).Grow(1);
                if (CoveredByReport(bounds)) return;
            }
            DrawStringOutline(font,baseline,value,fontSize:fontSize,size:BattleChromeArt.OnePixelOutline,modulate:Colors.Black);
            DrawString(font,baseline,value,fontSize:fontSize,modulate:color);
        }
    }

    private void DrawTechniqueShade()
    {
        if (!techniqueMasked && techniqueSweep >= 1) return;
        var view = VisibleField;
        int columns = Mathf.CeilToInt(view.Size.X/Tile);
        float edge = Math.Min(view.Size.X,Mathf.CeilToInt(columns*techniqueSweep)*Tile);
        float left = techniqueMasked ? 0 : edge;
        float right = techniqueMasked ? edge : view.Size.X;
        if (right > left)
        {
            // Anchor the checkerboard to even map pixels while scrolling at fractional zoom.
            var origin = ((view.Position+new Vector2(left,0))/2).Floor()*2;
            var end = new Vector2(view.Position.X+right,view.End.Y);
            DrawTextureRect(Chrome.Dither(0x2d),new(origin,end-origin),true);
        }

        // Strike frames restore the participants' terrain tiles, then composite sprites (up to 64×64).
        foreach (var unit in exposedStrikeUnits)
        {
            var cell = PresentedPosition(unit);
            DrawTerrainTile(this,Pixel(cell),cell);
        }
        foreach (var unit in exposedStrikeUnits) DrawActor(unit);
    }

    internal Texture2D PaletteLookup => effects.Lookup;
    internal Texture2D CellCursor => cursor;

    // Paint the selected cell without the cursor, including any scripted 3x3 terrain replacements.
    internal void DrawTerrainTile(CanvasItem target,Vector2 at,(int X,int Y) cell)
    {
        var source = new Rect2(Pixel(cell),TileSize);
        var dest = new Rect2(at,TileSize);
        if (session!.TerrainPatches.Pictures.TryGetValue(cell,out var picture)) DrawTerrainPicture(target,dest,picture);
        else target.DrawTextureRectRegion(Camera!.MapTexture,dest,source);
        DrawTerrainMarks(target,at-Pixel(cell),cell);
    }

    private void DrawTerrainPicture(CanvasItem target,Rect2 dest,TerrainPicture picture)
    {
        const int size = BattleMap.PatchSize;
        var key = (picture.Patch,picture.Undo);
        if (!terrainPatches.TryGetValue(key,out var texture))
        {
            using var image = Image.CreateFromData(size*Tile,size*Tile,false,Image.Format.Rgb8,
                session!.Map.RenderPatch(mapDirectory,picture.Patch,picture.Undo));
            terrainPatches[key] = texture = ImageTexture.CreateFromImage(image);
        }
        var source = new Vector2(picture.TileIndex%size,picture.TileIndex/size)*Tile;
        target.DrawTextureRectRegion(texture,dest,new(source,TileSize));
    }

    private void DrawTerrainMarks(CanvasItem target,Vector2 offset,(int X,int Y)? only = null)
    {
        foreach (var change in session!.TerrainPatches.Changes)
        {
            if (change.Patch >= terrainMarkFrames.Length || (only.HasValue && only.Value != change.Cell)) continue;
            var frames = terrainMarkFrames[change.Patch];
            target.DrawTexture(frames[(int)(idleBeat % frames.Length)],offset+Pixel(change.Cell));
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
                {
                    var rect = RangeRect(cell);
                    DrawStyleBox(strategyAreaCursor,rect);
                    DrawStyleBox(strategyAreaCursorInner,rect.Grow(-2));
                }
            }
        }
        DrawTexture(cursor,Pixel(hovered));
    }

    internal Task Walk(BattleActor actor, IReadOnlyList<(int X, int Y)> path)
    {
        var origin = drawnPositions.GetValueOrDefault(actor.Data.BattleId, actor.Position);
        return Walk(actor, path, origin);
    }

    internal async Task Walk(BattleActor actor, IReadOnlyList<(int X, int Y)> path, (int X, int Y) origin,
        bool followPath = false)
    {
        if (session is not {} bound || path.Count == 0 || SkipPresentation) return;
        // 0x44239C uses the mounted-family table (distinct from the footstep sound table).
        bool mounted = effects.Engine.ByteAt(0x43ffc4 + actor.Data.Family) == 0;
        int stride = moveSpeed switch { 0 => Tile, 1 => mounted ? 24 : 12, _ => mounted ? 12 : 6 };
        const double tickSeconds = 0.05;
        double remaining = 0;
        var from = origin;
        foreach (var next in path)
        {
            if (bound != session)
                return;

            if (followPath && !CellVisible(next)) Camera?.BringCellIntoView(next);
            int facing = BattleActor.Direction(from,next,actor.Facing);
            Vector2 start = Pixel(from);
            Vector2 direction = (Pixel(next) - start) / Tile;
            // The native walk commits the next logical cell after drawing this entire step.
            byte terrain = bound.Map.TerrainAt(from.X,from.Y);
            for (int pixels = stride; pixels <= Tile && !SkipPresentation; pixels += stride)
            {
                int frame = (pixels - 1) / (Tile / 2);
                animated = new ActorPose(actor.Data.BattleId, start + direction * pixels, facing, frame, terrain);
                QueueRedraw();
                // Carry frame rounding across cells to preserve the footstep cadence.
                remaining += tickSeconds;
                while (remaining > 1e-6 && !SkipPresentation)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if (bound != session) return;
                    remaining -= Math.Min(GetProcessDeltaTime(),tickSeconds * Engine.TimeScale);
                }
            }

            if (SkipPresentation) break;
            PlayFootstep(actor.Data.Family, bound.Map.TerrainAt(next.X, next.Y));
            from = next;
        }

        animated = null;
        QueueRedraw();
    }

    private BoatPose? RiverBoatPose(byte terrain, int facing, int width)
    {
        if (terrain != 13) return null;
        int direction = facing switch { 0 => 0, 2 => 1, _ => 2 };
        int frame = (int)(idleBeat & 1);
        var offsets = RiverBoatOffsets[direction];
        int mask = width == Tile ? offsets.Mask48 : offsets.Mask64;
        return new(riverBoatHulls[direction,frame],mask + frame*width*width,facing == 1);
    }

    private Texture2D? ActorSheet(BattleActor actor, UnitSheet kind = UnitSheet.Move, byte terrain = 0,
        bool mirror = false, bool darkened = false, bool poison = false, int tone = 0, BoatPose? boat = null)
    {
        int width = MovementSprites.Width(kind);
        int offset = boat?.MaskOffset ?? MovementSprites.MaskOffset(terrain,width);
        int sprite = promoting is {} previous && previous.Unit == actor ? previous.Sprite : actor.Data.Sprite;
        // Apply the mask in the hull's orientation after the unit frame is mirrored.
        bool mirrorMask = offset != 0 && (mirror ^ (boat?.Mirror ?? false));
        return UnitSheetTexture(new(sprite,kind,darkened,poison,tone,offset,mirrorMask));
    }

    private Texture2D? UnitSheetTexture(SheetKey key)
    {
        if (!sheets.TryGetValue(key, out var sheet))
        {
            if (movementSprites == null)
                return null;
            int width = MovementSprites.Width(key.Kind);
            int offset = key.MaskOffset;
            var mask = offset == 0 ? ReadOnlySpan<byte>.Empty : battleAtlas.AsSpan(offset,width*width);
            var pixels = movementSprites.ReadRgba(key.Sprite,key.Kind,mask,key.MirrorMask);
            if (key.Darkened) effects.ShiftSpritePalette(pixels,-4,-4,-4);
            if (key.Poison) effects.ShiftSpritePalette(pixels,-6,2,-6);
            if (key.Tone != 0) effects.TintSprite(pixels,key.Tone);
            sheet = MakeTexture(width,MovementSprites.Height(key.Kind),pixels);
            sheets.Add(key, sheet);
        }
        return sheet;
    }

    internal (AtlasTexture? Texture, bool Mirror) OfficerSprite(OfficerReading person)
    {
        var sheet = UnitSheetTexture(new(person.Sprite));
        if (sheet == null) return default;
        var (frame, mirror, _) = person.Unit is {} unit
            ? IdleUnitFrame(unit,PresentedFacing(unit),(int)(idleBeat & 7),unit.Status)
            : (6,false,false);
        return (new AtlasTexture { Atlas = sheet, Region = new Rect2(0,frame*Tile,Tile,Tile) },mirror);
    }

    private static int MovementDirectionIndex(int facing) => facing switch { 0 => 1, 1 or 3 => 2, _ => 0 };

    private (int Frame, bool Mirror, bool Darkened) IdleUnitFrame(BattleActor actor, int facing, int phase, int status,
        bool preview = false)
    {
        int flags = session!.LiveField(actor,31).GetValueOrDefault();
        int action = preview ? 0 : strikeActionFlags.GetValueOrDefault(actor,flags & 6);
        bool still = action != 0 || session.HasPendingMove(actor);
        var (hp,maxHp) = gauge?.Unit == actor ? (gauge.Reading.HP,gauge.Reading.MaxHP) : PresentedHealth(actor);
        bool weak = (flags & 0x20) != 0 || hp < maxHp/5;
        int direction = MovementDirectionIndex(facing);
        // 0x43E572 uses either action bit to stop animating. 0x43EB9F requires both to darken.
        int frame = weak ? 9 : still ? 6 + direction : 2 * direction;
        if (!still) frame += (status & 2) != 0 ? phase / 4 : phase & 1;
        return (frame,facing == 1 && !weak,action == 6);
    }

    private void DrawActor(BattleActor actor)
    {
        if (staged.TryGetValue(actor, out var action))
        {
            DrawStagePose(actor, action);
            return;
        }
        var preview = actionPreview?.Actor == actor ? actionPreview : null;
        var pose = animated is { } walking && walking.PersonId == actor.Data.BattleId
            ? walking
            : new ActorPose(actor.Data.BattleId, Pixel(PresentedPosition(actor)), preview?.Facing ?? PresentedFacing(actor), -1,
                session!.Map.TerrainAt(PresentedPosition(actor).X,PresentedPosition(actor).Y));
        int phase = (int)(idleBeat & 7);
        bool idle = pose.Step < 0;
        int status = strikeStatuses.TryGetValue(actor,out int displayed) ? displayed : actor.Status;
        bool poison = idle && (status & 0x10) != 0 && (phase & 2) != 0;
        var (frame, mirror, darkened) = idle
            ? IdleUnitFrame(actor,pose.Facing,phase,status,preview != null)
            : (2 * MovementDirectionIndex(pose.Facing) + pose.Step,pose.Facing == 1,false);
        var boat = RiverBoatPose(pose.Terrain,pose.Facing,Tile);
        var sheet = ActorSheet(actor,terrain:pose.Terrain,mirror:mirror,darkened:darkened,poison:poison,boat:boat);
        if (sheet == null) return;
        var source = new Rect2(0, frame * Tile, Tile, Tile);
        DrawBattleUnitFrame(sheet,pose.Pixel,source,mirror,boat,Colors.White);
        bool showBuffArrows = ShowUnitBuffArrows && !presenting && storyGraphics == null && actor.Active;
        if (idle) DrawStatusMark(actor,pose.Pixel,phase,status,showBuffArrows);
        if (showBuffArrows) DrawUnitBuffArrows(actor,pose.Pixel);
        DrawUnitHealthBar(actor,pose.Pixel);
    }

    private void DrawBattleUnitFrame(Texture2D sheet, Vector2 origin, Rect2 source, bool mirror, BoatPose? boat, Color modulate)
    {
        DrawUnitFrame(sheet,origin,source,mirror,modulate);
        if (boat is not {} river) return;
        // The native compositor centers the 48×48 hull under wider attack frames.
        float inset = (source.Size.X-Tile)/2;
        float height = Math.Min(Tile,source.Size.Y-inset);
        if (height > 0)
            DrawUnitFrame(river.Hull,origin + Vector2.One*inset,new Rect2(0,0,Tile,height),river.Mirror,modulate);
    }

    private void DrawUnitFrame(Texture2D texture, Vector2 origin, Rect2 source, bool mirror, Color modulate)
    {
        if (mirror)
        {
            DrawSetTransform(origin + new Vector2(source.Size.X,0),0,new Vector2(-1,1));
            DrawTextureRectRegion(texture,new Rect2(Vector2.Zero,source.Size),source,modulate);
            DrawSetTransform(Vector2.Zero);
        }
        else DrawTextureRectRegion(texture,new Rect2(origin,source.Size),source,modulate);
    }

    private void DrawUnitBuffArrows(BattleActor actor,Vector2 origin)
    {
        if (!VisibleField.Intersects(new Rect2(origin,TileSize))) return;

        for (int stat = 0; stat < BuffMarks.Length; stat++)
        {
            int stage = actor.Buff(stat);
            if (stage == 3) continue;

            var (offset,paletteIndex) = BuffMarks[stat];
            buffArrows ??= CreateBuffArrows();
            var arrow = stage > 3 ? buffArrows.Value.Up : buffArrows.Value.Down;
            // The SVG adds a one-pixel margin around its original 13×11 bounds.
            var bounds = new Rect2(origin+offset-Vector2.One,arrow.GetSize()/BuffArrowRasterScale);
            if (!CoveredByReport(bounds))
                DrawTextureRect(arrow,bounds,false,Chrome.PaletteColor(paletteIndex).Lerp(Colors.White,0.2f));
        }
    }

    private static (Texture2D Up,Texture2D Down) CreateBuffArrows()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="15" height="13" viewBox="-1 -1 15 13">
              <defs>
                <linearGradient id="face" x1="20%" y1="5%" x2="80%" y2="95%">
                  <stop offset="0%" stop-color="#fff"/>
                  <stop offset="35%" stop-color="#f0f0f0"/>
                  <stop offset="100%" stop-color="#b3b3b3"/>
                </linearGradient>
              </defs>
              <g transform="translate(6.5 5.5) scale(1.1) translate(-6.5 -5.5)">
                <path d="M6.5 0.95 12.1 5.65 8.45 5.65 8.45 9.9 4.55 9.9 4.55 5.65 0.9 5.65Z"
                      fill="url(#face)" stroke="#100d0c" stroke-width="1.6" stroke-linejoin="round"/>
                <path d="M6.45 2.05 2.75 5 5.25 5 5.25 9"
                      fill="none" stroke="#fff" stroke-width=".9" stroke-linecap="round" stroke-linejoin="round"/>
                <path d="M7.75 3.1 10.65 5H7.8V9.15H6"
                      fill="none" stroke="#747474" stroke-width=".65" stroke-linecap="round" stroke-linejoin="round"/>
              </g>
            </svg>
            """;
        using var image = new Image();
        var error = image.LoadSvgFromString(svg,BuffArrowRasterScale);
        if (error != Error.Ok) throw new InvalidDataException($"无法绘制能力箭头（{error}）。");

        var up = ImageTexture.CreateFromImage(image);
        image.FlipY();
        return (up,ImageTexture.CreateFromImage(image));
    }

    private void DrawStatusMark(BattleActor actor, Vector2 origin, int phase,int status,bool showBuffArrows)
    {
        int id = actor.Data.BattleId;
        int marks = status & 0xff;
        if (session!.World.AssassinationTurns(actor.Data.Slot) != 0) marks |= AssassinationEmblem;
        if (!visibleMarks.TryGetValue(id,out var mark) || mark.Beat != idleBeat || mark.Marks != marks)
        {
            Span<int> choices = stackalloc int[StatusMarks.Length];
            int count = 0;
            for (int i = 0; i < StatusMarks.Length; i++)
                if ((marks & StatusMarks[i].Bit) != 0) choices[count++] = i;
            int icon = count switch { 0 => -1, 1 => choices[0], _ => choices[Random.Shared.Next(count)] };
            visibleMarks[id] = mark = (idleBeat,marks,icon);
        }
        if (mark.Icon < 0) return;
        int side = phase & 1;
        bool overlaps = showBuffArrows && actor.Buff(side == 0 ? 0 : 3) != 3;
        DrawTexture(statusIcons[mark.Icon],origin + new Vector2(overlaps ? (Tile-16)/2 : 4+24*side,0));
    }

    private bool TryCell(Vector2 pixel, out (int X, int Y) cell)
    {
        cell = (Mathf.FloorToInt(pixel.X / Tile), Mathf.FloorToInt(pixel.Y / Tile));
        return session != null && (uint)cell.X < (uint)session.Map.Columns && (uint)cell.Y < (uint)session.Map.Rows;
    }

    internal bool InVisibleMap(Vector2 point)
    {
        return IsVisibleInTree() && VisibleField.HasPoint(GetGlobalTransform().AffineInverse()*point);
    }

    internal Vector2I EdgeScrollDirection(Vector2 point) =>
        acceptsMapInput && session is { Input: not PlayerInput.Command } && Camera != null && InVisibleMap(point)
            ? Camera.EdgeScrollDirection(point)
            : Vector2I.Zero;

    private void UpdateEdgeScroll(Vector2I direction)
    {
        if (direction == Vector2I.Zero || Camera == null)
        {
            nextEdgeScrollAt = 0;
            return;
        }

        ulong now = Time.GetTicksMsec();
        if (now < nextEdgeScrollAt) return;
        // Pan immediately, then wait through the second 50 ms tick before the next step.
        nextEdgeScrollAt = (now / EdgeScrollTickMs + 2) * EdgeScrollTickMs;
        int tiles = Input.IsMouseButtonPressed(MouseButton.Left) ? 8 : 1;
        Camera.ScrollOffset += direction * (tiles * Tile);
    }

    internal async Task FlashGoal()
    {
        // wagan.wa 0x45A0CE alternates ten ticks on and ten ticks off, three times.
        for (int i = 0; i < 6; i++)
        {
            goalVisible = (i & 1) == 0;
            await Hold(0.5);
        }
    }

    internal async Task ShowEntry(bool wait)
    {
        QueueRedraw();
        PlaySound(15);
        if (wait) await WaitForPresentation(0.2);
    }

    private static Vector2 Pixel((int X, int Y) cell) => new(cell.X * Tile, cell.Y * Tile);

    private static Rect2 RangeRect((int X, int Y) cell) => new Rect2(Pixel(cell), TileSize).Grow(-1);

    private static StyleBoxFlat RangeStyle(Color fill, Color border = default, int width = 0, int inset = 0)
    {
        var style = new StyleBoxFlat { BgColor = fill, DrawCenter = fill.A > 0, BorderColor = border,
            AntiAliasingSize = 0.5f };
        style.SetBorderWidthAll(width);
        style.SetCornerRadiusAll(RangeRadius - inset);
        return style;
    }

    internal static Texture2D AtlasTile(byte[] atlas, byte[] palette, int offset, int size = Tile, int? height = null)
    {
        int rows = height ?? size;
        byte[] rgba = new byte[size * rows * 4];
        for (int i = 0; i < size * rows; i++)
            WriteColor(rgba, i, palette, atlas[offset + i]);
        return MakeTexture(size, rows, rgba);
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
