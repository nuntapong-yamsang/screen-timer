using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class SettingsTests
{
    // ---- Best-practice defaults (feature #4) ----

    [Fact]
    public void Recommended_TimerSettings_AreHealthyAndValid()
    {
        var s = TimerSettings.Recommended;

        s.Validate(); // does not throw
        Assert.Equal(TimeSpan.FromMinutes(60), s.ScreenLimit);
        Assert.Equal(TimeSpan.FromMinutes(10), s.RestLimit);
        Assert.True(s.ScreenLimit > s.RestLimit);
    }

    [Fact]
    public void AppSettings_Default_ComposesValidSubSettings()
    {
        var s = AppSettings.Default;

        s.Validate(); // does not throw
        Assert.Equal(TimerSettings.Recommended, s.Timer);
        Assert.Equal(ManifestoSettings.Default, s.Manifesto);
        Assert.True(s.AutoStartOnLogin);
        Assert.Equal(s.Manifesto.Selected, s.PopupMessage);
    }

    // ---- Manifesto library (features #1–#3) ----

    [Fact]
    public void Presets_AreNonEmpty()
    {
        Assert.NotEmpty(Manifestos.Presets);
        Assert.All(Manifestos.Presets, m => Assert.False(string.IsNullOrWhiteSpace(m)));
    }

    [Fact]
    public void ManifestoSettings_Default_SelectsFirstPreset()
    {
        var m = ManifestoSettings.Default;
        Assert.Equal(Manifestos.Presets[0], m.Selected);
        Assert.Equal(Manifestos.Presets, m.Options);
    }

    [Fact]
    public void Add_AppendsCustomManifesto()
    {
        var m = ManifestoSettings.Default.Add("I would have a better health.");

        Assert.Contains("I would have a better health.", m.Options);
        Assert.Equal(Manifestos.Presets.Count + 1, m.Options.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Add_IgnoresBlankManifesto(string blank)
    {
        var m = ManifestoSettings.Default;
        var after = m.Add(blank);

        Assert.Equal(m.Options.Count, after.Options.Count);
    }

    [Fact]
    public void Add_IgnoresDuplicate()
    {
        var m = ManifestoSettings.Default;
        var after = m.Add(Manifestos.Presets[0]);

        Assert.Equal(m.Options.Count, after.Options.Count);
    }

    [Fact]
    public void Add_TrimsWhitespace()
    {
        var m = ManifestoSettings.Default.Add("  Rest your eyes.  ");
        Assert.Contains("Rest your eyes.", m.Options);
    }

    [Fact]
    public void Select_ChangesSelection_WhenOptionExists()
    {
        var target = Manifestos.Presets[2];
        var m = ManifestoSettings.Default.Select(target);
        Assert.Equal(target, m.Selected);
    }

    [Fact]
    public void Select_Throws_WhenOptionMissing()
    {
        Assert.Throws<ArgumentException>(() => ManifestoSettings.Default.Select("not in the list"));
    }

    [Fact]
    public void AddAndSelect_AddsCustomThenSelectsIt()
    {
        const string custom = "Touch grass, not glass.";
        var m = ManifestoSettings.Default.AddAndSelect(custom);

        Assert.Contains(custom, m.Options);
        Assert.Equal(custom, m.Selected);
    }

    [Fact]
    public void EditingSettings_DoesNotMutateOriginal()
    {
        var original = ManifestoSettings.Default;
        original.AddAndSelect("Something new.");

        // Records are immutable; the original is unchanged.
        Assert.Equal(Manifestos.Presets[0], original.Selected);
        Assert.Equal(Manifestos.Presets.Count, original.Options.Count);
    }
}
