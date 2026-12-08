using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Life.Cli;
using Life.Core;

namespace Life.Tests;

/// <summary>Whole headless runs over files in a temporary folder.</summary>
public sealed class CliAppTests : IDisposable
{
    private const string GliderRle = "#N glider\nx = 3, y = 3, rule = B3/S23\nbo$2bo$3o!";
    private const string BlinkerRle = "x = 3, y = 1, rule = B3/S23\n3o!";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "life-cli-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();

    public CliAppTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Out => Path.Combine(_folder, "out");

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    private string WriteField(string name, bool toroidal, int generation, params (int x, int y)[] alive)
    {
        var state = TestField.Of(10, 12, toroidal, alive).GetState();
        state.Generation = generation;
        return Write(name, AerialStateSerializer.Serialize(state));
    }

    private int Run(params string[] args) => Run(Token, args);

    private int Run(CancellationToken token, params string[] args) =>
        App.Run([.. args, "--out", Out], _output, _errors, token);

    [Fact]
    public void Rle_RunsOnTheInfinitePlane()
    {
        var input = Write("glider.rle", GliderRle);

        Assert.Equal(App.Success, Run(input, "--steps", "4000"));

        var world = Rle.ReadSparse(File.ReadAllText(Path.Combine(Out, "glider.rle")));
        Assert.Equal(4000, world.Generation);
        Assert.Equal(new SparseBounds(1000, 1000, 1002, 1002), world.Bounds());
        Assert.Contains("infinite, 4000 of 4000 steps", _output.ToString());
        Assert.Contains("completed", _output.ToString());
    }

    [Fact]
    public void Digits_WritesASeedThatRuns()
    {
        var seed = Path.Combine(_folder, "seeds", "2000.rle");

        Assert.Equal(App.Success, App.Run(["digits", "2000", "--out", seed], _output, _errors, Token));

        var world = Rle.ReadSparse(File.ReadAllText(seed));
        Assert.Equal(71, world.Population);
        Assert.Equal(new SparseBounds(0, 0, 6, 22), world.Bounds());
        Assert.Contains("23x7, 71 cells", _output.ToString());

        Assert.Equal(App.Success, Run(seed, "--steps", "10"));
        Assert.True(File.Exists(Path.Combine(Out, "2000.rle")));
    }

    [Theory]
    [InlineData("digits")]
    [InlineData("digits", "19a1")]
    [InlineData("digits", "1991", "--out", "1991.life")]
    [InlineData("digits", "1991", "--bogus")]
    public void Digits_BadUsage(params string[] args)
    {
        Assert.Equal(App.BadUsage, App.Run(args, _output, _errors, Token));
        Assert.Contains("error:", _errors.ToString());
    }

    [Fact]
    public void Result_CanBeContinued()
    {
        var input = Write("glider.rle", GliderRle);
        Run(input, "--steps", "40");

        var again = Path.Combine(_folder, "again");
        Assert.Equal(App.Success, App.Run(
            [Path.Combine(Out, "glider.rle"), "--steps", "40", "--out", again], _output, _errors, Token));

        var world = Rle.ReadSparse(File.ReadAllText(Path.Combine(again, "glider.rle")));
        Assert.Equal(80, world.Generation);
        Assert.Equal(new SparseBounds(20, 20, 22, 22), world.Bounds());
    }

    [Fact]
    public void Life_RunsAsSaved()
    {
        // A glider on a 10x12 torus comes back after 4 * 60 steps; 8 steps move it by 2.
        var input = WriteField("field.life", toroidal: true, generation: 5, (0, 1), (1, 2), (2, 0), (2, 1), (2, 2));

        Assert.Equal(App.Success, Run(input, "--steps", "8"));

        var state = AerialStateSerializer.Deserialize(File.ReadAllText(Path.Combine(Out, "field.life")));
        Assert.Equal(13, state.Generation);
        Assert.True(state.Toroidal);
        Assert.Equal((10, 12), (state.XDimension, state.YDimension));
        Assert.True(state.Cells![4][4]);
        Assert.Contains("torus, 8 of 8 steps", _output.ToString());
        Assert.Contains("12x10", _output.ToString());
    }

    [Fact]
    public void Life_OnTheInfinitePlane_LeavesItsField()
    {
        var input = WriteField("field.life", toroidal: false, generation: 0, (7, 9), (8, 10), (9, 8), (9, 9), (9, 10));

        Assert.Equal(App.Success, Run(input, "--steps", "400", "--world", "infinite"));

        var world = Rle.ReadSparse(File.ReadAllText(Path.Combine(Out, "field.rle")));
        Assert.Equal(5, world.Population);
        Assert.Equal(new SparseBounds(107, 108, 109, 110), world.Bounds());
    }

    [Fact]
    public void Life_WorldAndSizeOverrideTheFile()
    {
        var input = WriteField("field.life", toroidal: true, generation: 3, (4, 5), (4, 6), (5, 5), (5, 6));

        Assert.Equal(App.Success, Run(input, "--steps", "1", "--world", "plane", "--size", "20x30"));

        var state = AerialStateSerializer.Deserialize(File.ReadAllText(Path.Combine(Out, "field.life")));
        Assert.False(state.Toroidal);
        Assert.Equal((30, 20), (state.XDimension, state.YDimension));
        Assert.Equal(4, state.Generation);
        Assert.Equal(4, state.Cells!.Sum(row => row.Count(cell => cell)));
    }

    [Fact]
    public void Rle_OnABoundedField_IsStampedInTheMiddle()
    {
        var input = Write("blinker.rle", BlinkerRle);

        Assert.Equal(App.Success, Run(input, "--steps", "1", "--world", "torus", "--size", "9x7", "--no-cycle-check"));

        var state = AerialStateSerializer.Deserialize(File.ReadAllText(Path.Combine(Out, "blinker.life")));
        Assert.Equal((7, 9), (state.XDimension, state.YDimension));
        Assert.True(state.Cells![2][4] && state.Cells[3][4] && state.Cells[4][4]);
    }

    [Fact]
    public void Rle_OnABoundedField_NeedsASize()
    {
        var input = Write("blinker.rle", BlinkerRle);

        Assert.Equal(App.SomeFailed, Run(input, "--steps", "1", "--world", "plane"));

        Assert.Contains("--size", _errors.ToString());
    }

    [Fact]
    public void CycleCheck_StopsEarly_UnlessSwitchedOff()
    {
        var input = Write("blinker.rle", BlinkerRle);

        Run(input, "--steps", "50");
        Assert.Contains("2 of 50 steps", _output.ToString());
        Assert.Contains("cycling", _output.ToString());

        Run(input, "--steps", "50", "--no-cycle-check");
        Assert.Contains("50 of 50 steps", _output.ToString());
    }

    [Fact]
    public void DyingWorld_IsReportedDead()
    {
        var input = Write("dot.rle", "x = 1, y = 1\no!");

        Assert.Equal(App.Success, Run(input, "--steps", "50"));

        Assert.Contains("1 of 50 steps", _output.ToString());
        Assert.Contains("dead", _output.ToString());
    }

    [Fact]
    public void MaxCells_StopsAGrowingWorld()
    {
        var gun = Presets.Get("Gosper glider gun");
        var world = new SparseWorld(gun.AliveCells().Select(c => ((long)c.x, (long)c.y)));
        var input = Write("gun.rle", Rle.WriteSparse(world));

        Assert.Equal(App.Success, Run(input, "--steps", "100000", "--max-cells", "100"));

        Assert.Contains("limit", _output.ToString());
    }

    [Fact]
    public void Batch_ComputesEveryFile_AndReportsTheBadOne()
    {
        Write("a.rle", GliderRle);
        Write("b.rle", BlinkerRle);
        Write("bad.life", "{ not json");
        WriteField("c.life", toroidal: true, generation: 0, (1, 1), (1, 2), (2, 1), (2, 2));
        Write("notes.txt", "ignored");
        var summary = Path.Combine(_folder, "summary.json");

        Assert.Equal(App.SomeFailed, Run(_folder, "--steps", "20", "--summary", summary, "--jobs", "4"));

        Assert.Equal(
            ["a.rle", "b.rle", "c.life"],
            Directory.GetFiles(Out).Select(Path.GetFileName).Order());
        Assert.Contains("bad.life: error:", _errors.ToString());

        using var document = JsonDocument.Parse(File.ReadAllText(summary));
        var jobs = document.RootElement.EnumerateArray().ToArray();
        Assert.Equal(
            ["a.rle", "b.rle", "bad.life", "c.life"],
            jobs.Select(job => Path.GetFileName(job.GetProperty("input").GetString())));
        Assert.Equal(
            ["completed", "cycling", "error", "cycling"],
            jobs.Select(job => job.GetProperty("stop").GetString()));
        Assert.Equal(20, jobs[0].GetProperty("stepsDone").GetInt64());
        Assert.Equal(5, jobs[0].GetProperty("population").GetInt64());
    }

    [Fact]
    public void Wildcard_PicksMatchingFiles_AndCsvSummaryListsThem()
    {
        Write("a.rle", GliderRle);
        Write("b.rle", BlinkerRle);
        WriteField("c.life", toroidal: true, generation: 0, (1, 1));
        var summary = Path.Combine(_folder, "summary.csv");

        Assert.Equal(App.Success, Run(Path.Combine(_folder, "*.rle"), "--steps", "4", "--summary", summary));

        var lines = File.ReadAllLines(summary);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("input,world,stepsRequested,stepsDone", lines[0]);
        Assert.Contains("a.rle,infinite,4,4,4,5,3,3,1,1,completed", lines[1]);
    }

    [Fact]
    public void Cancelled_StopsWithItsOwnExitCode()
    {
        var input = Write("glider.rle", GliderRle);

        Assert.Equal(App.Interrupted, Run(new CancellationToken(canceled: true), input, "--steps", "100"));

        Assert.Contains("cancelled", _output.ToString());
        Assert.False(Directory.Exists(Out));
    }

    [Fact]
    public void BoundedField_RefusesMoreStepsThanItCanCount()
    {
        var input = WriteField("field.life", toroidal: true, generation: 0, (1, 1));

        Assert.Equal(App.SomeFailed, Run(input, "--steps", "5000000000"));

        Assert.Contains("--world infinite", _errors.ToString());
    }

    [Theory]
    [InlineData("missing.rle", "not found")]
    [InlineData("*.rle", "no .life or .rle files match")]
    public void MissingInput_IsAUsageError(string name, string reason)
    {
        Assert.Equal(App.BadUsage, Run(Path.Combine(_folder, name), "--steps", "1"));

        Assert.Contains(reason, _errors.ToString());
    }

    [Fact]
    public void Result_NeverOverwritesAnInput()
    {
        var input = Write("glider.rle", GliderRle);

        Assert.Equal(App.BadUsage, App.Run([input, "--steps", "1", "--out", _folder], _output, _errors, Token));

        Assert.Contains("overwrite", _errors.ToString());
        Assert.Equal(GliderRle, File.ReadAllText(input));
    }

    [Fact]
    public void SameNameFromTwoFolders_IsAUsageError()
    {
        var input = Write("glider.rle", GliderRle);
        Directory.CreateDirectory(Path.Combine(_folder, "sub"));
        var other = Write(Path.Combine("sub", "glider.rle"), GliderRle);

        Assert.Equal(App.BadUsage, Run(input, other, "--steps", "1"));

        Assert.Contains("both be written", _errors.ToString());
    }

    [Fact]
    public void NoArguments_ShowsUsage()
    {
        Assert.Equal(App.BadUsage, App.Run([], _output, _errors, Token));
        Assert.Contains("Usage:", _errors.ToString());
    }
}
