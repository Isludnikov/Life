using System;
using Life.Core;

namespace Life.Tests;

public class AerialTests
{
    [Fact]
    public void Constructor_SetsDimensionsAndCreatesEmptyField()
    {
        var aerial = new Aerial(4, 7);

        Assert.Equal(4, aerial.XDimension);
        Assert.Equal(7, aerial.YDimension);
        Assert.Equal(0, aerial.Iteration);
        Assert.Empty(TestField.AliveCells(aerial));
    }

    [Fact]
    public void Set_ThenGet_ReturnsValue()
    {
        var aerial = new Aerial(3, 3);

        aerial.Set(1, 2, true);

        Assert.True(aerial.Get(1, 2));
        Assert.Equal(TestField.Cells((1, 2)), TestField.AliveCells(aerial));

        aerial.Set(1, 2, false);

        Assert.False(aerial.Get(1, 2));
    }

    [Fact]
    public void Set_OnDeadField_ResetsIteration()
    {
        var aerial = TestField.Of(5, 5, (2, 2));
        aerial.Step();
        Assert.Equal(StepResult.Dead, aerial.Step());
        Assert.Equal(1, aerial.Iteration);

        aerial.Set(1, 1, true);

        Assert.Equal(0, aerial.Iteration);
    }

    [Fact]
    public void Set_OnLiveField_KeepsIteration()
    {
        var aerial = TestField.Of(6, 6, (1, 1), (1, 2), (2, 1), (2, 2));
        aerial.Step();

        aerial.Set(4, 4, true);

        Assert.Equal(1, aerial.Iteration);
    }

    [Fact]
    public void Clear_KillsAllCellsAndResetsIteration()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(1, aerial.Iteration);

        aerial.Clear();

        Assert.Empty(TestField.AliveCells(aerial));
        Assert.Equal(0, aerial.Iteration);
        Assert.Equal(5, aerial.XDimension);
        Assert.Equal(5, aerial.YDimension);
    }

    [Fact]
    public void Sow_ZeroFactor_LeavesFieldEmpty()
    {
        var aerial = new Aerial(10, 10);

        aerial.Sow(0);

        Assert.Empty(TestField.AliveCells(aerial));
    }

    [Fact]
    public void Sow_FactorOne_FillsWholeField()
    {
        var aerial = new Aerial(6, 4);

        aerial.Sow(1.0);

        Assert.Equal(24, TestField.AliveCells(aerial).Count);
    }

    [Fact]
    public void Sow_DefaultFactor_FillsSomeButNotAllCells()
    {
        var aerial = new Aerial(50, 50);

        aerial.Sow();

        var alive = TestField.AliveCells(aerial).Count;
        Assert.InRange(alive, 1, 2500 - 1);
    }

    [Fact]
    public void Sow_KeepsAlreadyAliveCells()
    {
        var aerial = TestField.Of(5, 5, (0, 0), (4, 4));

        aerial.Sow(0);

        Assert.Equal(TestField.Cells((0, 0), (4, 4)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Sow_ResetsIteration()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        aerial.Step();
        Assert.Equal(2, aerial.Iteration);

        aerial.Sow(0);

        Assert.Equal(0, aerial.Iteration);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(-1, 5)]
    public void Constructor_NonPositiveSize_Throws(int x, int y)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Aerial(x, y));
    }

    [Fact]
    public void Sow_SameSeed_GivesSameField()
    {
        var first = new Aerial(20, 20, new Random(42));
        var second = new Aerial(20, 20, new Random(42));

        first.Sow(0.3);
        second.Sow(0.3);

        Assert.Equal(TestField.AliveCells(first), TestField.AliveCells(second));
    }
}
