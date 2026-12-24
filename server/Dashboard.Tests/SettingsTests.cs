using Dashboard.Core;

namespace Dashboard.Tests;

public class SettingsTests
{
    [Fact]
    public void First_run_creates_valid_defaults_and_keeps_user_edits()
    {
        using var folder = new TempFolder();
        Assert.Contains("media.playPause", Settings.Load(folder.Path).Actions.Keys);

        File.WriteAllText(Settings.PathIn(folder.Path),
            """{"port":9000,"actions":{"site":{"title":"GitHub","target":"https://github.com","type":"open"}}}""");
        var edited = Settings.Load(folder.Path);
        Assert.Equal(9000, edited.Port);
        Assert.Equal("https://github.com", Assert.IsType<OpenAction>(edited.Actions["site"]).Target);
    }

    [Theory]
    [InlineData("""{"actions":""")]
    [InlineData("""{"port":0,"actions":{}}""")]
    [InlineData("""{"actions":{"a":null}}""")]
    [InlineData("""{"actions":{"a":{"type":"shell","title":"A"}}}""")]
    [InlineData("""{"actions":{"a":{"type":"open","title":"A"}}}""")]
    [InlineData("""{"actions":{"a":{"type":"lock","title":null}}}""")]
    [InlineData("""{"actions":{"a":{"type":"lock","title":"A","typo":1}}}""")]
    [InlineData("""{"actions":{"a":{"type":"keys","title":"A","keys":"Ctrl+Foo"}}}""")]
    [InlineData("""{"actions":{"a":{"type":"lock","title":"A"},"a":{"type":"lock","title":"B"}}}""")]
    public void Broken_settings_are_reported_and_left_untouched(string json)
    {
        using var folder = new TempFolder();
        var path = Settings.PathIn(folder.Path);
        File.WriteAllText(path, json);
        var error = Assert.Throws<SettingsException>(() => Settings.Load(folder.Path));
        Assert.Contains(path, error.Message);
        Assert.Equal(json, File.ReadAllText(path));
    }

    [Theory]
    [InlineData("Ctrl+Shift+s", new ushort[] { 0xA2, 0xA0, 0x53 })]
    [InlineData("win + F12", new ushort[] { 0x5B, 0x7B })]
    [InlineData("MediaPlayPause", new ushort[] { 0xB3 })]
    public void Key_chords_parse(string text, ushort[] expected) => Assert.Equal(expected, KeyChord.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("F25")]
    [InlineData("F0")]
    [InlineData("Ctrl+Ctrl")]
    [InlineData("ы")]
    public void Bad_key_chords_are_rejected(string text) =>
        Assert.Throws<FormatException>(() => KeyChord.Parse(text));
}
