namespace Dashboard.Tests;

internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("dashboard-test-").FullName;
    public void Dispose() => Directory.Delete(Path, recursive: true);
}
