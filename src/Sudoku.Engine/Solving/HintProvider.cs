namespace Sudoku.Engine.Solving;

/// <param name="Mistakes">Cells whose digit is wrong. When there are any, fix them before asking for a move.</param>
/// <param name="Steps">The reasoning that leads to the next digit. Only the last step places one.</param>
public sealed record Hint(IReadOnlyList<int> Mistakes, IReadOnlyList<SolvingStep> Steps);

public static class HintProvider
{
    /// <summary>Explains how to reach the next digit from the player's current grid.</summary>
    public static Hint Next(Puzzle puzzle, IReadOnlyList<int> current)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        ArgumentNullException.ThrowIfNull(current);
        int[] mistakes = [.. Enumerable.Range(0, current.Count).Where(c => current[c] != 0 && current[c] != puzzle.Solution[c])];
        if (mistakes.Length > 0)
            return new(mistakes, []);

        var grid = new CandidateGrid(puzzle.Type, current);
        var steps = new List<SolvingStep>();
        while (!grid.IsComplete && LogicSolver.NextStep(grid) is { } step)
        {
            steps.Add(step);
            if (step.Placements.Count > 0)
                break;
            grid.Apply(step);
        }
        return new([], steps);
    }
}
