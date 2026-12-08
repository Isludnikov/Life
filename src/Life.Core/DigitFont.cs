using System;

namespace Life.Core;

/// <summary>
/// Draws numbers as a seed for the game: the digits 0-9 in a 5x7 pixel font,
/// one empty column between them. Cells follow the field's convention, <c>cells[x][y]</c>.
/// </summary>
public static class DigitFont
{
    public const int Width = 5;
    public const int Height = 7;
    public const int Gap = 1;

    // Each glyph: Height rows of Width characters, '#' alive and '.' dead.
    private static readonly string[][] Glyphs =
    [
        [".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###."], // 0
        ["..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###."], // 1
        [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"], // 2
        ["#####", "...#.", "..#..", "...#.", "....#", "#...#", ".###."], // 3
        ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."], // 4
        ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."], // 5
        ["..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###."], // 6
        ["#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..."], // 7
        [".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###."], // 8
        [".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.."], // 9
    ];

    /// <summary>The digits side by side: <see cref="Height"/> rows, n * Width + (n - 1) * Gap columns.</summary>
    /// <exception cref="ArgumentException">The text is empty or holds something other than digits 0-9.</exception>
    public static bool[][] Render(string digits)
    {
        ArgumentNullException.ThrowIfNull(digits);
        if (digits.Length == 0) throw new ArgumentException("no digits", nameof(digits));
        foreach (var c in digits)
        {
            if (c is < '0' or > '9') throw new ArgumentException($"'{c}' is not a digit", nameof(digits));
        }

        var cells = CellGrid.Create(Height, digits.Length * Width + (digits.Length - 1) * Gap);
        for (var i = 0; i < digits.Length; i++)
        {
            var glyph = Glyphs[digits[i] - '0'];
            var left = i * (Width + Gap);
            for (var x = 0; x < Height; x++)
            {
                for (var y = 0; y < Width; y++)
                {
                    cells[x][left + y] = glyph[x][y] == '#';
                }
            }
        }
        return cells;
    }

    /// <summary>The digits as a figure to stamp, named after them.</summary>
    public static Pattern ToPattern(string digits) => new(digits, Render(digits));
}
