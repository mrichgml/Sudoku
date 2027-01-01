namespace Sudoku.Engine.Solving;

internal static class Wings
{
    /// <summary>A pivot with digits x and y sees cells holding x-z and y-z, so one of those two must be z.</summary>
    public static SolvingStep? XY(CandidateGrid g)
    {
        var pairs = new List<int>();
        for (var cell = 0; cell < g.Type.CellCount; cell++)
            if (CandidateGrid.Count(g.CandidatesOf(cell)) == 2)
                pairs.Add(cell);

        foreach (var pivot in pairs)
        {
            var xy = g.CandidatesOf(pivot);
            foreach (var a in pairs)
            {
                var xz = g.CandidatesOf(a);
                if (!g.Type.Sees(pivot, a) || CandidateGrid.Count(xy & xz) != 1)
                    continue;
                foreach (var b in pairs)
                {
                    // b must hold exactly the two digits that pivot and a do not share.
                    if (b <= a || !g.Type.Sees(pivot, b) || g.CandidatesOf(b) != (xy ^ xz))
                        continue;
                    var z = CandidateGrid.LowestDigit(xz & ~xy);
                    var removed = new List<CellDigit>();
                    foreach (var cell in g.Type.PeersOf(a))
                        if (cell != pivot && g.Type.Sees(cell, b) && g.Allows(cell, z))
                            removed.Add(new(cell, z));
                    if (removed.Count > 0)
                        return new(Technique.XYWing, [pivot, a, b], [], [], removed,
                            $"Whichever digit {g.Type.NameOf(pivot)} takes, either {g.Type.NameOf(a)} or {g.Type.NameOf(b)} must be {z}, so {z} is ruled out of every cell that sees both.");
                }
            }
        }
        return null;
    }
}
