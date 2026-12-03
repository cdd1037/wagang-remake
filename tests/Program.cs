string directory = Path.GetFullPath(args.FirstOrDefault(arg => arg != "--scripts") ?? "game");

if (!args.Contains("--scripts"))
{
    OpeningChecks.StartBattle(directory);
    Console.WriteLine("Passed opening deployment, duel experience and initial battle state.");
    return;
}

ScenarioChecks.Run(directory);
var (field, victory) = OpeningChecks.Run(directory);
await CampaignChecks.Run(directory, field, victory);
