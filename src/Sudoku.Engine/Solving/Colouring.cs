namespace Sudoku.Engine.Solving;

internal static class Colouring
{
    /// <summary>
    /// Links cells where a digit has only two homes in a group. Along a chain of links the cells
    /// alternate between true and false, which can rule the digit out elsewhere.
    /// </summary>
    public static SolvingStep? Simple(CandidateGrid g)
    {
        for (var digit = 1; digit <= g.Type.Size; digit++)
        {
            var links = new List<int>?[g.Type.CellCount];
            foreach (var house in g.Type.Houses)
            {
                int first = -1, second = -1, count = 0;
                foreach (var cell in house.Cells)
                    if (g.Allows(cell, digit))
                    {
                        (first, second) = (second, cell);
                        count++;
                    }
                if (count != 2)
                    continue;
                (links[first] ??= []).Add(second);
                (links[second] ??= []).Add(first);
            }

            var colour = new int[g.Type.CellCount];
            for (var start = 0; start < colour.Length; start++)
            {
                if (links[start] is null || colour[start] != 0)
                    continue;
                var chain = new List<int> { start };
                colour[start] = 1;
                for (var i = 0; i < chain.Count; i++)
                    foreach (var next in links[chain[i]]!)
                        if (colour[next] == 0)
                        {
                            colour[next] = -colour[chain[i]];
                            chain.Add(next);
                        }
                if ((Conflict(g, digit, chain, colour) ?? Trap(g, digit, chain, colour)) is { } step)
                    return step;
            }
        }
        return null;
    }

    private static SolvingStep? Conflict(CandidateGrid g, int digit, List<int> chain, int[] colour)
    {
        foreach (var a in chain)
            foreach (var b in chain)
                if (a < b && colour[a] == colour[b] && g.Type.Sees(a, b))
                    return new(Technique.SimpleColouring, chain, [], [],
                        [.. chain.Where(c => colour[c] == colour[a]).Select(c => new CellDigit(c, digit))],
                        $"Following the pairs of places for {digit}, {g.Type.NameOf(a)} and {g.Type.NameOf(b)} would both have to be {digit}, which is impossible, so {digit} is ruled out of that half of the chain.");
        return null;
    }

    private static SolvingStep? Trap(CandidateGrid g, int digit, List<int> chain, int[] colour)
    {
        var removed = new List<CellDigit>();
        for (var cell = 0; cell < g.Type.CellCount; cell++)
            if (g.Allows(cell, digit) && !chain.Contains(cell)
                && chain.Exists(c => colour[c] == 1 && g.Type.Sees(c, cell))
                && chain.Exists(c => colour[c] == -1 && g.Type.Sees(c, cell)))
                removed.Add(new(cell, digit));
        return removed.Count == 0 ? null : new(Technique.SimpleColouring, chain, [], [], removed,
            $"Following the pairs of places for {digit}, one of two sets of cells must hold it, so {digit} is ruled out of any cell that sees both sets.");
    }
}
