using System.Collections.Generic;

namespace Wagang.Rules;

internal interface ICombatField
{
    ScriptWorld World { get; }
    BattleActor Actor(int battleId);
    (bool Member,int AverageLevel) GrowthContext(int battleId);
    IReadOnlyList<CombatTarget> CollectPhysicalTargets(int attacker,int defender,int area);
    int EatBunAfterStrike(int battleId);
    int CountFormationMembers(int battleId);
    int ChargeDistance(int battleId);
}
