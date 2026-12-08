using System;
using System.Linq;
using Life.Core;

namespace Life.Tests;

public class DigitFontTests
{
    private static int Alive(bool[][] cells) => cells.Sum(row => row.Count(cell => cell));

    [Fact]
    public void Render_OneDigit_IsFiveBySeven()
    {
        var cells = DigitFont.Render("0");

        Assert.Equal(7, cells.Length);
        Assert.All(cells, row => Assert.Equal(5, row.Length));
    }

    [Fact]
    public void Render_DigitsAreSeparatedByAnEmptyColumn()
    {
        var cells = DigitFont.Render("1991");

        Assert.Equal(7, cells.Length);
        Assert.Equal(4 * 5 + 3, cells[0].Length);
        foreach (var gap in new[] { 5, 11, 17 })
        {
            Assert.All(cells, row => Assert.False(row[gap]));
        }
    }

    [Fact]
    public void Render_One()
    {
        var expected = Grid("..o..", ".oo..", "..o..", "..o..", "..o..", "..o..", ".ooo.");

        Assert.True(CellGrid.Equal(expected, DigitFont.Render("1")));
    }

    [Theory]
    [InlineData("1991", 50)]
    [InlineData("2000", 71)]
    public void Render_Population(string digits, int alive)
    {
        Assert.Equal(alive, Alive(DigitFont.Render(digits)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("19a1")]
    [InlineData("-1")]
    public void Render_RejectsAnythingButDigits(string text)
    {
        Assert.Throws<ArgumentException>(() => DigitFont.Render(text));
    }

    [Fact]
    public void WriteFile_ReadsBack()
    {
        var cells = DigitFont.Render("2000");

        var text = Rle.WriteFile("2000", cells);

        var pattern = Rle.ParseFile(text, "fallback");
        Assert.Equal("2000", pattern.Name);
        Assert.Equal(cells.Length, pattern.Rows);
        Assert.Equal(cells[0].Length, pattern.Columns);
        Assert.All(pattern.AliveCells(), cell => Assert.True(cells[cell.x][cell.y]));
        Assert.Equal(Alive(cells), pattern.AliveCells().Count());
        Assert.Equal(Alive(cells), Rle.ReadSparse(text).Population);
    }

    private static bool[][] Grid(params string[] rows) =>
        [.. rows.Select(row => row.Select(c => c == 'o').ToArray())];
}
