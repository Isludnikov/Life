using System.Collections.Generic;
using System.Linq;
using Life.Core;

namespace Life.Tests;

public class PresetsTests
{
    private const int FieldSize = 60;

    [Fact]
    public void Presets_HaveUniqueNames()
    {
        var names = Presets.All.Select(p => p.Name.ToLowerInvariant()).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Theory]
    [InlineData("block", 2, 2, 4)]
    [InlineData("beehive", 4, 3, 6)]
    [InlineData("loaf", 4, 4, 7)]
    [InlineData("boat", 3, 3, 5)]
    [InlineData("blinker", 3, 1, 3)]
    [InlineData("toad", 4, 2, 6)]
    [InlineData("beacon", 4, 4, 8)]
    [InlineData("pulsar", 13, 13, 48)]
    [InlineData("pentadecathlon", 10, 3, 12)]
    [InlineData("glider", 3, 3, 5)]
    [InlineData("lightweight spaceship", 5, 4, 9)]
    [InlineData("middleweight spaceship", 6, 5, 11)]
    [InlineData("heavyweight spaceship", 7, 5, 13)]
    [InlineData("R-pentomino", 3, 3, 5)]
    [InlineData("diehard", 8, 3, 7)]
    [InlineData("acorn", 7, 3, 7)]
    [InlineData("Gosper glider gun", 36, 9, 36)]
    public void Preset_HasKnownSizeAndPopulation(string name, int width, int height, int population)
    {
        var pattern = Presets.Get(name);

        Assert.Equal(width, pattern.Columns);
        Assert.Equal(height, pattern.Rows);
        Assert.Equal(population, pattern.AliveCells().Count());
    }

    // Still lifes and oscillators come back in place; spaceships come back shifted.
    [Theory]
    [InlineData("block", 1, 0, 0)]
    [InlineData("beehive", 1, 0, 0)]
    [InlineData("loaf", 1, 0, 0)]
    [InlineData("boat", 1, 0, 0)]
    [InlineData("blinker", 2, 0, 0)]
    [InlineData("toad", 2, 0, 0)]
    [InlineData("beacon", 2, 0, 0)]
    [InlineData("pulsar", 3, 0, 0)]
    [InlineData("pentadecathlon", 15, 0, 0)]
    [InlineData("glider", 4, 1, 1)]
    [InlineData("lightweight spaceship", 4, 0, -2)]
    [InlineData("middleweight spaceship", 4, 0, -2)]
    [InlineData("heavyweight spaceship", 4, 0, -2)]
    public void Preset_ReturnsToItselfAfterItsPeriod(string name, int period, int dx, int dy)
    {
        var aerial = Placed(name, out var start);

        for (var i = 1; i < period; i++)
        {
            aerial.Step();
            Assert.NotEqual(start, TestField.AliveCells(aerial));
        }
        aerial.Step();

        var expected = start.Select(c => (c.x + dx, c.y + dy)).ToHashSet();
        Assert.Equal(expected, TestField.AliveCells(aerial));
    }

    [Fact]
    public void Diehard_VanishesAfter130Generations()
    {
        var aerial = Placed("diehard", out _);

        for (var i = 0; i < 129; i++) aerial.Step();
        Assert.NotEmpty(TestField.AliveCells(aerial));

        aerial.Step();
        Assert.Empty(TestField.AliveCells(aerial));
    }

    [Fact]
    public void GosperGun_ReturnsEvery30GenerationsAndShootsAGlider()
    {
        var aerial = Placed("Gosper glider gun", out var start);

        for (var i = 0; i < 30; i++) aerial.Step();

        var alive = TestField.AliveCells(aerial);
        Assert.Superset(start, alive);
        Assert.Equal(start.Count + 5, alive.Count);
    }

    [Fact]
    public void Get_IgnoresCase()
    {
        Assert.Same(Presets.Get("glider"), Presets.Get("GLIDER"));
    }

    [Fact]
    public void Get_UnknownName_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => Presets.Get("no such thing"));
    }

    // A plane large enough that the edges never matter within the test.
    private static Aerial Placed(string name, out HashSet<(int x, int y)> start)
    {
        var aerial = new Aerial(FieldSize, FieldSize, toroidal: false);
        Assert.True(aerial.Stamp(Presets.Get(name), FieldSize / 2, FieldSize / 2, out var error), error);
        start = TestField.AliveCells(aerial);
        return aerial;
    }
}
