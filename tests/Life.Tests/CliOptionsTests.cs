using Life.Cli;

namespace Life.Tests;

public class CliOptionsTests
{
    [Fact]
    public void TryParse_Minimal_UsesDefaults()
    {
        Assert.True(Options.TryParse(["a.rle", "--steps", "100"], out var options, out _));

        Assert.Equal(["a.rle"], options.Inputs);
        Assert.Equal(100, options.Steps);
        Assert.Equal(WorldMode.Auto, options.World);
        Assert.Null(options.Size);
        Assert.Equal("out", options.OutputDirectory);
        Assert.Null(options.SummaryPath);
        Assert.True(options.DetectCycles);
        Assert.Equal(Options.DefaultMaxCells, options.MaxCells);
    }

    [Fact]
    public void TryParse_AllOptions()
    {
        string[] args =
        [
            "a.life", "--steps", "5000000000", "b.rle", "--world", "PLANE", "--size", "80x60", "--out", "results",
            "--summary", "s.csv", "--no-cycle-check", "--jobs", "3", "--max-cells", "500",
        ];

        Assert.True(Options.TryParse(args, out var options, out _));

        Assert.Equal(["a.life", "b.rle"], options.Inputs);
        Assert.Equal(5_000_000_000, options.Steps);
        Assert.Equal(WorldMode.Plane, options.World);
        Assert.Equal((60, 80), options.Size);
        Assert.Equal("results", options.OutputDirectory);
        Assert.Equal("s.csv", options.SummaryPath);
        Assert.False(options.DetectCycles);
        Assert.Equal(3, options.Jobs);
        Assert.Equal(500, options.MaxCells);
    }

    [Fact]
    public void TryParse_Help()
    {
        Assert.True(Options.TryParse(["--help"], out var options, out _));
        Assert.True(options.Help);
    }

    [Theory]
    [InlineData("--steps 10", "no input")]
    [InlineData("a.rle", "--steps is required")]
    [InlineData("a.rle --steps", "needs a value")]
    [InlineData("a.rle --steps -5", "steps")]
    [InlineData("a.rle --steps many", "steps")]
    [InlineData("a.rle --steps 1 --world cube", "unknown world")]
    [InlineData("a.rle --steps 1 --world torus --size 80", "invalid size")]
    [InlineData("a.rle --steps 1 --world torus --size 80x999", "out of range")]
    [InlineData("a.rle --steps 1 --size 80x60", "--size needs")]
    [InlineData("a.rle --steps 1 --world infinite --size 80x60", "--size needs")]
    [InlineData("a.rle --steps 1 --summary s.txt", ".json or .csv")]
    [InlineData("a.rle --steps 1 --jobs 0", "jobs")]
    [InlineData("a.rle --steps 1 --max-cells 0", "cell limit")]
    [InlineData("a.rle --steps 1 --fast yes", "unknown option")]
    public void TryParse_Bad_ExplainsWhy(string commandLine, string reason)
    {
        Assert.False(Options.TryParse(commandLine.Split(' '), out _, out var error));

        Assert.Contains(reason, error);
    }
}
