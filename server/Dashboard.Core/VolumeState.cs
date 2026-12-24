namespace Dashboard.Core;

/// <summary>The "volume" topic: sound of the whole PC, as in the Windows taskbar.</summary>
public sealed record VolumeState(int Level, bool Muted)
{
    /// <summary>The target a panel names to change it.</summary>
    public const string Master = "master";
}
