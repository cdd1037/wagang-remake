internal sealed class TestFiles : IDisposable
{
    internal string DirectoryPath { get; } = Directory.CreateTempSubdirectory().FullName;

    internal string PathFor(string name = "checkpoint.wgb") => Path.Combine(DirectoryPath, name);

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(DirectoryPath)) File.Delete(file);
        Directory.Delete(DirectoryPath);
    }
}
