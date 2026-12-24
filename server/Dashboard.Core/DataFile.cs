using System.Text.Json;

namespace Dashboard.Core;

/// <summary>Small JSON files the program itself writes to the settings folder.</summary>
internal static class DataFile
{
    /// <summary>Returns null if the file does not exist. The hint tells the user how to recover from a damaged one.</summary>
    public static T? Read<T>(string path, string hint) where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonSerializerOptions.Web) : null;
        }
        catch (JsonException e)
        {
            throw new SettingsException($"Файл повреждён: {path}\n{hint}", e);
        }
    }

    /// <summary>Replaces the file in one step, so a crash cannot leave half of it.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, JsonSerializerOptions.Web));
        File.Move(temp, path, overwrite: true);
    }
}
