namespace Sudoku.Engine;

/// <param name="Type">The rules the puzzle follows.</param>
/// <param name="Level">The level of the hardest technique it needs.</param>
/// <param name="Seed">The seed that recreates it with the same generator version.</param>
/// <param name="Givens">The starting grid, with 0 for an empty cell.</param>
/// <param name="Solution">The only solution.</param>
public sealed record Puzzle(GameType Type, Level Level, ulong Seed, IReadOnlyList<int> Givens, IReadOnlyList<int> Solution);
