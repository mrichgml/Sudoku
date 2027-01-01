using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Generation;

/// <summary>Creates puzzles of a chosen level, each with exactly one solution.</summary>
public static class PuzzleGenerator
{
    /// <summary>
    /// Raise this when a change makes a seed produce a different puzzle, because daily puzzles
    /// will then differ between people running different versions.
    /// </summary>
    public const int Version = 1;

    /// <summary>The same type, level and seed always give the same puzzle.</summary>
    public static Puzzle Generate(GameType type, Level level, ulong seed, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!type.Levels.Contains(level))
            throw new ArgumentException($"{type.Name} has no {level} puzzles.", nameof(level));

        var random = new StableRandom(seed);
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            // Every Jigsaw puzzle gets regions of its own.
            var rules = type.Id == GameType.Jigsaw.Id ? GameType.WithRegions(RegionMaker.Make(random)) : type;
            if (type.Id == GameType.Killer.Id)
            {
                // Killer needs far more work, so make several at once. Keeping the first in order makes the result repeatable.
                var tries = new (GameType Type, int[] Solution)?[4];
                var seeds = tries.Select(_ => random.NextUInt64()).ToArray();
                Parallel.For(0, tries.Length, new ParallelOptions { CancellationToken = cancel }, (i, loop) =>
                {
                    tries[i] = TryKiller(level, new StableRandom(seeds[i]), cancel);
                    if (tries[i] is not null)
                        loop.Break();
                });
                if (tries.FirstOrDefault(t => t is not null) is var (killer, answer))
                    return new(killer, level, seed, new int[type.CellCount], answer);
            }
            else if (TryOnce(rules, level, random) is var (givens, solution))
                return new(rules, level, seed, givens, solution);
        }
    }

    /// <summary>The level of the daily puzzle: easy on Monday, rising to Expert on Sunday.</summary>
    public static Level DailyLevel(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Monday or DayOfWeek.Tuesday => Level.Easy,
        DayOfWeek.Wednesday or DayOfWeek.Thursday => Level.Medium,
        DayOfWeek.Friday or DayOfWeek.Saturday => Level.Hard,
        _ => Level.Expert,
    };

    /// <summary>The Classic puzzle everyone gets on a date.</summary>
    public static Puzzle Daily(DateOnly date, CancellationToken cancel = default) => Daily(GameType.Classic, DailyLevel(date), date, cancel);

    /// <summary>A puzzle for a date, type and level. It is worked out from the date, so needs no server.</summary>
    public static Puzzle Daily(GameType type, Level level, DateOnly date, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        // FNV-1a, because string.GetHashCode changes on every run.
        var hash = 14695981039346656037UL;
        foreach (var c in $"{date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)}/{type.Id}/{(int)level}")
            hash = (hash ^ c) * 1099511628211UL;
        return Generate(type, level, hash, cancel);
    }

    /// <summary>Killer starts with an empty grid: the cage totals take the place of given digits.</summary>
    private static (GameType Type, int[] Solution)? TryKiller(Level level, StableRandom random, CancellationToken cancel)
    {
        var empty = new int[GameType.Killer.CellCount];
        var solution = FastSolver.Solve(GameType.Classic, empty, random)!;
        return CageMaker.Make(solution, level, random, cancel) is { } type && LogicSolver.Rate(type, empty) == level ? (type, solution) : null;
    }

    private static (int[] Givens, int[] Solution)? TryOnce(GameType type, Level level, StableRandom random)
    {
        // Some irregular regions cannot be filled, or only with a very long search, so give up early on those.
        if (FastSolver.Solve(type, new int[type.CellCount], random, mostSteps: type.Regions is null ? int.MaxValue : 2000) is not { } solution)
            return null;
        int[] givens = [.. solution];
        var left = type.CellCount;
        var fewest = FewestGivens(type, level);

        // Visit each cell with its partner half a turn away, so the givens form a symmetrical pattern.
        var order = Enumerable.Range(0, (type.CellCount + 1) / 2).ToArray();
        random.Shuffle(order);
        foreach (var cell in order)
        {
            var partner = type.CellCount - 1 - cell;
            var removed = cell == partner ? 1 : 2;
            if (left - removed < fewest)
                continue;
            givens[cell] = givens[partner] = 0;
            // Staying solvable at this level keeps harder techniques out as digits are removed.
            if (FastSolver.HasUniqueSolution(type, givens) && LogicSolver.Solve(type, givens, level).IsSolved)
            {
                left -= removed;
                continue;
            }
            givens[cell] = solution[cell];
            givens[partner] = solution[partner];
        }
        return LogicSolver.Rate(type, givens) == level ? (givens, solution) : null;
    }

    /// <summary>The easiest levels keep extra digits, so there is always somewhere to start.</summary>
    private static int FewestGivens(GameType type, Level level) => level switch
    {
        Level.Beginner => type.CellCount * 45 / 100,
        Level.Easy => type.CellCount * 38 / 100,
        _ => 0,
    };
}
