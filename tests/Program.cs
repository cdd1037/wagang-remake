string directory = Path.GetFullPath(args.FirstOrDefault(arg => arg != "--scripts") ?? "game");

if (args.Contains("--scripts")) ScenarioChecks.Run(directory);
var (field, victory) = OpeningChecks.Run(directory);
await CampaignChecks.Run(directory, field, victory);
