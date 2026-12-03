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
    public int PollCount => scripted.Length;
    public EexSection Introduction { get; }
    public EexSection AfterVictory { get; }
    public string VictoryConditions { get; }
    public string Goal { get; }

    private OpeningEvents(EexScenario file)
    {
        var scenes = file.Scenes;
        Introduction = scenes[0][0];
        AfterVictory = scenes[2][0];
        VictoryConditions = Introduction.Body.Single(i => i.Code == 0x19).Text;
        Goal = Introduction.Body.Single(i => i.Code == 0x1a).Text;
        scripted = file.Number == 1 ? scenes[1][1..] : scenes[1];
    }

    public static OpeningEvents Load(string directory,int number = 1)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if ((number & 1) == 0) throw new InvalidDataException("战场入口需要 S 剧本。");
        var file = EexScenario.Load(directory,number,routine:(scene,index,title) => (number,scene,index,title) switch
        {
            (1,1,8 or 19 or 20,"奖能力") => EexSection.ResultBonus,
            (1,1,14 or 16 or 18,"hpcur") => EexSection.DropsAtActionEnd,
            _ => null
        });
        return new OpeningEvents(file);
    }

    public EexSection? Check(ScriptCheckpoint state) =>
        EexMachine.Select(scripted,test => state.Matches(test));
}
