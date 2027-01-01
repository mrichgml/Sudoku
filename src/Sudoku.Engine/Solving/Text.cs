namespace Sudoku.Engine.Solving;

internal static class Text
{
    public static string Cells(CandidateGrid g, IEnumerable<int> cells) => Join(cells.Select(g.Type.NameOf));

    public static string Digits(int mask) => Join(CandidateGrid.Digits(mask).Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    public static string Join(IEnumerable<string> items)
    {
        string[] all = [.. items];
        return all.Length < 2 ? string.Concat(all) : $"{string.Join(", ", all[..^1])} and {all[^1]}";
    }
}
