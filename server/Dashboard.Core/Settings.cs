using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dashboard.Core;

/// <summary>One thing the panel may ask the PC to do. The panel only knows its id and title.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(KeysAction), "keys")]
[JsonDerivedType(typeof(OpenAction), "open")]
[JsonDerivedType(typeof(LockAction), "lock")]
public abstract record PanelAction
{
    public required string Title { get; init; }
}

public sealed record KeysAction : PanelAction
{
    public required string Keys { get; init; }
}

public sealed record OpenAction : PanelAction
{
    public required string Target { get; init; }
    public string Arguments { get; init; } = "";
}

public sealed record LockAction : PanelAction;

/// <summary>A user-facing problem with a file in the settings folder.</summary>
public sealed class SettingsException(string message, Exception inner) : Exception(message, inner);

public sealed record Settings
{
    public int Port { get; init; } = 8787;
    public required Dictionary<string, PanelAction> Actions { get; init; }

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dashboard");

    public static string PathIn(string folder) => Path.Combine(folder, "settings.json");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        AllowOutOfOrderMetadataProperties = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Reads settings.json, creating it with defaults on first run. Never overwrites an existing file.</summary>
    public static Settings Load(string folder)
    {
        var path = PathIn(folder);
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, Default);
        }
        try
        {
            return Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            throw new SettingsException($"Ошибка в файле настроек {path}:\n{e.Message}", e);
        }
    }

    public static Settings Parse(string json)
    {
        var settings = JsonSerializer.Deserialize<Settings>(json, Json)
            ?? throw new FormatException("файл пустой");
        if (settings.Port is < 1 or > 65535)
            throw new FormatException($"порт {settings.Port} вне диапазона 1–65535");
        foreach (var (id, action) in settings.Actions)
        {
            if (action is null) throw new FormatException($"действие «{id}» пустое");
            if (action is not KeysAction keys) continue;
            try { KeyChord.Parse(keys.Keys); }
            catch (FormatException e) { throw new FormatException($"действие «{id}»: {e.Message}", e); }
        }
        return settings;
    }

    private const string Default = """
        // Настройки Dashboard. После изменения перезапусти программу.
        // Типы действий:
        //   keys  нажать клавиши: "keys": "Ctrl+Shift+S"
        //   open  открыть программу, файл или сайт: "target": "https://github.com", "arguments": "" (необязательно)
        //   lock  заблокировать компьютер
        {
          "port": 8787,
          "actions": {
            "media.playPause":   { "type": "keys", "title": "Играть / пауза",     "keys": "MediaPlayPause" },
            "media.next":        { "type": "keys", "title": "Следующий трек",     "keys": "MediaNext" },
            "media.previous":    { "type": "keys", "title": "Предыдущий трек",    "keys": "MediaPrevious" },
            "volume.up":         { "type": "keys", "title": "Громче",             "keys": "VolumeUp" },
            "volume.down":       { "type": "keys", "title": "Тише",               "keys": "VolumeDown" },
            "volume.mute":       { "type": "keys", "title": "Выключить звук",     "keys": "VolumeMute" },
            "screen.screenshot": { "type": "keys", "title": "Снимок экрана",      "keys": "Win+PrintScreen" },
            "pc.lock":           { "type": "lock", "title": "Заблокировать" }
          }
        }
        """;
}
