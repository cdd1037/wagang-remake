using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private Texture2D? fieldMask;
    private string[] conditionLines = [];
    private int maskColumns, revealedLines, clearedRows;
    private bool startBanner, conditionLimit;

    internal async Task ShowBattleAnnouncement(string? goal = null)
    {
        var view = VisibleField;
        int cols = Mathf.CeilToInt(view.Size.X/Tile);
        int rows = Mathf.CeilToInt(view.Size.Y/Tile);
        fieldMask = Chrome.Dither(0x1f);
        presenting = true;
        try
        {
            // 0x44BAC2 covers the field one column from either end before printing the title.
            if (goal == null)
            {
                for (maskColumns=1; maskColumns*2 < cols; maskColumns++) await Hold(0);
                startBanner = true;
            }
            else
            {
                maskColumns = cols;
                conditionLines = WrapGoal(goal).ToArray();
            }
            await Hold(1);
            if (goal != null)
            {
                for (int i=0;i<conditionLines.Length;i++) { revealedLines++; await Hold(1); }
                conditionLimit = true;
                await Hold(1);
                await WaitRewardPage(2);
            }
            startBanner = conditionLimit = false;
            conditionLines = [];
            for (clearedRows=1;clearedRows<rows;clearedRows++) await Hold(0);
        }
        finally
        {
            fieldMask = null;
            conditionLines = [];
            startBanner = conditionLimit = presenting = false;
            clearedRows = revealedLines = maskColumns = 0;
            QueueRedraw();
        }
    }

    private static IEnumerable<string> WrapGoal(string text)
    {
        byte[] bytes = OriginalText.Gbk.GetBytes(text.Replace("\r",""));
        int offset = 0;
        while (offset < bytes.Length)
        {
            int length = 0;
            while (length < 28 && offset+length < bytes.Length && bytes[offset+length] != 10) length++;
            yield return "  "+OriginalText.Gbk.GetString(bytes,offset,length);
            offset += length;
            if (length < 28 && offset < bytes.Length) offset++;
        }
    }

    private void DrawAnnouncement()
    {
        if (fieldMask == null) return;
        var art = Chrome;
        var view = VisibleField;
        float y = view.Position.Y + clearedRows*Tile;
        float h = view.End.Y-y;
        float w = Math.Min(maskColumns*Tile,view.Size.X/2);
        if (h <= 0) return;
        DrawTextureRect(fieldMask,new(view.Position.X,y,w,h),true);
        DrawTextureRect(fieldMask,new(view.End.X-w,y,w,h),true);
        if (clearedRows != 0) return;
        int size = view.Size.X < 720 ? 32 : view.Size.X < 960 ? 48 : 64;
        if (startBanner)
        {
            size = view.Size.X < 720 ? 48 : 64;
            Line(art.Engine.TextAt(0x48e1c8),view.GetCenter().Y-size/2,0x18,0x15);
        }
        else if (maskColumns*Tile >= view.Size.X-1 || conditionLines.Length > 0 || conditionLimit)
        {
            // The text rectangle begins 72 pixels from the top of the main client, including its toolbar.
            float top = view.Position.Y+Math.Max(0,72-(Camera?.DrawableBounds.Position.Y ?? 0))/Scale.Y;
            Line(art.Engine.TextAt(0x48e1d4),top,0x2a,0x28);
            for (int i=0;i<revealedLines && i<conditionLines.Length;i++)
            {
                top += size+16;
                Line(conditionLines[i],top,0x18,0x15);
            }
            if (conditionLimit) Line(art.Engine.TextAt(0x48e1e0).Replace("%3u",session!.TurnLimit.ToString().PadLeft(3)),
                top+size+64,0x1f,0x18);
        }

        void Line(string text,float top,int outer,int inner) => ShowBattleHeading(text,top,size,outer,inner);
    }

    private void ShowBattleHeading(string text,float top,int size,int outer,int inner,int ink = 0x12)
    {
        var view = VisibleField;
        headings.Draw(text,new(view.Position.X,top),view.Size.X,size,Chrome.PaletteColor(ink),
            Chrome.PaletteColor(inner),Chrome.PaletteColor(outer));
    }

    // 0x44AC28 sweeps in opposite directions for the player and enemy phases.
    private BattlePhase? announcedPhase;
    private int phaseColumns,phaseCleared;
    private bool phaseTitle,phaseTurn;

    internal async Task ShowPhaseBanner(BattlePhase phase,Action resetActionFlags)
    {
        announcedPhase = phase;
        int columns = Mathf.CeilToInt(VisibleField.Size.X/Tile);
        presenting = true;
        try
        {
            for (phaseColumns=1;phaseColumns<columns;phaseColumns++) await Hold(0);
            phaseTitle = true;
            if (phase == BattlePhase.Player)
            {
                await Hold(0.5);
                phaseTurn = true;
            }
            await Hold(1);
            resetActionFlags();
            phaseTitle = phaseTurn = false;
            for (phaseCleared=1;phaseCleared<columns;phaseCleared++) await Hold(0);
        }
        finally
        {
            announcedPhase = null;
            phaseColumns = phaseCleared = 0;
            phaseTitle = phaseTurn = presenting = false;
            QueueRedraw();
        }
    }

    private void DrawPhaseBanner(BattlePhase phase)
    {
        var view = VisibleField;
        bool player = phase == BattlePhase.Player;
        float covered = Math.Min(view.Size.X,phaseColumns*Tile);
        float cleared = Math.Min(covered,phaseCleared*Tile);
        float x = player ? view.Position.X+cleared : view.End.X-covered;
        DrawTextureRect(Chrome.Dither(player ? 0x2d : 0x3f),new(x,view.Position.Y,covered-cleared,view.Size.Y),true);
        if (!phaseTitle) return;
        int size = view.Size.X < 720 ? 48 : 64;
        float y = view.GetCenter().Y-size/2;
        ShowBattleHeading(Chrome.Engine.TextAt(player ? 0x48e154 : 0x48e160),y,size,player ? 0x2a : 0x3a,player ? 0x24 : 0x35);
        if (!phaseTurn) return;
        var battle = session!;
        string turn = battle.Turn >= battle.TurnLimit ? Chrome.Engine.TextAt(0x48e16c) :
            Chrome.Engine.TextAt(0x48e178).Replace("%2u",battle.Turn.ToString().PadLeft(2));
        ShowBattleHeading(turn,y+size+8,size,0x1f,0x18);
    }
}
