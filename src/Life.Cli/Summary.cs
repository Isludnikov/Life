using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Life.Cli;

/// <summary>Reports job results: a line for the console, a .json or .csv file for the whole run.</summary>
public static class Summary
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        // The file is read by people and scripts, not embedded in HTML: keep quotes and non-Latin names readable.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly string[] CsvHeader =
    [
        "input", "world", "stepsRequested", "stepsDone", "generation", "population",
        "rows", "columns", "top", "left", "stop", "elapsedMs", "output", "error",
    ];

    /// <summary>Sizes read as width x height, the way the app shows them.</summary>
    public static string Line(JobResult result)
    {
        if (result.Stop == Job.Failed) return $"{result.Input}: error: {result.Error}";
        if (result.World == null) return $"{result.Input}: {result.Stop}";

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"{result.Input}: {result.World}, {result.StepsDone} of {result.StepsRequested} steps, ");
        text.Append(CultureInfo.InvariantCulture,
            $"generation {result.Generation}, population {result.Population}, {result.Columns}x{result.Rows}");
        if (result.Top != null) text.Append(CultureInfo.InvariantCulture, $" at row {result.Top}, column {result.Left}");
        text.Append(CultureInfo.InvariantCulture, $", {result.Stop}, {result.ElapsedMs} ms -> {result.Output}");
        return text.ToString();
    }

    /// <summary>Writes the results as JSON or CSV, by the extension of <paramref name="path"/>.</summary>
    public static void Write(string path, IReadOnlyList<JobResult> results)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var csv = string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(path, csv ? ToCsv(results) : ToJson(results));
    }

    public static string ToJson(IReadOnlyList<JobResult> results) => JsonSerializer.Serialize(results, JsonOptions);

    public static string ToCsv(IReadOnlyList<JobResult> results)
    {
        var text = new StringBuilder();
        text.AppendJoin(',', CsvHeader).Append('\n');
        foreach (var r in results)
        {
            object?[] fields =
            [
                r.Input, r.World, r.StepsRequested, r.StepsDone, r.Generation, r.Population,
                r.Rows, r.Columns, r.Top, r.Left, r.Stop, r.ElapsedMs, r.Output, r.Error,
            ];
            text.AppendJoin(',', fields.Select(Field)).Append('\n');
        }
        return text.ToString();
    }

    private static string Field(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        return text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}
