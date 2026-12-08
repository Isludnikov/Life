using System;
using System.Collections.Generic;
using System.Linq;

namespace Life.Core;

/// <summary>Well-known figures to stamp onto the field, written as RLE (see <see cref="Rle"/>).</summary>
public static class Presets
{
    public static IReadOnlyList<Pattern> All { get; } =
    [
        // Still lifes.
        Make("block", 2, 2, "2o$2o!"),
        Make("beehive", 4, 3, "b2o$o2bo$b2o!"),
        Make("loaf", 4, 4, "b2o$o2bo$bobo$2bo!"),
        Make("boat", 3, 3, "2o$obo$bo!"),

        // Oscillators.
        Make("blinker", 3, 1, "3o!"),
        Make("toad", 4, 2, "b3o$3o!"),
        Make("beacon", 4, 4, "2o$2o$2b2o$2b2o!"),
        Make("pulsar", 13, 13,
            "2b3o3b3o2$o4bobo4bo$o4bobo4bo$o4bobo4bo$2b3o3b3o2$2b3o3b3o$o4bobo4bo$o4bobo4bo$o4bobo4bo2$2b3o3b3o!"),
        Make("pentadecathlon", 10, 3, "2bo4bo$2ob4ob2o$2bo4bo!"),

        // Spaceships.
        Make("glider", 3, 3, "bo$2bo$3o!"),
        Make("lightweight spaceship", 5, 4, "bo2bo$o$o3bo$4o!"),
        Make("middleweight spaceship", 6, 5, "3bo$bo3bo$o$o4bo$5o!"),
        Make("heavyweight spaceship", 7, 5, "3b2o$bo4bo$o$o5bo$6o!"),

        // Methuselahs: small seeds that take long to settle.
        Make("R-pentomino", 3, 3, "b2o$2o$bo!"),
        Make("diehard", 8, 3, "6bo$2o$bo3b3o!"),
        Make("acorn", 7, 3, "bo$3bo$2o2b3o!"),

        // Guns.
        Make("Gosper glider gun", 36, 9,
            "24bo$22bobo$12b2o6b2o12b2o$11bo3bo4b2o12b2o$2o8bo5bo3b2o$2o8bo3bob2o4bobo$10bo5bo7bo$11bo3bo$12b2o!"),
    ];

    /// <exception cref="KeyNotFoundException">There is no preset with this name.</exception>
    public static Pattern Get(string name) =>
        All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new KeyNotFoundException($"no preset '{name}'");

    // Width and height as in an RLE header.
    private static Pattern Make(string name, int width, int height, string rle) =>
        new(name, Rle.Decode(rle, height, width));
}
