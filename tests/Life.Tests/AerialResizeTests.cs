using System;
using Life.Core;

namespace Life.Tests;

public class AerialResizeTests
{
    [Fact]
    public void Resize_Larger_KeepsContentCentered()
    {
        var aerial = TestField.Of(3, 3, (0, 0), (1, 1), (2, 2));

        aerial.Resize(7, 5);

        Assert.Equal(7, aerial.XDimension);
        Assert.Equal(5, aerial.YDimension);
        Assert.Equal(TestField.Cells((2, 1), (3, 2), (4, 3)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Resize_Smaller_CutsAroundTheCenter()
    {
        var aerial = TestField.Of(7, 7, (0, 0), (3, 3), (2, 4), (6, 6));

        aerial.Resize(3, 3);

        Assert.Equal(TestField.Cells((1, 1), (0, 2)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Resize_ResetsIterationAndHistory()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(StepResult.Cycling, aerial.Step());

        aerial.Resize(5, 5);

        Assert.Equal(0, aerial.Iteration);
        Assert.Equal(StepResult.Normal, aerial.Step());
    }

    [Fact]
    public void Resize_KeepsEdges()
    {
        var aerial = TestField.Of(5, 5, toroidal: false);

        aerial.Resize(8, 8);

        Assert.False(aerial.IsToroidal);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, -1)]
    [InlineData(Config.MaxDimension + 1, 5)]
    public void Resize_OutOfRange_ThrowsAndKeepsField(int x, int y)
    {
        var aerial = TestField.Of(4, 4, (1, 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => aerial.Resize(x, y));

        Assert.Equal(4, aerial.XDimension);
        Assert.Equal(TestField.Cells((1, 1)), TestField.AliveCells(aerial));
    }
}
