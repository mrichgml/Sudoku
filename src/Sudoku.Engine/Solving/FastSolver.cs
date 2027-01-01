using System.Numerics;

namespace Sudoku.Engine.Solving;

/// <summary>
/// Finds solutions by search, as fast as possible. It proves that a puzzle has exactly one solution;
/// it says nothing about how hard the puzzle is for a person.
/// </summary>
public static class FastSolver
{
    /// <summary>Counts solutions, stopping once <paramref name="limit"/> have been found.</summary>
    public static int CountSolutions(GameType type, IReadOnlyList<int> cells, int limit = 2)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var search = new Search(type, limit, random: null);
        return search.Load(cells) ? search.Run() : 0;
    }

    /// <summary>Like the other overload, but returns null if it is still unsure after <paramref name="mostSteps"/> positions.</summary>
    public static int? CountSolutions(GameType type, IReadOnlyList<int> cells, int limit, int mostSteps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var search = new Search(type, limit, random: null, mostSteps);
        if (!search.Load(cells))
            return 0;
        var count = search.Run();
        return count < limit && search.GaveUp ? null : count;
    }

    public static bool HasUniqueSolution(GameType type, IReadOnlyList<int> cells) => CountSolutions(type, cells) == 1;

    /// <summary>Returns a solution, or null when there is none.</summary>
    public static int[]? Solve(GameType type, IReadOnlyList<int> cells) => Solve(type, cells, random: null);

    /// <summary>Also gives up, returning null, after looking at <paramref name="mostSteps"/> positions.</summary>
    internal static int[]? Solve(GameType type, IReadOnlyList<int> cells, StableRandom? random, int mostSteps = int.MaxValue)
    {
        var search = new Search(type, limit: 1, random, mostSteps);
        return search.Load(cells) && search.Run() == 1 ? search.Found : null;
    }

    private sealed class Search(GameType type, int limit, StableRandom? random, int mostSteps = int.MaxValue)
    {
        private readonly int[] _values = new int[type.CellCount];
        private readonly int[] _used = new int[type.Houses.Count];
        private int _count;
        private int _steps;

        public bool GaveUp => _steps > mostSteps;

        public int[]? Found { get; private set; }

        public bool Load(IReadOnlyList<int> cells)
        {
            if (cells.Count != type.CellCount)
                throw new ArgumentException($"{type.Name} needs {type.CellCount} cells.", nameof(cells));
            for (var cell = 0; cell < cells.Count; cell++)
            {
                if (cells[cell] == 0)
                    continue;
                var bit = 1 << (cells[cell] - 1);
                if ((Candidates(cell) & bit) == 0)
                    return false;
                Set(cell, bit);
            }
            return true;
        }

        public int Run()
        {
            Step();
            return _count;
        }

        private int Candidates(int cell)
        {
            var used = 0;
            foreach (var house in type.HousesOf(cell))
                used |= _used[house];
            if (type.CageOf(cell) is { } cage)
                used |= CageSums.Left(cage, _values).Used;
            return type.AllDigits & ~used;
        }

        private void Set(int cell, int bit)
        {
            _values[cell] = BitOperations.TrailingZeroCount(bit) + 1;
            foreach (var house in type.HousesOf(cell))
                _used[house] |= bit;
        }

        private void Clear(int cell, int bit)
        {
            _values[cell] = 0;
            foreach (var house in type.HousesOf(cell))
                _used[house] &= ~bit;
        }

        private void Step()
        {
            if (++_steps > mostSteps)
                return;
            // Branch on the emptiest choice: the cell with the fewest digits, or a digit with one home.
            int bestCell = -1, bestMask = 0, bestCount = int.MaxValue;
            Span<int> candidates = stackalloc int[type.CellCount];
            for (var cell = 0; cell < candidates.Length; cell++)
                if (_values[cell] == 0)
                    candidates[cell] = Candidates(cell);
            foreach (var cage in type.Cages)
                if (!FitCage(cage, candidates))
                    return;

            for (var cell = 0; cell < candidates.Length; cell++)
            {
                if (_values[cell] != 0)
                    continue;
                var mask = candidates[cell];
                var count = BitOperations.PopCount((uint)mask);
                if (count == 0)
                    return;
                if (count < bestCount)
                    (bestCell, bestMask, bestCount) = (cell, mask, count);
            }

            if (bestCell < 0)
            {
                _count++;
                Found ??= [.. _values];
                return;
            }

            if (bestCount > 1 && !FindOnlyHome(candidates, ref bestCell, ref bestMask))
                return;

            while (bestMask != 0 && _count < limit && !GaveUp)
            {
                var bit = PickBit(bestMask);
                bestMask &= ~bit;
                Set(bestCell, bit);
                Step();
                Clear(bestCell, bit);
            }
        }

        /// <summary>Keeps only digits from sets that make the cage's total. Returns false when there is none.</summary>
        private bool FitCage(Cage cage, Span<int> candidates)
        {
            var (count, sum, used) = CageSums.Left(cage, _values);
            if (count == 0)
                return sum == 0;
            var digits = 0;
            foreach (var set in CageSums.Sets(count, sum))
            {
                if ((set & used) != 0)
                    continue;
                int seen = 0;
                var fits = true;
                foreach (var cell in cage.Cells)
                    if (_values[cell] == 0)
                    {
                        seen |= candidates[cell];
                        fits &= (candidates[cell] & set) != 0;
                    }
                if (fits && (set & ~seen) == 0)
                    digits |= set;
            }
            foreach (var cell in cage.Cells)
                candidates[cell] &= digits;
            return digits != 0;
        }

        /// <summary>Returns false when some digit has no home left in a group.</summary>
        private bool FindOnlyHome(ReadOnlySpan<int> candidates, ref int bestCell, ref int bestMask)
        {
            for (var h = 0; h < _used.Length; h++)
            {
                int once = 0, twice = 0;
                var cells = type.Houses[h].Cells;
                for (var i = 0; i < cells.Count; i++)
                {
                    var mask = candidates[cells[i]];
                    twice |= once & mask;
                    once |= mask;
                }
                if ((once | _used[h]) != type.AllDigits)
                    return false;

                var single = once & ~twice;
                if (single == 0)
                    continue;
                single &= -single;
                for (var i = 0; i < cells.Count; i++)
                    if ((candidates[cells[i]] & single) != 0)
                        (bestCell, bestMask) = (cells[i], single);
                return true;
            }
            return true;
        }

        private int PickBit(int mask)
        {
            if (random is null)
                return mask & -mask;
            for (var skip = random.Next(BitOperations.PopCount((uint)mask)); skip > 0; skip--)
                mask &= mask - 1;
            return mask & -mask;
        }
    }
}
