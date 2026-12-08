using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Life.Core;

/// <summary>Saved form of an <see cref="Aerial"/>; this is what a .life file holds.</summary>
public sealed class AerialState
{
    public string? Version { get; set; }
    public int XDimension { get; set; }
    public int YDimension { get; set; }
    public bool[][]? Aerial { get; set; }

    /// <summary>Checks that the state can be loaded, and says why when it cannot.</summary>
    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        error = Validate();
        return error == null;
    }

    private string? Validate()
    {
        if (Version != Config.Version) return $"unsupported version '{Version}'";
        if (XDimension <= 0 || YDimension <= 0) return $"invalid size {XDimension}x{YDimension}";
        if (Aerial == null || Aerial.Length != XDimension) return "field does not match its size";
        // The state comes from JSON, where a row may be null despite the annotations.
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        return Aerial.Any(column => column == null || column.Length != YDimension)
            ? "field does not match its size"
            : null;
    }
}
