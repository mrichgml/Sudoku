namespace Sudoku.Engine.Solving;

public readonly record struct CellDigit(int Cell, int Digit);

/// <summary>One move in a human solution, with enough detail to highlight and explain it.</summary>
/// <param name="Technique">The technique used.</param>
/// <param name="Cells">The cells that form the pattern.</param>
/// <param name="Houses">The groups the pattern sits in.</param>
/// <param name="Placements">Digits that can now be written in.</param>
/// <param name="Eliminations">Digits that can now be ruled out.</param>
/// <param name="Explanation">The reasoning in plain English.</param>
public sealed record SolvingStep(
    Technique Technique,
    IReadOnlyList<int> Cells,
    IReadOnlyList<House> Houses,
    IReadOnlyList<CellDigit> Placements,
    IReadOnlyList<CellDigit> Eliminations,
    string Explanation);
