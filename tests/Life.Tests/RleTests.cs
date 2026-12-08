using System;
using System.Linq;
using Life.Core;

namespace Life.Tests;

public class RleTests
{
    [Fact]
    public void Encode_Glider()
    {
        Assert.Equal("bo$2bo$3o!", Rle.Encode(Grid(".o.", "..o", "ooo")));
    }

    [Fact]
    public void Encode_EmptyField_IsJustTheEnd()
    {
        Assert.Equal("!", Rle.Encode(CellGrid.Create(3, 4)));
    }

    [Fact]
    public void Encode_SkipsEmptyRowsAndTrailingDeadCells()
    {
        Assert.Equal("o3$3bo!", Rle.Encode(Grid("o...", "....", "....", "...o", "....")));
    }

    [Fact]
    public void Encode_WrapsLongLinesWithoutSplittingRuns()
    {
        var cells = CellGrid.Create(1, 200);
        for (var y = 0; y < 200; y += 2) cells[0][y] = true;

        var rle = Rle.Encode(cells);

        Assert.All(rle.Split('\n'), line => Assert.InRange(line.Length, 1, 70));
        Assert.True(CellGrid.Equal(cells, Rle.Decode(rle, 1, 200)));
    }

    [Fact]
    public void Decode_RunCountsAboveNine()
    {
        var cells = Rle.Decode("12o$3b10o!", 2, 13);

        Assert.Equal(12, cells[0].Count(c => c));
        Assert.Equal(Enumerable.Range(3, 10), Enumerable.Range(0, 13).Where(y => cells[1][y]));
    }

    [Fact]
    public void Decode_IgnoresWhitespaceAndLineBreaks()
    {
        var cells = Rle.Decode(" bo$\r\n2bo$\n3o! trailing text", 3, 3);

        Assert.True(CellGrid.Equal(Grid(".o.", "..o", "ooo"), cells));
    }

    [Fact]
    public void Decode_RandomFields_RoundTrip()
    {
        var random = new Random(7);
        for (var i = 0; i < 50; i++)
        {
            var rows = random.Next(1, 20);
            var columns = random.Next(1, 90);
            var cells = CellGrid.Create(rows, columns);
            foreach (var row in cells)
            {
                for (var y = 0; y < columns; y++) row[y] = random.NextDouble() < 0.4;
            }

            Assert.True(CellGrid.Equal(cells, Rle.Decode(Rle.Encode(cells), rows, columns)));
        }
    }

    [Theory]
    [InlineData("3o", "'!'")]
    [InlineData("4o!", "longer")]
    [InlineData("3b2o!", "longer")]
    [InlineData("o$o$o$o!", "rows")]
    [InlineData("oxo!", "'x'")]
    [InlineData("0o!", "0")]
    [InlineData("1 2o!", "whitespace")]
    public void Decode_Malformed_Throws(string body, string reason)
    {
        var exception = Assert.Throws<FormatException>(() => Rle.Decode(body, 3, 3));

        Assert.Contains(reason, exception.Message);
    }

    [Fact]
    public void ParseFile_ReadsNameSizeAndCells()
    {
        const string text = """
            #N Glider
            #O Richard K. Guy
            #C The smallest spaceship.
            x = 3, y = 3, rule = B3/S23
            bo$2bo$3o!
            """;

        var pattern = Rle.ParseFile(text, "fallback");

        Assert.Equal("Glider", pattern.Name);
        Assert.Equal(3, pattern.Rows);
        Assert.Equal(3, pattern.Columns);
        Assert.Equal(TestField.Cells((0, 1), (1, 2), (2, 0), (2, 1), (2, 2)), pattern.AliveCells().ToHashSet());
    }

    [Theory]
    [InlineData("x = 4, y = 2\nb3o$3o!")]
    [InlineData("x=4,y=2,rule=b3/s23\nb3o$3o!")]
    [InlineData("x = 4, y = 2, rule = 23/3\nb3o$3o!")]
    [InlineData("x = 4, y = 2, rule = B3/S23:T40,30\nb3o$3o!")]
    public void ParseFile_AcceptsHeaderVariants(string text)
    {
        var pattern = Rle.ParseFile(text, "toad");

        Assert.Equal("toad", pattern.Name);
        Assert.Equal(2, pattern.Rows);
        Assert.Equal(4, pattern.Columns);
        Assert.Equal(6, pattern.AliveCells().Count());
    }

    [Theory]
    [InlineData("x = 3, y = 3, rule = B36/S23\nbo$2bo$3o!", "B36/S23")]
    [InlineData("#N only comments\n", "header")]
    [InlineData("bo$2bo$3o!", "header")]
    [InlineData("x = 0, y = 3\n!", "size")]
    [InlineData("x = 2, y = 2\n3o!", "longer")]
    public void ParseFile_Bad_Throws(string text, string reason)
    {
        var exception = Assert.Throws<FormatException>(() => Rle.ParseFile(text, "x"));

        Assert.Contains(reason, exception.Message);
    }

    [Fact]
    public void Pattern_RotateAndFlip()
    {
        var glider = new Pattern("glider", Grid(".o.", "..o", "ooo"));

        var rotated = glider.Rotate();
        var flipped = glider.FlipHorizontal();

        Assert.Equal("o$obo$2o!", Rle.Encode(ToGrid(rotated)));
        Assert.Equal("bo$o$3o!", Rle.Encode(ToGrid(flipped)));
        Assert.Equal(Rle.Encode(ToGrid(glider)), Rle.Encode(ToGrid(glider.Rotate().Rotate().Rotate().Rotate())));
    }

    private static bool[][] Grid(params string[] rows) => rows.Select(r => r.Select(c => c == 'o').ToArray()).ToArray();

    private static bool[][] ToGrid(Pattern pattern)
    {
        var cells = CellGrid.Create(pattern.Rows, pattern.Columns);
        foreach (var (x, y) in pattern.AliveCells()) cells[x][y] = true;
        return cells;
    }
}
