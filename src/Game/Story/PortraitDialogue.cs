using System;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal partial class ScriptMessageView
{
    private sealed class SpeakerOrder
    {
        private int previous = -1;
        private bool left = true;

        public bool Place(int person)
        {
            if (person != previous) left = !left;
            if (person == 0) left = true;
            previous = person;
            return left;
        }
    }

    private SpeakerOrder battleSpeakers = new(), storySpeakers = new();
    private Texture2D? leftMark, rightMark, unitMark;
    private BattleChromeArt portraitArt = null!;
    private readonly FontVariation dialogueFont = new()
    {
        BaseFont = new SystemFont
        {
            FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
            DisableEmbeddedBitmaps = true
        },
        VariationEmbolden = 0.8f
    };
    internal Func<int,(Vector2 Position,int? Facing)?> SpeakerPosition { get; set; } = null!;

    internal void BindPortraitArt(NativeResources marks,BattleChromeArt art,bool resetSpeakers)
    {
        portraitArt = art;
        leftMark = OriginalArt.Bitmap(marks.Read(2,2),keyBlack:true);
        rightMark = OriginalArt.Bitmap(marks.Read(2,3),keyBlack:true);
        unitMark = OriginalArt.Bitmap(marks.Read(2,5),keyBlack:true);
        if (resetSpeakers) (battleSpeakers,storySpeakers) = (new(),new());
    }

    // Original battlefield layout (42CD06). Keep the anchor on the unit when scrolled partway through a tile.
    private static Vector2 BattleBasis(Vector2 view,Vector2? center,float tileSize,out Vector2? marker)
    {
        int columns = (int)(view.X/tileSize), rows = (int)(view.Y/tileSize);
        marker = null;
        if (center == null) return new(columns/2*tileSize-216,rows/2*tileSize-48);
        var tile = (center.Value-Vector2.One*tileSize/2).Round();
        float column = Mathf.Ceil(tile.X/tileSize);
        bool upper = Mathf.Ceil(tile.Y/tileSize) < rows/2;
        float x, y;
        if (column < 2 || column >= columns-2)
        {
            bool nearLeft = column < 2;
            x = nearLeft ? tile.X+tileSize+16 : tile.X-448;
            y = tile.Y+(upper ? 8 : -56);
            marker = new Vector2(center.Value.X+(nearLeft ? 9 : -3),tile.Y-18);
        }
        else
        {
            x = column*tileSize < 200 ? tile.X-40 : column*tileSize+248 >= view.X ? (columns-1)*tileSize-440 : tile.X-184;
            y = tile.Y+(upper ? tileSize+16 : -112);
            marker = new Vector2(center.Value.X-3,tile.Y-16);
        }
        return new(x,y);
    }

    private void DrawCells(ReadOnlySpan<char> text,Vector2 position,Color color) =>
        BattleChromeArt.DrawCells(canvas,dialogueFont,text,position,color);

    private void DrawPortraitDialogue()
    {
        var view = messageField.Size/canvas.Scale;
        var actor = SpeakerPosition(person);
        Vector2? anchor = actor is {} speakerAt ? canvas.GetTransform().AffineInverse()*speakerAt.Position : null;
        Vector2 portrait, band, name, tail;
        Vector2? battleMark = null;
        if (story)
        {
            float y = anchor?.Y > 160 ? 0 : 268;
            portrait = new(left ? 16 : 505,y);
            band = new(left ? 160 : 178,y+29);
            name = new(left ? 168 : 184,y+31);
            tail = new(left ? 136 : 490,y+80);
            if (anchor is {} sprite && actor?.Facing is int facing)
            {
                bool facesLeft = facing >= 2;
                DrawSpeakerMark(facesLeft ? portraitArt.TownSpeakerLeft : portraitArt.TownSpeakerRight,
                    sprite+new Vector2(facesLeft ? -16 : 40,-16),view);
            }
        }
        else
        {
            var basis = BattleBasis(view,anchor,48*MapScale()/canvas.Scale.X,out battleMark);
            // Only move the assembled panel if an edge would clip it. The dialogue uses UI pixels even when the map is zoomed.
            float first = left ? -49 : 6, end = left ? 407 : 461;
            basis.X = Mathf.Clamp(basis.X,-first,view.X-end);
            basis.Y = Mathf.Clamp(basis.Y,31,view.Y-89);
            portrait = basis+new Vector2(left ? -49 : 341,-31);
            band = basis+new Vector2(left ? 94 : 14,-2);
            name = new(Mathf.Floor((basis.X+(left ? 104 : 24))/8)*8,basis.Y+1);
            tail = basis+new Vector2(left ? 71 : 327,47);
        }
        // The large native backing rectangle stores map pixels. Only this strip is filled.
        canvas.DrawRect(new Rect2(band,new(305,80)),portraitArt.PaletteColor(0x12));
        canvas.DrawTexture(left ? portraitArt.LeftDialogueTail : portraitArt.RightDialogueTail,tail);
        if (face != null) canvas.DrawTexture(face,portrait);
        if (leftMark != null) canvas.DrawTexture(leftMark,portrait+new Vector2(left ? 136 : -335,29));
        if (rightMark != null) canvas.DrawTexture(rightMark,portrait+new Vector2(left ? 448 : -22,29));
        DrawCells(speaker,name,portraitArt.PaletteColor(0x3a));
        var body = name+new Vector2(0,story ? 19 : 18);
        int remaining = (int)shown;
        for (int i=lineStart;i<Math.Min(lines.Count,lineStart+Rows);i++)
        {
            int count = Math.Min(remaining,lines[i].Length);
            DrawCells(lines[i].AsSpan(0,count),body,portraitArt.PaletteColor(0x1f));
            remaining -= count;
            body.Y += 20;
        }
        if (battleMark is {} at && unitMark != null) DrawSpeakerMark(unitMark,at,view);
    }

    private void DrawSpeakerMark(Texture2D texture,Vector2 position,Vector2 view)
    {
        var clipped = new Rect2(position,texture.GetSize()).Intersection(new Rect2(Vector2.Zero,view));
        if (clipped.HasArea())
            canvas.DrawTextureRectRegion(texture,clipped,new Rect2(clipped.Position-position,clipped.Size));
    }
}
