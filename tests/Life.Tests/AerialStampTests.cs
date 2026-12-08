using Life.Core;

namespace Life.Tests;

public class AerialStampTests
{
    // .o.
    // ..o
    // ooo
    private static readonly Pattern Glider = Presets.Get("glider");

    [Fact]
    public void Stamp_PutsPatternCenterOnTheCell()
    {
        var aerial = new Aerial(7, 7);

        Assert.True(aerial.Stamp(Glider, 3, 3, out _));

        Assert.Equal(TestField.Cells((2, 3), (3, 4), (4, 2), (4, 3), (4, 4)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Stamp_KeepsCellsAround()
    {
        var aerial = TestField.Of(7, 7, (0, 0), (3, 3));

        Assert.True(aerial.Stamp(Glider, 3, 3, out _));

        Assert.Contains((0, 0), TestField.AliveCells(aerial));
        Assert.Contains((3, 3), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Stamp_OnTorus_WrapsAroundEdges()
    {
        var aerial = new Aerial(5, 5);

        Assert.True(aerial.Stamp(Glider, 0, 0, out _));

        Assert.Equal(TestField.Cells((4, 0), (0, 1), (1, 4), (1, 0), (1, 1)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Stamp_OnPlane_CutsOffWhatIsBeyondEdges()
    {
        var aerial = new Aerial(5, 5, toroidal: false);

        Assert.True(aerial.Stamp(Glider, 0, 0, out _));

        Assert.Equal(TestField.Cells((0, 1), (1, 0), (1, 1)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Stamp_PatternLargerThanField_IsRejected()
    {
        var aerial = TestField.Of(33, 33, (1, 1));

        Assert.False(aerial.Stamp(Presets.Get("Gosper glider gun"), 16, 16, out var error));

        Assert.Contains("36x9", error);
        Assert.Equal(TestField.Cells((1, 1)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Stamp_OnDeadField_ResetsIteration()
    {
        var aerial = TestField.Of(9, 9, (4, 4));
        aerial.Step();
        Assert.Equal(StepResult.Dead, aerial.Step());

        Assert.True(aerial.Stamp(Presets.Get("block"), 4, 4, out _));

        Assert.Equal(0, aerial.Iteration);
    }

    [Fact]
    public void Stamp_ClearsHistory()
    {
        var aerial = TestField.Of(9, 9, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(StepResult.Cycling, aerial.Step());

        Assert.True(aerial.Stamp(Presets.Get("block"), 6, 6, out _));

        Assert.Equal(StepResult.Normal, aerial.Step());
    }
}
