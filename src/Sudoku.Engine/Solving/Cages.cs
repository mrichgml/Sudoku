namespace Sudoku.Engine.Solving;

/// <summary>Killer techniques: what the cage totals say about the digits.</summary>
internal static class Cages
{
    public static SolvingStep? LastCell(CandidateGrid g)
    {
        foreach (var cage in g.Type.Cages)
        {
            var (count, sum, _) = CageSums.Left(cage, g.Values);
            if (count != 1)
                continue;
            var cell = cage.Cells.First(c => g.Values[c] == 0);
            if (!Fits(g, cell, sum))
                continue;
            return Place(Technique.CageLastCell, cell, sum, [], cage.Cells.Count == 1
                ? $"{g.Type.NameOf(cell)} is a cage of its own, so it holds its total, {sum}."
                : $"{g.Type.NameOf(cell)} is the last empty cell of {Name(g, cage)}, and the other digits leave {sum}.");
        }
        return null;
    }

    /// <summary>Only one set of digits makes the total, such as 8 and 9 for 17.</summary>
    public static SolvingStep? OneCombination(CandidateGrid g) => Combinations(g, onlyOne: true);

    public static SolvingStep? Combinations(CandidateGrid g) => Combinations(g, onlyOne: false);

    private static SolvingStep? Combinations(CandidateGrid g, bool onlyOne)
    {
        foreach (var cage in g.Type.Cages)
        {
            var (count, sum, used) = CageSums.Left(cage, g.Values);
            var digits = CageSums.Digits(count, sum, used);
            if (count == 0 || digits == 0 || (onlyOne && CandidateGrid.Count(digits) != count))
                continue;
            var removed = Outside(g, cage, digits);
            if (removed.Length == 0)
                continue;
            var rest = count == cage.Cells.Count ? Name(g, cage) : $"the rest of {Name(g, cage)}, which needs {sum} more,";
            return onlyOne
                ? new(Technique.CageOneCombination, Empty(g, cage), [], [], removed, $"Only {Text.Digits(digits)} can fill {rest}".TrimEnd(',') + ".")
                : new(Technique.CageCombinations, Empty(g, cage), [], [], removed,
                    $"Every way to fill {rest} uses only {Text.Digits(digits)}. Other digits are ruled out.");
        }
        return null;
    }

    /// <summary>Uses what each cell can still hold, not only the total.</summary>
    public static SolvingStep? Arrangements(CandidateGrid g)
    {
        foreach (var cage in g.Type.Cages)
        {
            if (Arrange(g, cage) is not var (cells, possible, _))
                continue;
            CellDigit[] removed = [.. cells.SelectMany((c, i) => CandidateGrid.Digits(g.CandidatesOf(c) & ~possible[i]).Select(d => new CellDigit(c, d)))];
            if (removed.Length > 0)
                return new(Technique.CageArrangement, cells, [], [], removed,
                    $"With the digits still possible in each cell, {Name(g, cage)} cannot reach its total using {string.Join(" or ", removed.Select(r => $"{r.Digit} in {g.Type.NameOf(r.Cell)}"))}.");
        }
        return null;
    }

    /// <summary>A digit that every way of filling a cage needs is ruled out of the cells that see all its places there.</summary>
    public static SolvingStep? NeededDigit(CandidateGrid g)
    {
        foreach (var cage in g.Type.Cages)
        {
            if (Arrange(g, cage) is not var (cells, possible, needed))
                continue;
            foreach (var digit in CandidateGrid.Digits(needed))
            {
                int[] homes = [.. cells.Where((_, i) => (possible[i] & (1 << (digit - 1))) != 0)];
                var removed = new List<CellDigit>();
                foreach (var cell in g.Type.PeersOf(homes[0]))
                    if (g.Allows(cell, digit) && !cells.Contains(cell) && Array.TrueForAll(homes, h => g.Type.Sees(cell, h)))
                        removed.Add(new(cell, digit));
                if (removed.Count > 0)
                    return new(Technique.CageNeededDigit, homes, [], [], [.. removed],
                        $"{char.ToUpperInvariant(Name(g, cage)[0])}{Name(g, cage)[1..]} must contain {digit}, in {Text.Cells(g, homes)}. So {digit} is ruled out of every cell outside the cage that shares a group with {(homes.Length == 1 ? "it" : "all of those")}.");
            }
        }
        return null;
    }

    /// <summary>A row, column or box adds up to 45, which gives away a cell that sticks in or out of the cages.</summary>
    public static SolvingStep? RuleOf45(CandidateGrid g)
    {
        if (g.Type.Cages.Count > 0)
            foreach (var house in g.Type.Houses)
                if (RuleOf45(g, [house], Technique.RuleOf45) is { } step)
                    return step;
        return null;
    }

    /// <summary>The same for two, three or four groups side by side.</summary>
    public static SolvingStep? RuleOf45Wide(CandidateGrid g)
    {
        if (g.Type.Cages.Count == 0)
            return null;
        for (var count = 2; count <= 4; count++)
            foreach (var kind in new[] { HouseKind.Row, HouseKind.Column, HouseKind.Box })
            {
                House[] houses = [.. g.Type.Houses.Where(h => h.Kind == kind)];
                for (var first = 0; first + count <= houses.Length; first++)
                    // Boxes only count as side by side within one band.
                    if ((kind != HouseKind.Box || first / 3 == (first + count - 1) / 3)
                        && RuleOf45(g, houses[first..(first + count)], Technique.RuleOf45Wide) is { } step)
                        return step;
            }
        return null;
    }

    private static SolvingStep? RuleOf45(CandidateGrid g, House[] houses, Technique technique)
    {
        Span<bool> area = stackalloc bool[g.Type.CellCount];
        foreach (var house in houses)
            foreach (var cell in house.Cells)
                area[cell] = true;

        // "In" cells belong to cages that leave the area; "out" cells are where those cages end up.
        int total = 45 * houses.Length, inside = 0, touching = 0, knownIn = 0, knownOut = 0, emptyIn = 0, emptyOut = 0, lastIn = -1, lastOut = -1;
        foreach (var cage in g.Type.Cages)
        {
            var within = 0;
            for (var i = 0; i < cage.Cells.Count; i++)
                if (area[cage.Cells[i]])
                    within++;
            if (within > 0)
                touching += cage.Sum;
            if (within == cage.Cells.Count)
                inside += cage.Sum;
            if (within == 0 || within == cage.Cells.Count)
                continue;
            foreach (var cell in cage.Cells)
                if (area[cell])
                {
                    knownIn += g.Values[cell];
                    if (g.Values[cell] == 0)
                        (emptyIn, lastIn) = (emptyIn + 1, cell);
                }
                else
                {
                    knownOut += g.Values[cell];
                    if (g.Values[cell] == 0)
                        (emptyOut, lastOut) = (emptyOut + 1, cell);
                }
        }

        var name = houses.Length == 1 ? houses[0].ToString()
            : $"{houses[0].Kind.ToString().ToLowerInvariant()}{(houses[0].Kind == HouseKind.Box ? "es" : "s")} {houses[0].Number} to {houses[^1].Number}";
        var add = houses.Length == 1 ? "adds" : "add";
        if (emptyIn == 1 && Fits(g, lastIn, total - inside - knownIn))
            return Place(technique, lastIn, total - inside - knownIn, houses,
                $"{Capital(name)} {add} up to {total}. The cages wholly inside{(knownIn > 0 ? " and the digits already known" : "")} make {inside + knownIn}, which leaves {total - inside - knownIn} for {g.Type.NameOf(lastIn)}.");
        if (emptyOut == 1 && Fits(g, lastOut, touching - total - knownOut))
            return Place(technique, lastOut, touching - total - knownOut, houses,
                $"The cages that reach into {name} make {touching}, and {name} {add} up to {total}. {(knownOut > 0 ? $"The known digits outside make {knownOut}, which" : "That")} leaves {touching - total - knownOut} for {g.Type.NameOf(lastOut)}.");
        return null;
    }

    /// <summary>The digits each empty cell holds in some way of filling the cage, and those that every way uses.</summary>
    private static (int[] Cells, int[] Possible, int Needed)? Arrange(CandidateGrid g, Cage cage)
    {
        var (count, sum, used) = CageSums.Left(cage, g.Values);
        if (count is < 2 or > 5) // Bigger cages have too many ways for a person to go through.
            return null;
        var cells = Empty(g, cage);
        var possible = new int[count];
        var needed = g.Type.AllDigits;
        foreach (var set in CageSums.Sets(count, sum))
            if ((set & used) == 0 && Fill(0, set))
                needed &= set;
        return possible.Contains(0) ? null : (cells, possible, needed);

        bool Fill(int i, int left)
        {
            if (i == count)
                return true;
            var any = false;
            for (var choices = left & g.CandidatesOf(cells[i]); choices != 0; choices &= choices - 1)
            {
                var bit = choices & -choices;
                if (!Fill(i + 1, left & ~bit))
                    continue;
                possible[i] |= bit;
                any = true;
            }
            return any;
        }
    }

    private static bool Fits(CandidateGrid g, int cell, int digit) => digit is >= 1 and <= 9 && g.Allows(cell, digit);

    private static int[] Empty(CandidateGrid g, Cage cage) => [.. cage.Cells.Where(c => g.Values[c] == 0)];

    private static CellDigit[] Outside(CandidateGrid g, Cage cage, int digits) =>
        [.. cage.Cells.SelectMany(c => CandidateGrid.Digits(g.CandidatesOf(c) & ~digits).Select(d => new CellDigit(c, d)))];

    private static SolvingStep Place(Technique technique, int cell, int digit, House[] houses, string why) =>
        new(technique, [cell], houses, [new(cell, digit)], [], why);

    private static string Name(CandidateGrid g, Cage cage) => $"the {cage.Sum} cage at {g.Type.NameOf(cage.Cells[0])}";

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
