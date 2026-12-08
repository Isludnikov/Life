using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Life.Core;

/// <summary>
/// Run Length Encoded patterns, the format of Golly and LifeWiki.
/// RLE lines run top to bottom and characters left to right, so an RLE line is an X (row)
/// of the field and a character in it a Y (column). In an RLE header <c>x</c> is therefore
/// the width (<see cref="Aerial.YDimension"/>) and <c>y</c> the height (<see cref="Aerial.XDimension"/>).
/// </summary>
public static partial class Rle
{
    private const int LineLength = 70;

    /// <summary>The body of an RLE pattern: runs of <c>b</c> (dead) and <c>o</c> (alive), <c>$</c> between rows, <c>!</c> at the end.</summary>
    public static string Encode(bool[][] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var writer = new RunWriter();
        var pendingRows = 0;
        foreach (var row in cells)
        {
            var end = Array.LastIndexOf(row, true) + 1;
            if (end == 0)
            {
                pendingRows++;
                continue;
            }
            if (pendingRows > 0) writer.Write(pendingRows, '$');
            var y = 0;
            while (y < end)
            {
                var start = y;
                while (y < end && row[y] == row[start]) y++;
                writer.Write(y - start, row[start] ? 'o' : 'b');
            }
            pendingRows = 1;
        }
        writer.Write(1, '!');
        return writer.ToString();
    }

    /// <summary>Reads an RLE body into a field of the given size.</summary>
    /// <exception cref="FormatException">The body is malformed or does not fit the size.</exception>
    public static bool[][] Decode(string body, int rows, int columns)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);

        var cells = CellGrid.Create(rows, columns);
        foreach (var run in Runs(body))
        {
            if (run.Alive && run.Row >= rows) throw new FormatException(Text.Format(Messages.TooManyRows, rows));
            if (run.Column + run.Count > columns)
            {
                throw new FormatException(Text.Format(Messages.RowTooLong, run.Row + 1, columns));
            }
            if (!run.Alive) continue;
            for (var i = 0; i < run.Count; i++) cells[run.Row][run.Column + i] = true;
        }
        return cells;
    }

    /// <summary>
    /// The runs of cells in an RLE body, each with the row and column (from 0) where it starts.
    /// Stops at <c>!</c>; the body is checked as it is walked.
    /// </summary>
    private static IEnumerable<(long Row, long Column, int Count, bool Alive)> Runs(string body)
    {
        long x = 0, y = 0;
        var count = 0;
        var hasCount = false;
        foreach (var c in body)
        {
            if (char.IsDigit(c))
            {
                count = checked(count * 10 + (c - '0'));
                hasCount = true;
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                if (hasCount) throw new FormatException(Messages.WhitespaceInRunCount);
                continue;
            }

            var run = hasCount ? count : 1;
            if (hasCount && run == 0) throw new FormatException(Messages.ZeroRunCount);
            count = 0;
            hasCount = false;
            switch (c)
            {
                case '!':
                    yield break;
                case '$':
                    x += run;
                    y = 0;
                    break;
                case 'b':
                case '.':
                    yield return (x, y, run, false);
                    y += run;
                    break;
                case 'o':
                case 'A':
                    yield return (x, y, run, true);
                    y += run;
                    break;
                default:
                    throw new FormatException(Text.Format(Messages.UnexpectedCharacter, c));
            }
        }
        throw new FormatException(Messages.NoEndMark);
    }

    /// <summary>
    /// Writes a bounded figure as a whole .rle file: a <c>#N</c> line with the name, the header
    /// with Conway's rule and the body. <see cref="ParseFile"/> and <see cref="ReadSparse"/> read it.
    /// </summary>
    public static string WriteFile(string name, bool[][] cells)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(cells);
        var width = cells.Length == 0 ? 0 : cells[0].Length;
        return Invariant($"#N {name}\nx = {width}, y = {cells.Length}, rule = B3/S23\n{Encode(cells)}\n");
    }

    /// <summary>
    /// Reads a whole .rle file: <c>#N</c> gives the name, other <c>#</c> lines are ignored,
    /// then a header line <c>x = m, y = n, rule = B3/S23</c> and the body.
    /// Only Conway's rule is accepted; a bounded-grid suffix such as <c>:T20,20</c> is ignored.
    /// </summary>
    /// <exception cref="FormatException">The text is not an RLE pattern for Conway's Game of Life.</exception>
    public static Pattern ParseFile(string text, string fallbackName)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var reader = new StringReader(text);
        var header = ReadPreamble(reader, out var name, out _);
        var width = ParseSize(header.Groups["x"].Value);
        var height = ParseSize(header.Groups["y"].Value);

        return new Pattern(name ?? fallbackName, Decode(reader.ReadToEnd(), height, width));
    }

    /// <summary>
    /// Reads a whole .rle file onto an unbounded plane, whatever its size. Golly's
    /// <c>#CXRLE Pos=x,y Gen=n</c> line, when present, gives the place of the top-left corner
    /// (x to the right, y down) and the generation; otherwise the pattern starts at the origin
    /// at generation 0.
    /// </summary>
    /// <exception cref="FormatException">The text is not an RLE pattern for Conway's Game of Life.</exception>
    public static SparseWorld ReadSparse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var reader = new StringReader(text);
        ReadPreamble(reader, out _, out var extended);

        long left = 0, top = 0, generation = 0;
        if (extended != null)
        {
            var position = PositionRegex().Match(extended);
            if (position.Success)
            {
                left = ParseNumber(position.Groups["x"].Value);
                top = ParseNumber(position.Groups["y"].Value);
            }
            var gen = GenerationRegex().Match(extended);
            if (gen.Success) generation = ParseNumber(gen.Groups["n"].Value);
        }

        var cells = new HashSet<(long X, long Y)>();
        foreach (var run in Runs(reader.ReadToEnd()))
        {
            if (!run.Alive) continue;
            for (var i = 0; i < run.Count; i++) cells.Add((top + run.Row, left + run.Column + i));
        }
        return new SparseWorld(cells, generation);
    }

    /// <summary>
    /// Writes an unbounded world as a whole .rle file: a <c>#CXRLE</c> line with the place of the
    /// top-left corner and the generation, the header and the body. <see cref="ReadSparse"/> restores it.
    /// </summary>
    public static string WriteSparse(SparseWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var text = new StringBuilder();
        var generation = world.Generation.ToString(CultureInfo.InvariantCulture);
        if (world.Bounds() is not { } bounds)
        {
            return text.Append(Invariant($"#CXRLE Gen={generation}\nx = 0, y = 0, rule = B3/S23\n!\n")).ToString();
        }

        text.Append(Invariant($"#CXRLE Pos={bounds.MinY},{bounds.MinX} Gen={generation}\n"));
        text.Append(Invariant($"x = {bounds.Columns}, y = {bounds.Rows}, rule = B3/S23\n"));

        var cells = new List<(long X, long Y)>(world.Cells);
        cells.Sort();
        var writer = new RunWriter();
        long row = bounds.MinX, column = bounds.MinY, alive = 0;
        foreach (var (x, y) in cells)
        {
            if (x != row || y != column)
            {
                if (alive > 0) writer.Write(alive, 'o');
                alive = 0;
                if (x != row)
                {
                    writer.Write(x - row, '$');
                    row = x;
                    column = bounds.MinY;
                }
                if (y > column) writer.Write(y - column, 'b');
            }
            alive++;
            column = y + 1;
        }
        writer.Write(alive, 'o');
        writer.Write(1, '!');
        return text.Append(writer).Append('\n').ToString();
    }

    /// <summary>
    /// Reads the comment lines and the header line, checks the rule and leaves the reader at the body.
    /// </summary>
    private static Match ReadPreamble(StringReader reader, out string? name, out string? extended)
    {
        name = null;
        extended = null;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                if (line.StartsWith("#CXRLE", StringComparison.Ordinal)) extended = line[6..];
                else if (line.StartsWith("#N", StringComparison.Ordinal) && line.Length > 2) name = line[2..].Trim();
                continue;
            }
            break;
        }
        if (line == null) throw new FormatException(Messages.NoHeader);

        var header = HeaderRegex().Match(line);
        if (!header.Success) throw new FormatException(Text.Format(Messages.InvalidHeader, line));
        if (header.Groups["rule"].Success) CheckRule(header.Groups["rule"].Value);
        return header;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static long ParseNumber(string value) =>
        long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new FormatException(Text.Format(Messages.InvalidNumber, value));

    private static int ParseSize(string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size)
            || size <= 0 || size > Config.MaxDimension)
        {
            throw new FormatException(Text.Format(Messages.InvalidPatternSize, value));
        }
        return size;
    }

    private static void CheckRule(string rule)
    {
        var colon = rule.IndexOf(':');
        var core = (colon >= 0 ? rule[..colon] : rule).Trim().ToUpperInvariant();
        if (core is not ("B3/S23" or "23/3")) throw new FormatException(Text.Format(Messages.UnsupportedRule, rule.Trim()));
    }

    [GeneratedRegex(@"^x\s*=\s*(?<x>\d+)\s*,\s*y\s*=\s*(?<y>\d+)\s*(,\s*rule\s*=\s*(?<rule>\S.*?))?\s*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"\bPos\s*=\s*(?<x>-?\d+)\s*,\s*(?<y>-?\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex PositionRegex();

    [GeneratedRegex(@"\bGen\s*=\s*(?<n>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex GenerationRegex();

    /// <summary>Writes runs, wrapping lines so that no run is split.</summary>
    private sealed class RunWriter
    {
        private readonly StringBuilder _text = new();
        private int _lineStart;

        public void Write(long count, char symbol)
        {
            var run = count == 1 ? symbol.ToString() : count.ToString(CultureInfo.InvariantCulture) + symbol;
            if (_text.Length - _lineStart + run.Length > LineLength)
            {
                _text.Append('\n');
                _lineStart = _text.Length;
            }
            _text.Append(run);
        }

        public override string ToString() => _text.ToString();
    }
}
