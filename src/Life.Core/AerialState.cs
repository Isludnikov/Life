using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Life.Core;

/// <summary>
/// Snapshot of an <see cref="Aerial"/>: what a .life file holds.
/// The file layout itself belongs to <see cref="AerialStateSerializer"/>.
/// </summary>
public sealed class AerialState
{
    public int XDimension { get; set; }
    public int YDimension { get; set; }
    public bool Toroidal { get; set; } = Config.DefaultToroidal;
    public int Generation { get; set; }

    /// <summary><c>Cells[x][y]</c>, X along rows, Y along columns.</summary>
    public bool[][]? Cells { get; set; }

    /// <summary>Checks that the state can be loaded, and says why when it cannot.</summary>
    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        error = Validate();
        return error == null;
    }

    private string? Validate()
    {
        if (XDimension <= 0 || YDimension <= 0) return Text.Format(Messages.InvalidSize, XDimension, YDimension);
        if (XDimension > Config.MaxDimension || YDimension > Config.MaxDimension)
        {
            return Text.Format(Messages.SizeTooLarge, XDimension, YDimension, Config.MaxDimension, Config.MaxDimension);
        }
        if (Generation < 0) return Text.Format(Messages.InvalidGeneration, Generation);
        if (Cells == null || Cells.Length != XDimension) return Messages.FieldDoesNotMatchSize;
        // The state may come from JSON, where a row may be null despite the annotations.
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        return Cells.Any(column => column == null || column.Length != YDimension)
            ? Messages.FieldDoesNotMatchSize
            : null;
    }
}
