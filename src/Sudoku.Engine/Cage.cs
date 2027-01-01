namespace Sudoku.Engine;

/// <summary>A Killer cage: joined cells whose digits are all different and add up to a total.</summary>
/// <param name="Cells">In reading order, so the total is shown in the first.</param>
public sealed record Cage(int Sum, IReadOnlyList<int> Cells);

/// <summary>Which sets of different digits from 1 to 9 make each total. Digit d is bit d - 1.</summary>
internal static class CageSums
{
    private const int Sums = 46;
    private static readonly int[][] Table = [.. Enumerable.Range(0, 10 * Sums).Select(i => Enumerable.Range(0, 1 << 9)
        .Where(set => Solving.CandidateGrid.Count(set) == i / Sums && Solving.CandidateGrid.Digits(set).Sum() == i % Sums).ToArray())];

    public static ReadOnlySpan<int> Sets(int count, int sum) =>
        count is >= 0 and <= 9 && sum is >= 0 and < Sums ? Table[count * Sums + sum] : [];

    /// <summary>Every digit in some set that makes the total without the digits already used.</summary>
    public static int Digits(int count, int sum, int used)
    {
        var digits = 0;
        foreach (var set in Sets(count, sum))
            if ((set & used) == 0)
                digits |= set;
        return digits;
    }

    /// <summary>What is left to fill in a cage: the empty cells, the total they need and the digits already there.</summary>
    public static (int Count, int Sum, int Used) Left(Cage cage, IReadOnlyList<int> values)
    {
        int count = 0, sum = cage.Sum, used = 0;
        foreach (var cell in cage.Cells)
            if (values[cell] is var digit && digit == 0)
                count++;
            else
            {
                sum -= digit;
                used |= 1 << (digit - 1);
            }
        return (count, sum, used);
    }
}
