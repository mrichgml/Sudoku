namespace Sudoku.Engine;

/// <summary>Reads and writes grids as text, one character per cell, with '.' or '0' for an empty cell.</summary>
public static class Grid
{
    public static int[] Parse(GameType type, string text)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(text);
        var symbols = text.Where(c => !char.IsWhiteSpace(c)).ToArray();
        if (symbols.Length != type.CellCount)
            throw new FormatException($"{type.Name} needs {type.CellCount} cells, but the text has {symbols.Length}.");

        return [.. symbols.Select(c => c switch
        {
            '.' or '0' => 0,
            >= '1' and <= '9' when c - '0' <= type.Size => c - '0',
            _ => throw new FormatException($"'{c}' is not a digit in {type.Name}."),
        })];
    }

    public static string Format(IEnumerable<int> cells) =>
        string.Concat(cells.Select(d => d == 0 ? '.' : (char)('0' + d)));

    /// <summary>Whether no digit repeats within a group, and every full cage makes its total. Empty cells are allowed.</summary>
    public static bool IsConsistent(GameType type, IReadOnlyList<int> cells)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(cells);
        for (var cell = 0; cell < type.CellCount; cell++)
            foreach (var peer in type.PeersOf(cell))
                if (cells[cell] != 0 && cells[cell] == cells[peer])
                    return false;
        return type.Cages.All(cage => CageSums.Left(cage, cells) is not (0, not 0, _));
    }

    /// <summary>Whether the grid is full and breaks no rule.</summary>
    public static bool IsSolved(GameType type, IReadOnlyList<int> cells) =>
        !cells.Contains(0) && IsConsistent(type, cells);
}
