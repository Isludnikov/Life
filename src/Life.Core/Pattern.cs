using System;
using System.Collections.Generic;

namespace Life.Core;

/// <summary>
/// A named figure to stamp onto a field, such as a glider.
/// Cells use the field's convention: <c>Cells[x][y]</c>, X along rows (down), Y along columns (right).
/// </summary>
public sealed class Pattern
{
    public Pattern(string name, bool[][] cells)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Length == 0) throw new ArgumentException("a pattern needs at least one row", nameof(cells));
        var columns = cells[0].Length;
        if (columns == 0) throw new ArgumentException("a pattern needs at least one column", nameof(cells));
        foreach (var row in cells)
        {
            if (row.Length != columns) throw new ArgumentException("pattern rows differ in length", nameof(cells));
        }

        Name = name;
        Cells = CellGrid.Clone(cells);
    }

    public string Name { get; }

    public int Rows => Cells.Length;

    public int Columns => Cells[0].Length;

    private bool[][] Cells { get; }

    public bool Get(int x, int y) => Cells[x][y];

    /// <summary>Live cells, relative to the pattern's top-left corner.</summary>
    public IEnumerable<(int x, int y)> AliveCells()
    {
        for (var x = 0; x < Rows; x++)
        {
            for (var y = 0; y < Columns; y++)
            {
                if (Cells[x][y]) yield return (x, y);
            }
        }
    }

    /// <summary>Where the pattern's top-left corner goes when its center is put on cell (x, y).</summary>
    public (int x, int y) Origin(int x, int y) => (x - Rows / 2, y - Columns / 2);

    /// <summary>The same figure turned a quarter clockwise.</summary>
    public Pattern Rotate()
    {
        var rotated = CellGrid.Create(Columns, Rows);
        for (var x = 0; x < Rows; x++)
        {
            for (var y = 0; y < Columns; y++)
            {
                rotated[y][Rows - 1 - x] = Cells[x][y];
            }
        }
        return new Pattern(Name, rotated);
    }

    /// <summary>The mirror image, left and right swapped.</summary>
    public Pattern FlipHorizontal()
    {
        var flipped = CellGrid.Create(Rows, Columns);
        for (var x = 0; x < Rows; x++)
        {
            for (var y = 0; y < Columns; y++)
            {
                flipped[x][Columns - 1 - y] = Cells[x][y];
            }
        }
        return new Pattern(Name, flipped);
    }

    /// <summary>The same figure under another name, such as its name in the user's language.</summary>
    public Pattern WithName(string name) => new(name, Cells);

    public override string ToString() => Name;
}
