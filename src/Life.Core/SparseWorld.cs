using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Life.Core;

/// <summary>The smallest rectangle that holds every live cell of a <see cref="SparseWorld"/>.</summary>
public readonly record struct SparseBounds(long MinX, long MinY, long MaxX, long MaxY)
{
    public long Rows => MaxX - MinX + 1;

    public long Columns => MaxY - MinY + 1;
}

/// <summary>
/// A Game of Life on an unbounded plane without edges: only the live cells are stored,
/// so a pattern may grow and travel as far as it goes.
/// Coordinates follow <see cref="Aerial"/>: X along rows (down), Y along columns (right).
/// </summary>
public sealed class SparseWorld
{
    private const ulong SeedA = 0x9E3779B97F4A7C15;
    private const ulong SeedB = 0xC2B2AE3D27D4EB4F;

    private readonly Queue<Fingerprint> _history = new();
    private readonly Dictionary<(long X, long Y), int> _neighbors = new(CellComparer.Instance);
    private HashSet<(long X, long Y)> _cells;
    private HashSet<(long X, long Y)> _spare = new(CellComparer.Instance);
    private Fingerprint _fingerprint;
    private bool _detectCycles = true;

    public SparseWorld(IEnumerable<(long X, long Y)>? cells = null, long generation = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(generation);
        _cells = new HashSet<(long X, long Y)>(cells ?? [], CellComparer.Instance);
        _fingerprint = Fingerprint.Of(_cells);
        Generation = generation;
    }

    public long Generation { get; private set; }

    public int Population => _cells.Count;

    public IReadOnlyCollection<(long X, long Y)> Cells => _cells;

    /// <summary>
    /// When true (the default) a step tells whether the new generation repeats one of the last
    /// <see cref="Config.HistoryLimit"/> generations in the same place. Generations are compared
    /// by their population and two 64-bit hashes, not cell by cell.
    /// </summary>
    public bool DetectCycles
    {
        get => _detectCycles;
        set
        {
            _detectCycles = value;
            _history.Clear();
        }
    }

    /// <summary>Most live cells <see cref="Run"/> keeps computing with; guards the memory against endless growth.</summary>
    public int MaxCells { get; set; } = int.MaxValue;

    public bool IsOverLimit => Population > MaxCells;

    public bool Get(long x, long y) => _cells.Contains((x, y));

    /// <summary>The rectangle around the live cells, or null when there are none.</summary>
    public SparseBounds? Bounds()
    {
        if (_cells.Count == 0) return null;

        long minX = long.MaxValue, minY = long.MaxValue, maxX = long.MinValue, maxY = long.MinValue;
        foreach (var (x, y) in _cells)
        {
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
        return new SparseBounds(minX, minY, maxX, maxY);
    }

    /// <summary>One generation; like <see cref="Aerial.Step"/>, a dead world is reported without counting a step.</summary>
    public StepResult Step()
    {
        if (_cells.Count == 0) return StepResult.Dead;

        if (_detectCycles)
        {
            _history.Enqueue(_fingerprint);
            if (_history.Count > Config.HistoryLimit) _history.Dequeue();
        }

        _neighbors.Clear();
        foreach (var (x, y) in _cells)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    CollectionsMarshal.GetValueRefOrAddDefault(_neighbors, (x + dx, y + dy), out _)++;
                }
            }
        }

        var next = _spare;
        next.Clear();
        var fingerprint = default(Fingerprint);
        foreach (var (cell, count) in _neighbors)
        {
            if (count == 3 || (count == 2 && _cells.Contains(cell)))
            {
                next.Add(cell);
                fingerprint = fingerprint.With(cell);
            }
        }

        _spare = _cells;
        _cells = next;
        _fingerprint = fingerprint;
        Generation++;

        return _detectCycles && _history.Contains(fingerprint) ? StepResult.Cycling : StepResult.Normal;
    }

    /// <summary>
    /// Makes up to <paramref name="steps"/> steps; stops early when the world dies, repeats itself
    /// (see <see cref="DetectCycles"/>) or outgrows <see cref="MaxCells"/> (see <see cref="IsOverLimit"/>).
    /// A cancelled or outgrown run returns <see cref="StepResult.Normal"/> at the generation reached.
    /// </summary>
    public StepResult Run(long steps, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        for (long i = 0; i < steps; i++)
        {
            if (cancellationToken.IsCancellationRequested || IsOverLimit) return StepResult.Normal;
            var result = Step();
            if (result != StepResult.Normal) return result;
        }
        return StepResult.Normal;
    }

    /// <summary>Compares cells faster than the default comparer of tuples; a step is mostly hashing.</summary>
    private sealed class CellComparer : IEqualityComparer<(long X, long Y)>
    {
        public static readonly CellComparer Instance = new();

        public bool Equals((long X, long Y) a, (long X, long Y) b) => a.X == b.X && a.Y == b.Y;

        public int GetHashCode((long X, long Y) cell) =>
            unchecked((int)(((ulong)cell.X * SeedA + (ulong)cell.Y * SeedB) >> 32));
    }

    /// <summary>Order-independent digest of a generation.</summary>
    private readonly record struct Fingerprint(int Population, ulong A, ulong B)
    {
        public static Fingerprint Of(IEnumerable<(long X, long Y)> cells)
        {
            var fingerprint = default(Fingerprint);
            foreach (var cell in cells) fingerprint = fingerprint.With(cell);
            return fingerprint;
        }

        public Fingerprint With((long X, long Y) cell) => new(
            Population + 1,
            A + Hash(cell, SeedA),
            B + Hash(cell, SeedB));

        private static ulong Hash((long X, long Y) cell, ulong seed) =>
            Mix(Mix(unchecked((ulong)cell.X) + seed) ^ unchecked((ulong)cell.Y));

        // The finalizer of SplitMix64.
        private static ulong Mix(ulong value)
        {
            unchecked
            {
                value += 0x9E3779B97F4A7C15;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
                return value ^ (value >> 31);
            }
        }
    }
}
