using Sudoku.Engine;
using Sudoku.Engine.Solving;

namespace Sudoku.App;

/// <summary>One reason within a hint, and the cells to outline while it is read.</summary>
public sealed class HintView
{
    private readonly IReadOnlyList<SolvingStep> _steps;
    private readonly int _index;

    private HintView(IReadOnlyList<SolvingStep> steps, int index)
    {
        _steps = steps;
        _index = index;
        var step = steps[index];
        Text = step.Explanation;
        Cells = step.Cells;
        RuledOut = [.. step.Eliminations.Select(e => e.Cell).Distinct()];
        Placement = step.Placements.Count > 0 ? step.Placements[0] : null;
        Progress = (steps.Count > 1 ? $"Step {index + 1} of {steps.Count}. " : "") + "r1c2 means row 1, column 2.";
    }

    private HintView(string text, IReadOnlyList<int> cells)
    {
        _steps = [];
        Text = text;
        Cells = cells;
        RuledOut = [];
        Progress = "";
    }

    public string Text { get; }
    public string Progress { get; }
    public IReadOnlyList<int> Cells { get; }
    public IReadOnlyList<int> RuledOut { get; }

    /// <summary>The digit this reason leads to, if it is the last one.</summary>
    public CellDigit? Placement { get; }

    public string NextLabel => Placement is { } move ? $"Enter {move.Digit}" : _index + 1 < _steps.Count ? "Next" : "OK";

    public HintView? Next() => _index + 1 < _steps.Count ? new(_steps, _index + 1) : null;

    public static HintView For(GameType type, Hint hint) => hint switch
    {
        { Mistakes.Count: 1 } => new($"The digit in {type.NameOf(hint.Mistakes[0])} is wrong. Change it first.", hint.Mistakes),
        { Mistakes.Count: > 1 } => new("The outlined digits are wrong. Change them first.", hint.Mistakes),
        { Steps.Count: > 0 } => new(hint.Steps, 0),
        _ => new("There is no hint for this position.", []),
    };
}
