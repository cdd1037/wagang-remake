using Godot;

namespace Wagang.Game;

internal static class ScriptTextTiming
{
    internal const double TickSeconds = 0.05;

    // 0x42C8B0 dispatches these GBK A1 pairs. CP936 decodes the unassigned pairs into private-use characters.
    internal static int PauseTicksAfter(char glyph,char next)
    {
        if (next == '\0') return 0;
        return glyph switch
        {
            '、' or '\uE4C8' => 1, // A1 A2, A1 42
            '\uE4C9' or '\uE4D9' or '\uE4DA' when next != '）' => 6, // A1 43, A1 53, A1 54
            '\uE504' => 6, // A1 7E
            _ => 0
        };
    }

    // 0x42C733 alternates cursor slots after three 100 ms intervals.
    internal static int WaitCursorFrame(ulong? started) => started is ulong start
        ? 1+(int)((Time.GetTicksMsec()-start)/300%2) : 0;
}
