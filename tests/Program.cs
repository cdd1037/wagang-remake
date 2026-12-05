string[] options = args.Where(arg => arg.StartsWith("--")).ToArray();
string[] paths = args.Where(arg => !arg.StartsWith("--")).ToArray();
string? suite = options.FirstOrDefault();
if (paths.Length > 1 || options.Length > 1 ||
    suite is not (null or "--battle" or "--combat" or "--scenarios" or "--campaign" or "--saves" or "--scripts"))
{
    Console.Error.WriteLine("Usage: Wagang.Tests [game-directory] [--battle | --combat | --scenarios | --campaign | --saves | --scripts]");
    return 2;
}

string directory = Path.GetFullPath(paths.FirstOrDefault() ?? "game");
if (suite is null or "--battle" or "--scripts")
{
    FirstBattleChecks.CheckDeployment(directory);
    Console.WriteLine("Passed opening deployment, duel experience and initial battle state.");
}
if (suite is "--scenarios" or "--scripts")
{
    ScenarioChecks.Run(directory);
    BattleTimingChecks.Run(directory);
}
if (suite is "--battle" or "--scripts")
{
    PickupChecks.Run(directory);
    HandoverChecks.Run(directory);
    CommandPathChecks.Run(directory);
    AiRetreatChecks.Run(directory);
    AiObjectiveChecks.Run(directory);
    AiStrategyChecks.Run(directory);
}
if (suite is "--combat" or "--scripts") CombatChecks.Run(directory);
if (suite is "--saves" or "--scripts")
{
    SystemRecordChecks.Run(directory);
    AutosaveChecks.Run(directory);
}
if (suite is "--battle" or "--campaign" or "--scripts")
{
    var (field, victory) = FirstBattleChecks.Run(directory);
    if (suite is "--campaign" or "--scripts")
    {
        TownShopChecks.Run(directory);
        WarehouseChecks.Run(directory);
        await CampaignChecks.Run(directory,field,victory);
    }
}
if (suite != null) Console.WriteLine($"Passed {suite[2..]} checks.");
return 0;
