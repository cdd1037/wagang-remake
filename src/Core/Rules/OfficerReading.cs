using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

// Town dialogs read the party record in the current script, including uncommitted recruits.
// Battle dialogs additionally read the unit slot for current HP/MP, buffs and status.
internal sealed class OfficerReading
{
    internal ScriptWorld World { get; }
    internal int Id { get; }
    internal BattleActor? Unit { get; }
    private readonly CombatGear? gear;

    internal OfficerReading(ScriptWorld world,int id,BattleActor? unit = null)
    {
        (World,Id,Unit) = (world,id,unit);
        if (unit == null) gear = world.PartyGear(id);
    }

    private int Field(int index) => World.Field(Id,index)!.Value;
    internal string Name => string.Concat(World.PersonName(Id).Where(c => !char.IsAsciiDigit(c)));
    internal int ClassId => Field(17);
    internal int Family => ClassId < 39 ? ClassId/3 : ClassId-26;
    internal int Level => Field(18);
    internal int Experience => Field(19);
    internal int Status => Unit?.Status ?? 0;
    internal bool Acted => Unit?.Acted ?? false;
    internal int MaxHP => Unit?.MaxHP ?? Math.Clamp(Field(7)+gear!.Bonus(5),1,9999);
    internal int MaxMP => Unit?.MaxMP ?? Math.Clamp(Field(8)+gear!.Bonus(6),1,255);
    internal int HP => Unit?.HP ?? MaxHP;
    internal int MP => Unit?.MP ?? MaxMP;
    internal int Buff(int i) => Unit?.Buff(i) ?? 3;
    internal int BaseStat(int i) => Unit?.BaseStat(i) ?? Field(2+i)+gear!.Bonus(i);
    internal int Stat(int i) => Unit?.Stat(i) ?? BaseStat(i);
    internal int RawStat(int i) => Field(9+i);
    internal int Equipment(int slot) => Field(20+slot*3);
    internal int EquipmentLevel(int slot) => slot < 2 ? Field(21+slot*3) : 0;
    internal int EquipmentExperience(int slot) => Field(22+slot*3);
    internal int EquipmentNextLevel(int slot) => Unit?.EquipmentNextLevel(slot) ?? gear!.NextLevel(slot);
    internal int Sprite => Unit?.Data.Sprite ?? OpeningBattle.BattleSprite(ClassId,0,Field(27));
}

internal sealed partial class ScriptWorld
{
    internal IEnumerable<int> PartyMembers() => Enumerable.Range(0,1024)
        .Where(id => Field(id,16) == 0 && PersonName(id).Length > 0);

    internal CombatGear PartyGear(int id) => new(items,f => Field(id,20+f)!.Value);
}
