using System.Linq;
using Life.Core;

namespace Life.Tests;

public class AerialStepTests
{
    private static readonly (int x, int y)[] NeighborsOfCenter =
    [
        (1, 1), (2, 1), (3, 1),
        (1, 2),         (3, 2),
        (1, 3), (2, 3), (3, 3),
    ];

    [Fact]
    public void Step_EmptyField_ReturnsDeadAndKeepsIteration()
    {
        var aerial = new Aerial(5, 5);

        Assert.Equal(StepResult.Dead, aerial.Step());
        Assert.Equal(0, aerial.Iteration);
    }

    [Fact]
    public void Step_SingleCell_DiesThenFieldIsDead()
    {
        var aerial = TestField.Of(5, 5, (2, 2));

        Assert.Equal(StepResult.Normal, aerial.Step());
        Assert.Empty(TestField.AliveCells(aerial));
        Assert.Equal(1, aerial.Iteration);

        Assert.Equal(StepResult.Dead, aerial.Step());
        Assert.Equal(1, aerial.Iteration);
    }

    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, false)]
    [InlineData(false, 2, false)]
    [InlineData(false, 3, true)]
    [InlineData(false, 4, false)]
    [InlineData(false, 5, false)]
    [InlineData(false, 6, false)]
    [InlineData(false, 7, false)]
    [InlineData(false, 8, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, false)]
    [InlineData(true, 2, true)]
    [InlineData(true, 3, true)]
    [InlineData(true, 4, false)]
    [InlineData(true, 5, false)]
    [InlineData(true, 6, false)]
    [InlineData(true, 7, false)]
    [InlineData(true, 8, false)]
    public void Step_AppliesConwayRules(bool aliveBefore, int neighbors, bool aliveAfter)
    {
        var aerial = TestField.Of(5, 5, [.. NeighborsOfCenter.Take(neighbors)]);
        aerial.Set(2, 2, aliveBefore);

        aerial.Step();

        Assert.Equal(aliveAfter, aerial.Get(2, 2));
    }

    [Fact]
    public void Step_Block_IsStillLifeAndCyclesImmediately()
    {
        var block = TestField.Cells((1, 1), (1, 2), (2, 1), (2, 2));
        var aerial = TestField.Of(5, 5, [.. block]);

        Assert.Equal(StepResult.Cycling, aerial.Step());
        Assert.Equal(block, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_Blinker_OscillatesAndCyclesOnSecondStep()
    {
        var horizontal = TestField.Cells((1, 2), (2, 2), (3, 2));
        var vertical = TestField.Cells((2, 1), (2, 2), (2, 3));
        var aerial = TestField.Of(5, 5, [.. horizontal]);

        Assert.Equal(StepResult.Normal, aerial.Step());
        Assert.Equal(vertical, TestField.AliveCells(aerial));

        Assert.Equal(StepResult.Cycling, aerial.Step());
        Assert.Equal(horizontal, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_IncrementsIterationEachLiveStep()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));

        for (var i = 1; i <= 5; i++)
        {
            aerial.Step();
            Assert.Equal(i, aerial.Iteration);
        }
    }

    [Fact]
    public void Step_BlockAcrossCorners_WrapsAroundTorus()
    {
        var block = TestField.Cells((0, 0), (0, 4), (4, 0), (4, 4));
        var aerial = TestField.Of(5, 5, [.. block]);

        Assert.Equal(StepResult.Cycling, aerial.Step());
        Assert.Equal(block, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_BlinkerAcrossEdge_WrapsAroundTorus()
    {
        var aerial = TestField.Of(5, 5, (4, 2), (0, 2), (1, 2));

        aerial.Step();

        Assert.Equal(TestField.Cells((0, 1), (0, 2), (0, 3)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_Glider_MovesDiagonallyEveryFourSteps()
    {
        var glider = new[] { (1, 0), (2, 1), (0, 2), (1, 2), (2, 2) };
        var aerial = TestField.Of(8, 8, glider);

        for (var i = 0; i < 4; i++) aerial.Step();

        var shifted = glider.Select(c => (c.Item1 + 1, c.Item2 + 1)).ToArray();
        Assert.Equal(TestField.Cells(shifted), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_Glider_CyclesOnlyAfterFullLapOfTorus()
    {
        // An 8x8 torus brings the glider back to its start after 8 shifts of 4 steps each.
        var glider = new[] { (1, 0), (2, 1), (0, 2), (1, 2), (2, 2) };
        var aerial = TestField.Of(8, 8, glider);

        for (var i = 1; i < 32; i++)
        {
            Assert.Equal(StepResult.Normal, aerial.Step());
        }

        Assert.Equal(StepResult.Cycling, aerial.Step());
        Assert.Equal(TestField.Cells(glider), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_BlockAcrossCorners_OnPlane_Dies()
    {
        var aerial = TestField.Of(5, 5, toroidal: false, (0, 0), (0, 4), (4, 0), (4, 4));

        aerial.Step();

        Assert.Empty(TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_BlinkerAtEdge_OnPlane_DoesNotWrap()
    {
        // A vertical blinker in column 0: on a plane it turns into a horizontal one cut by the wall.
        var aerial = TestField.Of(5, 5, toroidal: false, (1, 0), (2, 0), (3, 0));

        aerial.Step();

        Assert.Equal(TestField.Cells((2, 0), (2, 1)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_BlinkerInside_OnPlane_Oscillates()
    {
        var horizontal = TestField.Cells((1, 2), (2, 2), (3, 2));
        var aerial = TestField.Of(5, 5, toroidal: false, [.. horizontal]);

        Assert.Equal(StepResult.Normal, aerial.Step());
        Assert.Equal(StepResult.Cycling, aerial.Step());
        Assert.Equal(horizontal, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Step_Glider_OnPlane_HitsTheWallAndSettles()
    {
        // On a torus the glider would fly forever; on a plane it crashes into a corner and becomes a block.
        var glider = new[] { (1, 0), (2, 1), (0, 2), (1, 2), (2, 2) };
        var aerial = TestField.Of(8, 8, toroidal: false, glider);

        var result = StepResult.Normal;
        for (var i = 0; i < 100 && result == StepResult.Normal; i++) result = aerial.Step();

        Assert.Equal(StepResult.Cycling, result);
        Assert.Equal(TestField.Cells((6, 6), (6, 7), (7, 6), (7, 7)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void IsToroidal_Change_ClearsHistory()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(StepResult.Cycling, aerial.Step());

        aerial.IsToroidal = false;

        Assert.Equal(StepResult.Normal, aerial.Step());
    }

    [Fact]
    public void Set_ClearsHistory()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(StepResult.Cycling, aerial.Step());

        // Rewriting a cell with its own value changes nothing but forgets the history.
        aerial.Set(2, 2, aerial.Get(2, 2));

        Assert.Equal(StepResult.Normal, aerial.Step());
        Assert.Equal(StepResult.Cycling, aerial.Step());
    }

    [Fact]
    public void Sow_ClearsHistory()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        Assert.Equal(StepResult.Cycling, aerial.Step());

        aerial.Sow(0);

        Assert.Equal(StepResult.Normal, aerial.Step());
    }

    [Fact]
    public void ClearHistory_ForgetsPreviousStates()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        aerial.Step();

        aerial.ClearHistory();

        Assert.Equal(StepResult.Normal, aerial.Step());
    }
}
