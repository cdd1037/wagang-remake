using System;
using System.IO;
using System.Linq;
using System.Text;
using Wagang.Original;

namespace Wagang.Rules;

internal enum OpeningPhase { Player, Friend, Enemy }

internal readonly record struct OpeningEventUnit(int PersonId, int X, int Y, int Side, int HitPoints, bool OnMap)
{
    public bool Active => OnMap && HitPoints > 0;
}

internal sealed class OpeningEvents
{
    private readonly EexSection[] scripted;
    public EexSection Introduction { get; }
    public EexSection AfterVictory { get; }
    public string VictoryConditions { get; }
    public string Goal { get; }

    private OpeningEvents(BinaryReader script)
    {
        Introduction = EexSection.Read(script,0,0,0,(_,title) =>
            title == "初始化数据" ? EexSection.OpeningVariables : null)[0];
        AfterVictory = EexSection.Read(script,2,0,0,(_,_) => null)[0];
        VictoryConditions = Introduction.Body.Single(i => i.Code == 0x19).Text;
        Goal = Introduction.Body.Single(i => i.Code == 0x1a).Text;
        // Section zero is the release's disabled debug script. Battle events are polled in reverse file order.
        scripted = EexSection.Read(script,1,1,21,(index,title) => (index,title) switch
        {
            (6,_) when title.Split(',') is [var x,var y] && int.TryParse(x,out _) && int.TryParse(y,out _) =>
                EexSection.TreasureTerrain,
            (8 or 19 or 20,"奖能力") => EexSection.ResultBonus,
            (14 or 16 or 18,"hpcur") => EexSection.DropsAtActionEnd,
            _ => null
        });
    }

    public static OpeningEvents Load(string directory)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var file = new BinaryReader(File.OpenRead(Path.Combine(directory,"S_00.wagan")));
        return new OpeningEvents(file);
    }

    public EexSection? Check(ScriptCheckpoint state) =>
        scripted.LastOrDefault(section => Array.TrueForAll(section.Conditions, test => state.Matches(test)));
}
