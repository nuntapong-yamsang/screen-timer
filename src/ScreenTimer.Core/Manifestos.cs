namespace ScreenTimer.Core;

/// <summary>
/// Built-in manifesto presets — short motivational statements shown when the screen locks or
/// when the user returns too early (features #1–#3). The user can pick one of these or add their
/// own; see <see cref="ManifestoSettings"/>.
/// </summary>
public static class Manifestos
{
    /// <summary>The default set of manifestos offered to the user.</summary>
    public static IReadOnlyList<string> Presets { get; } = new[]
    {
        "I will have better health.",
        "My eyes and mind deserve a real rest.",
        "Step away, breathe, and reset.",
        "Long-term focus beats short-term scrolling.",
        "A short break now keeps me sharp later.",
        "I control my screen; it does not control me.",
    };
}
