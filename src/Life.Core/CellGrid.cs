using System;
using System.Linq;

namespace Life.Core;

/// <summary>Helpers for the jagged <c>bool[x][y]</c> arrays that hold a field.</summary>
public static class CellGrid
{
    public static bool[][] Create(int x, int y)
    {
        var grid = new bool[x][];
        for (var i = 0; i < x; i++)
        {
            grid[i] = new bool[y];
        }
        return grid;
    }

    public static bool[][] Clone(bool[][] source)
    {
        var grid = new bool[source.Length][];
        for (var i = 0; i < source.Length; i++)
        {
            grid[i] = (bool[])source[i].Clone();
        }
        return grid;
    }

    public static bool Equal(bool[][] a, bool[][] b)
    {
        if (a.Length != b.Length) return false;

        return !a.Where((t, x) => !t.AsSpan().SequenceEqual(b[x])).Any();
    }
}
