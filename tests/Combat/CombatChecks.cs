using static BattleFixture;

internal static class CombatChecks
{
    internal static void Run(string directory)
    {
        MovementGearChecks.Run(directory);
        PhysicalAttackChecks.CheckPhysicalPlayback(StartBattle(directory));
        PhysicalAttackChecks.CheckSiegeStopsOnDefeat(directory);
        PhysicalAttackChecks.CheckCounterEquipment(StartBattle(directory));
        PhysicalAttackChecks.CheckStrikeAilments(StartBattle(directory));
        PhysicalAttackChecks.CheckAttackAreas(StartBattle(directory));
        PhysicalDamageChecks.CheckGrudge(StartBattle(directory),directory);
        PhysicalDamageChecks.CheckFormationStats(StartBattle(directory));
        AttackCommandChecks.Run(directory);
        SpecialMoveChecks.Run(directory);
        AttackTechniqueChecks.Run(directory);
        OfficerTalentChecks.Run(directory);
        RecoveryChecks.Run(directory);
        ReactivationChecks.Run(directory);
        AssassinationChecks.Run(directory);

        var magic = StartBattle(directory);
        StrategyCommandChecks.Run(magic);
        PhysicalDamageChecks.CheckDamageModifiers(magic,directory);
        ElementStrategyChecks.Run(directory);
        RepeatedStrategyChecks.Run(directory);
        EightFormationsChecks.Run(directory);
        AilmentStrategyChecks.Run(directory);
        MagicStrategyChecks.Run(directory);
        StatStrategyChecks.Run(directory);
        WeatherStrategyChecks.Run(directory);
    }
}
