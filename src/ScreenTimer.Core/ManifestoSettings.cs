namespace ScreenTimer.Core;

/// <summary>
/// The user's manifesto library and current selection (features #1–#3). Immutable: the mutating
/// helpers return a new instance, which suits binding to a settings UI and persisting after edits.
/// <see cref="Selected"/> is the text shown in the lock/warning popup (feature #2).
/// </summary>
public sealed record ManifestoSettings
{
    /// <summary>All manifestos available to choose from (presets plus any the user added).</summary>
    public IReadOnlyList<string> Options { get; init; } = Manifestos.Presets;

    /// <summary>The manifesto currently shown in the popup. Always one of <see cref="Options"/>.</summary>
    public string Selected { get; init; } = Manifestos.Presets[0];

    /// <summary>The default library: all presets, with the first one selected.</summary>
    public static ManifestoSettings Default { get; } = new();

    /// <summary>
    /// Returns a copy with <paramref name="manifesto"/> appended to the options. Whitespace-only
    /// text and exact duplicates are ignored (the same instance is returned).
    /// </summary>
    public ManifestoSettings Add(string manifesto)
    {
        if (string.IsNullOrWhiteSpace(manifesto))
            return this;

        string trimmed = manifesto.Trim();
        if (Options.Contains(trimmed))
            return this;

        return this with { Options = new List<string>(Options) { trimmed } };
    }

    /// <summary>Returns a copy with <paramref name="manifesto"/> selected.</summary>
    /// <exception cref="ArgumentException">The manifesto is not in <see cref="Options"/>.</exception>
    public ManifestoSettings Select(string manifesto)
    {
        string trimmed = (manifesto ?? string.Empty).Trim();
        if (!Options.Contains(trimmed))
            throw new ArgumentException($"Manifesto '{manifesto}' is not in the options.", nameof(manifesto));

        return this with { Selected = trimmed };
    }

    /// <summary>Adds a custom manifesto (if new) and selects it.</summary>
    public ManifestoSettings AddAndSelect(string manifesto) => Add(manifesto).Select(manifesto.Trim());
}
