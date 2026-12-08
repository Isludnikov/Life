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
    public void ReadSparse_WithoutPosition_StartsAtTheOrigin()
    {
        var world = Rle.ReadSparse("#N glider\nx = 3, y = 3, rule = B3/S23\nbo$2bo$3o!");

        Assert.Equal(0, world.Generation);
        Assert.Equal([(0, 1), (1, 2), (2, 0), (2, 1), (2, 2)], world.Cells.Order());
    }

    [Fact]
    public void ReadSparse_ReadsPositionAndGeneration()
    {
        // Pos is x (to the right), y (down): the corner is in column -5 of row 7.
        var world = Rle.ReadSparse("#CXRLE Pos=-5,7 Gen=1234\nx = 2, y = 2, rule = B3/S23\no$bo!");

        Assert.Equal(1234, world.Generation);
        Assert.Equal([(7, -5), (8, -4)], world.Cells.Order());
    }

    [Fact]
    public void ReadSparse_AcceptsPatternsLargerThanAField()
    {
        var world = Rle.ReadSparse("x = 300, y = 500, rule = B3/S23\n300o499$o!");

        Assert.Equal(301, world.Population);
        Assert.Equal(new SparseBounds(0, 0, 499, 299), world.Bounds());
    }

    [Theory]
    [InlineData("3o!", "header")]
    [InlineData("x = 3, y = 1, rule = B36/S23\n3o!", "rule")]
    [InlineData("x = 3, y = 1\n3o", "'!'")]
    [InlineData("x = 3, y = 1\n3z!", "unexpected")]
    public void ReadSparse_Bad_Throws(string text, string reason)
    {
        var exception = Assert.Throws<FormatException>(() => Rle.ReadSparse(text));

        Assert.Contains(reason, exception.Message);
    }

    [Fact]
    public void WriteSparse_WritesCornerGenerationSizeAndBody()
    {
        var world = new SparseWorld([(7, -4), (8, -3), (9, -5), (9, -4), (9, -3)], generation: 12);

        Assert.Equal("#CXRLE Pos=-5,7 Gen=12\nx = 3, y = 3, rule = B3/S23\nbo$2bo$3o!\n", Rle.WriteSparse(world));
    }

    [Fact]
    public void WriteSparse_SkipsEmptyRowsAndGaps()
    {
        var world = new SparseWorld([(0, 0), (3, 3), (3, 5)]);

        Assert.Equal("#CXRLE Pos=0,0 Gen=0\nx = 6, y = 4, rule = B3/S23\no3$3bobo!\n", Rle.WriteSparse(world));
    }

    [Fact]
    public void WriteSparse_RoundTrips()
    {
        var cells = new[] { (-1000L, 2000L), (-1000L, 2001L), (0L, 0L), (5L, -300L), (5L, -299L), (5L, -297L) };
        var world = new SparseWorld(cells, generation: 5_000_000_000);

        var restored = Rle.ReadSparse(Rle.WriteSparse(world));

        Assert.Equal(world.Generation, restored.Generation);
        Assert.Equal(world.Cells.Order(), restored.Cells.Order());
    }

    [Fact]
    public void WriteSparse_EmptyWorld_RoundTrips()
    {
        var restored = Rle.ReadSparse(Rle.WriteSparse(new SparseWorld(generation: 9)));

        Assert.Equal(9, restored.Generation);
        Assert.Equal(0, restored.Population);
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
