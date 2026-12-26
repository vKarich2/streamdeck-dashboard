using System.Text;
using Dashboard.Core;

namespace Dashboard.Tests;

public sealed class MediaTests
{
    private static byte[] Update(byte entity, byte attribute, string value, byte flags = 0) =>
        [entity, attribute, flags, .. Encoding.UTF8.GetBytes(value)];

    private static AppleMedia Playing(string info)
    {
        var media = new AppleMedia();
        media.Apply(Update(2, 0, "Исполнитель"), 0);
        media.Apply(Update(2, 2, "Трек"), 0);
        media.Apply(Update(2, 3, "228.5"), 0);
        media.Apply(Update(0, 1, info), 1000);
        return media;
    }

    [Fact]
    public void Phone_updates_become_a_track()
    {
        Assert.Equal(new MediaState("Трек", "Исполнитель", true, 12.5, 228.5, 1000, "phone"), Playing("1,1.0,12.5").Read(9000));
        Assert.Equal(new MediaState("Трек", "Исполнитель", false, 12.5, 228.5, 1000, "phone"), Playing("0,0.0,12.5").Read(9000));
    }

    [Fact]
    public void Faster_playback_is_counted_on_the_pc() =>
        Assert.Equal(new MediaState("Трек", "Исполнитель", true, 13, 228.5, 3000, "phone"), Playing("1,1.5,10").Read(3000));

    [Fact]
    public void Empty_or_broken_updates_are_harmless()
    {
        var media = new AppleMedia();
        media.Apply([], 0);
        media.Apply([2, 2], 0);
        media.Apply(Update(0, 1, ",,"), 0);
        media.Apply(Update(9, 9, "x"), 0);
        Assert.Null(media.Read(0));
        media.Apply(Update(2, 2, "Трек"), 0);
        media.Apply(Update(2, 3, "nan"), 0);
        Assert.Equal(new MediaState("Трек", "", false, null, null, null, "phone"), media.Read(0));
    }

    [Fact]
    public void Truncated_flag_is_seen()
    {
        Assert.True(AppleMedia.IsTruncated(Update(2, 2, "Нач", flags: 1)));
        Assert.False(AppleMedia.IsTruncated(Update(2, 2, "Трек")));
    }

    [Fact]
    public void What_plays_is_shown_and_a_pause_does_not_switch()
    {
        MediaState pc = new("pc", "", true, null, null, null), pcPaused = pc with { Playing = false };
        MediaState phone = pc with { Title = "phone", Source = "phone" }, phonePaused = phone with { Playing = false };
        Assert.Equal(pc, MediaState.Pick("phone", pc, phone));
        Assert.Equal(phone, MediaState.Pick("pc", pcPaused, phone));
        Assert.Equal(phonePaused, MediaState.Pick("phone", pcPaused, phonePaused));
        Assert.Equal(pcPaused, MediaState.Pick("pc", pcPaused, phonePaused));
        Assert.Equal(pcPaused, MediaState.Pick("phone", pcPaused, null));
        Assert.Equal(phonePaused, MediaState.Pick(null, null, phonePaused));
        Assert.Null(MediaState.Pick("phone", null, null));
    }
}
