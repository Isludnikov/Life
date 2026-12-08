using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using Life.Core;

namespace Life.Cli;

/// <summary>What became of one input: a line of the summary.</summary>
public sealed record JobResult
{
    public required string Input { get; init; }

    /// <summary><c>infinite</c>, <c>torus</c> or <c>plane</c>; null when the input could not be read.</summary>
    public string? World { get; init; }

    public long StepsRequested { get; init; }

    public long StepsDone { get; init; }

    public long Generation { get; init; }

    public long Population { get; init; }

    /// <summary>Size of the bounded field, or of the rectangle around the live cells of an infinite world.</summary>
    public long Rows { get; init; }

    public long Columns { get; init; }

    /// <summary>Row and column of the top-left corner of that rectangle; infinite worlds only.</summary>
    public long? Top { get; init; }

    public long? Left { get; init; }

    /// <summary><c>completed</c>, <c>dead</c>, <c>cycling</c>, <c>limit</c>, <c>cancelled</c> or <c>error</c>.</summary>
    public required string Stop { get; init; }

    public long ElapsedMs { get; init; }

    public string? Output { get; init; }

    public string? Error { get; init; }
}

/// <summary>Computes one input: load, run, save.</summary>
public static class Job
{
    public const string Completed = "completed";
    public const string Dead = "dead";
    public const string Cycling = "cycling";
    public const string Limit = "limit";
    public const string Cancelled = "cancelled";
    public const string Failed = "error";

    /// <summary>Never throws for a bad input or an unwritable result: those become an <c>error</c> result.</summary>
    public static JobResult Run(JobPlan plan, Options options, CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        if (cancellationToken.IsCancellationRequested)
        {
            return new JobResult { Input = plan.Input, StepsRequested = options.Steps, Stop = Cancelled };
        }

        try
        {
            var result = plan.Infinite
                ? RunInfinite(plan, options, cancellationToken)
                : RunBounded(plan, options, cancellationToken);
            return result with { ElapsedMs = watch.ElapsedMilliseconds };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or FormatException or OverflowException or JobException)
        {
            return new JobResult
            {
                Input = plan.Input,
                StepsRequested = options.Steps,
                Stop = Failed,
                Error = e.Message,
                ElapsedMs = watch.ElapsedMilliseconds,
            };
        }
    }

    private static JobResult RunInfinite(JobPlan plan, Options options, CancellationToken cancellationToken)
    {
        var world = plan.IsLifeFile ? ToSparse(LoadState(plan.Input)) : Rle.ReadSparse(File.ReadAllText(plan.Input));
        world.DetectCycles = options.DetectCycles;
        world.MaxCells = options.MaxCells;

        var start = world.Generation;
        var outcome = world.Run(options.Steps, cancellationToken);
        var done = world.Generation - start;

        Save(plan.Output, Rle.WriteSparse(world));
        var bounds = world.Bounds();
        return new JobResult
        {
            Input = plan.Input,
            World = "infinite",
            StepsRequested = options.Steps,
            StepsDone = done,
            Generation = world.Generation,
            Population = world.Population,
            Rows = bounds?.Rows ?? 0,
            Columns = bounds?.Columns ?? 0,
            Top = bounds?.MinX,
            Left = bounds?.MinY,
            Stop = StopReason(outcome, done, options.Steps, world.IsOverLimit),
            Output = plan.Output,
        };
    }

    private static JobResult RunBounded(JobPlan plan, Options options, CancellationToken cancellationToken)
    {
        var aerial = plan.IsLifeFile ? LoadField(plan.Input, options) : StampPattern(plan.Input, options);
        aerial.DetectCycles = options.DetectCycles;

        var start = aerial.Iteration;
        if (options.Steps > int.MaxValue - (long)start)
        {
            throw new JobException(
                $"a bounded field counts generations up to {int.MaxValue}; use --world infinite for longer runs");
        }
        var outcome = aerial.Run((int)options.Steps, cancellationToken);
        var done = aerial.Iteration - start;

        var state = aerial.GetState();
        Save(plan.Output, AerialStateSerializer.Serialize(state));
        return new JobResult
        {
            Input = plan.Input,
            World = aerial.IsToroidal ? "torus" : "plane",
            StepsRequested = options.Steps,
            StepsDone = done,
            Generation = aerial.Iteration,
            Population = CountAlive(state.Cells!),
            Rows = aerial.XDimension,
            Columns = aerial.YDimension,
            Stop = StopReason(outcome, done, options.Steps, overLimit: false),
            Output = plan.Output,
        };
    }

    private static string StopReason(StepResult outcome, long done, long requested, bool overLimit) => outcome switch
    {
        StepResult.Dead => Dead,
        StepResult.Cycling => Cycling,
        _ when done >= requested => Completed,
        _ when overLimit => Limit,
        _ => Cancelled,
    };

    private static AerialState LoadState(string path)
    {
        var state = AerialStateSerializer.Deserialize(File.ReadAllText(path));
        if (!state.IsValid(out var error)) throw new JobException(error);
        return state;
    }

    private static SparseWorld ToSparse(AerialState state)
    {
        var cells = new List<(long X, long Y)>();
        for (var x = 0; x < state.XDimension; x++)
        {
            for (var y = 0; y < state.YDimension; y++)
            {
                if (state.Cells![x][y]) cells.Add((x, y));
            }
        }
        return new SparseWorld(cells, state.Generation);
    }

    /// <summary>A saved field, with the edges and the size of the command line when they are given.</summary>
    private static Aerial LoadField(string path, Options options)
    {
        var state = LoadState(path);
        var aerial = new Aerial(state.XDimension, state.YDimension);
        if (!aerial.LoadState(state, out var error)) throw new JobException(error);
        if (options.World == WorldMode.Auto) return aerial;

        if (options.Size is var (rows, columns)) aerial.Resize(rows, columns);
        // Resizing starts a new game in the model; here it is the same game in another world.
        var adjusted = aerial.GetState();
        adjusted.Generation = state.Generation;
        adjusted.Toroidal = options.World == WorldMode.Torus;
        if (!aerial.LoadState(adjusted, out error)) throw new JobException(error);
        return aerial;
    }

    /// <summary>An .rle pattern in the middle of an empty bounded field.</summary>
    private static Aerial StampPattern(string path, Options options)
    {
        if (options.Size is not var (rows, columns))
        {
            throw new JobException("an .rle pattern needs --size to be put on a bounded field");
        }
        var pattern = Rle.ParseFile(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
        var aerial = new Aerial(rows, columns, toroidal: options.World == WorldMode.Torus);
        if (!aerial.Stamp(pattern, rows / 2, columns / 2, out var error)) throw new JobException(error);
        return aerial;
    }

    private static void Save(string path, string text)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(path, text);
    }

    private static long CountAlive(bool[][] cells)
    {
        long count = 0;
        foreach (var row in cells)
        {
            foreach (var cell in row)
            {
                if (cell) count++;
            }
        }
        return count;
    }

    private sealed class JobException(string message) : Exception(message);
}
