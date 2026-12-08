using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Life.Core;

namespace Life.Cli;

/// <summary>Which world the inputs are computed in.</summary>
public enum WorldMode
{
    /// <summary>An .rle pattern on the unbounded plane, a .life field the way it was saved.</summary>
    Auto,

    /// <summary>The unbounded plane without edges.</summary>
    Infinite,

    /// <summary>A bounded field whose edges wrap around.</summary>
    Torus,

    /// <summary>A bounded field whose edges are walls.</summary>
    Plane,
}

/// <summary>The command line of a headless run.</summary>
public sealed record Options
{
    public const int DefaultMaxCells = 10_000_000;

    public const string Usage = """
        Usage: Life.Cli <inputs...> --steps N [options]
               Life.Cli digits <number> [--out FILE.rle]

        Computes N generations of every input without a window and writes the final states.
        'digits' draws a number in a 5x7 font as an .rle seed (see digits --help).

          <inputs>            .life and .rle files, wildcards (patterns\*.rle) or folders
          --steps N           generations to compute (required)
          --world MODE        auto (default): .rle on the infinite plane, .life as saved
                              infinite: every input on the unbounded plane without edges
                              torus | plane: a bounded field, wrapping or with walls
          --size WxH          size of the bounded field (with --world torus or plane);
                              required for .rle, resizes a .life field
          --out DIR           folder for the results (default: out)
          --summary FILE      also write the summary as .json or .csv
          --no-cycle-check    do not stop when the state repeats; only a dead world ends early
          --jobs K            inputs computed in parallel (default: number of processors)
          --max-cells M       stop an infinite world that outgrows M live cells (default: 10000000)
          -h, --help          show this text
        """;

    public IReadOnlyList<string> Inputs { get; init; } = [];

    public long Steps { get; init; }

    public WorldMode World { get; init; } = WorldMode.Auto;

    /// <summary>Rows and columns of the bounded field, when given.</summary>
    public (int Rows, int Columns)? Size { get; init; }

    public string OutputDirectory { get; init; } = "out";

    public string? SummaryPath { get; init; }

    public bool DetectCycles { get; init; } = true;

    public int Jobs { get; init; } = Environment.ProcessorCount;

    public int MaxCells { get; init; } = DefaultMaxCells;

    public bool Help { get; init; }

    public static bool TryParse(
        IReadOnlyList<string> args,
        [NotNullWhen(true)] out Options? options,
        [NotNullWhen(false)] out string? error)
    {
        options = null;
        var inputs = new List<string>();
        long? steps = null;
        var world = WorldMode.Auto;
        (int Rows, int Columns)? size = null;
        var output = "out";
        string? summary = null;
        var detectCycles = true;
        var jobs = Environment.ProcessorCount;
        var maxCells = DefaultMaxCells;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith('-'))
            {
                inputs.Add(arg);
                continue;
            }

            switch (arg)
            {
                case "-h":
                case "--help":
                    options = new Options { Help = true };
                    error = null;
                    return true;
                case "--no-cycle-check":
                    detectCycles = false;
                    continue;
            }

            if (i + 1 >= args.Count)
            {
                error = $"{arg} needs a value";
                return false;
            }
            var value = args[++i];
            switch (arg)
            {
                case "--steps":
                    if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                    {
                        error = $"invalid number of steps '{value}'";
                        return false;
                    }
                    steps = n;
                    break;
                case "--world":
                    if (!Enum.TryParse(value, ignoreCase: true, out world) || !Enum.IsDefined(world))
                    {
                        error = $"unknown world '{value}': expected auto, infinite, torus or plane";
                        return false;
                    }
                    break;
                case "--size":
                    if (!TryParseSize(value, out size, out error)) return false;
                    break;
                case "--out":
                    output = value;
                    break;
                case "--summary":
                    var extension = System.IO.Path.GetExtension(value).ToLowerInvariant();
                    if (extension is not (".json" or ".csv"))
                    {
                        error = $"summary '{value}' must be a .json or .csv file";
                        return false;
                    }
                    summary = value;
                    break;
                case "--jobs":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out jobs) || jobs < 1)
                    {
                        error = $"invalid number of jobs '{value}'";
                        return false;
                    }
                    break;
                case "--max-cells":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out maxCells) || maxCells < 1)
                    {
                        error = $"invalid cell limit '{value}'";
                        return false;
                    }
                    break;
                default:
                    error = $"unknown option '{arg}'";
                    return false;
            }
        }

        if (inputs.Count == 0)
        {
            error = "no input files";
            return false;
        }
        if (steps == null)
        {
            error = "--steps is required";
            return false;
        }
        if (size != null && world is not (WorldMode.Torus or WorldMode.Plane))
        {
            error = "--size needs --world torus or --world plane";
            return false;
        }

        options = new Options
        {
            Inputs = inputs,
            Steps = steps.Value,
            World = world,
            Size = size,
            OutputDirectory = output,
            SummaryPath = summary,
            DetectCycles = detectCycles,
            Jobs = jobs,
            MaxCells = maxCells,
        };
        error = null;
        return true;
    }

    /// <summary>Reads <c>WxH</c>, width first, the way the app shows sizes.</summary>
    private static bool TryParseSize(string value, out (int Rows, int Columns)? size, [NotNullWhen(false)] out string? error)
    {
        size = null;
        var parts = value.Split('x', 'X');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height))
        {
            error = $"invalid size '{value}': expected WIDTHxHEIGHT, such as 80x60";
            return false;
        }
        if (width < 1 || height < 1 || width > Config.MaxDimension || height > Config.MaxDimension)
        {
            error = $"size '{value}' is out of range: each side is 1 to {Config.MaxDimension}";
            return false;
        }
        size = (height, width);
        error = null;
        return true;
    }
}
