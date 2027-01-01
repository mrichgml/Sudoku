using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Generation;

/// <summary>Divides a solved grid into Killer cages that give just enough away for a level.</summary>
internal static class CageMaker
{
    /// <summary>Joins neighbouring cages for as long as the puzzle can still be solved at the level. Null if it never can.</summary>
    public static GameType? Make(int[] solution, Level level, StableRandom random, CancellationToken cancel)
    {
        var biggest = level switch { Level.Beginner => 3, Level.Easy => 4, _ => 5 };
        const int size = 9;
        var borders = new List<(int A, int B)>();
        for (var cell = 0; cell < solution.Length; cell++)
        {
            if (cell % size < size - 1)
                borders.Add((cell, cell + 1));
            if (cell / size < size - 1)
                borders.Add((cell, cell + size));
        }
        var order = Enumerable.Range(0, borders.Count).ToArray();
        random.Shuffle(order);

        var cageOf = Enumerable.Range(0, solution.Length).ToArray();
        GameType? best = null;
        // Pair cells up first, which seldom does any harm and leaves few lone cells. Then join whatever can be joined.
        foreach (var most in new[] { 2, biggest })
            foreach (var border in order)
            {
                var (a, b) = borders[border];
                cancel.ThrowIfCancellationRequested();
                if (cageOf[a] == cageOf[b] || Join(cageOf, a, b, solution, most) is not { } joined)
                    continue;
                var type = GameType.WithCages(Cages(joined, solution));
                if (!LogicSolver.Solve(type, new int[solution.Length], level).IsSolved)
                    continue;
                (cageOf, best) = (joined, type);
            }
        return best;
    }

    private static int[]? Join(int[] cageOf, int a, int b, int[] solution, int most)
    {
        int digits = 0, count = 0;
        var joined = (int[])cageOf.Clone();
        for (var cell = 0; cell < cageOf.Length; cell++)
        {
            if (cageOf[cell] != cageOf[a] && cageOf[cell] != cageOf[b])
                continue;
            var bit = 1 << solution[cell];
            if ((digits & bit) != 0 || ++count > most)
                return null;
            digits |= bit;
            joined[cell] = cageOf[a];
        }
        return joined;
    }

    private static Cage[] Cages(int[] cageOf, int[] solution) =>
        [.. Enumerable.Range(0, cageOf.Length).GroupBy(c => cageOf[c]).Select(g => new Cage(g.Sum(c => solution[c]), [.. g]))];
}
