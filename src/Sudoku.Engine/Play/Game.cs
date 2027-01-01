namespace Sudoku.Engine.Play;

/// <summary>A puzzle being played: the digits and notes entered so far, with full undo.</summary>
public sealed class Game
{
    private readonly int[] _values;
    private readonly int[] _notes;
    private readonly List<CellChange[]> _moves = [];
    private int _done;

    public Game(Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        Puzzle = puzzle;
        _values = [.. puzzle.Givens];
        _notes = new int[puzzle.Type.CellCount];
    }

    internal Game(Puzzle puzzle, IEnumerable<CellChange[]> moves, int done, TimeSpan elapsed) : this(puzzle)
    {
        _moves.AddRange(moves);
        Elapsed = elapsed;
        while (_done < done)
            Redo();
    }

    public Puzzle Puzzle { get; }
    public GameType Type => Puzzle.Type;
    public IReadOnlyList<int> Values => _values;
    public TimeSpan Elapsed { get; set; }
    public bool CanUndo => _done > 0 && !IsSolved;
    public bool CanRedo => _done < _moves.Count;
    public bool IsSolved => _values.AsSpan().SequenceEqual(Puzzle.Solution.ToArray());

    internal IReadOnlyList<CellChange[]> Moves => _moves;
    internal int MovesDone => _done;

    public bool IsGiven(int cell) => Puzzle.Givens[cell] != 0;

    public bool HasNote(int cell, int digit) => (_notes[cell] & Bit(digit)) != 0;

    /// <summary>How many of a digit are still to be placed. It is never below zero.</summary>
    public int Remaining(int digit) => Math.Max(0, Type.Size - _values.Count(v => v == digit));

    /// <summary>Whether a cell repeats a digit that is already in its row, column or other group.</summary>
    public bool IsConflict(int cell)
    {
        if (_values[cell] != 0)
            foreach (var peer in Type.PeersOf(cell))
                if (_values[peer] == _values[cell])
                    return true;
        return false;
    }

    /// <summary>Writes a digit, or clears it if it is already there. Matching notes nearby are tidied away.</summary>
    public bool Enter(int cell, int digit)
    {
        CheckDigit(digit);
        if (!CanChange(cell))
            return false;
        if (_values[cell] == digit)
            return Erase(cell);

        var move = new List<CellChange> { new(cell, _values[cell], _notes[cell], digit, 0) };
        foreach (var peer in Type.PeersOf(cell))
            if (HasNote(peer, digit))
                move.Add(new(peer, _values[peer], _notes[peer], _values[peer], _notes[peer] & ~Bit(digit)));
        return Do([.. move]);
    }

    /// <summary>Adds or removes a small reminder digit in an empty cell.</summary>
    public bool ToggleNote(int cell, int digit)
    {
        CheckDigit(digit);
        return CanChange(cell) && _values[cell] == 0
            && Do([new(cell, 0, _notes[cell], 0, _notes[cell] ^ Bit(digit))]);
    }

    /// <summary>Clears the digit and notes of a cell.</summary>
    public bool Erase(int cell) =>
        CanChange(cell) && (_values[cell] != 0 || _notes[cell] != 0)
        && Do([new(cell, _values[cell], _notes[cell], 0, 0)]);

    public bool Undo()
    {
        if (!CanUndo)
            return false;
        foreach (var change in _moves[--_done])
            (_values[change.Cell], _notes[change.Cell]) = (change.OldValue, change.OldNotes);
        return true;
    }

    public bool Redo()
    {
        if (!CanRedo)
            return false;
        foreach (var change in _moves[_done++])
            (_values[change.Cell], _notes[change.Cell]) = (change.NewValue, change.NewNotes);
        return true;
    }

    private bool CanChange(int cell) => !IsGiven(cell) && !IsSolved;

    private bool Do(CellChange[] move)
    {
        _moves.RemoveRange(_done, _moves.Count - _done);
        _moves.Add(move);
        return Redo();
    }

    private void CheckDigit(int digit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digit, Type.Size);
    }

    private static int Bit(int digit) => 1 << (digit - 1);
}

/// <summary>What one move did to one cell. Notes are masks: digit d is bit d - 1.</summary>
internal readonly record struct CellChange(int Cell, int OldValue, int OldNotes, int NewValue, int NewNotes);
