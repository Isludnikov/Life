using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Life.Core;

/// <summary>
/// A Game of Life field on a torus: the edges wrap around.
/// Remembers recent states to tell when the game starts repeating itself.
/// </summary>
public sealed class Aerial
{
    private readonly Random _random;
    private readonly Queue<bool[][]> _history = new();
    private bool[][] _cells;

    public Aerial(int xDimension, int yDimension, Random? random = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(xDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(yDimension);

        XDimension = xDimension;
        YDimension = yDimension;
        _cells = CellGrid.Create(xDimension, yDimension);
        _random = random ?? new Random();
    }

    public int XDimension { get; private set; }

    public int YDimension { get; private set; }

    public int Iteration { get; private set; }

    public bool Get(int x, int y) => _cells[x][y];

    public void Set(int x, int y, bool value)
    {
        _cells[x][y] = value;
        ClearHistory();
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

    public StepResult Step()
    {
        if (!AnyAlive()) return StepResult.Dead;

        _history.Enqueue(_cells);
        if (_history.Count > Config.HistoryLimit) _history.Dequeue();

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

        return SeenBefore(next) ? StepResult.Cycling : StepResult.Normal;
    }

    /// <summary>A snapshot of the field; later changes to the field do not affect it.</summary>
    public AerialState GetState() => new()
    {
        Version = Config.Version,
        XDimension = XDimension,
        YDimension = YDimension,
        Aerial = CellGrid.Clone(_cells),
    };

    public bool LoadState(AerialState? state) => LoadState(state, out _);

    /// <summary>
    /// Replaces the field with a copy of <paramref name="state"/>.
    /// An invalid state is rejected and leaves the field unchanged.
    /// </summary>
    public bool LoadState(AerialState? state, [NotNullWhen(false)] out string? error)
    {
        if (state == null)
        {
            error = "no state";
            return false;
        }
        if (!state.IsValid(out error)) return false;

        XDimension = state.XDimension;
        YDimension = state.YDimension;
        _cells = CellGrid.Clone(state.Aerial!);
        Restart();
        return true;
    }

    private void Restart()
    {
        Iteration = 0;
        ClearHistory();
    }

    private bool SeenBefore(bool[][] cells)
    {
        foreach (var past in _history)
        {
            if (CellGrid.Equal(past, cells)) return true;
        }
        return false;
    }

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
                var nx = (x + dx + XDimension) % XDimension;
                var ny = (y + dy + YDimension) % YDimension;
                if (_cells[nx][ny]) count++;
            }
        }
        return count;
    }

    private bool AnyAlive()
    {
        foreach (var column in _cells)
        {
            if (Array.IndexOf(column, true) >= 0) return true;
        }
        return false;
    }
}
