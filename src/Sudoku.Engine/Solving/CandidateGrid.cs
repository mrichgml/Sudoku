using System.Numerics;

namespace Sudoku.Engine.Solving;

/// <summary>A grid in progress, with the digits still possible in each empty cell.</summary>
public sealed class CandidateGrid
{
    private readonly int[] _values;
    private readonly int[] _candidates;

    public CandidateGrid(GameType type, IReadOnlyList<int> cells)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Count != type.CellCount)
            throw new ArgumentException($"{type.Name} needs {type.CellCount} cells.", nameof(cells));

        Type = type;
        _values = new int[type.CellCount];
        _candidates = new int[type.CellCount];
        Array.Fill(_candidates, type.AllDigits);
        EmptyCount = type.CellCount;
        for (var cell = 0; cell < cells.Count; cell++)
            if (cells[cell] != 0)
                Place(cell, cells[cell]);
    }

    public GameType Type { get; }
    public int EmptyCount { get; private set; }
    public bool IsComplete => EmptyCount == 0;
    public IReadOnlyList<int> Values => _values;

    /// <summary>The possible digits of an empty cell as a mask (digit d is bit d - 1), or 0 for a filled cell.</summary>
    public int CandidatesOf(int cell) => _candidates[cell];

    public bool Allows(int cell, int digit) => (_candidates[cell] & (1 << (digit - 1))) != 0;

    public void Place(int cell, int digit)
    {
        if (_values[cell] != 0)
            throw new InvalidOperationException($"{Type.NameOf(cell)} is already filled.");
        _values[cell] = digit;
        _candidates[cell] = 0;
        EmptyCount--;
        foreach (var peer in Type.PeersOf(cell))
            _candidates[peer] &= ~(1 << (digit - 1));
    }

    public void Remove(int cell, int digit) => _candidates[cell] &= ~(1 << (digit - 1));

    public void Apply(SolvingStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        foreach (var (cell, digit) in step.Placements)
            Place(cell, digit);
        foreach (var (cell, digit) in step.Eliminations)
            Remove(cell, digit);
    }

    internal static int Count(int mask) => BitOperations.PopCount((uint)mask);
    internal static int LowestDigit(int mask) => BitOperations.TrailingZeroCount(mask) + 1;

    internal static IEnumerable<int> Digits(int mask)
    {
        for (; mask != 0; mask &= mask - 1)
            yield return LowestDigit(mask);
    }
}
