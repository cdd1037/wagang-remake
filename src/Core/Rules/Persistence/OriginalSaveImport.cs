using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;
using static Wagang.Original.OriginalSave;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    internal static void ConvertOriginalSave(string directory,OriginalSave saved,ImportTarget target,DateTime modified)
    {
        int number = saved.Mode == 3 ? saved.Scenario : saved.Scenario-1;
        var events = BattleScenario.LoadCampaign(directory,number);
        var memory = new EexMemory();
        for (int i=0;i<4096;i++) memory.Set(i,Integer(saved.Extended,0x1000+4*i));
        var formation = events.Deployment!.Select(saved.Flags,memory,(uint)Environment.TickCount) ??
            throw new InvalidDataException("无法根据原版旗标还原战场部署。");
        // The first battle reconstructs its single player slot from R_00 on load.
        if (number == 1 && saved.Party is not [{ Person:0 }])
            throw new InvalidDataException("首战出战名单与剧本不符。");
        var game = new CampaignSession(directory,number,number == 1 ? [] : saved.Party,events,formation:formation);
        game.ImportCampaignState(saved);
        if (saved.Mode == 3) game.ImportBattle(saved);
        else game.ImportStory(saved);

        var point = saved.Mode == 2 ? SavePoint.Town : SavePoint.Battle;
        if (point == SavePoint.Battle) game.battleChapter = saved.Title;
        target.Publish(temporary =>
        {
            game.Save(temporary,point);
            LoadSave(directory,temporary);
            File.SetLastWriteTimeUtc(temporary,modified);
        });
    }

    private void ImportCampaignState(OriginalSave saved)
    {
        var d = saved.Main;
        var b = saved.Extended;
        Flags.UnionWith(saved.Flags);
        foreach (var entry in saved.Chronicle)
            Chronicle.Add(ChronicleEntry.FromScript(entry.Category,entry.Text));
        // ReadSavedGameState (0x40CC65) skips the original display preferences.
        Gold = Integer(d,0x32);
        World.SetInteraction(Word(d,0x39));
        Music = d[0x3b];
        variables[0x4b0781] = d[0x3c];
        variables[0x4b0776] = d[0x3d];
        variables[ScriptWorld.ScenarioCounter] = saved.Scenario;
        Story.Alignment = d[0x56];
        World.Memory.MenuSelection = Integer(saved.Script,0x2848);
        World.Memory.Write(0x4b09ec,d[0x41],1);
        for (int i=0;i<10;i++) World.Memory.Write(0x4b09f0+4*i,(uint)Word(d,0x42+2*i));
        for (int i=0;i<PartyInventory.Capacity*3+17;i++)
            World.Memory.Write(PartyInventory.Address+i,d[0x57+i],1);
        World.SetSortie(saved.Party.Select(p => p.Person).ToArray());

        // The interpreter stores byte variables by address, EV by index and PT by word address.
        for (int i=0;i<0x1000;i++) variables[EexMemory.ByteVars+i] = b[i];
        for (int i=0;i<4096;i++) World.Memory.Set(i,Integer(b,0x1000+4*i));
        for (int i=0;i<2048;i++) variables[EexMemory.PT+4*i] = Integer(b,0x9000+4*i);
        Story.SystemRecord = (byte)World.Memory.Variable(2699);
        World.ImportAssassinations(b);
        for (int id=0;id<1024;id++)
        {
            // ReadSavedPersonRecord (0x409018). The original's victory count has no WGB field.
            var p = saved.Person(id);
            World.SetField(id,0,Word(b,0xb000+2*id));
            World.SetField(id,1,Word(p,0));
            for (int i=0;i<5;i++)
            {
                World.SetField(id,2+i,Word(p,4+2*i));
                World.SetField(id,9+i,p[14+i]);
            }
            World.SetField(id,7,Word(p,19));
            World.SetField(id,8,p[21]);
            World.SetField(id,14,p[34]);
            World.SetField(id,15,p[36]);
            World.SetField(id,16,p[3]);
            if (p[3] == 0) Story.Recruits.Add(id);
            for (int field=17;field<=26;field++) World.SetField(id,field,p[field+5]);
        }
        foreach (var actor in Actors)
        {
            if (actor.Data.DuplicatePerson)
                for (int f=1;f<=26;f++) WriteLiveField(actor,f,World.Field(actor.Data.PersonId,f)!.Value);
            World.RefreshActor(actor);
        }
    }

    private void ImportStory(OriginalSave saved)
    {
        Outcome = BattleOutcome.Victory;
        var file = StoryFile(Data.Directory,saved.Scenario);
        if (saved.Scene >= file.Scenes.Length || file.Scenes[saved.Scene].Length != saved.SectionCount)
            throw new InvalidDataException("原版剧情场景与当前剧本不符。");
        Story.Scene = saved.Scene;
        Story.SceneCount = file.Scenes.Length;
        Story.Source = file.Digest;
        if (saved.Mode == 4) return;
        if (!World.TownInteractionEnabled || !BeginStory(Data.Directory).WaitsForInput)
            throw new InvalidDataException("城镇存档没有停在可操作的剧情段落。");
        var d = saved.Main;
        var figures = new List<TownFigure>();
        for (int at=0x2dc;at<0x14dc;at+=36)
        {
            if ((Word(d,at+24) & 0x8000) == 0) continue;
            int identity = Word(d,at+34);
            if ((identity & 0xf000) != 0x1000) continue;
            int person = identity & 0xfff;
            if (person >= 1024) throw new InvalidDataException("原版城镇演员编号无效。");
            figures.Add(new(person,World.Field(person,0)!.Value,Word(d,at+4),Word(d,at+6),Word(d,at+28),Word(d,at+26)));
        }
        int image = Word(d,0x2db);
        var art = new StoryGraphics(Data.Directory);
        art.Grid(image);
        art.Background(image+40);
        foreach (int sprite in figures.Select(f => f.Sprite).Distinct())
        {
            art.Figure(sprite,false);
            art.Figure(sprite,true);
        }
        Story.View = new(2,image,saved.Title,saved.Place,"",Music,false,figures.ToArray(),[]);
    }

    private void ImportBattle(OriginalSave saved)
    {
        var s = saved.Tactical;
        if (s[0x23] != Setup.MapId || s[0x2c] >= WeatherTable.GetLength(0) || saved.SectionCount != Events.PollCount)
            throw new InvalidDataException("原版战场与当前地图或剧本不符。");
        Turn = s[2];
        TurnLimit = s[0x26];
        if (s[0x2c] != Setup.Climate) variables[BattleClimate] = s[0x2c];
        currentWeatherLevel = s[0x2d];
        Conditions = OriginalText.ReadField(saved.Script.AsSpan(0x6bd,0x181));
        // The saved repeat bit is the inverse of the fifth argument of script command 0x5B.
        if (s[0x27] != 0 || s.AsSpan(0x28,4).ContainsAnyExcept((byte)0))
            ApplyStep(new(SceneOp.FlashArea,Items:[s[0x28],s[0x29],s[0x2a],s[0x2b],s[0x27] == 0 ? 1 : 0]));
        var changes = new List<TerrainChange>();
        for (int at=0x33;at<0x515;at+=5)
        {
            if (s[at] == 255) continue;
            var cell = (X:(int)s[at],Y:(int)s[at+1]);
            if (!Map.Contains(cell) || s[at+2] >= 30 || s[at+3] >= 30)
                throw new InvalidDataException("原版地形修改记录无效。");
            changes.Add(new(cell,s[at+4],s[at+3],s[at+2]));
            World.SetTerrain(cell.X,cell.Y,s[at+2]);
        }
        TerrainPatches.Restore(changes.ToArray());
        var slots = Actors.ToDictionary(a => a.Data.Slot);
        var occupied = new HashSet<(int,int)>();
        for (int slot=0;slot<115;slot++)
        {
            // The runtime packs gaps in the deployment table. S and AI targets use runtime slots.
            var u = saved.Unit(slot);
            var actor = slots.GetValueOrDefault(slot);
            if (actor == null && Word(u,0) == 65535 && u[14] == 0) continue;
            if (actor == null || actor.Data.PersonId != Word(u,0) || u[6] != slot || actor.Data.Side != u[7])
                throw new InvalidDataException($"原版战场槽 {slot} 的人物或阵营与当前部署不符。");
            if (u[14] is < 1 or > 3 || u[17] > 3 || Word(u,4) > 255 || u[18..24].ContainsAnyExceptInRange((byte)0,(byte)6))
                throw new InvalidDataException($"原版战场槽 {slot} 的单位状态无效。");
            actor.Presence = (UnitPresence)u[14];
            if (u[8] != 255 || u[9] != 255) actor.Position = (u[8],u[9]);
            if (actor.Presence == UnitPresence.OnMap &&
                (u[8] == 255 || !Map.Contains(actor.Position) || !occupied.Add(actor.Position)))
                throw new InvalidDataException($"原版战场槽 {slot} 的位置无效或重叠。");
            actor.AiMode = u[16];
            actor.Facing = u[17];
            actor.Destination = Map.Contains((u[10],u[11])) ? (u[10],u[11]) : null;
            World.SetAiTarget(actor,slots.GetValueOrDefault(u[12]));
            WriteLiveField(actor,31,u[15]);
            combat.TransferVital(actor.Data.BattleId,33,Word(u,2));
            combat.TransferVital(actor.Data.BattleId,34,Word(u,4));
            for (int i=0;i<7;i++) WriteLiveField(actor,35+i,u[18+i]);
            SetRetreatLine(actor,u[25] != 0);
        }
    }
}

internal sealed partial class ScriptWorld
{
    internal void ImportAssassinations(byte[] extended)
    {
        for (int at=AssassinationMark;at<AssassinationLink+115;at++)
            values[at] = extended[at-EexMemory.ByteVars];
    }
}
