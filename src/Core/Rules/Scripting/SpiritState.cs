using System.Collections.Generic;

namespace Wagang.Rules;

// A live view of the variables owned by the campaign or its current story scene.
internal sealed class SpiritState(IReadOnlyDictionary<int,int> variables)
{
    private const int GuanYiStage = 3184, ChengYaojinStage = 3185, GuanshiStage = 3223;

    internal int GuanYiOffering => Value(GuanYiStage);
    internal int XuanyuanMissBaseChance => Value(2700);
    internal bool BoostsLevelGrowth => (byte)GuanYiOffering == 4;
    internal int AxeTraining => (byte)Value(ChengYaojinStage);
    internal bool YuchiKillRecoveryUnlocked => Value(3183) >= 4;
    internal bool ShanMountUpgradeUnlocked => (byte)Value(3190) >= 3;

    // Combat and the skill caption read a byte. The town attack calculation reads a dword.
    internal bool GuanshiActive => (byte)Value(GuanshiStage) >= 3;
    internal bool GuanshiTownAttackActive => (uint)Value(GuanshiStage) >= 3;
    internal int GuanshiAttackPercent => Value(3257);
    internal int GuanshiPreviousAttackBonus => Value(3451);

    internal (int Slot,int Item,int Coefficient,int PreviousBonus)? TownEquipmentBonus(int person,int stat)
    {
        var (slot,item,stage,coefficient,previousBonus) = (person,stat) switch
        {
            (0,>= 0 and <= 4) => (0,0x17,GuanYiStage,3204,3416+stat),
            (1,1) => (0,0x19,ChengYaojinStage,3205,3422),
            (8,0) => (0,0x18,3181,3201,3401),
            (13,4) => (1,0x2e,3182,3202,0),
            (19,3) => (0,0x1a,3189,3209,0),
            (21,2) => (0,0x23,3186,3206,0),
            _ => (-1,0,0,0,0)
        };
        if (slot < 0 || (byte)Value(stage) == 0) return null;
        return (slot,item,Value(coefficient),previousBonus == 0 ? 0 : Value(previousBonus));
    }

    // 0x44D158 selects the bonuses by deployment slot, including a separate friendly slot group.
    internal int BattleStatPercent(int slot,byte stage) => stage switch
    {
        > 3 => slot < 15 && (byte)Value(3000) != 0 ? (byte)Value(3001) : 120,
        < 3 => slot >= 35 && (byte)Value(3002) != 0 ? (byte)Value(3003) : 80,
        _ => 100
    };

    private int Value(int variable) => variables.GetValueOrDefault(variable);
}
