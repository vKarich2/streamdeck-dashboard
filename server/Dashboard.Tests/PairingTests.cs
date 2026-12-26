using Dashboard.Core;

namespace Dashboard.Tests;

public class PairingTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static string Wrong(string code) => code == "000000" ? "000001" : "000000";

    [Fact]
    public void Code_works_once_and_token_survives_restart_without_being_stored()
    {
        using var folder = new TempFolder();
        var pairing = new Pairing(folder.Path);
        Assert.Null(pairing.Redeem(null));

        var code = pairing.NewCode();
        var token = pairing.Redeem(code)!;
        Assert.Null(pairing.Redeem(code));
        Assert.True(new Pairing(folder.Path).IsPaired(token));
        Assert.False(pairing.IsPaired("other"));
        Assert.DoesNotContain(token, File.ReadAllText(Path.Combine(folder.Path, "devices.json")));

        pairing.RevokeAll();
        Assert.False(new Pairing(folder.Path).IsPaired(token));
    }

    [Fact]
    public void Code_expires()
    {
        using var folder = new TempFolder();
        var clock = new Clock();
        var pairing = new Pairing(folder.Path, clock);
        var code = pairing.NewCode();
        clock.Now += Pairing.CodeLifetime;
        Assert.Null(pairing.Redeem(code));
    }

    [Fact]
    public void Code_dies_after_five_wrong_attempts()
    {
        using var folder = new TempFolder();
        var pairing = new Pairing(folder.Path);
        var code = pairing.NewCode();
        for (var i = 0; i < 4; i++) Assert.Null(pairing.Redeem(Wrong(code)));
        Assert.NotNull(pairing.Redeem(code));

        code = pairing.NewCode();
        for (var i = 0; i < 5; i++) Assert.Null(pairing.Redeem(Wrong(code)));
        Assert.Null(pairing.Redeem(code));
    }

    [Fact]
    public void State_tells_when_a_code_can_be_renewed_and_when_a_person_must_do_it()
    {
        using var folder = new TempFolder();
        var clock = new Clock();
        var pairing = new Pairing(folder.Path, clock);
        Assert.Equal(CodeState.None, pairing.State);

        var code = pairing.NewCode();
        Assert.Equal(CodeState.Active, pairing.State);
        pairing.Redeem(code);
        Assert.Equal(CodeState.None, pairing.State);

        code = pairing.NewCode();
        for (var i = 0; i < 5; i++) pairing.Redeem(Wrong(code));
        Assert.Equal(CodeState.Blocked, pairing.State);
        clock.Now += Pairing.CodeLifetime;
        Assert.Equal(CodeState.Blocked, pairing.State);

        pairing.NewCode();
        Assert.Equal(CodeState.Active, pairing.State);
        clock.Now += Pairing.CodeLifetime;
        Assert.Equal(CodeState.None, pairing.State);
    }

    [Fact]
    public void Damaged_device_file_is_reported()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "devices.json"), "{");
        Assert.Throws<SettingsException>(() => new Pairing(folder.Path));
    }
}
