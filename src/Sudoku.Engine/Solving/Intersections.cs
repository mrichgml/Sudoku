namespace Sudoku.Engine.Solving;

/// <summary>A digit confined to the overlap of two groups can be ruled out elsewhere in the second.</summary>
internal static class Intersections
{
    public static SolvingStep? Pointing(CandidateGrid g) => Find(g, Technique.PointingPair);

    public static SolvingStep? BoxLine(CandidateGrid g) => Find(g, Technique.BoxLineReduction);

    private static SolvingStep? Find(CandidateGrid g, Technique technique)
    {
        foreach (var from in g.Type.Houses)
        {
            if (from.Kind == HouseKind.Box != (technique == Technique.PointingPair))
                continue;
            for (var digit = 1; digit <= g.Type.Size; digit++)
            {
                var homes = new List<int>();
                foreach (var cell in from.Cells)
                    if (g.Allows(cell, digit))
                        homes.Add(cell);
                // Two groups never share more cells than one side of a box.
                if (homes.Count < 2 || homes.Count > Math.Max(g.Type.BoxRows, g.Type.BoxColumns))
                    continue;

                foreach (var h in g.Type.HousesOf(homes[0]))
                {
                    var to = g.Type.Houses[h];
                    if (to == from || !homes.All(to.Cells.Contains))
                        continue;
                    CellDigit[] removed = [.. to.Cells.Where(c => g.Allows(c, digit) && !homes.Contains(c)).Select(c => new CellDigit(c, digit))];
                    if (removed.Length > 0)
                        return new(technique, homes, [from, to], [], removed,
                            $"In {from}, {digit} can only go in cells that are also in {to}, so {digit} is ruled out of the rest of {to}.");
                }
            }
        }
        return null;
    }
}
