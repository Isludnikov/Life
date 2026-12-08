using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

namespace Life.Core;

/// <summary>
/// A Game of Life field. On a torus the edges wrap around; on a plane everything
/// beyond the edges is dead. Remembers recent states to tell when the game starts repeating itself.
/// </summary>
public sealed class Aerial
{
    private readonly Random _random;
    private readonly Queue<bool[][]> _history = new();
    private bool[][] _cells;
    private bool _isToroidal;
    private bool _detectCycles = true;

    public Aerial(int xDimension, int yDimension, Random? random = null, bool toroidal = Config.DefaultToroidal)
    {
        CheckDimensions(xDimension, yDimension);

        XDimension = xDimension;
        YDimension = yDimension;
        _isToroidal = toroidal;
        _cells = CellGrid.Create(xDimension, yDimension);
        _random = random ?? new Random();
    }

    public int XDimension { get; private set; }

    public int YDimension { get; private set; }

    public int Iteration { get; private set; }

    /// <summary>True when the edges wrap around; false when cells beyond them are dead.</summary>
    public bool IsToroidal
    {
        get => _isToroidal;
        set
        {
            _isToroidal = value;
            ClearHistory();
        }
    }

    /// <summary>
    /// When true (the default) the field remembers recent states and a step reports a repeat as
    /// <see cref="StepResult.Cycling"/>. Without it steps are cheaper and only a dead field ends a run.
    /// </summary>
    public bool DetectCycles
    {
        get => _detectCycles;
        set
        {
            _detectCycles = value;
            ClearHistory();
        }
    }

    public bool Get(int x, int y) => _cells[x][y];

    /// <summary>Changes one cell; editing a dead field starts a new game, so the iteration is reset.</summary>
    public void Set(int x, int y, bool value)
    {
        var wasEmpty = !AnyAlive();
        _cells[x][y] = value;
        AfterEdit(wasEmpty);
    }

    /// <summary>Brings each cell to life with the given probability; live cells stay alive.</summary>
    public void Sow(double sowFactor = 0.1)
    {
        for (var x = 0; x < XDimension; x++)
        {
            for (var y = 0; y < YDimension; y++)
            {
                _cells[x][y] |= _random.NextDouble() <= sowFactor;
            }
        }
        Restart();
    }

    public void Clear()
    {
        _cells = CellGrid.Create(XDimension, YDimension);
        Restart();
    }

    public void ClearHistory() => _history.Clear();

    /// <summary>
    /// Changes the size of the field and keeps its content centered;
    /// what does not fit is cut off.
    /// </summary>
    public void Resize(int xDimension, int yDimension)
    {
        CheckDimensions(xDimension, yDimension);

        var next = CellGrid.Create(xDimension, yDimension);
        var dx = (xDimension - XDimension) / 2;
        var dy = (yDimension - YDimension) / 2;
        for (var x = 0; x < XDimension; x++)
        {
            var nx = x + dx;
            if (nx < 0 || nx >= xDimension) continue;
            for (var y = 0; y < YDimension; y++)
            {
                var ny = y + dy;
                if (ny >= 0 && ny < yDimension) next[nx][ny] = _cells[x][y];
            }
        }

        XDimension = xDimension;
        YDimension = yDimension;
        _cells = next;
        Restart();
    }

    /// <summary>
    /// Brings the live cells of <paramref name="pattern"/> to life with its center on cell (x, y);
    /// the cells around it are kept. On a torus the pattern wraps around the edges,
    /// on a plane the part beyond them is cut off. A pattern larger than the field is rejected.
    /// </summary>
    public bool Stamp(Pattern pattern, int x, int y, [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (pattern.Rows > XDimension || pattern.Columns > YDimension)
        {
            // Sizes read as width x height, the way patterns are usually described.
            error = Text.Format(Messages.PatternDoesNotFit, pattern.Name, pattern.Columns, pattern.Rows, YDimension, XDimension);
            return false;
        }

        var wasEmpty = !AnyAlive();
        var (ox, oy) = pattern.Origin(x, y);
        foreach (var (px, py) in pattern.AliveCells())
        {
            if (TryPlace(ox + px, oy + py, out var fx, out var fy)) _cells[fx][fy] = true;
        }
        AfterEdit(wasEmpty);
        error = null;
        return true;
    }

    /// <summary>
    /// Maps a cell that may lie beyond the edges onto the field:
    /// wraps it on a torus, rejects it on a plane.
    /// </summary>
    public bool TryPlace(int x, int y, out int fieldX, out int fieldY)
    {
        if (IsToroidal)
        {
            fieldX = Mod(x, XDimension);
            fieldY = Mod(y, YDimension);
            return true;
        }
        fieldX = x;
        fieldY = y;
        return x >= 0 && x < XDimension && y >= 0 && y < YDimension;
    }

    public StepResult Step()
    {
        if (!AnyAlive()) return StepResult.Dead;

        if (_detectCycles)
        {
            _history.Enqueue(_cells);
            if (_history.Count > Config.HistoryLimit) _history.Dequeue();
        }

        var next = CellGrid.Create(XDimension, YDimension);
        for (var x = 0; x < XDimension; x++)
        {
            for (var y = 0; y < YDimension; y++)
            {
                next[x][y] = WillLive(x, y);
            }
        }
        _cells = next;
        Iteration++;

        return _detectCycles && SeenBefore(next) ? StepResult.Cycling : StepResult.Normal;
    }

    /// <summary>
    /// Makes up to <paramref name="iterations"/> steps; stops early when the field dies or repeats itself
    /// (see <see cref="DetectCycles"/>).
    /// A cancelled run returns <see cref="StepResult.Normal"/> and leaves the field at the iteration reached.
    /// </summary>
    public StepResult Run(int iterations, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(iterations);
        for (var i = 0; i < iterations; i++)
        {
            if (cancellationToken.IsCancellationRequested) return StepResult.Normal;
            var result = Step();
            if (result != StepResult.Normal) return result;
        }
        return StepResult.Normal;
    }

    /// <summary>A snapshot of the field; later changes to the field do not affect it.</summary>
    public AerialState GetState() => new()
    {
        XDimension = XDimension,
        YDimension = YDimension,
        Toroidal = IsToroidal,
        Generation = Iteration,
        Cells = CellGrid.Clone(_cells),
    };

    public bool LoadState(AerialState? state) => LoadState(state, out _);

    /// <summary>
    /// Replaces the field, its edges and its generation with a copy of <paramref name="state"/>.
    /// An invalid state is rejected and leaves the field unchanged.
    /// </summary>
    public bool LoadState(AerialState? state, [NotNullWhen(false)] out string? error)
    {
        if (state == null)
        {
            error = Messages.NoState;
            return false;
        }
        if (!state.IsValid(out error)) return false;

        XDimension = state.XDimension;
        YDimension = state.YDimension;
        _isToroidal = state.Toroidal;
        _cells = CellGrid.Clone(state.Cells!);
        ClearHistory();
        Iteration = state.Generation;
        return true;
    }

    private void Restart()
    {
        Iteration = 0;
        ClearHistory();
    }

    /// <summary>Cells drawn on a dead field begin a new game; edits of a live field keep the count.</summary>
    private void AfterEdit(bool wasEmpty)
    {
        if (wasEmpty) Restart();
        else ClearHistory();
    }

    private bool SeenBefore(bool[][] cells) => _history.Any(past => CellGrid.Equal(past, cells));

    private bool WillLive(int x, int y)
    {
        var neighbors = AliveNeighbors(x, y);
        return neighbors == 3 || (neighbors == 2 && _cells[x][y]);
    }

    private int AliveNeighbors(int x, int y)
    {
        var count = 0;
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                if (TryPlace(x + dx, y + dy, out var nx, out var ny) && _cells[nx][ny]) count++;
            }
        }
        return count;
    }

    private static void CheckDimensions(int xDimension, int yDimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(xDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(yDimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(xDimension, Config.MaxDimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(yDimension, Config.MaxDimension);
    }

    private static int Mod(int value, int modulus) => ((value % modulus) + modulus) % modulus;

    private bool AnyAlive() => _cells.Any(column => Array.IndexOf(column, true) >= 0);
}
