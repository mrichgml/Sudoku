namespace Sudoku.Engine.Solving;

/// <summary>X-Wing (two lines) and Swordfish (three lines).</summary>
internal static class Fish
{
    public static SolvingStep? Find(CandidateGrid g, int size) =>
        Find(g, size, HouseKind.Row, HouseKind.Column) ?? Find(g, size, HouseKind.Column, HouseKind.Row);

    private static SolvingStep? Find(CandidateGrid g, int size, HouseKind baseKind, HouseKind coverKind)
    {
        House[] bases = [.. g.Type.Houses.Where(h => h.Kind == baseKind)];
        House[] covers = [.. g.Type.Houses.Where(h => h.Kind == coverKind)];
        var homes = new int[bases.Length];
        for (var digit = 1; digit <= g.Type.Size; digit++)
        {
            var usable = new List<int>();
            for (var line = 0; line < bases.Length; line++)
            {
                homes[line] = 0;
                for (var i = 0; i < g.Type.Size; i++)
                    if (g.Allows(bases[line].Cells[i], digit))
                        homes[line] |= 1 << i;
                if (CandidateGrid.Count(homes[line]) is > 1 and var n && n <= size)
                    usable.Add(line);
            }

            foreach (var lines in Combinations.Of(usable, size))
            {
                var crossing = 0;
                foreach (var line in lines)
                    crossing |= homes[line];
                if (CandidateGrid.Count(crossing) != size)
                    continue;

                House[] from = [.. lines.Select(l => bases[l])];
                House[] to = [.. CandidateGrid.Digits(crossing).Select(i => covers[i - 1])];
                CellDigit[] removed = [.. to.SelectMany(h => h.Cells)
                    .Where(c => g.Allows(c, digit) && !from.Any(h => h.Cells.Contains(c)))
                    .Select(c => new CellDigit(c, digit))];
                if (removed.Length == 0)
                    continue;
                int[] cells = [.. from.SelectMany(h => h.Cells).Where(c => g.Allows(c, digit))];
                return new(size == 2 ? Technique.XWing : Technique.Swordfish, cells, [.. from, .. to], [], removed,
                    $"In {Text.Join(from.Select(h => h.ToString()))}, {digit} can only go in {Text.Join(to.Select(h => h.ToString()))}, so {digit} is ruled out of the rest of {Text.Join(to.Select(h => h.ToString()))}.");
            }
        }
        return null;
    }
}
