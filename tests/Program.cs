var options = args.Where(arg => arg.StartsWith("--", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
string[] paths = args.Where(arg => !arg.StartsWith("--", StringComparison.Ordinal)).ToArray();
string[] suites = ["--battle", "--combat", "--scenarios", "--campaign", "--saves", "--assets", "--all"];
string usage = $"Usage: Wagang.Tests [game-directory] [{string.Join(" | ", suites)}]... [--help]";
if (paths.Length > 1 || options.Any(option => option != "--help" && !suites.Contains(option)))
{
    Console.Error.WriteLine(usage);
    return 2;
}
if (options.Contains("--help"))
{
    Console.WriteLine(usage);
    Console.WriteLine("With no suite, checks opening deployment. --all runs every suite.");
    return 0;
}

string directory = Path.GetFullPath(paths.FirstOrDefault() ?? "game");
bool all = options.Contains("--all");
bool Includes(string suite) => all || options.Contains(suite);
bool battle = Includes("--battle"), campaign = Includes("--campaign");

if (options.Count == 0 || battle)
{
    FirstBattleChecks.CheckDeployment(directory);
    Console.WriteLine("Passed opening deployment, duel experience and initial battle state.");
}
if (Includes("--scenarios"))
{
    ScenarioChecks.Run(directory);
    BattleTimingChecks.Run(directory);
}
if (battle)
{
    PickupChecks.Run(directory);
    HandoverChecks.Run(directory);
    CommandPathChecks.Run(directory);
    AiRetreatChecks.Run(directory);
    AiObjectiveChecks.Run(directory);
    AiStrategyChecks.Run(directory);
}
if (Includes("--combat")) CombatChecks.Run(directory);
if (Includes("--assets")) OriginalAssetChecks.Run(directory);
if (Includes("--saves"))
{
    SystemRecordChecks.Run(directory);
    SaveSlotChecks.Run();
    AutosaveChecks.Run(directory);
    OriginalSaveChecks.Run(directory);
}
if (battle || campaign)
{
    var (field, victory) = FirstBattleChecks.Run(directory,checkBattleBranches:battle);
    if (campaign)
    {
        TownShopChecks.Run(directory);
        WarehouseChecks.Run(directory);
        await CampaignChecks.Run(directory,field,victory);
    }
}
if (options.Count > 0)
    Console.WriteLine(all ? "Passed all checks." : $"Passed {string.Join(", ", options.Select(option => option[2..]))} checks.");
return 0;
