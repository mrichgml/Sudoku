namespace Sudoku.Engine;

/// <summary>
/// The rules of one kind of Sudoku, described as data: a square grid plus the groups that cannot
/// repeat a digit. Cells are numbered left to right, top to bottom, from 0.
/// </summary>
public sealed class GameType
{
    public static GameType Classic { get; } = new("classic", "Classic", 3, 3, diagonals: false,
        [Level.Beginner, Level.Easy, Level.Medium, Level.Hard, Level.Expert]);

    public static GameType Diagonal { get; } = new("diagonal", "Diagonal", 3, 3, diagonals: true,
        [Level.Beginner, Level.Easy, Level.Medium, Level.Hard, Level.Expert]);

    // The Mini levels come from a survey of thousands of random puzzles: 4×4 never needed more than
    // hidden singles in a box, and 6×6 almost never needed a pair or triple (Hard) without more.
    public static GameType Mini4 { get; } = new("mini4", "Mini 4×4", 2, 2, diagonals: false,
        [Level.Beginner]);

    public static GameType Mini6 { get; } = new("mini6", "Mini 6×6", 2, 3, diagonals: false,
        [Level.Beginner, Level.Easy, Level.Medium, Level.Expert]);

    /// <summary>Stands for every Jigsaw puzzle. Each real one has its own regions, made by <see cref="WithRegions"/>.</summary>
    public static GameType Jigsaw { get; } = new("jigsaw", "Jigsaw", 3, 3, diagonals: false,
        [Level.Beginner, Level.Easy, Level.Medium, Level.Hard, Level.Expert],
        [.. "111113333112122333122225563444225563445555666744495696747899696777889999777888888".Select(c => c - '1')]);

    /// <summary>Stands for every Killer puzzle. Each real one has its own cages, made by <see cref="WithCages(string)"/>.</summary>
    public static GameType Killer { get; } = new("killer", "Killer", 3, 3, diagonals: false,
        [Level.Beginner, Level.Easy, Level.Medium, Level.Hard, Level.Expert]);

    public static IReadOnlyList<GameType> All { get; } = [Classic, Mini4, Mini6, Diagonal, Jigsaw, Killer];

    private readonly int[][] _peers;
    private readonly int[][] _housesOfCell;
    private readonly bool[] _sees;
    private readonly Cage?[] _cageOf;

    private GameType(string id, string name, int boxRows, int boxColumns, bool diagonals, Level[] levels, int[]? regions = null, IReadOnlyList<Cage>? cages = null)
    {
        Id = id;
        Name = name;
        BoxRows = boxRows;
        BoxColumns = boxColumns;
        Size = boxRows * boxColumns;
        CellCount = Size * Size;
        AllDigits = (1 << Size) - 1;
        Levels = levels;
        Houses = BuildHouses(diagonals, regions);
        Regions = regions is null ? null : string.Concat(regions.Select(r => (char)('1' + r)));

        _sees = new bool[CellCount * CellCount];
        Cages = cages ?? [];
        _cageOf = new Cage?[CellCount];
        foreach (var cage in Cages)
            foreach (var cell in cage.Cells)
                _cageOf[cell] = cage;

        foreach (var group in Houses.Select(h => h.Cells).Concat(Cages.Select(c => c.Cells)))
            foreach (var a in group)
                foreach (var b in group)
                    if (a != b)
                        _sees[a * CellCount + b] = true;

        _peers = [.. Enumerable.Range(0, CellCount).Select(c => Enumerable.Range(0, CellCount).Where(o => Sees(c, o)).ToArray())];
        _housesOfCell = [.. Enumerable.Range(0, CellCount).Select(c => Enumerable.Range(0, Houses.Count).Where(h => Houses[h].Cells.Contains(c)).ToArray())];
    }

    /// <summary>A stable identifier, safe to save in files.</summary>
    public string Id { get; }
    public string Name { get; }

    /// <summary>The number of rows, columns and digits.</summary>
    public int Size { get; }
    public int BoxRows { get; }
    public int BoxColumns { get; }
    public int CellCount { get; }

    /// <summary>A mask with one bit set per digit; digit d is bit d - 1.</summary>
    public int AllDigits { get; }

    public IReadOnlyList<House> Houses { get; }

    /// <summary>For Jigsaw, one character per cell saying which region it is in, from 1. Otherwise null.</summary>
    public string? Regions { get; }

    /// <summary>For Killer, the cages, which cover the whole grid. Otherwise empty.</summary>
    public IReadOnlyList<Cage> Cages { get; }

    public Cage? CageOf(int cell) => _cageOf[cell];

    /// <summary>The cages as text, such as "17:0,1 6:2,3,12": each total, then its cells. Null when there are none.</summary>
    public string? CageText => Cages.Count == 0 ? null : string.Join(' ', Cages.Select(c => $"{c.Sum}:{string.Join(',', c.Cells)}"));

    /// <summary>The ability levels this grid can really provide. Small grids cannot need the harder techniques.</summary>
    public IReadOnlyList<Level> Levels { get; }

    /// <summary>The cells that share a group or cage with this one.</summary>
    public ReadOnlySpan<int> PeersOf(int cell) => _peers[cell];

    /// <summary>Indexes into <see cref="Houses"/> of the groups containing this cell.</summary>
    public ReadOnlySpan<int> HousesOf(int cell) => _housesOfCell[cell];

    /// <summary>Whether two cells share a group or cage, so cannot hold the same digit.</summary>
    public bool Sees(int a, int b) => _sees[a * CellCount + b];

    public int RowOf(int cell) => cell / Size;
    public int ColumnOf(int cell) => cell % Size;

    /// <summary>A readable cell name such as r3c7.</summary>
    public string NameOf(int cell) => $"r{RowOf(cell) + 1}c{ColumnOf(cell) + 1}";

    /// <summary>Jigsaw with the given regions, written like <see cref="Regions"/>.</summary>
    public static GameType WithRegions(string regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        int[] numbers = [.. regions.Select(c => c - '1')];
        if (numbers.Length != 81 || Enumerable.Range(0, 9).Any(r => numbers.Count(n => n == r) != 9 || !Generation.RegionMaker.IsConnected(numbers, r)))
            throw new FormatException("Jigsaw needs nine regions of nine joined cells.");
        return WithRegions(numbers);
    }

    internal static GameType WithRegions(int[] regions) =>
        new(Jigsaw.Id, Jigsaw.Name, 3, 3, diagonals: false, [.. Jigsaw.Levels], regions);

    /// <summary>Killer with the given cages, written like <see cref="CageText"/>.</summary>
    public static GameType WithCages(string cages)
    {
        ArgumentNullException.ThrowIfNull(cages);
        var list = new List<Cage>();
        foreach (var part in cages.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = part.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0 || !TryRead(part[..colon], out var sum))
                throw new FormatException($"'{part}' is not a cage.");
            int[] cells = [.. part[(colon + 1)..].Split(',').Select(c => TryRead(c, out var cell) && cell < 81 ? cell : throw new FormatException($"'{part}' is not a cage.")).Order()];
            var map = new int[81];
            foreach (var cell in cells)
                map[cell] = 1;
            if (!Generation.RegionMaker.IsConnected(map, 1) || CageSums.Sets(cells.Length, sum).IsEmpty)
                throw new FormatException($"'{part}' is not joined up, or cannot make its total.");
            list.Add(new(sum, cells));
        }
        if (!list.SelectMany(c => c.Cells).Order().SequenceEqual(Enumerable.Range(0, 81)))
            throw new FormatException("Killer needs every cell to be in one cage.");
        return WithCages(list);

        static bool TryRead(string text, out int number) =>
            int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number);
    }

    internal static GameType WithCages(IReadOnlyList<Cage> cages) =>
        new(Killer.Id, Killer.Name, 3, 3, diagonals: false, [.. Killer.Levels], cages: cages);

    public static GameType FromId(string id) =>
        All.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException($"Unknown game type '{id}'.", nameof(id));

    public override string ToString() => Name;

    private List<House> BuildHouses(bool diagonals, int[]? regions)
    {
        var all = Enumerable.Range(0, Size).ToArray();
        var houses = new List<House>();
        foreach (var r in all)
            houses.Add(new(HouseKind.Row, r + 1, [.. all.Select(c => r * Size + c)]));
        foreach (var c in all)
            houses.Add(new(HouseKind.Column, c + 1, [.. all.Select(r => r * Size + c)]));
        foreach (var b in all)
        {
            if (regions is not null)
            {
                houses.Add(new(HouseKind.Region, b + 1, [.. Enumerable.Range(0, CellCount).Where(c => regions[c] == b)]));
                continue;
            }
            // Each band holds BoxRows boxes side by side, because Size / BoxColumns == BoxRows.
            var top = b / BoxRows * BoxRows;
            var left = b % BoxRows * BoxColumns;
            houses.Add(new(HouseKind.Box, b + 1, [.. all.Select(i => (top + i / BoxColumns) * Size + left + i % BoxColumns)]));
        }
        if (diagonals)
        {
            houses.Add(new(HouseKind.Diagonal, 1, [.. all.Select(i => i * Size + i)]));
            houses.Add(new(HouseKind.Diagonal, 2, [.. all.Select(i => i * Size + Size - 1 - i)]));
        }
        return houses;
    }
}
