using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Life.Core;

namespace Life.Tests;

public class SparseWorldTests
{
    private static readonly (long X, long Y)[] Glider = [(0, 1), (1, 2), (2, 0), (2, 1), (2, 2)];
    private static readonly (long X, long Y)[] Blinker = [(0, 0), (0, 1), (0, 2)];
    private static readonly (long X, long Y)[] Block = [(0, 0), (0, 1), (1, 0), (1, 1)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static HashSet<(long X, long Y)> Set(IEnumerable<(long X, long Y)> cells) => [.. cells];

    private static SparseWorld Preset(string name, long x = 0, long y = 0) =>
        new(Presets.Get(name).AliveCells().Select(c => (c.x + x, c.y + y)));

    [Fact]
    public void Step_Blinker_Turns()
    {
        var world = new SparseWorld(Blinker);

        Assert.Equal(StepResult.Normal, world.Step());

        Assert.Equal(1, world.Generation);
        Assert.Equal(Set([(-1, 1), (0, 1), (1, 1)]), Set(world.Cells));
    }

    [Fact]
    public void Run_Glider_TravelsFarBeyondAnyField()
    {
        var world = new SparseWorld(Glider);

        Assert.Equal(StepResult.Normal, world.Run(4000, Token));

        Assert.Equal(4000, world.Generation);
        Assert.Equal(Set(Glider.Select(c => (c.X + 1000, c.Y + 1000))), Set(world.Cells));
    }

    [Fact]
    public void Run_Glider_TravelsIntoNegativeCoordinates()
    {
        var world = new SparseWorld(Glider.Select(c => (-c.X, -c.Y)));

        Assert.Equal(StepResult.Normal, world.Run(400, Token));

        Assert.Equal(Set(Glider.Select(c => (-c.X - 100, -c.Y - 100))), Set(world.Cells));
    }

    [Fact]
    public void Run_GliderGun_KeepsGrowing()
    {
        var world = Preset("Gosper glider gun");
        var population = world.Population;
        var bounds = world.Bounds()!.Value;

        Assert.Equal(StepResult.Normal, world.Run(300, Token));

        Assert.True(world.Population >= population + 5 * 8, $"population {world.Population}");
        Assert.True(world.Bounds()!.Value.Rows > bounds.Rows + 50, $"rows {world.Bounds()!.Value.Rows}");
    }

    [Fact]
    public void Run_Block_StopsOnFirstRepeat()
    {
        var world = new SparseWorld(Block);

        Assert.Equal(StepResult.Cycling, world.Run(10, Token));

        Assert.Equal(1, world.Generation);
        Assert.Equal(Set(Block), Set(world.Cells));
    }

    [Fact]
    public void Run_Blinker_StopsWhenItComesBack()
    {
        var world = new SparseWorld(Blinker);

        Assert.Equal(StepResult.Cycling, world.Run(10, Token));

        Assert.Equal(2, world.Generation);
    }

    [Fact]
    public void Run_WithoutCycleDetection_MakesAllSteps()
    {
        var world = new SparseWorld(Blinker) { DetectCycles = false };

        Assert.Equal(StepResult.Normal, world.Run(10, Token));

        Assert.Equal(10, world.Generation);
        Assert.Equal(Set(Blinker), Set(world.Cells));
    }

    [Fact]
    public void Run_SingleCell_StopsWhenWorldDies()
    {
        var world = new SparseWorld([(5, 5)]);

        Assert.Equal(StepResult.Dead, world.Run(10, Token));

        Assert.Equal(1, world.Generation);
        Assert.Equal(0, world.Population);
        Assert.Null(world.Bounds());
    }

    [Fact]
    public void Run_EmptyWorld_ReturnsDeadAndKeepsGeneration()
    {
        var world = new SparseWorld(generation: 7);

        Assert.Equal(StepResult.Dead, world.Run(10, Token));
        Assert.Equal(7, world.Generation);
    }

    [Fact]
    public void Run_CancelledToken_MakesNoSteps()
    {
        var world = new SparseWorld(Glider);

        Assert.Equal(StepResult.Normal, world.Run(10, new CancellationToken(canceled: true)));

        Assert.Equal(0, world.Generation);
    }

    [Fact]
    public void Run_NegativeSteps_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SparseWorld(Glider).Run(-1, Token));
    }

    [Fact]
    public void Run_StopsWhenWorldOutgrowsTheLimit()
    {
        var world = Preset("Gosper glider gun");
        world.MaxCells = world.Population + 20;

        Assert.Equal(StepResult.Normal, world.Run(10_000, Token));

        Assert.True(world.IsOverLimit);
        Assert.InRange(world.Generation, 1, 9_999);
    }

    [Fact]
    public void Bounds_SurroundLiveCells()
    {
        var world = new SparseWorld([(-3, 10), (4, -2)]);

        Assert.Equal(new SparseBounds(-3, -2, 4, 10), world.Bounds());
        Assert.Equal(8, world.Bounds()!.Value.Rows);
        Assert.Equal(13, world.Bounds()!.Value.Columns);
    }

    [Fact]
    public void Run_MatchesAerialWhileThePatternStaysAwayFromTheWalls()
    {
        const int size = 200, offset = 99, steps = 90;
        var pattern = Presets.Get("R-pentomino");
        var aerial = new Aerial(size, size, toroidal: false) { DetectCycles = false };
        Assert.True(aerial.Stamp(pattern, offset + pattern.Rows / 2, offset + pattern.Columns / 2, out _));
        var world = Preset("R-pentomino", offset, offset);
        world.DetectCycles = false;

        aerial.Run(steps, Token);
        world.Run(steps, Token);

        var expected = TestField.AliveCells(aerial).Select(c => ((long)c.x, (long)c.y));
        Assert.Equal(Set(expected), Set(world.Cells));
        Assert.Equal(aerial.Iteration, world.Generation);
    }
}
