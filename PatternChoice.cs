using System.ComponentModel;
using Life.Core;

namespace Life;

/// <summary>
/// An entry of the pattern list; <see cref="None"/> (no pattern) means clicks toggle single cells.
/// Built-in figures are shown, and stamped, under their name in the current language.
/// </summary>
public sealed class PatternChoice : INotifyPropertyChanged
{
    private PatternChoice(Pattern? pattern, bool isPreset)
    {
        Pattern = pattern;
        IsPreset = isPreset;
    }

    public static PatternChoice None { get; } = new(null, false);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The figure under its own name: for a built-in one, the English name Life.Core knows it by.</summary>
    public Pattern? Pattern { get; }

    public bool IsPreset { get; }

    public string Title => Pattern == null ? Loc.Instance["SingleCells"]
        : IsPreset ? Loc.Instance.PresetName(Pattern)
        : Pattern.Name;

    /// <summary>The figure to stamp, named as the user sees it.</summary>
    public Pattern? Stamp => Pattern == null || !IsPreset ? Pattern : Pattern.WithName(Title);

    public static PatternChoice Preset(Pattern pattern) => new(pattern, true);

    /// <summary>A figure read from a file or written in digits: its name is shown as it is.</summary>
    public static PatternChoice Custom(Pattern pattern) => new(pattern, false);

    /// <summary>Shows the title in the current language.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));

    public override string ToString() => Title;
}
