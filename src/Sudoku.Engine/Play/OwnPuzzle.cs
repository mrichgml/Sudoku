using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Play;

/// <summary>Puzzles that the player types in or pastes, such as one from a newspaper.</summary>
public static class OwnPuzzle
{
    /// <summary>Ample for any real puzzle. It stops a nonsense grid from being searched for minutes.</summary>
    private const int MostSteps = 2_000_000;

    /// <summary>Jigsaw and Killer would also need a way to draw regions or cages.</summary>
    public static bool Supports(GameType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Id != GameType.Jigsaw.Id && type.Id != GameType.Killer.Id;
    }

    /// <summary>An empty grid to type into. Its solution matches no digit, so it never counts as solved.</summary>
    public static Game Blank(GameType type)
    {
        if (!Supports(type))
            throw new ArgumentException($"{type.Name} puzzles cannot be typed in.", nameof(type));
        return new(new(type, Level.Beginner, 0, new int[type.CellCount], [.. Enumerable.Repeat(-1, type.CellCount)])) { IsOwn = true };
    }

    /// <summary>Returns a game to play, or else a sentence on what is wrong with the digits.</summary>
    public static (Game? Game, string? Problem) Check(GameType type, IReadOnlyList<int> cells)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(cells);
        if (!cells.Any(d => d != 0))
            return (null, "Type in the puzzle's digits first.");
        if (!Grid.IsConsistent(type, cells))
            return (null, "The marked digits break a rule. Check them against the original.");
        if (!cells.Contains(0))
            return (null, "Every cell is filled, so there is nothing left to solve.");
        if (FastSolver.CountSolutions(type, cells, limit: 2, MostSteps) is not { } solutions)
            return (null, "This puzzle is too hard to check. Look for a digit that is wrong or missing.");
        if (solutions == 0)
            return (null, "This puzzle has no solution. Check the digits against the original.");
        if (solutions > 1)
            return (null, "This puzzle has more than one solution. Look for a digit that is missing.");
        // Puzzles beyond every known technique count as Expert.
        return (new(new(type, LogicSolver.Rate(type, cells) ?? Level.Expert, 0, [.. cells], FastSolver.Solve(type, cells)!)) { IsOwn = true }, null);
    }

    /// <summary>Reads pasted text, ignoring the lines and spaces often drawn around a grid. Null when it does not fit the type.</summary>
    public static int[]? Read(GameType type, string text)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            return Grid.Parse(type, string.Concat(text.Where(c => !"|+-=,;\"'".Contains(c, StringComparison.Ordinal)).Select(c => c is '_' or '*' or 'x' or 'X' or '?' ? '.' : c)));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
