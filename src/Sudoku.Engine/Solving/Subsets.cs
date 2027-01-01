namespace Sudoku.Engine.Solving;

internal static class Subsets
{
    /// <summary>A few cells that hold only the same few digits keep those digits to themselves.</summary>
    public static SolvingStep? Naked(CandidateGrid g, int size)
    {
        foreach (var house in g.Type.Houses)
        {
            var small = new List<int>();
            foreach (var cell in house.Cells)
                if (CandidateGrid.Count(g.CandidatesOf(cell)) is > 1 and var n && n <= size)
                    small.Add(cell);

            foreach (var cells in Combinations.Of(small, size))
            {
                var digits = 0;
                foreach (var cell in cells)
                    digits |= g.CandidatesOf(cell);
                if (CandidateGrid.Count(digits) != size)
                    continue;
                CellDigit[] removed = [.. house.Cells.Where(c => !cells.Contains(c))
                    .SelectMany(c => CandidateGrid.Digits(g.CandidatesOf(c) & digits).Select(d => new CellDigit(c, d)))];
                if (removed.Length > 0)
                    return new(size == 2 ? Technique.NakedPair : Technique.NakedTriple, [.. cells], [house], [], removed,
                        $"In {house}, {Text.Cells(g, cells)} can only hold {Text.Digits(digits)}, so those digits are ruled out of the rest of {house}.");
            }
        }
        return null;
    }

    /// <summary>A few digits that fit only in the same few cells keep every other digit out of them.</summary>
    public static SolvingStep? Hidden(CandidateGrid g, int size)
    {
        foreach (var house in g.Type.Houses)
        {
            var homes = new int[g.Type.Size + 1];
            for (var i = 0; i < house.Cells.Count; i++)
                foreach (var digit in CandidateGrid.Digits(g.CandidatesOf(house.Cells[i])))
                    homes[digit] |= 1 << i;
            var rare = new List<int>();
            for (var digit = 1; digit <= g.Type.Size; digit++)
                if (CandidateGrid.Count(homes[digit]) is > 1 and var n && n <= size)
                    rare.Add(digit);

            foreach (var digits in Combinations.Of(rare, size))
            {
                int where = 0, keep = 0;
                foreach (var digit in digits)
                {
                    where |= homes[digit];
                    keep |= 1 << (digit - 1);
                }
                if (CandidateGrid.Count(where) != size)
                    continue;
                int[] cells = [.. CandidateGrid.Digits(where).Select(i => house.Cells[i - 1])];
                CellDigit[] removed = [.. cells.SelectMany(c => CandidateGrid.Digits(g.CandidatesOf(c) & ~keep).Select(d => new CellDigit(c, d)))];
                if (removed.Length > 0)
                    return new(size == 2 ? Technique.HiddenPair : Technique.HiddenTriple, cells, [house], [], removed,
                        $"In {house}, {Text.Digits(keep)} can only go in {Text.Cells(g, cells)}, so every other digit is ruled out of those cells.");
            }
        }
        return null;
    }
}
