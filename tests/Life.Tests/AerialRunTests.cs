using System;
using System.Linq;
using System.Threading;
using Life.Core;

namespace Life.Tests;

public class AerialRunTests
{
    private static readonly (int x, int y)[] Glider = [(1, 0), (2, 1), (0, 2), (1, 2), (2, 2)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Run_Glider_MakesAllStepsAndMovesIt()
    {
        var aerial = TestField.Of(8, 8, Glider);

        Assert.Equal(StepResult.Normal, aerial.Run(4, Token));

        Assert.Equal(4, aerial.Iteration);
        var shifted = Glider.Select(c => (c.x + 1, c.y + 1)).ToArray();
        Assert.Equal(TestField.Cells(shifted), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_Block_StopsOnFirstRepeat()
    {
        var block = TestField.Cells((1, 1), (1, 2), (2, 1), (2, 2));
        var aerial = TestField.Of(5, 5, [.. block]);

        Assert.Equal(StepResult.Cycling, aerial.Run(10, Token));

        Assert.Equal(1, aerial.Iteration);
        Assert.Equal(block, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_WithoutCycleDetection_MakesAllSteps()
    {
        var block = TestField.Cells((1, 1), (1, 2), (2, 1), (2, 2));
        var aerial = TestField.Of(5, 5, [.. block]);
        aerial.DetectCycles = false;

        Assert.Equal(StepResult.Normal, aerial.Run(10, Token));

        Assert.Equal(10, aerial.Iteration);
        Assert.Equal(block, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_SingleCell_StopsWhenFieldDies()
    {
        var aerial = TestField.Of(5, 5, (2, 2));

        Assert.Equal(StepResult.Dead, aerial.Run(10, Token));

        Assert.Equal(1, aerial.Iteration);
        Assert.Empty(TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_EmptyField_ReturnsDeadAndKeepsIteration()
    {
        var aerial = new Aerial(5, 5);

        Assert.Equal(StepResult.Dead, aerial.Run(10, Token));
        Assert.Equal(0, aerial.Iteration);
    }

    [Fact]
    public void Run_ZeroIterations_ChangesNothing()
    {
        var aerial = TestField.Of(8, 8, Glider);

        Assert.Equal(StepResult.Normal, aerial.Run(0, Token));

        Assert.Equal(0, aerial.Iteration);
        Assert.Equal(TestField.Cells(Glider), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_CancelledToken_MakesNoSteps()
    {
        var aerial = TestField.Of(8, 8, Glider);

        Assert.Equal(StepResult.Normal, aerial.Run(10, new CancellationToken(canceled: true)));

        Assert.Equal(0, aerial.Iteration);
        Assert.Equal(TestField.Cells(Glider), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Run_NegativeIterations_Throws()
    {
        var aerial = TestField.Of(8, 8, Glider);

        Assert.Throws<ArgumentOutOfRangeException>(() => aerial.Run(-1, Token));
    }
}
