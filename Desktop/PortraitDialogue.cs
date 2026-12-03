using System;
using Godot;
using Wagang.Original;

namespace Wagang.Desktop;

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
    private readonly SystemFont dialogueFont = new()
    {
        FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
        Antialiasing = TextServer.FontAntialiasing.None,
        DisableEmbeddedBitmaps = false,
        Oversampling = 1,
        SubpixelPositioning = TextServer.SubpixelPositioning.Disabled
    };
    internal Func<int,(Vector2 Position,int? Facing)?> SpeakerPosition { get; set; } = null!;

    internal void BindPortraitArt(NativeResources marks,BattleChromeArt art,bool resetSpeakers)
    {
        portraitArt = art;
        // Native cursor slots 0, 10 and 11 load groups 123, 125 and 126 (RT_CURSOR images 9, 10 and 11).
        dialogueCursors = [OriginalArt.DialogueCursor(art.Engine.Read(1,9)),
            OriginalArt.DialogueCursor(art.Engine.Read(1,10)),OriginalArt.DialogueCursor(art.Engine.Read(1,11))];
        leftMark = OriginalArt.Bitmap(marks.Read(2,2),keyBlack:true);
        rightMark = OriginalArt.Bitmap(marks.Read(2,3),keyBlack:true);
        unitMark = OriginalArt.Bitmap(marks.Read(2,5),keyBlack:true);
        if (resetSpeakers) (battleSpeakers,storySpeakers) = (new(),new());
    }

    // Original battlefield layout (42CD06). Keep the anchor on the unit when scrolled partway through a tile.
    private static Vector2 BattleBasis(Vector2 view,Vector2? center,out Vector2? marker)
    {
        int columns = (int)view.X/48, rows = (int)view.Y/48;
        marker = null;
        if (center == null) return new(columns/2*48-216,rows/2*48-48);
        var tile = (center.Value-new Vector2(24,24)).Round();
        float column = Mathf.Ceil(tile.X/48);
        bool upper = Mathf.Ceil(tile.Y/48) < rows/2;
        float x, y;
        if (column < 2 || column >= columns-2)
        {
            bool nearLeft = column < 2;
            x = nearLeft ? tile.X+64 : tile.X-448;
            y = tile.Y+(upper ? 8 : -56);
            marker = new Vector2(tile.X+(nearLeft ? 33 : 21),tile.Y-18);
        }
        else
        {
            x = column*48 < 200 ? tile.X-40 : column*48+248 >= view.X ? (columns-1)*48-440 : tile.X-184;
            y = tile.Y+(upper ? 64 : -112);
            marker = new Vector2(tile.X+21,y+(upper ? -80 : 96));
        }
        return new(x,y);
    }

    private static int CellWidth(char ch) => ch < 128 ? 8 : 16;

    private void DrawCells(string text,int count,Vector2 position,Color color)
    {
        var baseline = new Vector2(0,Mathf.Round(dialogueFont.GetAscent(FontSize)));
        for (int i=0;i<count;i++)
        {
            char ch = text[i];
            if (ch is >= '0' and <= '9')
                DrawTextureRectRegion(portraitArt.DialogueDigits,new Rect2(position,new(8,16)),
                    new Rect2((ch-'0')*8,0,8,16),color);
            else
            {
                // 40F941 widens double-byte glyphs one pixel to the left.
                if (CellWidth(ch) == 16) DrawChar(dialogueFont,position+baseline+Vector2.Left,ch.ToString(),FontSize,color);
                DrawChar(dialogueFont,position+baseline,ch.ToString(),FontSize,color);
            }
            position.X += CellWidth(ch);
        }
    }

    private void DrawPortraitDialogue()
    {
        var field = Field();
        if (field.Size.X <= 0 || field.Size.Y <= 0) return;
        float scale = story ? field.Size.X/640 : Math.Min(1,Math.Min(field.Size.X/456,field.Size.Y/120));
        var view = field.Size/scale;
        var actor = SpeakerPosition(person);
        var anchor = (actor?.Position-field.Position)/scale;
        DrawSetTransform(field.Position,0,Vector2.One*scale);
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
            var basis = BattleBasis(view,anchor,out battleMark);
            // Only move the assembled panel if an edge would clip it. Native battle art stays at map scale.
            float first = left ? -49 : 6, end = left ? 407 : 461;
            basis.X = Mathf.Clamp(basis.X,-first,view.X-end);
            basis.Y = Mathf.Clamp(basis.Y,31,view.Y-89);
            portrait = basis+new Vector2(left ? -49 : 341,-31);
            band = basis+new Vector2(left ? 94 : 14,-2);
            name = new(Mathf.Floor((basis.X+(left ? 104 : 24))/8)*8,basis.Y+1);
            tail = basis+new Vector2(left ? 71 : 327,47);
        }
        // The large native backing rectangle stores map pixels. Only this strip is filled.
        DrawRect(new Rect2(band,new(305,80)),portraitArt.PaletteColor(0x12));
        DrawTexture(left ? portraitArt.LeftDialogueTail : portraitArt.RightDialogueTail,tail);
        if (face != null) DrawTexture(face,portrait);
        if (leftMark != null) DrawTexture(leftMark,portrait+new Vector2(left ? 136 : -335,29));
        if (rightMark != null) DrawTexture(rightMark,portrait+new Vector2(left ? 448 : -22,29));
        DrawCells(speaker,speaker.Length,name,portraitArt.PaletteColor(0x3a));
        var body = name+new Vector2(0,story ? 19 : 18);
        int remaining = (int)shown;
        for (int i=lineStart;i<Math.Min(lines.Count,lineStart+Rows);i++)
        {
            int count = Math.Min(remaining,lines[i].Length);
            DrawCells(lines[i],count,body,portraitArt.PaletteColor(0x1f));
            remaining -= count;
            body.Y += 20;
        }
        if (battleMark is {} at && unitMark != null) DrawSpeakerMark(unitMark,at,view);
    }

    private void DrawSpeakerMark(Texture2D texture,Vector2 position,Vector2 view)
    {
        var clipped = new Rect2(position,texture.GetSize()).Intersection(new Rect2(Vector2.Zero,view));
        if (clipped.HasArea())
            DrawTextureRectRegion(texture,clipped,new Rect2(clipped.Position-position,clipped.Size));
    }
}
