namespace Sudoku.Engine.Solving;

internal static class Singles
{
    public static SolvingStep? LastCell(CandidateGrid g)
    {
        foreach (var house in g.Type.Houses)
        {
            var empty = -1;
            var count = 0;
            foreach (var cell in house.Cells)
                if (g.Values[cell] == 0)
                {
                    empty = cell;
                    count++;
                }
            if (count == 1 && CandidateGrid.Count(g.CandidatesOf(empty)) == 1)
            {
                var digit = CandidateGrid.LowestDigit(g.CandidatesOf(empty));
                return Place(Technique.LastCell, empty, digit, [house],
                    $"{g.Type.NameOf(empty)} is the last empty cell in {house}, so it must be {digit}.");
            }
        }
        return null;
    }

    public static SolvingStep? HiddenInBox(CandidateGrid g) => Hidden(g, Technique.HiddenSingleInBox);

    public static SolvingStep? HiddenInLine(CandidateGrid g) => Hidden(g, Technique.HiddenSingleInLine);

    public static SolvingStep? Naked(CandidateGrid g)
    {
        for (var cell = 0; cell < g.Type.CellCount; cell++)
            if (CandidateGrid.Count(g.CandidatesOf(cell)) == 1)
            {
                var digit = CandidateGrid.LowestDigit(g.CandidatesOf(cell));
                return Place(Technique.NakedSingle, cell, digit, [],
                    $"Every digit except {digit} is ruled out for {g.Type.NameOf(cell)}.");
            }
        return null;
    }

    private static SolvingStep? Hidden(CandidateGrid g, Technique technique)
    {
        foreach (var house in g.Type.Houses)
        {
            if (house.Kind == HouseKind.Box != (technique == Technique.HiddenSingleInBox))
                continue;
            int once = 0, twice = 0;
            foreach (var cell in house.Cells)
            {
                twice |= once & g.CandidatesOf(cell);
                once |= g.CandidatesOf(cell);
            }
            if ((once & ~twice) == 0)
                continue;
            var digit = CandidateGrid.LowestDigit(once & ~twice);
            var home = house.Cells.First(c => g.Allows(c, digit));
            return Place(technique, home, digit, [house],
                $"In {house}, {digit} can only go in {g.Type.NameOf(home)}.");
        }
        return null;
    }

    private static SolvingStep Place(Technique technique, int cell, int digit, House[] houses, string why) =>
        new(technique, [cell], houses, [new(cell, digit)], [], why);
}
