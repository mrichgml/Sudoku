namespace Sudoku.Engine.Solving;

/// <param name="IsSolved">Whether the allowed techniques finish the puzzle.</param>
/// <param name="Steps">The moves made, in order.</param>
public sealed record LogicResult(bool IsSolved, IReadOnlyList<SolvingStep> Steps)
{
    /// <summary>The level of the hardest technique used.</summary>
    public Level Level => Steps.Count == 0 ? Level.Beginner : Steps.Max(s => s.Technique.Level());
}

/// <summary>Solves the way a person does, always using the easiest technique that makes progress.</summary>
public static class LogicSolver
{
    private static readonly Func<CandidateGrid, SolvingStep?>[] Finders =
    [
        Singles.LastCell,
        Singles.HiddenInBox,
        Singles.HiddenInLine,
        Singles.Naked,
        Intersections.Pointing,
        Intersections.BoxLine,
        g => Subsets.Naked(g, 2),
        g => Subsets.Hidden(g, 2),
        g => Subsets.Naked(g, 3),
        g => Subsets.Hidden(g, 3),
        g => Fish.Find(g, 2),
        Wings.XY,
        Colouring.Simple,
        g => Fish.Find(g, 3),
    ];

    /// <summary>The easiest available move, or null when no allowed technique helps.</summary>
    public static SolvingStep? NextStep(CandidateGrid grid, Level hardest = Level.Expert)
    {
        for (var t = 0; t < Finders.Length && ((Technique)t).Level() <= hardest; t++)
            if (Finders[t](grid) is { } step)
                return step;
        return null;
    }

    public static LogicResult Solve(GameType type, IReadOnlyList<int> cells, Level hardest = Level.Expert)
    {
        var grid = new CandidateGrid(type, cells);
        var steps = new List<SolvingStep>();
        while (!grid.IsComplete && NextStep(grid, hardest) is { } step)
        {
            grid.Apply(step);
            steps.Add(step);
        }
        return new(grid.IsComplete && Grid.IsSolved(type, grid.Values), steps);
    }

    /// <summary>
    /// The level of a puzzle, or null when it has no single solution or needs more than the known techniques.
    /// </summary>
    public static Level? Rate(GameType type, IReadOnlyList<int> cells)
    {
        if (!FastSolver.HasUniqueSolution(type, cells))
            return null;
        var result = Solve(type, cells);
        return result.IsSolved ? result.Level : null;
    }
}
