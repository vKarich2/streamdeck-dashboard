namespace Dashboard.App;

/// <summary>
/// A small file that shows how far something got on a PC we cannot see. It starts anew with the program,
/// and only changes are written. Never pass track names here.
/// </summary>
internal sealed class StepLog
{
    private const int MaxBytes = 100_000;

    private readonly string _path;
    private string _last = "";

    public StepLog(string path)
    {
        _path = path;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Write(string line)
    {
        if (line == _last) return;
        _last = line;
        try
        {
            if (new FileInfo(_path) is { Exists: true, Length: > MaxBytes }) return;
            File.AppendAllText(_path, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
