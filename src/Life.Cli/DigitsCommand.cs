using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Life.Core;

namespace Life.Cli;

/// <summary><c>digits NUMBER [--out FILE.rle]</c>: draws a number in a 5x7 font and saves it as a seed.</summary>
public static class DigitsCommand
{
    public const string Name = "digits";

    public const string Usage = """
        Usage: Life.Cli digits <number> [--out FILE.rle]

        Draws the number in a 5x7 pixel font (one empty column between the digits)
        and saves it as an .rle pattern, ready to be computed: Life.Cli FILE.rle --steps N

          <number>            the digits 0-9 to draw, such as 1991
          --out FILE.rle      where to save the pattern (default: <number>.rle)
          -h, --help          show this text
        """;

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter errors)
    {
        string? number = null;
        string? path = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    output.WriteLine(Usage);
                    return App.Success;
                case "--out":
                    if (i + 1 >= args.Count) return Fail(errors, "--out needs a value");
                    path = args[++i];
                    break;
                default:
                    if (args[i].StartsWith('-')) return Fail(errors, $"unknown option '{args[i]}'");
                    if (number != null) return Fail(errors, "give one number");
                    number = args[i];
                    break;
            }
        }

        if (number == null) return Fail(errors, "no number to draw");
        if (number.Any(c => c is < '0' or > '9')) return Fail(errors, $"'{number}' is not a number of digits 0-9");
        path ??= number + ".rle";
        if (!JobPlan.HasExtension(path, ".rle")) return Fail(errors, $"'{path}' must be an .rle file");

        var cells = DigitFont.Render(number);
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, Rle.WriteFile(number, cells));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            errors.WriteLine($"error: cannot write '{path}': {e.Message}");
            return App.SomeFailed;
        }

        var alive = cells.Sum(row => row.Count(cell => cell));
        output.WriteLine($"{path}: {number}, {cells[0].Length}x{cells.Length}, {alive} cells");
        return App.Success;
    }

    private static int Fail(TextWriter errors, string message)
    {
        errors.WriteLine($"error: {message}");
        errors.WriteLine("Run 'digits --help' to see the options.");
        return App.BadUsage;
    }
}
