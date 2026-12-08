using System.Collections.Generic;
using Life.Core;

namespace Life.Tests;

internal static class TestField
{
    public static Aerial Of(int width, int height, params (int x, int y)[] alive) =>
        Of(width, height, toroidal: true, alive);

    public static Aerial Of(int width, int height, bool toroidal, params (int x, int y)[] alive)
    {
        var aerial = new Aerial(width, height, toroidal: toroidal);
        foreach (var (x, y) in alive)
        {
            aerial.Set(x, y, true);
        }
        return aerial;
    }

    public static HashSet<(int x, int y)> AliveCells(Aerial aerial)
    {
        var cells = new HashSet<(int x, int y)>();
        for (var x = 0; x < aerial.XDimension; x++)
        {
            for (var y = 0; y < aerial.YDimension; y++)
            {
                if (aerial.Get(x, y)) cells.Add((x, y));
            }
        }
        return cells;
    }

    public static HashSet<(int x, int y)> Cells(params (int x, int y)[] cells) => [.. cells];
}
