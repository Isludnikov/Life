using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace Life.Cli;

/// <summary>One input file and where its result goes.</summary>
public sealed record JobPlan(string Input, string Output, bool Infinite)
{
    public bool IsLifeFile => HasExtension(Input, ".life");

    internal static bool HasExtension(string path, string extension) =>
        string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Turns the inputs of the command line (files, wildcards, folders) into jobs.</summary>
public static class InputResolver
{
    public static bool TryResolve(
        Options options,
        [NotNullWhen(true)] out IReadOnlyList<JobPlan>? plans,
        [NotNullWhen(false)] out string? error)
    {
        plans = null;
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in options.Inputs)
        {
            if (!TryExpand(input, out var found, out error)) return false;
            foreach (var file in found)
            {
                if (seen.Add(Path.GetFullPath(file))) files.Add(file);
            }
        }

        var result = new List<JobPlan>();
        var outputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var infinite = options.World == WorldMode.Infinite
                || (options.World == WorldMode.Auto && !JobPlan.HasExtension(file, ".life"));
            var name = Path.GetFileNameWithoutExtension(file) + (infinite ? ".rle" : ".life");
            var output = Path.Combine(options.OutputDirectory, name);
            var fullOutput = Path.GetFullPath(output);

            if (seen.Contains(fullOutput))
            {
                error = $"the result of '{file}' would overwrite the input '{output}'; choose another --out folder";
                return false;
            }
            if (!outputs.TryAdd(fullOutput, file))
            {
                error = $"'{outputs[fullOutput]}' and '{file}' would both be written to '{output}'";
                return false;
            }
            result.Add(new JobPlan(file, output, infinite));
        }

        plans = result;
        error = null;
        return true;
    }

    private static bool TryExpand(string input, out IReadOnlyList<string> files, [NotNullWhen(false)] out string? error)
    {
        files = [];
        try
        {
            if (Directory.Exists(input))
            {
                files = Sorted(Directory.EnumerateFiles(input).Where(IsSupported));
                error = files.Count == 0 ? $"no .life or .rle files in '{input}'" : null;
                return error == null;
            }

            if (input.Contains('*') || input.Contains('?'))
            {
                var directory = Path.GetDirectoryName(input);
                if (string.IsNullOrEmpty(directory)) directory = ".";
                if (!Directory.Exists(directory))
                {
                    error = $"folder '{directory}' not found";
                    return false;
                }
                var mask = Path.GetFileName(input);
                var matches = Directory.EnumerateFiles(directory, mask).Where(IsSupported);
                // Keep the names as the user typed them: no ".\" before a bare mask.
                if (directory == ".") matches = matches.Select(Path.GetFileName)!;
                files = Sorted(matches);
                error = files.Count == 0 ? $"no .life or .rle files match '{input}'" : null;
                return error == null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error = $"cannot read '{input}': {e.Message}";
            return false;
        }

        if (!File.Exists(input))
        {
            error = $"file '{input}' not found";
            return false;
        }
        if (!IsSupported(input))
        {
            error = $"'{input}' is neither a .life nor an .rle file";
            return false;
        }
        files = [input];
        error = null;
        return true;
    }

    private static bool IsSupported(string path) =>
        JobPlan.HasExtension(path, ".life") || JobPlan.HasExtension(path, ".rle");

    private static List<string> Sorted(IEnumerable<string> files) =>
        [.. files.OrderBy(file => file, StringComparer.OrdinalIgnoreCase)];
}
